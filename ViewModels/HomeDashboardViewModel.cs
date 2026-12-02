namespace DemoMVC.ViewModels;

public sealed class HomeDashboardViewModel
{
    public bool IsAuthenticated { get; init; }
    public bool CanReadStudents { get; init; }
    public bool CanReadDepartments { get; init; }
    public bool CanManageStudents { get; init; }
    public bool CanManageDepartments { get; init; }
    public int? SelectedAdmissionYear { get; init; }
    public string? SelectedDepartmentCode { get; init; }
    public int? StudentCount { get; set; }
    public int? DepartmentCount { get; set; }
    public IReadOnlyList<int> AdmissionYearOptions { get; set; } = [];
    public IReadOnlyList<DepartmentFilterOptionViewModel> DepartmentFilterOptions { get; set; } = [];
    public IReadOnlyList<AdmissionYearSummaryViewModel> AdmissionYears { get; set; } = [];
    public IReadOnlyList<DepartmentSummaryViewModel> Departments { get; set; } = [];
    public IReadOnlyList<CodeSummaryViewModel> Majors { get; set; } = [];
    public IReadOnlyList<CodeSummaryViewModel> TrainingSystems { get; set; } = [];
}

public sealed record AdmissionYearSummaryViewModel(
    int AdmissionYear,
    int StudentCount,
    int BarPercentage);

public sealed record DepartmentFilterOptionViewModel(
    string DepartmentCode,
    string Name);

public sealed record DepartmentSummaryViewModel(
    string DepartmentCode,
    string Name,
    int? StudentCount);

public sealed record CodeSummaryViewModel(
    string Code,
    int StudentCount,
    int BarPercentage);
