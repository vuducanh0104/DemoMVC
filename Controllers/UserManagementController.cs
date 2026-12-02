using System.Data;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize(Roles = "Admin")]
public sealed class UserManagementController(
    ApplicationDbcontext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var term = searchString?.Trim() ?? string.Empty;
        var usersQuery = userManager.Users.AsNoTracking();
        if (term.Length > 0)
        {
            usersQuery = usersQuery.Where(user =>
                (user.Email != null && user.Email.Contains(term)) ||
                (user.UserName != null && user.UserName.Contains(term)));
        }

        var page = await PaginatedList<ApplicationUser>.CreateAsync(
            usersQuery.OrderBy(user => user.UserName),
            pageNumber,
            pageSize,
            HttpContext.RequestAborted);

        var pageUserIds = page.Items.Select(user => user.Id).ToArray();
        var roleAssignments = await dbContext.UserRoles
            .Where(userRole => pageUserIds.Contains(userRole.UserId))
            .Join(
                dbContext.Roles,
                userRole => userRole.RoleId,
                role => role.Id,
                (userRole, role) => new { userRole.UserId, RoleName = role.Name! })
            .ToListAsync(HttpContext.RequestAborted);
        var rolesByUser = roleAssignments
            .GroupBy(assignment => assignment.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(assignment => assignment.RoleName).ToList());
        var now = DateTimeOffset.UtcNow;
        var managedUsers = new List<ManagedUserViewModel>();
        foreach (var user in page.Items)
        {
            managedUsers.Add(new ManagedUserViewModel
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                EmailConfirmed = user.EmailConfirmed,
                IsLockedOut = user.LockoutEnabled &&
                    user.LockoutEnd is { } lockoutEnd &&
                    lockoutEnd >= now,
                Roles = rolesByUser.TryGetValue(user.Id, out var roles)
                    ? roles
                    : []
            });
        }

        return View(new UserManagementViewModel
        {
            Search = term,
            Page = page.PageNumber,
            TotalPages = page.TotalPages,
            Pagination = new PaginationViewModel
            {
                SearchString = term,
                PageNumber = page.PageNumber,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount,
                TotalPages = page.TotalPages
            },
            Users = managedUsers,
            Roles = await roleManager.Roles
                .OrderBy(role => role.Name)
                .Select(role => role.Name!)
                .ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var model = new ManagedUserViewModel
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            EmailConfirmed = user.EmailConfirmed,
            IsLockedOut = await userManager.IsLockedOutAsync(user),
            StudentCode = user.StudentCode,
            Roles = (await userManager.GetRolesAsync(user)).ToList()
        };
        model.AvailableStudents = await dbContext.Student
            .AsNoTracking()
            .Where(student =>
                student.StudentCode == user.StudentCode ||
                !dbContext.Users.Any(account => account.StudentCode == student.StudentCode))
            .OrderBy(student => student.StudentCode)
            .Select(student => new SelectListItem
            {
                Value = student.StudentCode,
                Text = student.StudentCode + " — " + student.FullName
            })
            .ToListAsync(HttpContext.RequestAborted);
        return IsAjaxRequest()
            ? PartialView("_DetailsModal", model)
            : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkStudent(string userId, string? studentCode)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        var normalizedStudentCode = studentCode?.Trim();
        if (!string.IsNullOrEmpty(normalizedStudentCode))
        {
            var studentExists = await dbContext.Student
                .AnyAsync(student => student.StudentCode == normalizedStudentCode);
            var linkedToAnotherUser = await dbContext.Users
                .AnyAsync(account =>
                    account.StudentCode == normalizedStudentCode &&
                    account.Id != userId);
            if (!studentExists || linkedToAnotherUser)
            {
                TempData["Error"] = "Sinh viên không tồn tại hoặc đã được liên kết với tài khoản khác.";
                return RedirectToAction(nameof(Details), new { id = userId });
            }
        }

        user.StudentCode = string.IsNullOrEmpty(normalizedStudentCode)
            ? null
            : normalizedStudentCode;
        try
        {
            await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is SqliteException
            {
                SqliteExtendedErrorCode: 787 or 1555 or 2067
            })
        {
            TempData["Error"] = "Không thể liên kết hồ sơ; sinh viên có thể đã bị xóa hoặc gán cho tài khoản khác.";
            return RedirectToAction(nameof(Details), new { id = userId });
        }

        TempData["Message"] = user.StudentCode is null
            ? "Đã gỡ liên kết sinh viên khỏi tài khoản."
            : "Đã liên kết tài khoản với sinh viên.";
        return RedirectToAction(nameof(Details), new { id = userId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(ChangeUserRoleViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Dữ liệu thay đổi vai trò không hợp lệ.";
            return RedirectToAction(nameof(Index), new
            {
                searchString = model.Search,
                pageNumber = model.Page,
                pageSize = model.PageSize
            });
        }

        var user = await userManager.FindByIdAsync(model.UserId);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            TempData["Error"] = "Bạn không thể tự thay đổi vai trò của chính mình.";
            return RedirectToAction(nameof(Index), new
            {
                searchString = model.Search,
                pageNumber = model.Page,
                pageSize = model.PageSize
            });
        }

        if (!await roleManager.RoleExistsAsync(model.RoleName))
        {
            TempData["Error"] = "Vai trò được chọn không tồn tại.";
            return RedirectToAction(nameof(Index), new
            {
                searchString = model.Search,
                pageNumber = model.Page,
                pageSize = model.PageSize
            });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            HttpContext.RequestAborted);
        var currentRoles = await userManager.GetRolesAsync(user);
        if (currentRoles.Contains("Admin") && model.RoleName != "Admin")
        {
            var admins = await userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
            {
                TempData["Error"] = "Không thể hạ quyền Admin cuối cùng.";
                return RedirectToAction(nameof(Index), new
                {
                    searchString = model.Search,
                    pageNumber = model.Page,
                    pageSize = model.PageSize
                });
            }
        }

        if (!currentRoles.Contains(model.RoleName))
        {
            var addResult = await userManager.AddToRoleAsync(user, model.RoleName);
            if (!addResult.Succeeded)
            {
                await transaction.RollbackAsync(HttpContext.RequestAborted);
                TempData["Error"] = string.Join(" ", addResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index), new
                {
                    searchString = model.Search,
                    pageNumber = model.Page,
                    pageSize = model.PageSize
                });
            }
        }

        var otherRoles = currentRoles.Where(role => role != model.RoleName).ToArray();
        if (otherRoles.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, otherRoles);
            if (!removeResult.Succeeded)
            {
                await transaction.RollbackAsync(HttpContext.RequestAborted);
                TempData["Error"] = string.Join(" ", removeResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index), new
                {
                    searchString = model.Search,
                    pageNumber = model.Page,
                    pageSize = model.PageSize
                });
            }
        }

        await transaction.CommitAsync(HttpContext.RequestAborted);
        TempData["Message"] = $"Đã cập nhật vai trò cho {user.UserName}.";
        return RedirectToAction(nameof(Index), new
        {
            searchString = model.Search,
            pageNumber = model.Page,
            pageSize = model.PageSize
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLockout(
        string userId,
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            TempData["Error"] = "Bạn không thể khóa tài khoản của chính mình.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            HttpContext.RequestAborted);
        var isLockedOut = await userManager.IsLockedOutAsync(user);
        if (!isLockedOut)
        {
            if (await userManager.IsInRoleAsync(user, "Admin") &&
                (await userManager.GetUsersInRoleAsync("Admin")).Count <= 1)
            {
                TempData["Error"] = "Không thể khóa tài khoản Admin cuối cùng.";
                return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
            }

            var enableResult = await userManager.SetLockoutEnabledAsync(user, true);
            if (!enableResult.Succeeded)
            {
                TempData["Error"] = string.Join(" ", enableResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
            }

            var lockResult = await userManager.SetLockoutEndDateAsync(
                user,
                DateTimeOffset.UtcNow.AddYears(100));
            if (!lockResult.Succeeded)
            {
                TempData["Error"] = string.Join(" ", lockResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
            }

            TempData["Message"] = $"Đã khóa tài khoản {user.UserName}.";
        }
        else
        {
            var unlockResult = await userManager.SetLockoutEndDateAsync(user, null);
            if (!unlockResult.Succeeded)
            {
                TempData["Error"] = string.Join(" ", unlockResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
            }

            TempData["Message"] = $"Đã mở khóa tài khoản {user.UserName}.";
        }

        await transaction.CommitAsync(HttpContext.RequestAborted);
        return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string userId,
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == userManager.GetUserId(User))
        {
            TempData["Error"] = "Bạn không thể xóa tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            HttpContext.RequestAborted);
        if (await userManager.IsInRoleAsync(user, "Admin") &&
            (await userManager.GetUsersInRoleAsync("Admin")).Count <= 1)
        {
            TempData["Error"] = "Không thể xóa tài khoản Admin cuối cùng.";
            return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
        }

        var result = await userManager.DeleteAsync(user);
        if (result.Succeeded)
        {
            await transaction.CommitAsync(HttpContext.RequestAborted);
        }

        TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded
            ? $"Đã xóa tài khoản {user.UserName}."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Index), new { searchString, pageNumber, pageSize });
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.Ordinal);
}
