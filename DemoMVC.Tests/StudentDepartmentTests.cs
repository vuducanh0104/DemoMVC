using System.ComponentModel.DataAnnotations;
using DemoMVC.Controllers;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

public sealed class StudentDepartmentTests
{
    [Fact]
    public async Task StudentCreate_GeneratesNextCodeFromYearSystemAndMajor()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", "Nguyen Van A"));
        await database.DbContext.SaveChangesAsync();

        var controller = database.PrepareController(
            new StudentController(database.DbContext),
            ajax: true);

        var result = await controller.Create(NewStudentInput("CNTT"));

        Assert.IsType<JsonResult>(result);
        var created = await database.DbContext.Student.SingleAsync(
            student => student.StudentCode == "2621050002");
        Assert.Equal(2026, created.AdmissionYear);
        Assert.Equal("21", created.TrainingSystemCode);
        Assert.Equal("05", created.MajorCode);
    }

    [Fact]
    public async Task StudentCreate_RejectsDepartmentThatDoesNotExist()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(
            new StudentController(database.DbContext),
            ajax: true);

        var result = await controller.Create(NewStudentInput("MISSING"));

        Assert.IsType<PartialViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Empty(await database.DbContext.Student.ToListAsync());
    }

    [Fact]
    public async Task StudentEdit_RejectsChangingCodeComponents()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", "Nguyen Van A"));
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));
        var changed = new Student
        {
            StudentCode = "2621050001",
            FullName = "Nguyen Van A",
            Email = "a@example.test",
            AdmissionYear = 2025,
            TrainingSystemCode = "21",
            MajorCode = "05",
            DepartmentCode = "CNTT"
        };

        var result = await controller.Edit("2621050001", changed);

        Assert.IsType<ViewResult>(result);
        Assert.Contains(nameof(Student.AdmissionYear), controller.ModelState.Keys);
        Assert.Equal(2026, (await database.DbContext.Student.SingleAsync()).AdmissionYear);
    }

    [Fact]
    public async Task StudentIndex_CombinesVietnameseSearchAndPagination()
    {
        await using var database = await TestDatabase.CreateAsync();
        for (var index = 1; index <= 7; index++)
        {
            database.DbContext.Student.Add(NewStudent(
                $"262105{index:0000}",
                "CNTT",
                $"Nguyễn Văn Ánh {index}"));
        }

        database.DbContext.Student.Add(NewStudent("2621050008", "DK", "Tran Van B"));
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));

        var result = await controller.Index("Nguyễn", pageNumber: 2, pageSize: 5);

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<PagedListViewModel<Student>>(view.Model);
        Assert.Equal("Nguyễn", model.Pagination.SearchString);
        Assert.Equal(2, model.Pagination.PageNumber);
        Assert.Equal(2, model.Items.Count);
        Assert.All(model.Items, student => Assert.Contains("Nguyễn", student.FullName));
    }

    [Fact]
    public async Task StudentIndex_TreatsSqlLikeWildcardAsLiteral()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", "Student 100%"));
        database.DbContext.Student.Add(NewStudent("2621050002", "CNTT", "Student 1000"));
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));

        var result = await controller.Index("%");

        var model = Assert.IsType<PagedListViewModel<Student>>(Assert.IsType<ViewResult>(result).Model);
        var student = Assert.Single(model.Items);
        Assert.Equal("Student 100%", student.FullName);
    }

    [Fact]
    public async Task StudentDelete_HonorsRequestCancellationBeforeSaving()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", "Student"));
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));
        controller.HttpContext.RequestAborted = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => controller.DeleteConfirmed("2621050001"));

        Assert.True(await database.DbContext.Student.AsNoTracking()
            .AnyAsync(student => student.StudentCode == "2621050001"));
    }

    [Fact]
    public async Task DepartmentIndex_TreatsSqlLikeWildcardAsLiteral()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Departments.Add(
            new Department { DepartmentCode = "PCT", Name = "Science 100%" });
        await database.DbContext.Departments.AddAsync(
            new Department { DepartmentCode = "OTHER", Name = "Science 1000" });
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new DepartmentController(database.DbContext));

        var result = await controller.Index("%");

        var model = Assert.IsType<PagedListViewModel<Department>>(Assert.IsType<ViewResult>(result).Model);
        var department = Assert.Single(model.Items);
        Assert.Equal("PCT", department.DepartmentCode);
    }

    [Fact]
    public async Task DepartmentEdit_HonorsRequestCancellationBeforeSaving()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(new DepartmentController(database.DbContext));
        controller.HttpContext.RequestAborted = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => controller.Edit(
                "CNTT",
                new Department
                {
                    DepartmentCode = "CNTT",
                    Name = "Updated name"
                }));

        var department = await database.DbContext.Departments.AsNoTracking()
            .SingleAsync(item => item.DepartmentCode == "CNTT");
        Assert.Equal("Khoa Công nghệ thông tin", department.Name);
    }

    [Fact]
    public async Task StudentIndex_ClampsOutOfRangePageToLastPageAndFiltersDepartment()
    {
        await using var database = await TestDatabase.CreateAsync();
        for (var index = 1; index <= 6; index++)
        {
            database.DbContext.Student.Add(NewStudent(
                $"262105{index:0000}",
                index <= 5 ? "CNTT" : "DK",
                $"Student {index}"));
        }

        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));

        var result = await controller.Index(
            searchString: null,
            pageNumber: 900,
            pageSize: 5,
            departmentCode: "CNTT");

        var model = Assert.IsType<PagedListViewModel<Student>>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(1, model.Pagination.PageNumber);
        Assert.Equal(5, model.Pagination.TotalCount);
        Assert.All(model.Items, student => Assert.Equal("CNTT", student.DepartmentCode));
    }

    [Fact]
    public async Task StudentDetails_ReturnsNotFoundForUnknownCode()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(new StudentController(database.DbContext));

        var result = await controller.Details("unknown");

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DepartmentCreate_TrimsValuesAndAddsDepartment()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(
            new DepartmentController(database.DbContext),
            ajax: true);

        var result = await controller.Create(new Department
        {
            DepartmentCode = " TEST ",
            Name = " Khoa kiểm thử "
        });

        Assert.IsType<JsonResult>(result);
        var created = await database.DbContext.Departments.SingleAsync(
            department => department.DepartmentCode == "TEST");
        Assert.Equal("Khoa kiểm thử", created.Name);
    }

    [Fact]
    public async Task DepartmentCreate_RejectsDuplicateCode()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(new DepartmentController(database.DbContext));

        var result = await controller.Create(new Department
        {
            DepartmentCode = "CNTT",
            Name = "Tên bị trùng mã"
        });

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Equal(12, await database.DbContext.Departments.CountAsync());
    }

    [Fact]
    public async Task DepartmentDelete_ReturnsConflictWhileStudentsAreLinked()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.Add(NewStudent("2621050001", "CNTT", "Nguyen Van A"));
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new DepartmentController(database.DbContext),
            ajax: true);

        var result = await controller.DeleteConfirmed("CNTT");

        Assert.IsType<ConflictObjectResult>(result);
        Assert.True(await database.DbContext.Departments.AnyAsync(
            department => department.DepartmentCode == "CNTT"));
    }

    [Fact]
    public async Task DepartmentIndex_SearchesVietnameseNames()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = database.PrepareController(new DepartmentController(database.DbContext));

        var result = await controller.Index("Công nghệ thông tin");

        var model = Assert.IsType<PagedListViewModel<Department>>(Assert.IsType<ViewResult>(result).Model);
        var department = Assert.Single(model.Items);
        Assert.Equal("CNTT", department.DepartmentCode);
        Assert.Equal("Công nghệ thông tin", model.Pagination.SearchString);
    }

    [Fact]
    public void StudentModel_RejectsMissingNameInvalidEmailAndMalformedCodeComponents()
    {
        var student = new Student
        {
            StudentCode = "bad",
            FullName = string.Empty,
            Email = "not-an-email",
            AdmissionYear = 2100,
            TrainingSystemCode = "2",
            MajorCode = "XX",
            DepartmentCode = string.Empty
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(
            student,
            new ValidationContext(student),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.True(results.Count >= 5);
    }

    [Fact]
    public void SearchPattern_EscapesSqlLikeWildcards()
    {
        Assert.Equal(@"%100\%\_\\\[%", SearchPattern.CreateContainsPattern(@"100%_\["));
    }

    private static Student NewStudent(string code, string departmentCode, string name) =>
        new()
        {
            StudentCode = code,
            FullName = name,
            Email = $"{code}@example.test",
            AdmissionYear = 2026,
            TrainingSystemCode = "21",
            MajorCode = "05",
            DepartmentCode = departmentCode
        };

    private static Student NewStudentInput(string departmentCode) =>
        new()
        {
            FullName = "Test Student",
            Email = "student@example.test",
            AdmissionYear = 2026,
            TrainingSystemCode = "21",
            MajorCode = "05",
            DepartmentCode = departmentCode
        };
}
