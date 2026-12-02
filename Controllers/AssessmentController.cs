using System.Data;
using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class AssessmentController(
    ApplicationDbcontext dbContext,
    UserManager<ApplicationUser> userManager) : Controller
{
    [Authorize(Policy = "Assessments.Read")]
    public async Task<IActionResult> Index()
    {
        var canManage = HasPermission("Assessments.Manage");
        var user = await userManager.GetUserAsync(User);
        var query = dbContext.DepartmentAssessments
            .AsNoTracking()
            .Include(assessment => assessment.Department)
            .Where(assessment => canManage || assessment.IsPublished);

        if (!canManage && !string.IsNullOrWhiteSpace(user?.StudentCode))
        {
            var student = await dbContext.Student
                .AsNoTracking()
                .Where(item => item.StudentCode == user.StudentCode)
                .Select(item => new { item.DepartmentCode, item.AdmissionYear })
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
            if (student is not null)
            {
                query = query.Where(assessment =>
                    assessment.DepartmentCode == student.DepartmentCode &&
                    (!assessment.AdmissionYear.HasValue ||
                     assessment.AdmissionYear == student.AdmissionYear));
            }
        }

        return View(new AssessmentIndexViewModel
        {
            Assessments = await query
                .OrderBy(assessment => assessment.StartsAt)
                .ThenBy(assessment => assessment.Title)
                .ToListAsync(HttpContext.RequestAborted),
            CanManage = canManage,
            CanRegister = HasPermission("Assessments.Register"),
            HasLinkedStudent = !string.IsNullOrWhiteSpace(user?.StudentCode)
        });
    }

    [Authorize(Policy = "Assessments.Manage")]
    public async Task<IActionResult> Create()
    {
        var now = DateTime.Now;
        var model = new AssessmentFormViewModel
        {
            StartsAt = now.Date.AddDays(7).AddHours(9),
            EndsAt = now.Date.AddDays(7).AddHours(11),
            RegistrationOpensAt = now,
            RegistrationClosesAt = now.Date.AddDays(6).AddHours(23)
        };
        await PopulateFormOptionsAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssessmentFormViewModel model)
    {
        await ValidateAssessmentAsync(model);
        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync(model);
            return View("Form", model);
        }

        var assessment = new DepartmentAssessment();
        ApplyForm(model, assessment);
        assessment.CreatedAt = DateTime.Now;
        dbContext.DepartmentAssessments.Add(assessment);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã tạo đợt thi ở trạng thái bản nháp.";
        return RedirectToAction(nameof(Details), new { id = assessment.Id });
    }

    [Authorize(Policy = "Assessments.Manage")]
    public async Task<IActionResult> Edit(int id)
    {
        var assessment = await dbContext.DepartmentAssessments
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (assessment is null)
        {
            return NotFound();
        }

        if (assessment.IsPublished)
        {
            TempData["Error"] = "Đợt thi đã công bố nên không thể sửa cấu hình.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var model = ToFormViewModel(assessment);
        await PopulateFormOptionsAsync(model);
        return View("Form", model);
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AssessmentFormViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        var assessment = await dbContext.DepartmentAssessments
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (assessment is null)
        {
            return NotFound();
        }

        if (assessment.IsPublished)
        {
            TempData["Error"] = "Đợt thi đã công bố nên không thể sửa cấu hình.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await ValidateAssessmentAsync(model);
        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync(model);
            return View("Form", model);
        }

        ApplyForm(model, assessment);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã cập nhật đợt thi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Policy = "Assessments.Read")]
    public async Task<IActionResult> Details(int id)
    {
        var assessment = await LoadAssessmentAsync(id);
        if (assessment is null || (!assessment.IsPublished && !HasPermission("Assessments.Manage")))
        {
            return NotFound();
        }

        var user = await userManager.GetUserAsync(User);
        var student = user?.StudentCode is null
            ? null
            : await dbContext.Student.AsNoTracking()
                .FirstOrDefaultAsync(item => item.StudentCode == user.StudentCode, HttpContext.RequestAborted);

        return View(await BuildDetailsViewModelAsync(assessment, student));
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var assessment = await dbContext.DepartmentAssessments
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (assessment is null)
        {
            return NotFound();
        }

        if (assessment.IsPublished)
        {
            TempData["Error"] = "Đợt thi đã được công bố.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (assessment.Category is (AssessmentCategory.Retake or AssessmentCategory.Improvement) &&
            assessment.IsMandatory)
        {
            TempData["Error"] = "Đợt thi lại hoặc nâng điểm không tạo lại nghĩa vụ bắt buộc.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            HttpContext.RequestAborted);
        if (assessment.IsMandatory)
        {
            var students = dbContext.Student
                .Where(student => student.DepartmentCode == assessment.DepartmentCode);
            if (assessment.AdmissionYear.HasValue)
            {
                students = students.Where(student => student.AdmissionYear == assessment.AdmissionYear);
            }

            var requirements = await students
                .Select(student => new AssessmentRequirement
                {
                    AssessmentId = assessment.Id,
                    StudentCode = student.StudentCode,
                    CapturedAt = DateTime.Now
                })
                .ToListAsync(HttpContext.RequestAborted);
            if (requirements.Count == 0)
            {
                TempData["Error"] = "Không thể công bố yêu cầu bắt buộc vì chưa có sinh viên phù hợp.";
                return RedirectToAction(nameof(Details), new { id });
            }

            dbContext.AssessmentRequirements.AddRange(requirements);
        }

        assessment.IsPublished = true;
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        await transaction.CommitAsync(HttpContext.RequestAborted);
        TempData["Message"] = assessment.IsMandatory
            ? "Đã công bố. Danh sách sinh viên bắt buộc đã được chụp tại thời điểm công bố."
            : "Đã công bố đợt thi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Manage")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDraft(int id)
    {
        var assessment = await dbContext.DepartmentAssessments
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);
        if (assessment is null)
        {
            return NotFound();
        }

        if (assessment.IsPublished ||
            await dbContext.AssessmentRegistrations.AnyAsync(
                item => item.AssessmentId == id,
                HttpContext.RequestAborted) ||
            await dbContext.AssessmentAttempts.AnyAsync(
                item => item.AssessmentId == id,
                HttpContext.RequestAborted))
        {
            TempData["Error"] = "Chỉ có thể xóa bản nháp chưa có đăng ký hoặc kết quả.";
            return RedirectToAction(nameof(Details), new { id });
        }

        dbContext.DepartmentAssessments.Remove(assessment);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã xóa bản nháp.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id, bool confirmScheduleConflict = false)
    {
        var assessment = await LoadAssessmentAsync(id);
        var user = await userManager.GetUserAsync(User);
        var student = user?.StudentCode is null
            ? null
            : await dbContext.Student.AsNoTracking()
                .FirstOrDefaultAsync(item => item.StudentCode == user.StudentCode, HttpContext.RequestAborted);
        if (assessment is null || !assessment.IsPublished)
        {
            return NotFound();
        }

        if (student is null)
        {
            TempData["Error"] = "Tài khoản chưa được quản trị viên liên kết với hồ sơ sinh viên.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!await IsStudentEligibleAsync(assessment, student))
        {
            TempData["Error"] = "Sinh viên không thuộc đối tượng được đăng ký đợt thi này.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var now = DateTime.Now;
        if (now < assessment.RegistrationOpensAt ||
            now > assessment.RegistrationClosesAt ||
            now >= assessment.StartsAt)
        {
            TempData["Error"] = "Đợt thi hiện không trong thời gian đăng ký.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var registration = await dbContext.AssessmentRegistrations
            .FirstOrDefaultAsync(
                item => item.AssessmentId == id && item.StudentCode == student.StudentCode,
                HttpContext.RequestAborted);
        if (registration is { IsCancelled: false })
        {
            TempData["Message"] = "Sinh viên đã đăng ký đợt thi này.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var conflicts = await FindScheduleConflictsAsync(assessment, student.StudentCode);
        if (conflicts.Count > 0 && !confirmScheduleConflict)
        {
            var model = await BuildDetailsViewModelAsync(assessment, student);
            model.ScheduleConflicts = conflicts;
            return View("Details", model);
        }

        if (registration is null)
        {
            dbContext.AssessmentRegistrations.Add(new AssessmentRegistration
            {
                AssessmentId = id,
                StudentCode = student.StudentCode,
                RegisteredAt = now
            });
        }
        else
        {
            registration.IsCancelled = false;
            registration.RegisteredAt = now;
        }

        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData[conflicts.Count > 0 ? "Error" : "Message"] = conflicts.Count > 0
            ? "Đã đăng ký dù lịch bị trùng. Vui lòng liên hệ khoa để điều chỉnh."
            : "Đăng ký thi thành công.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelRegistration(int id)
    {
        var user = await userManager.GetUserAsync(User);
        if (string.IsNullOrWhiteSpace(user?.StudentCode))
        {
            return Forbid();
        }

        var registration = await dbContext.AssessmentRegistrations
            .Include(item => item.Assessment)
            .FirstOrDefaultAsync(
                item => item.AssessmentId == id &&
                        item.StudentCode == user.StudentCode &&
                        !item.IsCancelled,
                HttpContext.RequestAborted);
        if (registration is null || registration.Assessment is null)
        {
            return NotFound();
        }

        if (DateTime.Now >= registration.Assessment.StartsAt ||
            DateTime.Now > registration.Assessment.RegistrationClosesAt)
        {
            TempData["Error"] = "Không thể hủy đăng ký sau khi thời gian đăng ký kết thúc.";
            return RedirectToAction(nameof(Details), new { id });
        }

        registration.IsCancelled = true;
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã hủy đăng ký. Nếu đây là đợt bắt buộc, nghĩa vụ dự thi vẫn được giữ nguyên.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Policy = "Assessments.Results")]
    public async Task<IActionResult> Report(int id)
    {
        var selectedAssessment = await LoadAssessmentAsync(id);
        if (selectedAssessment is null)
        {
            return NotFound();
        }

        if (!selectedAssessment.IsPublished || !HasPermission("Assessments.Manage"))
        {
            return Forbid();
        }

        var baseAssessmentId = selectedAssessment.RetakeOfAssessmentId ?? selectedAssessment.Id;
        var baseAssessment = selectedAssessment.RetakeOfAssessment ??
            await LoadAssessmentAsync(baseAssessmentId);
        if (baseAssessment is null)
        {
            return NotFound();
        }

        var series = await dbContext.DepartmentAssessments
            .AsNoTracking()
            .Where(item => item.Id == baseAssessmentId || item.RetakeOfAssessmentId == baseAssessmentId)
            .OrderBy(item => item.StartsAt)
            .ThenBy(item => item.Id)
            .ToListAsync(HttpContext.RequestAborted);
        var seriesIds = series.Select(item => item.Id).ToArray();
        var requirements = await dbContext.AssessmentRequirements
            .AsNoTracking()
            .Where(item => item.AssessmentId == baseAssessmentId)
            .Select(item => item.StudentCode)
            .ToListAsync(HttpContext.RequestAborted);
        var registrations = await dbContext.AssessmentRegistrations
            .AsNoTracking()
            .Where(item => seriesIds.Contains(item.AssessmentId) && !item.IsCancelled)
            .Select(item => new { item.AssessmentId, item.StudentCode })
            .ToListAsync(HttpContext.RequestAborted);
        var attempts = await dbContext.AssessmentAttempts
            .AsNoTracking()
            .Where(item => seriesIds.Contains(item.AssessmentId))
            .ToListAsync(HttpContext.RequestAborted);

        var studentCodes = requirements
            .Concat(registrations.Select(item => item.StudentCode))
            .Concat(attempts.Select(item => item.StudentCode))
            .Distinct()
            .ToArray();
        var students = await dbContext.Student
            .AsNoTracking()
            .Where(student => studentCodes.Contains(student.StudentCode))
            .OrderBy(student => student.FullName)
            .Select(student => new { student.StudentCode, student.FullName })
            .ToListAsync(HttpContext.RequestAborted);
        var eventStartTimes = series.ToDictionary(item => item.Id, item => item.StartsAt);
        var participantRows = new List<AssessmentParticipantViewModel>();
        foreach (var student in students)
        {
            var studentAttempts = attempts
                .Where(item => item.StudentCode == student.StudentCode)
                .OrderBy(item => eventStartTimes[item.AssessmentId])
                .ThenBy(item => item.AssessmentId)
                .ToList();
            var scoredAttempts = studentAttempts
                .Where(item => item.Status == AssessmentAttemptStatus.Scored && item.Score.HasValue)
                .ToList();
            var latestAttempt = studentAttempts.LastOrDefault();
            var finalAttempt = baseAssessment.GradingPolicy == AssessmentGradingPolicy.HighestScore
                ? scoredAttempts.OrderByDescending(item => item.Score).FirstOrDefault() ?? latestAttempt
                : latestAttempt;
            var finalScore = finalAttempt?.Status == AssessmentAttemptStatus.Scored
                ? finalAttempt.Score
                : null;
            var isRequired = requirements.Contains(student.StudentCode);
            var isRegisteredForSelected = registrations.Any(item =>
                item.AssessmentId == id && item.StudentCode == student.StudentCode);
            var completed = studentAttempts.Any(item =>
                item.Status is AssessmentAttemptStatus.Scored or AssessmentAttemptStatus.Excused);
            var requirementStatus = finalAttempt?.Status switch
            {
                AssessmentAttemptStatus.Absent => "Vắng thi",
                AssessmentAttemptStatus.Excused => "Được miễn",
                AssessmentAttemptStatus.Scored => "Đã dự thi",
                _ => isRegisteredForSelected ? "Đã đăng ký" : "Chưa tham gia"
            };
            if (isRequired && completed && finalAttempt?.Status != AssessmentAttemptStatus.Excused)
            {
                requirementStatus = "Đã dự thi";
            }

            var outcome = finalScore.HasValue
                ? finalScore >= baseAssessment.PassingScore ? "Đạt" : "Chưa đạt"
                : finalAttempt?.Status == AssessmentAttemptStatus.Absent
                    ? "Vắng thi"
                    : finalAttempt?.Status == AssessmentAttemptStatus.Excused
                        ? "Được miễn"
                        : "Chưa có kết quả";

            participantRows.Add(new AssessmentParticipantViewModel
            {
                StudentCode = student.StudentCode,
                FullName = student.FullName,
                IsRequired = isRequired,
                IsRegistered = isRegisteredForSelected,
                Attempt = studentAttempts.FirstOrDefault(item => item.AssessmentId == id),
                RequirementStatus = isRequired ? requirementStatus : "Không bắt buộc",
                Outcome = outcome,
                FinalScore = finalScore,
                AttemptCount = studentAttempts.Count
            });
        }

        return View(new AssessmentReportViewModel
        {
            Assessment = selectedAssessment,
            Participants = participantRows
        });
    }

    [HttpPost]
    [Authorize(Policy = "Assessments.Results")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordResult(
        int assessmentId,
        string studentCode,
        AssessmentAttemptStatus status,
        decimal? score,
        string? note)
    {
        var assessment = await LoadAssessmentAsync(assessmentId);
        if (assessment is null || !assessment.IsPublished)
        {
            return NotFound();
        }

        if (!Enum.IsDefined(status) ||
            (status == AssessmentAttemptStatus.Scored &&
             (!score.HasValue || score < 0 || score > assessment.MaximumScore)) ||
            (status != AssessmentAttemptStatus.Scored && score.HasValue))
        {
            TempData["Error"] = "Trạng thái kết quả hoặc điểm số không hợp lệ.";
            return RedirectToAction(nameof(Report), new { id = assessmentId });
        }

        var baseId = assessment.RetakeOfAssessmentId ?? assessment.Id;
        var isParticipant =
            await dbContext.AssessmentRequirements.AnyAsync(
                item => item.AssessmentId == baseId && item.StudentCode == studentCode,
                HttpContext.RequestAborted) ||
            await dbContext.AssessmentRegistrations.AnyAsync(
                item => item.AssessmentId == assessmentId &&
                        item.StudentCode == studentCode &&
                        !item.IsCancelled,
                HttpContext.RequestAborted);
        if (!isParticipant ||
            !await dbContext.Student.AnyAsync(
                item => item.StudentCode == studentCode,
                HttpContext.RequestAborted))
        {
            TempData["Error"] = "Chỉ có thể nhập kết quả cho sinh viên thuộc danh sách dự thi.";
            return RedirectToAction(nameof(Report), new { id = assessmentId });
        }

        var attempt = await dbContext.AssessmentAttempts
            .FirstOrDefaultAsync(
                item => item.AssessmentId == assessmentId && item.StudentCode == studentCode,
                HttpContext.RequestAborted);
        if (attempt is null)
        {
            attempt = new AssessmentAttempt
            {
                AssessmentId = assessmentId,
                StudentCode = studentCode
            };
            dbContext.AssessmentAttempts.Add(attempt);
        }

        attempt.Status = status;
        attempt.Score = score;
        attempt.Note = note?.Trim();
        attempt.RecordedAt = DateTime.Now;
        attempt.RecordedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await dbContext.SaveChangesAsync(HttpContext.RequestAborted);
        TempData["Message"] = "Đã lưu kết quả thi.";
        return RedirectToAction(nameof(Report), new { id = assessmentId });
    }

    private async Task<AssessmentDetailsViewModel> BuildDetailsViewModelAsync(
        DepartmentAssessment assessment,
        Student? student,
        List<string>? conflicts = null)
    {
        var canManage = HasPermission("Assessments.Manage");
        var isRequired = student is not null &&
            await dbContext.AssessmentRequirements.AnyAsync(
                item => item.AssessmentId == (assessment.RetakeOfAssessmentId ?? assessment.Id) &&
                        item.StudentCode == student.StudentCode,
                HttpContext.RequestAborted);
        var isEligible = student is not null && await IsStudentEligibleAsync(assessment, student);
        var registration = student is null
            ? null
            : await dbContext.AssessmentRegistrations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.AssessmentId == assessment.Id &&
                            item.StudentCode == student.StudentCode &&
                            !item.IsCancelled,
                    HttpContext.RequestAborted);
        var attempt = student is null
            ? null
            : await dbContext.AssessmentAttempts
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.AssessmentId == assessment.Id &&
                            item.StudentCode == student.StudentCode,
                    HttpContext.RequestAborted);

        var viewModel = new AssessmentDetailsViewModel
        {
            Assessment = assessment,
            CanManage = canManage,
            CanRegister = HasPermission("Assessments.Register") && student is not null,
            IsEligible = isEligible,
            IsRegistered = registration is not null,
            IsRequired = isRequired,
            Attempt = attempt,
            ScheduleConflicts = conflicts ?? []
        };
        var baseAssessmentId = assessment.RetakeOfAssessmentId ?? assessment.Id;
        var series = await dbContext.DepartmentAssessments
            .AsNoTracking()
            .Where(item =>
                item.Id == baseAssessmentId ||
                item.RetakeOfAssessmentId == baseAssessmentId)
            .OrderBy(item => item.StartsAt)
            .ThenBy(item => item.Id)
            .ToListAsync(HttpContext.RequestAborted);
        if (canManage || student is not null)
        {
            viewModel.RelatedAssessments = canManage
                ? series
                : series.Where(item => item.IsPublished).ToList();
        }

        if (canManage)
        {
            viewModel.RequiredStudentCount = await dbContext.AssessmentRequirements
                .CountAsync(item => item.AssessmentId == baseAssessmentId, HttpContext.RequestAborted);
            viewModel.RegistrationCount = await dbContext.AssessmentRegistrations
                .CountAsync(
                    item => item.AssessmentId == assessment.Id && !item.IsCancelled,
                    HttpContext.RequestAborted);
            viewModel.ResultCount = await dbContext.AssessmentAttempts
                .CountAsync(item => item.AssessmentId == assessment.Id, HttpContext.RequestAborted);
        }

        if (student is not null)
        {
            var baseAssessment = assessment.RetakeOfAssessment ??
                series.FirstOrDefault(item => item.Id == baseAssessmentId);
            if (baseAssessment is not null)
            {
                var seriesIds = series.Select(item => item.Id).ToArray();
                var attempts = await dbContext.AssessmentAttempts
                    .AsNoTracking()
                    .Where(item =>
                        item.StudentCode == student.StudentCode &&
                        seriesIds.Contains(item.AssessmentId))
                    .ToListAsync(HttpContext.RequestAborted);
                var orderedAttempts = attempts
                    .OrderBy(item => series.First(eventItem => eventItem.Id == item.AssessmentId).StartsAt)
                    .ThenBy(item => item.AssessmentId)
                    .ToList();
                var scoredAttempts = orderedAttempts
                    .Where(item => item.Status == AssessmentAttemptStatus.Scored && item.Score.HasValue)
                    .ToList();
                var finalAttempt = baseAssessment.GradingPolicy == AssessmentGradingPolicy.HighestScore
                    ? scoredAttempts.OrderByDescending(item => item.Score).FirstOrDefault() ??
                      orderedAttempts.LastOrDefault()
                    : orderedAttempts.LastOrDefault();
                viewModel.SeriesFinalScore = finalAttempt?.Status == AssessmentAttemptStatus.Scored
                    ? finalAttempt.Score
                    : null;
                viewModel.SeriesAttemptCount = orderedAttempts.Count;
                viewModel.SeriesOutcome = viewModel.SeriesFinalScore.HasValue
                    ? viewModel.SeriesFinalScore >= baseAssessment.PassingScore ? "Đạt" : "Chưa đạt"
                    : finalAttempt?.Status == AssessmentAttemptStatus.Absent
                        ? "Vắng thi"
                        : finalAttempt?.Status == AssessmentAttemptStatus.Excused
                            ? "Được miễn"
                            : "Chưa có kết quả";
            }
        }

        return viewModel;
    }

    private async Task<bool> IsStudentEligibleAsync(
        DepartmentAssessment assessment,
        Student student)
    {
        var baseAssessmentId = assessment.RetakeOfAssessmentId ?? assessment.Id;
        var baseAssessment = assessment.RetakeOfAssessment ??
            (assessment.RetakeOfAssessmentId.HasValue
                ? await dbContext.DepartmentAssessments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        item => item.Id == baseAssessmentId,
                        HttpContext.RequestAborted)
                : assessment);
        if (baseAssessment is null ||
            baseAssessment.DepartmentCode != student.DepartmentCode ||
            (baseAssessment.AdmissionYear.HasValue &&
             baseAssessment.AdmissionYear != student.AdmissionYear))
        {
            return false;
        }

        if (assessment.RetakeOfAssessmentId.HasValue)
        {
            return await dbContext.AssessmentRequirements.AnyAsync(
                       item => item.AssessmentId == baseAssessmentId &&
                               item.StudentCode == student.StudentCode,
                       HttpContext.RequestAborted) ||
                   await dbContext.AssessmentRegistrations.AnyAsync(
                       item => item.AssessmentId == baseAssessmentId &&
                               item.StudentCode == student.StudentCode &&
                               !item.IsCancelled,
                       HttpContext.RequestAborted) ||
                   await dbContext.AssessmentAttempts.AnyAsync(
                       item => item.AssessmentId == baseAssessmentId &&
                               item.StudentCode == student.StudentCode,
                       HttpContext.RequestAborted);
        }

        if (assessment.IsMandatory)
        {
            return await dbContext.AssessmentRequirements.AnyAsync(
                item => item.AssessmentId == assessment.Id &&
                        item.StudentCode == student.StudentCode,
                HttpContext.RequestAborted);
        }

        return true;
    }

    private async Task<List<string>> FindScheduleConflictsAsync(
        DepartmentAssessment assessment,
        string studentCode)
    {
        var conflicts = await dbContext.AssessmentRegistrations
            .AsNoTracking()
            .Where(registration =>
                registration.StudentCode == studentCode &&
                !registration.IsCancelled &&
                registration.AssessmentId != assessment.Id &&
                registration.Assessment != null &&
                registration.Assessment.IsPublished &&
                registration.Assessment.StartsAt < assessment.EndsAt &&
                registration.Assessment.EndsAt > assessment.StartsAt)
            .Select(registration => new
            {
                registration.Assessment!.Title,
                registration.Assessment.StartsAt,
                registration.Assessment.EndsAt
            })
            .OrderBy(item => item.StartsAt)
            .ToListAsync(HttpContext.RequestAborted);

        return conflicts
            .Select(item =>
                $"{item.Title} ({item.StartsAt:dd/MM/yyyy HH:mm}–{item.EndsAt:HH:mm})")
            .ToList();
    }

    private Task<DepartmentAssessment?> LoadAssessmentAsync(int id) =>
        dbContext.DepartmentAssessments
            .AsNoTracking()
            .Include(item => item.Department)
            .Include(item => item.RetakeOfAssessment)
            .FirstOrDefaultAsync(item => item.Id == id, HttpContext.RequestAborted);

    private async Task PopulateFormOptionsAsync(AssessmentFormViewModel model)
    {
        model.Departments = await dbContext.Departments
            .AsNoTracking()
            .OrderBy(item => item.Name)
            .Select(item => new SelectListItem(item.Name, item.DepartmentCode))
            .ToListAsync(HttpContext.RequestAborted);
        model.BaseAssessments = await dbContext.DepartmentAssessments
            .AsNoTracking()
            .Where(item => item.IsPublished && item.RetakeOfAssessmentId == null)
            .OrderByDescending(item => item.StartsAt)
            .Select(item => new SelectListItem(
                item.Title + " — " + item.DepartmentCode,
                item.Id.ToString()))
            .ToListAsync(HttpContext.RequestAborted);
    }

    private async Task ValidateAssessmentAsync(AssessmentFormViewModel model)
    {
        if (!Enum.IsDefined(model.Category) || !Enum.IsDefined(model.GradingPolicy))
        {
            ModelState.AddModelError(string.Empty, "Loại đợt thi hoặc cách tổng hợp điểm không hợp lệ.");
        }

        if (!await dbContext.Departments.AnyAsync(
                item => item.DepartmentCode == model.DepartmentCode,
                HttpContext.RequestAborted))
        {
            ModelState.AddModelError(nameof(model.DepartmentCode), "Vui lòng chọn khoa hợp lệ.");
        }

        if (model.RetakeOfAssessmentId.HasValue)
        {
            var baseAssessment = await dbContext.DepartmentAssessments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.Id == model.RetakeOfAssessmentId &&
                            item.IsPublished &&
                            item.RetakeOfAssessmentId == null,
                    HttpContext.RequestAborted);
            if (baseAssessment is null ||
                baseAssessment.DepartmentCode != model.DepartmentCode)
            {
                ModelState.AddModelError(
                    nameof(model.RetakeOfAssessmentId),
                    "Đợt thi lại/nâng điểm phải liên kết với đợt gốc đã công bố của cùng khoa.");
            }
            else if (model.AdmissionYear != baseAssessment.AdmissionYear)
            {
                ModelState.AddModelError(
                    nameof(model.AdmissionYear),
                    "Đợt thi lại/nâng điểm phải giữ nguyên đối tượng năm nhập học của đợt gốc.");
            }
            else
            {
                if (model.MaximumScore != baseAssessment.MaximumScore)
                {
                    ModelState.AddModelError(
                        nameof(model.MaximumScore),
                        "Thang điểm của đợt thi lại/nâng điểm phải giống đợt gốc.");
                }

                if (model.PassingScore != baseAssessment.PassingScore)
                {
                    ModelState.AddModelError(
                        nameof(model.PassingScore),
                        "Ngưỡng đạt của đợt thi lại/nâng điểm phải giống đợt gốc.");
                }

                if (model.GradingPolicy != baseAssessment.GradingPolicy)
                {
                    ModelState.AddModelError(
                        nameof(model.GradingPolicy),
                        "Cách tổng hợp điểm của đợt thi lại/nâng điểm phải giống đợt gốc.");
                }
            }

            if (model.IsMandatory)
            {
                ModelState.AddModelError(
                    nameof(model.IsMandatory),
                    "Đợt thi lại/nâng điểm không tạo lại danh sách nghĩa vụ bắt buộc.");
            }

            if (model.Category is not (AssessmentCategory.Retake or AssessmentCategory.Improvement))
            {
                ModelState.AddModelError(
                    nameof(model.Category),
                    "Đợt liên kết với kết quả trước phải có loại thi lại hoặc nâng điểm.");
            }
        }
        else if (model.Category is AssessmentCategory.Retake or AssessmentCategory.Improvement)
        {
            ModelState.AddModelError(
                nameof(model.RetakeOfAssessmentId),
                "Đợt thi lại/nâng điểm phải chọn đợt thi gốc.");
        }

        if (model.AdmissionYear.HasValue &&
            !await dbContext.Student.AnyAsync(
                student => student.DepartmentCode == model.DepartmentCode &&
                           student.AdmissionYear == model.AdmissionYear,
                HttpContext.RequestAborted))
        {
            ModelState.AddModelError(
                nameof(model.AdmissionYear),
                "Khoa hiện chưa có sinh viên ở năm nhập học đã chọn.");
        }
    }

    private static void ApplyForm(AssessmentFormViewModel model, DepartmentAssessment assessment)
    {
        assessment.Title = model.Title.Trim();
        assessment.Description = string.IsNullOrWhiteSpace(model.Description)
            ? null
            : model.Description.Trim();
        assessment.Category = model.Category;
        assessment.DepartmentCode = model.DepartmentCode;
        assessment.AdmissionYear = model.AdmissionYear;
        assessment.StartsAt = model.StartsAt;
        assessment.EndsAt = model.EndsAt;
        assessment.RegistrationOpensAt = model.RegistrationOpensAt;
        assessment.RegistrationClosesAt = model.RegistrationClosesAt;
        assessment.IsMandatory = model.IsMandatory;
        assessment.MaximumScore = model.MaximumScore;
        assessment.PassingScore = model.PassingScore;
        assessment.GradingPolicy = model.GradingPolicy;
        assessment.RetakeOfAssessmentId = model.RetakeOfAssessmentId;
    }

    private static AssessmentFormViewModel ToFormViewModel(DepartmentAssessment assessment) =>
        new()
        {
            Id = assessment.Id,
            Title = assessment.Title,
            Description = assessment.Description,
            Category = assessment.Category,
            DepartmentCode = assessment.DepartmentCode,
            AdmissionYear = assessment.AdmissionYear,
            StartsAt = assessment.StartsAt,
            EndsAt = assessment.EndsAt,
            RegistrationOpensAt = assessment.RegistrationOpensAt,
            RegistrationClosesAt = assessment.RegistrationClosesAt,
            IsMandatory = assessment.IsMandatory,
            MaximumScore = assessment.MaximumScore,
            PassingScore = assessment.PassingScore,
            GradingPolicy = assessment.GradingPolicy,
            RetakeOfAssessmentId = assessment.RetakeOfAssessmentId
        };

    private bool HasPermission(string permission) =>
        User.IsInRole("Admin") ||
        User.HasClaim(ApplicationPermissions.ClaimType, permission);
}
