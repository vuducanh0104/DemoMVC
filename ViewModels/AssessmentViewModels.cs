using System.ComponentModel.DataAnnotations;
using DemoMVC.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace DemoMVC.ViewModels;

public sealed class AssessmentFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required, StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    public AssessmentCategory Category { get; set; }

    [Required]
    public string DepartmentCode { get; set; } = string.Empty;

    [Range(2000, 2099)]
    public int? AdmissionYear { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime StartsAt { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime EndsAt { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime RegistrationOpensAt { get; set; }

    [DataType(DataType.DateTime)]
    public DateTime RegistrationClosesAt { get; set; }

    public bool IsMandatory { get; set; }

    [Range(typeof(decimal), "0.01", "100")]
    public decimal MaximumScore { get; set; } = 10;

    [Range(typeof(decimal), "0", "100")]
    public decimal PassingScore { get; set; } = 5;

    public AssessmentGradingPolicy GradingPolicy { get; set; } = AssessmentGradingPolicy.HighestScore;

    public int? RetakeOfAssessmentId { get; set; }

    public IEnumerable<SelectListItem> Departments { get; set; } = [];

    public IEnumerable<SelectListItem> BaseAssessments { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndsAt <= StartsAt)
        {
            yield return new ValidationResult(
                "Thời điểm kết thúc phải sau thời điểm bắt đầu.",
                [nameof(EndsAt)]);
        }

        if (RegistrationClosesAt < RegistrationOpensAt)
        {
            yield return new ValidationResult(
                "Thời điểm đóng đăng ký phải sau thời điểm mở đăng ký.",
                [nameof(RegistrationClosesAt)]);
        }

        if (RegistrationClosesAt > StartsAt)
        {
            yield return new ValidationResult(
                "Đăng ký phải đóng trước khi đợt thi bắt đầu.",
                [nameof(RegistrationClosesAt)]);
        }

        if (PassingScore > MaximumScore)
        {
            yield return new ValidationResult(
                "Điểm đạt không thể lớn hơn điểm tối đa.",
                [nameof(PassingScore)]);
        }
    }
}

public sealed class AssessmentIndexViewModel
{
    public List<DepartmentAssessment> Assessments { get; set; } = [];

    public bool CanManage { get; set; }

    public bool CanRegister { get; set; }

    public bool HasLinkedStudent { get; set; }
}

public sealed class AssessmentDetailsViewModel
{
    public DepartmentAssessment Assessment { get; set; } = new();

    public bool CanManage { get; set; }

    public bool CanRegister { get; set; }

    public bool IsEligible { get; set; }

    public bool IsRegistered { get; set; }

    public bool IsRequired { get; set; }

    public AssessmentAttempt? Attempt { get; set; }

    public List<string> ScheduleConflicts { get; set; } = [];

    public int RequiredStudentCount { get; set; }

    public int RegistrationCount { get; set; }

    public int ResultCount { get; set; }

    public List<DepartmentAssessment> RelatedAssessments { get; set; } = [];

    public decimal? SeriesFinalScore { get; set; }

    public string? SeriesOutcome { get; set; }

    public int SeriesAttemptCount { get; set; }
}

public sealed class AssessmentReportViewModel
{
    public DepartmentAssessment Assessment { get; set; } = new();

    public List<AssessmentParticipantViewModel> Participants { get; set; } = [];
}

public sealed class AssessmentParticipantViewModel
{
    public string StudentCode { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public bool IsRequired { get; set; }

    public bool IsRegistered { get; set; }

    public AssessmentAttempt? Attempt { get; set; }

    public string RequirementStatus { get; set; } = string.Empty;

    public string Outcome { get; set; } = string.Empty;

    public decimal? FinalScore { get; set; }

    public int AttemptCount { get; set; }
}
