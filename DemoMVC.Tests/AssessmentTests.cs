using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Controllers;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Tests;

public sealed class AssessmentTests
{
    [Fact]
    public async Task Publish_MandatoryAssessmentSnapshotsDepartmentAndCohort()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.DbContext.Student.AddRange(
            NewStudent("2621050001", "CNTT", 2026),
            NewStudent("2621050002", "CNTT", 2026),
            NewStudent("2621050003", "CNTT", 2025),
            NewStudent("2621050004", "DK", 2026));
        var assessment = NewAssessment("CNTT", isMandatory: true, admissionYear: 2026);
        database.DbContext.DepartmentAssessments.Add(assessment);
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new AssessmentController(
                database.DbContext,
                database.Services.GetRequiredService<UserManager<ApplicationUser>>()),
            ManagerPrincipal());

        var result = await controller.Publish(assessment.Id);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.True((await database.DbContext.DepartmentAssessments
            .SingleAsync(item => item.Id == assessment.Id)).IsPublished);
        Assert.Equal(
            ["2621050001", "2621050002"],
            await database.DbContext.AssessmentRequirements
                .OrderBy(item => item.StudentCode)
                .Select(item => item.StudentCode)
                .ToArrayAsync());

        database.DbContext.Student.Add(NewStudent("2621050005", "CNTT", 2026));
        await database.DbContext.SaveChangesAsync();
        Assert.Equal(2, await database.DbContext.AssessmentRequirements.CountAsync());
    }

    [Fact]
    public async Task Register_WarnsForOverlapAndRequiresExplicitConfirmation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = NewStudent("2621050001", "CNTT", 2026);
        database.DbContext.Student.Add(student);
        var user = NewLinkedUser(student.StudentCode);
        database.DbContext.Users.Add(user);
        var registeredAssessment = NewAssessment("CNTT", isPublished: true);
        registeredAssessment.StartsAt = DateTime.Now.Date.AddDays(2).AddHours(10);
        registeredAssessment.EndsAt = registeredAssessment.StartsAt.AddHours(1);
        var targetAssessment = NewAssessment("CNTT", isPublished: true);
        targetAssessment.StartsAt = registeredAssessment.StartsAt.AddMinutes(30);
        targetAssessment.EndsAt = targetAssessment.StartsAt.AddHours(1);
        targetAssessment.RegistrationOpensAt = DateTime.Now.AddDays(-1);
        targetAssessment.RegistrationClosesAt = targetAssessment.StartsAt.AddHours(-1);
        database.DbContext.DepartmentAssessments.AddRange(registeredAssessment, targetAssessment);
        await database.DbContext.SaveChangesAsync();
        database.DbContext.AssessmentRegistrations.Add(new AssessmentRegistration
        {
            AssessmentId = registeredAssessment.Id,
            StudentCode = student.StudentCode
        });
        await database.DbContext.SaveChangesAsync();

        var controller = database.PrepareController(
            new AssessmentController(
                database.DbContext,
                database.Services.GetRequiredService<UserManager<ApplicationUser>>()),
            StudentPrincipal(user.Id));

        var warning = await controller.Register(targetAssessment.Id);

        var warningView = Assert.IsType<ViewResult>(warning);
        Assert.IsType<AssessmentDetailsViewModel>(warningView.Model);
        Assert.Equal(
            0,
            await database.DbContext.AssessmentRegistrations
                .CountAsync(item => item.AssessmentId == targetAssessment.Id));

        var confirmed = await controller.Register(targetAssessment.Id, confirmScheduleConflict: true);

        Assert.IsType<RedirectToActionResult>(confirmed);
        Assert.True(await database.DbContext.AssessmentRegistrations.AnyAsync(
            item => item.AssessmentId == targetAssessment.Id &&
                    item.StudentCode == student.StudentCode &&
                    !item.IsCancelled));
    }

    [Theory]
    [InlineData(AssessmentGradingPolicy.HighestScore, 6, "Đạt")]
    [InlineData(AssessmentGradingPolicy.LatestAttempt, 4, "Chưa đạt")]
    public async Task Report_AppliesConfiguredGradingPolicyAcrossRetakeEvents(
        AssessmentGradingPolicy policy,
        decimal expectedScore,
        string expectedOutcome)
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = NewStudent("2621050001", "CNTT", 2026);
        database.DbContext.Student.Add(student);
        var original = NewAssessment("CNTT", isPublished: true);
        original.GradingPolicy = policy;
        original.PassingScore = 5;
        original.StartsAt = DateTime.Now.Date.AddDays(2).AddHours(9);
        var retake = NewAssessment("CNTT", isPublished: true);
        retake.Category = AssessmentCategory.Retake;
        retake.RetakeOfAssessment = original;
        retake.StartsAt = original.StartsAt.AddDays(14);
        retake.EndsAt = retake.StartsAt.AddHours(2);
        database.DbContext.DepartmentAssessments.AddRange(original, retake);
        await database.DbContext.SaveChangesAsync();
        database.DbContext.AssessmentRegistrations.AddRange(
            new AssessmentRegistration
            {
                AssessmentId = original.Id,
                StudentCode = student.StudentCode
            },
            new AssessmentRegistration
            {
                AssessmentId = retake.Id,
                StudentCode = student.StudentCode
            });
        database.DbContext.AssessmentAttempts.AddRange(
            new AssessmentAttempt
            {
                AssessmentId = original.Id,
                StudentCode = student.StudentCode,
                Status = AssessmentAttemptStatus.Scored,
                Score = 6
            },
            new AssessmentAttempt
            {
                AssessmentId = retake.Id,
                StudentCode = student.StudentCode,
                Status = AssessmentAttemptStatus.Scored,
                Score = 4
            });
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new AssessmentController(
                database.DbContext,
                database.Services.GetRequiredService<UserManager<ApplicationUser>>()),
            ManagerPrincipal());

        var result = await controller.Report(original.Id);

        var model = Assert.IsType<AssessmentReportViewModel>(Assert.IsType<ViewResult>(result).Model);
        var participant = Assert.Single(model.Participants);
        Assert.Equal(expectedScore, participant.FinalScore);
        Assert.Equal(expectedOutcome, participant.Outcome);
        Assert.Equal(2, participant.AttemptCount);
    }

    [Fact]
    public async Task RecordResult_RejectsScoreAboveConfiguredMaximum()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = NewStudent("2621050001", "CNTT", 2026);
        database.DbContext.Student.Add(student);
        var assessment = NewAssessment("CNTT", isPublished: true);
        database.DbContext.DepartmentAssessments.Add(assessment);
        await database.DbContext.SaveChangesAsync();
        database.DbContext.AssessmentRegistrations.Add(new AssessmentRegistration
        {
            AssessmentId = assessment.Id,
            StudentCode = student.StudentCode
        });
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new AssessmentController(
                database.DbContext,
                database.Services.GetRequiredService<UserManager<ApplicationUser>>()),
            ManagerPrincipal());

        var result = await controller.RecordResult(
            assessment.Id,
            student.StudentCode,
            AssessmentAttemptStatus.Scored,
            11,
            null);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Empty(await database.DbContext.AssessmentAttempts.ToListAsync());
        Assert.Equal("Trạng thái kết quả hoặc điểm số không hợp lệ.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task StudentDelete_RejectsRemovingAStudentWithAssessmentSnapshot()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = NewStudent("2621050001", "CNTT", 2026);
        database.DbContext.Student.Add(student);
        var assessment = NewAssessment("CNTT", isMandatory: true, isPublished: true);
        database.DbContext.DepartmentAssessments.Add(assessment);
        await database.DbContext.SaveChangesAsync();
        database.DbContext.AssessmentRequirements.Add(new AssessmentRequirement
        {
            AssessmentId = assessment.Id,
            StudentCode = student.StudentCode
        });
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new StudentController(database.DbContext),
            ajax: true);

        var result = await controller.DeleteConfirmed(student.StudentCode);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.True(await database.DbContext.Student.AnyAsync(
            item => item.StudentCode == student.StudentCode));
    }

    [Fact]
    public async Task DepartmentDelete_RejectsRemovingDepartmentWithAssessment()
    {
        await using var database = await TestDatabase.CreateAsync();
        var assessment = NewAssessment("CNTT");
        database.DbContext.DepartmentAssessments.Add(assessment);
        await database.DbContext.SaveChangesAsync();
        var controller = database.PrepareController(
            new DepartmentController(database.DbContext),
            ajax: true);

        var result = await controller.DeleteConfirmed("CNTT");

        Assert.IsType<ConflictObjectResult>(result);
        Assert.True(await database.DbContext.Departments.AnyAsync(
            item => item.DepartmentCode == "CNTT"));
    }

    [Fact]
    public async Task LinkStudent_EnforcesOneAccountPerStudent()
    {
        await using var database = await TestDatabase.CreateAsync();
        var student = NewStudent("2621050001", "CNTT", 2026);
        var firstUser = new ApplicationUser { Id = "first-user", UserName = "first-user" };
        var secondUser = new ApplicationUser { Id = "second-user", UserName = "second-user" };
        database.DbContext.Student.Add(student);
        database.DbContext.Users.AddRange(firstUser, secondUser);
        await database.DbContext.SaveChangesAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = database.Services.GetRequiredService<RoleManager<IdentityRole>>();
        var controller = database.PrepareController(
            new UserManagementController(database.DbContext, userManager, roleManager));

        var linked = await controller.LinkStudent(firstUser.Id, student.StudentCode);
        var duplicate = await controller.LinkStudent(secondUser.Id, student.StudentCode);

        Assert.IsType<RedirectToActionResult>(linked);
        Assert.IsType<RedirectToActionResult>(duplicate);
        Assert.Equal(student.StudentCode, (await userManager.FindByIdAsync(firstUser.Id))?.StudentCode);
        Assert.Null((await userManager.FindByIdAsync(secondUser.Id))?.StudentCode);
    }

    private static DepartmentAssessment NewAssessment(
        string departmentCode,
        bool isMandatory = false,
        int? admissionYear = null,
        bool isPublished = false)
    {
        var startsAt = DateTime.Now.Date.AddDays(10).AddHours(9);
        return new DepartmentAssessment
        {
            Title = "Kiểm tra giữa kỳ",
            Category = AssessmentCategory.Midterm,
            DepartmentCode = departmentCode,
            AdmissionYear = admissionYear,
            StartsAt = startsAt,
            EndsAt = startsAt.AddHours(2),
            RegistrationOpensAt = DateTime.Now.AddDays(-1),
            RegistrationClosesAt = startsAt.AddDays(-1),
            IsMandatory = isMandatory,
            MaximumScore = 10,
            PassingScore = 5,
            IsPublished = isPublished
        };
    }

    private static Student NewStudent(string code, string departmentCode, int admissionYear) =>
        new()
        {
            StudentCode = code,
            FullName = "Sinh viên " + code,
            Email = code + "@example.test",
            AdmissionYear = admissionYear,
            TrainingSystemCode = "21",
            MajorCode = "05",
            DepartmentCode = departmentCode
        };

    private static ApplicationUser NewLinkedUser(string studentCode) =>
        new()
        {
            Id = "account-" + studentCode,
            UserName = studentCode,
            NormalizedUserName = studentCode,
            StudentCode = studentCode
        };

    private static ClaimsPrincipal ManagerPrincipal() =>
        new(new ClaimsIdentity(
        [
            new Claim(ApplicationPermissions.ClaimType, "Assessments.Manage"),
            new Claim(ApplicationPermissions.ClaimType, "Assessments.Results")
        ], "test"));

    private static ClaimsPrincipal StudentPrincipal(string userId) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ApplicationPermissions.ClaimType, "Assessments.Register")
        ], "test"));
}
