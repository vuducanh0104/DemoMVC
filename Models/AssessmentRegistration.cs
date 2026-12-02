namespace DemoMVC.Models;

public class AssessmentRegistration
{
    public int AssessmentId { get; set; }

    public string StudentCode { get; set; } = string.Empty;

    public DateTime RegisteredAt { get; set; } = DateTime.Now;

    public bool IsCancelled { get; set; }

    public DepartmentAssessment? Assessment { get; set; }

    public Student? Student { get; set; }
}
