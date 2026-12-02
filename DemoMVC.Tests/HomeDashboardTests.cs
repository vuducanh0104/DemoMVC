using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Controllers;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC.Tests;

public sealed class HomeDashboardTests
{
    [Fact]
    public async Task Index_AggregatesStudentsAndDepartmentsForAuthorizedUser()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.AddRange(
            NewStudent("2621050001", "CNTT", 2026),
            NewStudent("2621050002", "CNTT", 2026),
            NewStudent("2521050001", "DK", 2025));
        await database.DbContext.SaveChangesAsync();
        var user = UserWithPermissions("Students.Read", "Departments.Read");
        var controller = database.PrepareController(new HomeController(database.DbContext), user);

        var result = await controller.Index();

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(3, model.StudentCount);
        Assert.Equal(12, model.DepartmentCount);
        Assert.Equal(
            new[] { (2026, 2), (2025, 1) },
            model.AdmissionYears.Select(year => (year.AdmissionYear, year.StudentCount)));
        Assert.Equal(3, Assert.Single(model.Majors).StudentCount);
        Assert.Equal(3, Assert.Single(model.TrainingSystems).StudentCount);
        Assert.Equal(2, Assert.Single(
            model.Departments,
            item => item.DepartmentCode == "CNTT").StudentCount);
    }

    [Fact]
    public async Task Index_AppliesYearAndDepartmentFiltersToStudentBreakdowns()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.AddRange(
            NewStudent("2621050001", "CNTT", 2026, "21", "05"),
            NewStudent("2622060001", "CNTT", 2026, "22", "06"),
            NewStudent("2621050002", "DK", 2026, "21", "05"),
            NewStudent("2521050001", "CNTT", 2025, "21", "05"));
        await database.DbContext.SaveChangesAsync();
        var user = UserWithPermissions("Students.Read", "Departments.Read");
        var controller = database.PrepareController(new HomeController(database.DbContext), user);

        var result = await controller.Index(2026, "CNTT");

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(2, model.StudentCount);
        Assert.Equal(2026, model.SelectedAdmissionYear);
        Assert.Equal("CNTT", model.SelectedDepartmentCode);
        Assert.Equal(
            new[] { (2026, 2) },
            model.AdmissionYears.Select(year => (year.AdmissionYear, year.StudentCount)));
        Assert.Equal(
            new[] { ("05", 1), ("06", 1) },
            model.Majors.Select(major => (major.Code, major.StudentCount)));
        Assert.Equal(
            new[] { ("21", 1), ("22", 1) },
            model.TrainingSystems.Select(system => (system.Code, system.StudentCount)));
        Assert.Equal(
            2,
            Assert.Single(model.Departments, department => department.DepartmentCode == "CNTT")
                .StudentCount);
    }

    [Fact]
    public async Task Index_IgnoresDepartmentFilterWithoutDepartmentReadPermission()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.AddRange(
            NewStudent("2621050001", "CNTT", 2026),
            NewStudent("2621050002", "DK", 2026));
        await database.DbContext.SaveChangesAsync();
        var user = UserWithPermissions("Students.Read");
        var controller = database.PrepareController(new HomeController(database.DbContext), user);

        var result = await controller.Index(2026, "CNTT");

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(2, model.StudentCount);
        Assert.Null(model.SelectedDepartmentCode);
        Assert.Empty(model.DepartmentFilterOptions);
        Assert.Empty(model.Departments);
    }

    [Fact]
    public async Task Index_DoesNotBroadenResultsForUnknownDepartmentFilter()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", 2026));
        await database.DbContext.SaveChangesAsync();
        var user = UserWithPermissions("Students.Read", "Departments.Read");
        var controller = database.PrepareController(new HomeController(database.DbContext), user);

        var result = await controller.Index(departmentCode: "UNKNOWN");

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(0, model.StudentCount);
        Assert.Empty(model.Departments);
        Assert.Empty(model.Majors);
        Assert.Empty(model.TrainingSystems);
    }

    [Fact]
    public async Task Index_DoesNotExposeStudentMetricsWithoutStudentReadPermission()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", 2026));
        await database.DbContext.SaveChangesAsync();
        var user = UserWithPermissions("Departments.Read");
        var controller = database.PrepareController(new HomeController(database.DbContext), user);

        var result = await controller.Index();

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Null(model.StudentCount);
        Assert.Empty(model.AdmissionYears);
        Assert.Empty(model.Majors);
        Assert.Empty(model.TrainingSystems);
        Assert.All(model.Departments, department => Assert.Null(department.StudentCount));
        Assert.Equal(12, model.DepartmentCount);
    }

    [Fact]
    public async Task Index_LeavesDashboardMetricsEmptyWithoutReadPermissions()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(
            new HomeController(database.DbContext),
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "viewer")], "Test")));

        var result = await controller.Index();

        var model = Assert.IsType<HomeDashboardViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.True(model.IsAuthenticated);
        Assert.Null(model.StudentCount);
        Assert.Null(model.DepartmentCount);
        Assert.Empty(model.AdmissionYears);
        Assert.Empty(model.Departments);
        Assert.Empty(model.Majors);
        Assert.Empty(model.TrainingSystems);
    }

    private static ClaimsPrincipal UserWithPermissions(params string[] permissions) =>
        new(new ClaimsIdentity(
            permissions.Select(permission => new Claim(ApplicationPermissions.ClaimType, permission))
                .Append(new Claim(ClaimTypes.Name, "manager")),
            "Test"));

    private static Student NewStudent(
        string code,
        string departmentCode,
        int admissionYear,
        string trainingSystemCode = "21",
        string majorCode = "05") =>
        new()
        {
            StudentCode = code,
            FullName = $"Student {code}",
            Email = $"{code}@example.test",
            AdmissionYear = admissionYear,
            DepartmentCode = departmentCode,
            TrainingSystemCode = trainingSystemCode,
            MajorCode = majorCode
        };
}
