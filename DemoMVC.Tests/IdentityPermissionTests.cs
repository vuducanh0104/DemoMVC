using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Controllers;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace DemoMVC.Tests;

public sealed class IdentityPermissionTests
{
    [Fact]
    public async Task IdentitySeeder_IsIdempotentAndDoesNotResetExistingAdminPassword()
    {
        await using var database = await TestDatabase.CreateAsync();
        var configuration = SeedConfiguration();

        await IdentitySeedData.InitializeAsync(
            database.Services,
            configuration,
            NullLogger.Instance);
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await userManager.FindByNameAsync("qa-admin");
        Assert.NotNull(admin);
        Assert.True(await userManager.CheckPasswordAsync(admin, "Initial-Test-27!"));

        var changeResult = await userManager.ChangePasswordAsync(
            admin,
            "Initial-Test-27!",
            "Changed-Test-28!");
        Assert.True(changeResult.Succeeded);

        await IdentitySeedData.InitializeAsync(
            database.Services,
            SeedConfiguration("Different-Test-29!"),
            NullLogger.Instance);

        Assert.Equal(3, database.Services.GetRequiredService<RoleManager<IdentityRole>>()
            .Roles.Count());
        Assert.Single(userManager.Users);
        Assert.True(await userManager.CheckPasswordAsync(admin, "Changed-Test-28!"));
        Assert.False(await userManager.CheckPasswordAsync(admin, "Different-Test-29!"));
        var managerRole = await database.Services.GetRequiredService<RoleManager<IdentityRole>>()
            .FindByNameAsync("Manager");
        Assert.NotNull(managerRole);
        Assert.Equal(ApplicationPermissions.ManagerDefaults.Count, (await database.Services.GetRequiredService<RoleManager<IdentityRole>>()
            .GetClaimsAsync(managerRole)).Count(claim => claim.Type == ApplicationPermissions.ClaimType));
        var userRole = await database.Services.GetRequiredService<RoleManager<IdentityRole>>()
            .FindByNameAsync("User");
        Assert.NotNull(userRole);
        Assert.Equal(ApplicationPermissions.UserDefaults.Count,
            (await database.Services.GetRequiredService<RoleManager<IdentityRole>>()
                .GetClaimsAsync(userRole)).Count(claim => claim.Type == ApplicationPermissions.ClaimType));
    }

    [Fact]
    public async Task IdentitySeeder_DoesNotModifyAnExistingMatchingAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = new ApplicationUser
        {
            UserName = "qa-admin",
            Email = "admin@example.test",
            EmailConfirmed = false
        };
        Assert.True((await userManager.CreateAsync(existing, "Existing-Test-27!")).Succeeded);

        await IdentitySeedData.InitializeAsync(
            database.Services,
            SeedConfiguration("Different-Test-28!"),
            NullLogger.Instance);

