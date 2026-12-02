namespace DemoMVC.Models;

public class AssessmentRequirement
{
    public int AssessmentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    public DateTime CapturedAt { get; set; } = DateTime.Now;

    public DepartmentAssessment? Assessment { get; set; }

    public Student? Student { get; set; }
}
