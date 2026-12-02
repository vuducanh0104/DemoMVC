using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models;

public class AssessmentAttempt
{
    public int AssessmentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    public AssessmentAttemptStatus Status { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal? Score { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    public DateTime RecordedAt { get; set; } = DateTime.Now;

    public string? RecordedByUserId { get; set; }

    public DepartmentAssessment? Assessment { get; set; }

    public Student? Student { get; set; }
}
