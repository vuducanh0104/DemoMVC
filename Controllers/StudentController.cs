using System.Data;
using DemoMVC.Authorization;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public class StudentController : Controller
{
    private readonly ApplicationDbcontext _context;

    public StudentController(ApplicationDbcontext context)
    {
        _context = context;
    }

    [Authorize(Policy = "Students.Read")]
    public async Task<IActionResult> Index(
        string? searchString,
        int pageNumber = 1,
        int pageSize = PaginationOptions.DefaultPageSize,
        string? departmentCode = null)
    {
        var normalizedSearch = searchString?.Trim() ?? string.Empty;
        var normalizedDepartmentCode = departmentCode?.Trim() ?? string.Empty;
        var query = _context.Student.AsNoTracking();

        if (normalizedDepartmentCode.Length > 0)
        {
            query = query.Where(student => student.DepartmentCode == normalizedDepartmentCode);
        }

        if (normalizedSearch.Length > 0)
        {
            var searchPattern = SearchPattern.CreateContainsPattern(normalizedSearch);
            query = query.Where(student =>
                EF.Functions.Like(student.StudentCode, searchPattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(student.FullName, searchPattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(student.Email, searchPattern, SearchPattern.EscapeCharacter) ||
                (student.Address != null &&
                 EF.Functions.Like(student.Address, searchPattern, SearchPattern.EscapeCharacter)) ||
                EF.Functions.Like(
                    student.AdmissionYear.ToString(),
                    searchPattern,
                    SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(student.TrainingSystemCode, searchPattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(student.MajorCode, searchPattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(student.DepartmentCode, searchPattern, SearchPattern.EscapeCharacter) ||
                (student.Department != null &&
                 EF.Functions.Like(
                     student.Department.Name,
                     searchPattern,
                     SearchPattern.EscapeCharacter)));
        }

        var students = await PaginatedList<Student>.CreateAsync(
            query.Include(student => student.Department)
                .OrderBy(student => student.StudentCode),
            pageNumber,
            pageSize,
            HttpContext.RequestAborted);
        ViewData["DepartmentFilter"] = new SelectList(
            await _context.Departments
                .AsNoTracking()
                .OrderBy(department => department.Name)
                .ToListAsync(HttpContext.RequestAborted),
            nameof(Department.DepartmentCode),
            nameof(Department.Name),
            normalizedDepartmentCode);

        return View(new PagedListViewModel<Student>
        {
            Items = students.Items,
            Pagination = new PaginationViewModel
            {
                SearchString = normalizedSearch,
                PageNumber = students.PageNumber,
                PageSize = students.PageSize,
                TotalCount = students.TotalCount,
                TotalPages = students.TotalPages,
                DepartmentCode = normalizedDepartmentCode
            }
        });
    }

    [Authorize(Policy = "Students.Manage")]
    public async Task<IActionResult> Create()
    {
        await PopulateDepartmentsAsync();
        var student = new Student { AdmissionYear = DateTime.Now.Year };
        return IsAjaxRequest()
            ? PartialView("_CreateModal", student)
            : View(student);
    }

    [HttpPost]
    [Authorize(Policy = "Students.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("FullName,Address,Email,AdmissionYear,TrainingSystemCode,MajorCode,DepartmentCode")]
        Student student)
    {
        ModelState.Remove(nameof(student.StudentCode));

        if (!await _context.Departments.AnyAsync(
                department => department.DepartmentCode == student.DepartmentCode))
        {
            ModelState.AddModelError(
                nameof(student.DepartmentCode),
                "Vui lòng chọn một khoa hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_CreateModal", student)
                : View(student);
        }

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                HttpContext.RequestAborted);
            var prefix = $"{student.AdmissionYear % 100:00}" +
                         $"{student.TrainingSystemCode}{student.MajorCode}";
            var existingCodes = await _context.Student
                .Where(item => item.StudentCode.StartsWith(prefix))
                .Select(item => item.StudentCode)
                .ToListAsync(HttpContext.RequestAborted);
            var lastSequence = existingCodes
                .Where(code => code.Length == prefix.Length + 4)
                .Select(code => int.TryParse(code.AsSpan(prefix.Length), out var sequence)
                    ? sequence
                    : 0)
                .DefaultIfEmpty(0)
                .Max();

            if (lastSequence >= 9999)
            {
                await transaction.RollbackAsync(HttpContext.RequestAborted);
                ModelState.AddModelError(
                    string.Empty,
                    $"Mã sinh viên với tiền tố {prefix} đã vượt quá 4 chữ số thứ tự.");
                await PopulateDepartmentsAsync();
                return IsAjaxRequest()
                    ? PartialView("_CreateModal", student)
                    : View(student);
            }

            student.StudentCode = $"{prefix}{lastSequence + 1:0000}";
            _context.Student.Add(student);
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
            await transaction.CommitAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể cấp mã sinh viên duy nhất hoặc khoa không còn hợp lệ. Vui lòng thử lại.");
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_CreateModal", student)
                : View(student);
        }
        catch (DbUpdateException exception) when (IsSqliteWriteConflict(exception))
        {
            ModelState.AddModelError(
                string.Empty,
                "Một thao tác khác đang ghi dữ liệu. Vui lòng thử lại.");
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_CreateModal", student)
                : View(student);
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            ModelState.AddModelError(
                string.Empty,
                "Một thao tác khác đang ghi dữ liệu. Vui lòng thử lại.");
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_CreateModal", student)
                : View(student);
        }

        TempData["Message"] = $"Đã thêm sinh viên với mã {student.StudentCode}.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Students.Manage")]
    public async Task<IActionResult> Edit(string? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var student = await _context.Student.FindAsync(id);
        if (student is null)
        {
            return NotFound();
        }

        await PopulateDepartmentsAsync();
        return IsAjaxRequest()
            ? PartialView("_EditModal", student)
            : View(student);
    }

    [HttpPost]
    [Authorize(Policy = "Students.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        string id,
        [Bind("StudentCode,FullName,Address,Email,AdmissionYear,TrainingSystemCode,MajorCode,DepartmentCode")]
        Student input)
    {
        if (id != input.StudentCode)
        {
            return NotFound();
        }

        var student = await _context.Student.FindAsync(id);
        if (student is null)
        {
            return NotFound();
        }

        if (input.AdmissionYear != student.AdmissionYear)
        {
            ModelState.AddModelError(
                nameof(input.AdmissionYear),
                "Năm nhập học không thể thay đổi sau khi mã sinh viên đã được tạo.");
        }

        if (!string.Equals(input.TrainingSystemCode, student.TrainingSystemCode, StringComparison.Ordinal))
        {
            ModelState.AddModelError(
                nameof(input.TrainingSystemCode),
                "Mã hệ đào tạo không thể thay đổi sau khi mã sinh viên đã được tạo.");
        }

        if (!string.Equals(input.MajorCode, student.MajorCode, StringComparison.Ordinal))
        {
            ModelState.AddModelError(
                nameof(input.MajorCode),
                "Mã ngành không thể thay đổi sau khi mã sinh viên đã được tạo.");
        }

        if (!await _context.Departments.AnyAsync(
                department => department.DepartmentCode == input.DepartmentCode))
        {
            ModelState.AddModelError(
                nameof(input.DepartmentCode),
                "Vui lòng chọn một khoa hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_EditModal", input)
                : View(input);
        }

        student.FullName = input.FullName;
        student.Address = input.Address;
        student.Email = input.Email;
        student.DepartmentCode = input.DepartmentCode;
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            ModelState.AddModelError(
                nameof(input.DepartmentCode),
                "Khoa không còn hợp lệ. Chọn lại một khoa hiện có.");
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_EditModal", input)
                : View(input);
        }
        catch (DbUpdateException exception) when (IsSqliteWriteConflict(exception))
        {
            ModelState.AddModelError(string.Empty, "Database đang được ghi bởi thao tác khác. Vui lòng thử lại.");
            await PopulateDepartmentsAsync();
            return IsAjaxRequest()
                ? PartialView("_EditModal", input)
                : View(input);
        }

        TempData["Message"] = "Đã cập nhật thông tin sinh viên.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = "Students.Read")]
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var student = await _context.Student
            .AsNoTracking()
            .Include(item => item.Department)
            .FirstOrDefaultAsync(item => item.StudentCode == id);
        if (student is null)
        {
            return NotFound();
        }

        return IsAjaxRequest()
            ? PartialView("_DetailsModal", student)
            : View(student);
    }

    [Authorize(Policy = "Students.Manage")]
    public async Task<IActionResult> Delete(string? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var student = await _context.Student
            .AsNoTracking()
            .Include(item => item.Department)
            .FirstOrDefaultAsync(item => item.StudentCode == id);
        if (student is null)
        {
            return NotFound();
        }

        ViewData["HasLinkedAccount"] = await _context.Users
            .AnyAsync(user => user.StudentCode == id, HttpContext.RequestAborted);
        ViewData["HasAssessmentRecords"] =
            await _context.AssessmentRequirements.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted) ||
            await _context.AssessmentRegistrations.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted) ||
            await _context.AssessmentAttempts.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted);
        return IsAjaxRequest()
            ? PartialView("_DeleteModal", student)
            : View(student);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Policy = "Students.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var student = await _context.Student.FindAsync(id);
        if (student is null)
        {
            return NotFound();
        }

        var isLinkedOrHasAssessmentData =
            await _context.Users.AnyAsync(
                user => user.StudentCode == id,
                HttpContext.RequestAborted) ||
            await _context.AssessmentRequirements.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted) ||
            await _context.AssessmentRegistrations.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted) ||
            await _context.AssessmentAttempts.AnyAsync(
                item => item.StudentCode == id,
                HttpContext.RequestAborted);
        if (isLinkedOrHasAssessmentData)
        {
            const string message = "Không thể xóa sinh viên đã liên kết tài khoản hoặc có dữ liệu thi.";
            if (IsAjaxRequest())
            {
                return Conflict(new { success = false, message });
            }

            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        _context.Student.Remove(student);
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch (DbUpdateException exception) when (IsSqliteConstraintViolation(exception))
        {
            const string message = "Không thể xóa sinh viên đang được dữ liệu khác sử dụng.";
            if (IsAjaxRequest())
            {
                return Conflict(new { success = false, message });
            }

            TempData["Error"] = message;
            return RedirectToAction(nameof(Index));
        }
        TempData["Message"] = "Đã xóa sinh viên.";
        if (IsAjaxRequest())
        {
            return Json(new { success = true });
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateDepartmentsAsync()
    {
        ViewData["DepartmentCode"] = new SelectList(
            await _context.Departments
                .AsNoTracking()
                .OrderBy(department => department.Name)
                .ToListAsync(),
            nameof(Department.DepartmentCode),
            nameof(Department.Name));
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.Ordinal);

    private static bool IsSqliteConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteExtendedErrorCode: 1555 or 2067 or 787
        };

    private static bool IsSqliteWriteConflict(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteErrorCode: 5 or 6 };
}
