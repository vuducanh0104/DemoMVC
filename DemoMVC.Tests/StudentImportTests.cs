using System.Security.Claims;
using ClosedXML.Excel;
using DemoMVC.Controllers;
using DemoMVC.Models;
using DemoMVC.Services;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

public sealed class StudentImportTests
{
    [Fact]
    public async Task Template_ReturnsAnExcelWorkbook()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = CreateController(database);

        var result = Assert.IsType<FileContentResult>(controller.Template());

        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.ContentType);
        Assert.Equal("StudentImportTemplate.xlsx", result.FileDownloadName);
        using var workbook = new XLWorkbook(new MemoryStream(result.FileContents));
        Assert.Equal("StudentCode", workbook.Worksheet(1).Cell(1, 1).GetString());
    }

    [Fact]
    public async Task Preview_RejectsNonExcelFileWithoutDatabaseWrites()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = CreateController(database);
        var file = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "students.csv");

        var result = await controller.Preview(file, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Empty(await database.DbContext.Student.ToListAsync());
    }

    [Fact]
    public async Task PreviewAndConfirm_ImportsValidRowOnceAndConsumesPreviewToken()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = CreateController(database);
        var file = CreateWorkbookFile();

        var previewResult = await controller.Preview(file, CancellationToken.None);

        var preview = Assert.IsType<StudentImportViewModel>(
            Assert.IsType<ViewResult>(previewResult).Model);
        Assert.Equal(1, preview.ValidCount);
        Assert.NotNull(preview.PreviewToken);

        var confirmResult = await controller.Confirm(preview.PreviewToken, CancellationToken.None);

        var confirmed = Assert.IsType<StudentImportViewModel>(
            Assert.IsType<ViewResult>(confirmResult).Model);
        Assert.Single(await database.DbContext.Student.ToListAsync());
        Assert.Equal("Đã nhập thành công 1 sinh viên.", confirmed.Message);

        var replay = await controller.Confirm(preview.PreviewToken, CancellationToken.None);

        Assert.IsType<ViewResult>(replay);
        Assert.Single(await database.DbContext.Student.ToListAsync());
    }

    [Fact]
    public async Task Preview_MarksUnknownDepartmentAndInvalidCodeAsErrors()
    {
        await using var database = await TestDatabase.CreateAsync();
        var controller = CreateController(database);
        var file = CreateWorkbookFile(departmentCode: "MISSING", studentCode: "wrong");

        var result = await controller.Preview(file, CancellationToken.None);

        var model = Assert.IsType<StudentImportViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(0, model.ValidCount);
        Assert.Equal(1, model.InvalidCount);
        Assert.Contains(model.Rows[0].Errors, error => error.Contains("DepartmentCode"));
        Assert.Contains(model.Rows[0].Errors, error => error.Contains("StudentCode"));
        Assert.Empty(await database.DbContext.Student.ToListAsync());
    }

    [Fact]
    public async Task Confirm_RejectsPreviewOwnedByAnotherUser()
    {
        await using var database = await TestDatabase.CreateAsync();
        var store = database.Services.GetRequiredService<StudentImportPreviewStore>();
        var token = store.Save("owner-a",
        [
            new StudentImportRowViewModel
            {
                Student = new Student
                {
                    StudentCode = "2621050001",
                    FullName = "Test Student",
                    Email = "student@example.test",
                    AdmissionYear = 2026,
                    TrainingSystemCode = "21",
                    MajorCode = "05",
                    DepartmentCode = "CNTT"
                }
            }
        ]);
        var controller = CreateController(database, "owner-b");

        var result = await controller.Confirm(token, CancellationToken.None);

        Assert.IsType<ViewResult>(result);
        Assert.Empty(await database.DbContext.Student.ToListAsync());
    }

    private static StudentImportController CreateController(TestDatabase database, string ownerId = "qa-user")
    {
        var controller = new StudentImportController(
            database.DbContext,
            database.Services.GetRequiredService<StudentImportPreviewStore>(),
            database.Services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<StudentImportController>>());
        return database.PrepareController(
            controller,
            new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, ownerId)],
                "test")));
    }

    private static IFormFile CreateWorkbookFile(
        string departmentCode = "CNTT",
        string studentCode = "2621050001")
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Students");
        var headers = new[]
        {
            "StudentCode",
            "FullName",
            "Email",
            "Address",
            "AdmissionYear",
            "TrainingSystemCode",
            "MajorCode",
            "DepartmentCode"
        };
        for (var column = 0; column < headers.Length; column++)
        {
            worksheet.Cell(1, column + 1).Value = headers[column];
        }

        var values = new object[]
        {
            studentCode,
            "Test Student",
            "student@example.test",
            "Test address",
            2026,
            "21",
            "05",
            departmentCode
        };
        for (var column = 0; column < values.Length; column++)
        {
            worksheet.Cell(2, column + 1).Value = XLCellValue.FromObject(values[column]);
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return new FormFile(stream, 0, stream.Length, "file", "students.xlsx");
    }
}
