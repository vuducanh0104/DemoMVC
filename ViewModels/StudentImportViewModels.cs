using DemoMVC.Models;

namespace DemoMVC.ViewModels;

public sealed class StudentImportRowViewModel
{
    public int RowNumber { get; set; }
    public Student Student { get; set; } = new();
    public List<string> Errors { get; set; } = [];
    public bool IsValid => Errors.Count == 0;
}

public sealed class StudentImportViewModel
{
    public string? PreviewToken { get; set; }
    public string? Message { get; set; }
    public List<StudentImportRowViewModel> Rows { get; set; } = [];
    public int ValidCount => Rows.Count(row => row.IsValid);
    public int InvalidCount => Rows.Count(row => !row.IsValid);
}
