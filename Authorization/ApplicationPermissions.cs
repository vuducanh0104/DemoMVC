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
        new("Departments.Manage", "Quản lý khoa")
    ];

    public static IReadOnlyList<string> ManagerDefaults { get; } =
    [
        "Students.Read",
        "Students.Manage",
        "Departments.Read",
        "Departments.Manage"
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
