using Microsoft.AspNetCore.Authorization;

namespace DemoMVC.Authorization;

public sealed record PermissionDefinition(string Name, string DisplayName);

public static class ApplicationPermissions
{
    public const string ClaimType = "permission";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new("Students.Read", "Xem sinh viên"),
        new("Students.Manage", "Quản lý sinh viên"),
        new("Departments.Read", "Xem khoa"),
        new("Departments.Manage", "Quản lý khoa"),
        new("Assessments.Read", "Xem đợt thi"),
        new("Assessments.Register", "Đăng ký thi"),
        new("Assessments.Manage", "Quản lý đợt thi"),
        new("Assessments.Results", "Nhập và xem kết quả thi")
    ];

    public static IReadOnlyList<string> ManagerDefaults { get; } =
    [
        "Students.Read",
        "Students.Manage",
        "Departments.Read",
        "Departments.Manage",
        "Assessments.Read",
        "Assessments.Register",
        "Assessments.Manage",
        "Assessments.Results"
    ];

    public static IReadOnlyList<string> UserDefaults { get; } =
    [
        "Assessments.Read",
        "Assessments.Register"
    ];

    public static bool IsKnown(string permission) =>
        All.Any(item => string.Equals(item.Name, permission, StringComparison.Ordinal));
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.IsInRole("Admin") ||
            context.User.HasClaim(ApplicationPermissions.ClaimType, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
