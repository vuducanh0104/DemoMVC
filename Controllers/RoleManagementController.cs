using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize(Roles = "Admin")]
public sealed class RoleManagementController(
    ApplicationDbcontext dbContext,
    RoleManager<IdentityRole> roleManager) : Controller
{
    private static readonly HashSet<string> SystemRoles =
        new(StringComparer.OrdinalIgnoreCase) { "Admin", "Manager", "User" };

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var term = searchString?.Trim() ?? string.Empty;
        var rolesQuery = roleManager.Roles.AsNoTracking();
        if (term.Length > 0)
        {
            rolesQuery = rolesQuery.Where(role =>
                role.Name != null && role.Name.Contains(term));
        }

        var page = await PaginatedList<IdentityRole>.CreateAsync(
            rolesQuery.OrderBy(role => role.Name),
            pageNumber,
            pageSize,
            HttpContext.RequestAborted);
        var roleIds = page.Items.Select(role => role.Id).ToArray();
        var userCounts = await dbContext.UserRoles
            .AsNoTracking()
            .Where(userRole => roleIds.Contains(userRole.RoleId))
            .GroupBy(userRole => userRole.RoleId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Key, item => item.Count, HttpContext.RequestAborted);
        var roleClaims = await dbContext.RoleClaims
            .AsNoTracking()
            .Where(claim => roleIds.Contains(claim.RoleId) &&
                            claim.ClaimType == ApplicationPermissions.ClaimType)
            .ToListAsync(HttpContext.RequestAborted);

        var items = page.Items.Select(role =>
        {
            var assignedPermissions = roleClaims
                .Where(claim => claim.RoleId == role.Id)
                .Select(claim => claim.ClaimValue)
                .ToHashSet(StringComparer.Ordinal);
            var isAdmin = string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase);

            return new ManagedRoleViewModel
            {
                Id = role.Id,
                Name = role.Name ?? string.Empty,
                UserCount = userCounts.GetValueOrDefault(role.Id),
                IsSystemRole = SystemRoles.Contains(role.Name ?? string.Empty),
                Permissions = ApplicationPermissions.All
                    .Select(permission => new RolePermissionViewModel
                    {
                        Name = permission.Name,
                        DisplayName = permission.DisplayName,
                        IsAssigned = isAdmin || assignedPermissions.Contains(permission.Name)
                    })
                    .ToList()
            };
        }).ToList();

        return View(new RoleManagementViewModel
        {
            Pagination = new PaginationViewModel
            {
                SearchString = term,
                PageNumber = page.PageNumber,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount,
                TotalPages = page.TotalPages
            },
            Roles = items
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleManagementViewModel model)
    {
        var roleName = model.NewRoleName?.Trim() ?? string.Empty;
        if (roleName.Length is < 2 or > 50 ||
            roleName.Any(character => !char.IsLetterOrDigit(character) && character != ' '))
        {
            TempData["Error"] = "Tên vai trò phải dài 2-50 ký tự và chỉ gồm chữ, số hoặc khoảng trắng.";
            return RedirectToAction(nameof(Index), new
            {
                searchString = model.Pagination.SearchString,
                pageNumber = model.Pagination.PageNumber,
                pageSize = model.Pagination.PageSize
            });
        }

        if (SystemRoles.Contains(roleName) || await roleManager.RoleExistsAsync(roleName))
        {
            TempData["Error"] = "Vai trò này đã tồn tại hoặc là vai trò mặc định.";
            return RedirectToAction(nameof(Index), new
            {
                searchString = model.Pagination.SearchString,
                pageNumber = model.Pagination.PageNumber,
                pageSize = model.Pagination.PageSize
            });
        }

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded
            ? $"Đã tạo vai trò {roleName}."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index), new
        {
            searchString = model.Pagination.SearchString,
            pageNumber = model.Pagination.PageNumber,
            pageSize = model.Pagination.PageSize
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePermissions(
        string roleId,
        string[]? permissions,
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            return NotFound();
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "Quyền của Admin được cấp đầy đủ và không thể thay đổi tại đây.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        var selected = (permissions ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        if (selected.Any(permission => !ApplicationPermissions.IsKnown(permission)))
        {
            TempData["Error"] = "Danh sách quyền gửi lên không hợp lệ.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            HttpContext.RequestAborted);
        var existingClaims = await roleManager.GetClaimsAsync(role);
        foreach (var permission in ApplicationPermissions.All)
        {
            var existing = existingClaims
                .Where(claim => claim.Type == ApplicationPermissions.ClaimType &&
                                claim.Value == permission.Name)
                .ToArray();
            var shouldBeAssigned = selected.Contains(permission.Name);

            if (shouldBeAssigned && existing.Length == 0)
            {
                var result = await roleManager.AddClaimAsync(
                    role,
                    new Claim(ApplicationPermissions.ClaimType, permission.Name));
                if (!result.Succeeded)
                {
                    await transaction.RollbackAsync(HttpContext.RequestAborted);
                    TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Description));
                    return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
                }
            }
            else if (!shouldBeAssigned && existing.Length > 0)
            {
                foreach (var claim in existing)
                {
                    var result = await roleManager.RemoveClaimAsync(role, claim);
                    if (!result.Succeeded)
                    {
                        await transaction.RollbackAsync(HttpContext.RequestAborted);
                        TempData["Error"] = string.Join(" ", result.Errors.Select(error => error.Description));
                        return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
                    }
                }
            }
        }

        await transaction.CommitAsync(HttpContext.RequestAborted);
        TempData["Message"] = $"Đã cập nhật quyền cho vai trò {role.Name}. Người dùng cần đăng nhập lại để nhận quyền mới.";
        return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string roleId,
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var role = await roleManager.FindByIdAsync(roleId);
        if (role is null)
        {
            return NotFound();
        }

        if (SystemRoles.Contains(role.Name ?? string.Empty))
        {
            TempData["Error"] = "Không thể xóa vai trò mặc định.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        if (await dbContext.UserRoles.AnyAsync(userRole => userRole.RoleId == role.Id))
        {
            TempData["Error"] = "Không thể xóa vai trò đang được gán cho người dùng.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        var result = await roleManager.DeleteAsync(role);
        TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded
            ? $"Đã xóa vai trò {role.Name}."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
    }
}