        var unchanged = await userManager.FindByIdAsync(existing.Id);
        Assert.NotNull(unchanged);
        Assert.False(unchanged.EmailConfirmed);
        Assert.False(await userManager.IsInRoleAsync(unchanged, "Admin"));
        Assert.True(await userManager.CheckPasswordAsync(unchanged, "Existing-Test-27!"));
        Assert.False(await userManager.CheckPasswordAsync(unchanged, "Different-Test-28!"));
        Assert.Single(userManager.Users);
    }

    [Fact]
    public async Task IdentitySeeder_RejectsMissingConfigurationBeforeWritingRoles()
    {
        await using var database = await TestDatabase.CreateAsync();
        var configuration = new ConfigurationBuilder().Build();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            IdentitySeedData.InitializeAsync(database.Services, configuration, NullLogger.Instance));

        Assert.Empty(database.Services.GetRequiredService<RoleManager<IdentityRole>>().Roles);
        Assert.Empty(database.Services.GetRequiredService<UserManager<ApplicationUser>>().Users);
    }

    [Fact]
    public async Task IdentitySeeder_RejectsPasswordThatDoesNotMeetIdentityPolicy()
    {
        await using var database = await TestDatabase.CreateAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            IdentitySeedData.InitializeAsync(
                database.Services,
                SeedConfiguration("weak"),
                NullLogger.Instance));

        Assert.Empty(database.Services.GetRequiredService<RoleManager<IdentityRole>>().Roles);
    }

    [Fact]
    public async Task IdentitySeeder_RejectsUsernameEmailConflict()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await userManager.CreateAsync(new ApplicationUser
        {
            UserName = "another-user",
            Email = "admin@example.test",
            EmailConfirmed = true
        }, "Valid-Test-27!");
        Assert.True(existing.Succeeded);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            IdentitySeedData.InitializeAsync(
                database.Services,
                SeedConfiguration(),
                NullLogger.Instance));
    }

    [Fact]
    public async Task UserManagementIndex_ProjectsRolesAndLockoutState()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = database.Services.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roleManager.CreateAsync(new IdentityRole("Manager"))).Succeeded);

        var user = new ApplicationUser
        {
            UserName = "locked-manager",
            Email = "locked-manager@example.test",
            EmailConfirmed = true
        };
        Assert.True((await userManager.CreateAsync(user, "Valid-Test-27!")).Succeeded);
        Assert.True((await userManager.SetLockoutEnabledAsync(user, true)).Succeeded);
        Assert.True((await userManager.SetLockoutEndDateAsync(
            user,
            DateTimeOffset.UtcNow.AddMinutes(10))).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Manager")).Succeeded);

        var controller = database.PrepareController(
            new UserManagementController(database.DbContext, userManager, roleManager));

        var result = await controller.Index(searchString: null);

        var model = Assert.IsType<UserManagementViewModel>(Assert.IsType<ViewResult>(result).Model);
        var managedUser = Assert.Single(model.Users);
        Assert.True(managedUser.IsLockedOut);
        Assert.Equal(["Manager"], managedUser.Roles);
    }

    [Fact]
    public async Task PermissionHandler_AllowsAdminAndExplicitPermissionButRejectsUnclaimedUser()
    {
        var handler = new PermissionAuthorizationHandler();
        var requirement = new PermissionRequirement("Students.Manage");

        var admin = new AuthorizationHandlerContext(
            [requirement],
            new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, "Admin")],
                "test")),
            null);
        await handler.HandleAsync(admin);
        Assert.True(admin.HasSucceeded);

        var manager = new AuthorizationHandlerContext(
            [requirement],
            new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ApplicationPermissions.ClaimType, "Students.Manage")],
                "test")),
            null);
        await handler.HandleAsync(manager);
        Assert.True(manager.HasSucceeded);

        var ordinaryUser = new AuthorizationHandlerContext(
            [requirement],
            new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, "User")],
                "test")),
            null);
        await handler.HandleAsync(ordinaryUser);
        Assert.False(ordinaryUser.HasSucceeded);
    }

    [Fact]
    public void Controllers_DeclareAuthorizationAntiforgeryAndAnonymousAccountEndpoints()
    {
        Assert.Contains(typeof(StudentController).GetCustomAttributes(true),
            attribute => attribute is AuthorizeAttribute);
        Assert.Contains(typeof(DepartmentController).GetCustomAttributes(true),
            attribute => attribute is AuthorizeAttribute);
        Assert.Contains(typeof(UserManagementController).GetCustomAttributes(true),
            attribute => attribute is AuthorizeAttribute { Roles: "Admin" });
        Assert.Contains(typeof(RoleManagementController).GetCustomAttributes(true),
            attribute => attribute is AuthorizeAttribute { Roles: "Admin" });

        var studentCreate = typeof(StudentController).GetMethod(nameof(StudentController.Create), [typeof(Student)]);
        Assert.NotNull(studentCreate);
        Assert.NotNull(studentCreate.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).SingleOrDefault());

        var login = typeof(AccountController).GetMethod(nameof(AccountController.Login), [typeof(string)]);
        Assert.NotNull(login);
        Assert.NotNull(login.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).SingleOrDefault());

        var accountLoginPost = typeof(AccountController).GetMethods()
            .Single(method => method.Name == nameof(AccountController.Login) &&
                              method.GetParameters().Length == 2);
        Assert.NotNull(accountLoginPost.GetCustomAttributes(
            typeof(ValidateAntiForgeryTokenAttribute),
            true).SingleOrDefault());
    }

    [Fact]
    public void RegistrationViewModel_AllowsMissingEmailAndValidatesProvidedEmail()
    {
        var model = new RegisterViewModel
        {
            UserName = "new-user",
            Password = "Valid-Test-27!",
            ConfirmPassword = "Valid-Test-27!"
        };
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var isValid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            model,
            new System.ComponentModel.DataAnnotations.ValidationContext(model),
            results,
            validateAllProperties: true);

        Assert.True(isValid);

        model.Email = "not-an-email";
        results.Clear();
        isValid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            model,
            new System.ComponentModel.DataAnnotations.ValidationContext(model),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(model.Email)));
    }

    private static IConfiguration SeedConfiguration(string adminPassword = "Initial-Test-27!") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IdentitySeed:AdminUserName"] = "qa-admin",
                ["IdentitySeed:AdminEmail"] = "admin@example.test",
                ["IdentitySeed:AdminPassword"] = adminPassword
            })
            .Build();
}
