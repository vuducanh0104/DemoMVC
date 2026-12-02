using System.Diagnostics;
using DemoMVC.Authorization;
using DemoMVC.Data;
using Microsoft.AspNetCore.Mvc;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbcontext _context;

    public HomeController(ApplicationDbcontext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? admissionYear = null, string? departmentCode = null)
    {
        var canReadStudents = CanAccess("Students.Read");
        var canReadDepartments = CanAccess("Departments.Read");
        var selectedDepartmentCode = canReadDepartments
            ? departmentCode?.Trim()
            : null;
        if (string.IsNullOrEmpty(selectedDepartmentCode))
        {
            selectedDepartmentCode = null;
        }

        var model = new HomeDashboardViewModel
        {
            IsAuthenticated = User.Identity?.IsAuthenticated == true,
            CanReadStudents = canReadStudents,
            CanReadDepartments = canReadDepartments,
            CanManageStudents = CanAccess("Students.Manage"),
            CanManageDepartments = CanAccess("Departments.Manage"),
            SelectedAdmissionYear = admissionYear,
            SelectedDepartmentCode = selectedDepartmentCode
        };

        if (canReadStudents)
        {
            var students = _context.Student.AsNoTracking();
            if (admissionYear.HasValue)
            {
                students = students.Where(student => student.AdmissionYear == admissionYear.Value);
            }

            if (selectedDepartmentCode is not null)
            {
                students = students.Where(student => student.DepartmentCode == selectedDepartmentCode);
            }

            model.StudentCount = await students.CountAsync(HttpContext.RequestAborted);
            model.AdmissionYearOptions = await _context.Student
                .AsNoTracking()
                .Select(student => student.AdmissionYear)
                .Distinct()
                .OrderByDescending(year => year)
                .ToListAsync(HttpContext.RequestAborted);

            var admissionYears = await students
                .GroupBy(student => student.AdmissionYear)
                .Select(group => new
                {
                    AdmissionYear = group.Key,
                    StudentCount = group.Count()
                })
                .OrderByDescending(group => group.AdmissionYear)
                .Take(5)
                .ToListAsync(HttpContext.RequestAborted);
            var maxYearCount = admissionYears
                .Select(group => group.StudentCount)
                .DefaultIfEmpty()
                .Max();

            model.AdmissionYears = admissionYears
                .Select(group => new AdmissionYearSummaryViewModel(
                    group.AdmissionYear,
                    group.StudentCount,
                    maxYearCount == 0 ? 0 : (int)Math.Round(group.StudentCount * 100d / maxYearCount)))
                .ToList();

            var majorCounts = await students
                .GroupBy(student => student.MajorCode)
                .Select(group => new
                {
                    Code = group.Key,
                    StudentCount = group.Count()
                })
                .OrderByDescending(summary => summary.StudentCount)
                .ThenBy(summary => summary.Code)
                .ToListAsync(HttpContext.RequestAborted);
            model.Majors = AddBarPercentages(majorCounts
                .Select(summary => new CodeSummaryViewModel(summary.Code, summary.StudentCount, 0))
                .ToList());

            var trainingSystemCounts = await students
                .GroupBy(student => student.TrainingSystemCode)
                .Select(group => new
                {
                    Code = group.Key,
                    StudentCount = group.Count()
                })
                .OrderByDescending(summary => summary.StudentCount)
                .ThenBy(summary => summary.Code)
                .ToListAsync(HttpContext.RequestAborted);
            model.TrainingSystems = AddBarPercentages(trainingSystemCounts
                .Select(summary => new CodeSummaryViewModel(summary.Code, summary.StudentCount, 0))
                .ToList());

            if (canReadDepartments)
            {
                var departmentCounts = await students
                    .GroupBy(student => student.DepartmentCode)
                    .Select(group => new
                    {
                        DepartmentCode = group.Key,
                        StudentCount = group.Count()
                    })
                    .ToDictionaryAsync(
                        group => group.DepartmentCode,
                        group => group.StudentCount,
                        HttpContext.RequestAborted);

                var departments = await _context.Departments
                    .AsNoTracking()
                    .Where(department => selectedDepartmentCode == null ||
                                         department.DepartmentCode == selectedDepartmentCode)
                    .OrderBy(department => department.Name)
                    .Select(department => new DepartmentSummaryViewModel(
                        department.DepartmentCode,
                        department.Name,
                        null))
                    .ToListAsync(HttpContext.RequestAborted);
                model.Departments = departments
                    .Select(department => department with
                    {
                        StudentCount = departmentCounts.TryGetValue(
                            department.DepartmentCode,
                            out var count)
                            ? count
                            : 0
                    })
                    .ToList();
            }
        }

        if (canReadDepartments)
        {
            model.DepartmentCount = await _context.Departments
                .CountAsync(HttpContext.RequestAborted);

            if (canReadStudents)
            {
                model.DepartmentFilterOptions = await _context.Departments
                    .AsNoTracking()
                    .OrderBy(department => department.Name)
                    .Select(department => new DepartmentFilterOptionViewModel(
                        department.DepartmentCode,
                        department.Name))
                    .ToListAsync(HttpContext.RequestAborted);
            }
            else
            {
                model.Departments = await _context.Departments
                    .AsNoTracking()
                    .OrderBy(department => department.Name)
                    .Select(department => new DepartmentSummaryViewModel(
                        department.DepartmentCode,
                        department.Name,
                        null))
                    .ToListAsync(HttpContext.RequestAborted);
            }
        }

        return View(model);
    }

    private static IReadOnlyList<CodeSummaryViewModel> AddBarPercentages(
        IReadOnlyList<CodeSummaryViewModel> summaries)
    {
        var maxCount = summaries
            .Select(summary => summary.StudentCount)
            .DefaultIfEmpty()
            .Max();

        return summaries
            .Select(summary => summary with
            {
                BarPercentage = maxCount == 0
                    ? 0
                    : (int)Math.Round(summary.StudentCount * 100d / maxCount)
            })
            .ToList();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private bool CanAccess(string permission) =>
        User.IsInRole("Admin") ||
        User.HasClaim(ApplicationPermissions.ClaimType, permission);
}
