using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public class DepartmentController : Controller
{
    private readonly ApplicationDbcontext _context;

    public DepartmentController(ApplicationDbcontext context)
    {
        _context = context;
    }

    [Authorize(Policy = "Departments.Read")]
    public async Task<IActionResult> Index(
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize)
    {
        var normalizedSearch = searchString?.Trim() ?? string.Empty;
        var query = _context.Departments.AsNoTracking();

        if (normalizedSearch.Length > 0)
        {
            var searchPattern = SearchPattern.CreateContainsPattern(normalizedSearch);
            query = query.Where(department =>
                EF.Functions.Like(
                    department.DepartmentCode,
                    searchPattern,
                    SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(
                    department.Name,
                    searchPattern,
                    SearchPattern.EscapeCharacter));
        }

        var departments = await PaginatedList<Department>.CreateAsync(
            query.OrderBy(department => department.Name)
                .ThenBy(department => department.DepartmentCode),
            pageNumber,
            pageSize,
            HttpContext.RequestAborted);

        return View(new PagedListViewModel<Department>
        {
            Items = departments.Items,
            Pagination = new PaginationViewModel
            {
                SearchString = normalizedSearch,
                PageNumber = departments.PageNumber,
                PageSize = departments.PageSize,
                TotalCount = departments.TotalCount,
                TotalPages = departments.TotalPages
            }
        });
    }

    [Authorize(Policy = "Departments.Manage")]
    public IActionResult Create()
    {
        return IsAjaxRequest()
            ? PartialView("_CreateModal", new Department())
            : View();
    }

    [HttpPost]
    [Authorize(Policy = "Departments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("DepartmentCode,Name")] Department department)
    {
        department.DepartmentCode = department.DepartmentCode?.Trim() ?? string.Empty;
        department.Name = department.Name?.Trim() ?? string.Empty;
        if (await _context.Departments.AnyAsync(
                item => item.DepartmentCode == department.DepartmentCode))
        {
            ModelState.AddModelError(
                nameof(department.DepartmentCode),
                "Mã khoa này đã tồn tại.");
        }

        TryValidateModel(department);
        if (!ModelState.IsValid)
        {
            return IsAjaxRequest()
                ? PartialView("_CreateModal", department)
                : View(department);
        }

        _context.Departments.Add(department);
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            ModelState.AddModelError(
                nameof(department.DepartmentCode),
                "Mã khoa này đã được sử dụng.");
            return IsAjaxRequest()
                ? PartialView("_CreateModal", department)
                : View(department);
        }

        TempData["Message"] = "Đã thêm khoa.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Departments.Manage")]
    public async Task<IActionResult> Edit(string? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var department = await _context.Departments.FindAsync(id);
        if (department is null)
        {
            return NotFound();
        }

        return IsAjaxRequest()
            ? PartialView("_EditModal", department)
            : View(department);
    }

    [HttpPost]
    [Authorize(Policy = "Departments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        string id,
        [Bind("DepartmentCode,Name")] Department input)
    {
        input.DepartmentCode = input.DepartmentCode?.Trim() ?? string.Empty;
        input.Name = input.Name?.Trim() ?? string.Empty;
        TryValidateModel(input);
        if (id != input.DepartmentCode)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return IsAjaxRequest()
                ? PartialView("_EditModal", input)
                : View(input);
        }

        var department = await _context.Departments.FindAsync(id);
        if (department is null)
        {
            return NotFound();
        }

        department.Name = input.Name;
        await _context.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã cập nhật thông tin khoa.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Departments.Read")]
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var department = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.DepartmentCode == id);
        if (department is null)
        {
            return NotFound();
        }

        ViewData["StudentCount"] = await _context.Student
            .CountAsync(student => student.DepartmentCode == id);
        return IsAjaxRequest()
            ? PartialView("_DetailsModal", department)
            : View(department);
    }

    [Authorize(Policy = "Departments.Manage")]
    public async Task<IActionResult> Delete(string? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var department = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.DepartmentCode == id);
        if (department is null)
        {
            return NotFound();
        }

        ViewData["HasStudents"] = await _context.Student
            .AnyAsync(student => student.DepartmentCode == id);
        ViewData["HasAssessments"] = await _context.DepartmentAssessments
            .AnyAsync(assessment => assessment.DepartmentCode == id);
        return IsAjaxRequest()
            ? PartialView("_DeleteModal", department)
            : View(department);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Policy = "Departments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var department = await _context.Departments.FindAsync(id);
        if (department is null)
        {
            return NotFound();
        }

        var hasStudents = await _context.Student.AnyAsync(
            student => student.DepartmentCode == id,
            HttpContext.RequestAborted);
        var hasAssessments = await _context.DepartmentAssessments.AnyAsync(
            assessment => assessment.DepartmentCode == id,
            HttpContext.RequestAborted);
        if (hasStudents || hasAssessments)
        {
            const string message = "Không thể xóa khoa đang được sinh viên hoặc đợt thi sử dụng.";
            if (IsAjaxRequest())
            {
                return Conflict(new { success = false, message });
            }

            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        _context.Departments.Remove(department);
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsSqliteForeignKeyViolation(exception))
        {
            const string message = "Không thể xóa khoa đang được sinh viên hoặc đợt thi sử dụng.";
            if (IsAjaxRequest())
            {
                return Conflict(new { success = false, message });
            }

            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        TempData["Message"] = "Đã xóa khoa.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.Ordinal);

    private static bool IsSqliteConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteExtendedErrorCode: 1555 or 2067
        };

    private static bool IsSqliteForeignKeyViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteExtendedErrorCode: 787 };
}
