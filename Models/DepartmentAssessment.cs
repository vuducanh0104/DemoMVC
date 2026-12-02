using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models;

public enum AssessmentCategory
{
    Midterm,
    Final,
    DepartmentCompetition,
    Retake,
    Improvement,
    Other
}

public enum AssessmentGradingPolicy
{
    HighestScore,
    LatestAttempt
}

public enum AssessmentAttemptStatus
{
    Scored,
    Absent,
    Excused
}

public class DepartmentAssessment
{
    public int Id { get; set; }

    [Required]
    [StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    public AssessmentCategory Category { get; set; }

    [Required]
    [StringLength(10)]
    public string DepartmentCode { get; set; } = string.Empty;

    [Range(2000, 2099)]
    public int? AdmissionYear { get; set; }

    public DateTime StartsAt { get; set; }

    public DateTime EndsAt { get; set; }

    public DateTime RegistrationOpensAt { get; set; }

    public DateTime RegistrationClosesAt { get; set; }

    public bool IsMandatory { get; set; }

    [Range(typeof(decimal), "0.01", "100")]
    public decimal MaximumScore { get; set; } = 10;

    [Range(typeof(decimal), "0", "100")]
    public decimal PassingScore { get; set; } = 5;

    public AssessmentGradingPolicy GradingPolicy { get; set; } = AssessmentGradingPolicy.HighestScore;

    public int? RetakeOfAssessmentId { get; set; }

    public bool IsPublished { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Department? Department { get; set; }

    public DepartmentAssessment? RetakeOfAssessment { get; set; }

    public ICollection<AssessmentRequirement> Requirements { get; set; } = [];

    public ICollection<AssessmentRegistration> Registrations { get; set; } = [];

    public ICollection<AssessmentAttempt> Attempts { get; set; } = [];
}
