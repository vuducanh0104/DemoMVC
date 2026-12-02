using DemoMVC.Configuration;
using DemoMVC.Controllers;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DemoMVC.Tests;

public sealed class AccountTests
{
    [Theory]
    [InlineData("new-user@example.test")]
    [InlineData(null)]
    public async Task Register_CreatesUserWithoutEmailConfirmationOrEmailDelivery(string? email)
    {
        await using var database = await TestDatabase.CreateAsync();
        await IdentitySeedData.InitializeAsync(
            database.Services,
            SeedConfiguration(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        var controller = CreateController(database);

        var result = await controller.Register(new RegisterViewModel
        {
            Email = email,
            UserName = "new-user",
            Password = "Valid-Test-27!",
            ConfirmPassword = "Valid-Test-27!"
        });

        Assert.IsType<RedirectToActionResult>(result);
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var created = await userManager.FindByNameAsync("new-user");
        Assert.NotNull(created);
        Assert.Equal(email, created.Email);
        Assert.False(created.EmailConfirmed);
        Assert.True(await userManager.IsInRoleAsync(created, "User"));
        Assert.Empty(database.Services.GetRequiredService<TestEmailSink>().Messages);
    }

    [Fact]
    public async Task Login_AllowsCorrectPasswordWithoutEmailConfirmation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var createResult = await userManager.CreateAsync(new ApplicationUser
        {
            UserName = "unconfirmed",
            Email = "unconfirmed@example.test"
        }, "Valid-Test-27!");
        Assert.True(createResult.Succeeded);

        var httpContext = new DefaultHttpContext { RequestServices = database.Services };
        database.Services.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        var signInManager = database.Services.GetRequiredService<SignInManager<ApplicationUser>>();
        var result = await signInManager.CheckPasswordSignInAsync(
            Assert.IsType<ApplicationUser>(await userManager.FindByNameAsync("unconfirmed")),
            "Valid-Test-27!",
            lockoutOnFailure: false);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task ForgotPassword_SendsResetLinkForUnconfirmedAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = database.Services.GetRequiredService<UserManager<ApplicationUser>>();
        var createResult = await userManager.CreateAsync(new ApplicationUser
        {
            UserName = "unconfirmed",
            Email = "unconfirmed@example.test"
        }, "Valid-Test-27!");
        Assert.True(createResult.Succeeded);

        var controller = CreateController(database);
        var result = await controller.ForgotPassword(new ForgotPasswordViewModel
        {
            Email = "unconfirmed@example.test"
        });

        Assert.IsType<RedirectToActionResult>(result);
        var sent = Assert.Single(database.Services.GetRequiredService<TestEmailSink>().Messages);
        Assert.Equal("unconfirmed@example.test", sent.Recipient);
        Assert.Contains("ResetPassword", sent.HtmlBody);
    }

    private static AccountController CreateController(TestDatabase database)
    {
        var controller = new AccountController(
            database.DbContext,
            database.Services.GetRequiredService<UserManager<ApplicationUser>>(),
            database.Services.GetRequiredService<SignInManager<ApplicationUser>>(),
            database.Services.GetRequiredService<IEmailService>(),
            Options.Create(new AuthenticationLinkSettings
            {
                PublicOrigin = "https://app.example.test"
            }),
            database.Services.GetRequiredService<Microsoft.Extensions.Logging.ILogger<AccountController>>());
        database.PrepareController(controller);
        controller.Url = new TestUrlHelper(controller.ControllerContext);
        return controller;
    }

    private static IConfiguration SeedConfiguration() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IdentitySeed:AdminUserName"] = "qa-admin",
                ["IdentitySeed:AdminEmail"] = "admin@example.test",
                ["IdentitySeed:AdminPassword"] = "Initial-Test-27!"
            })
            .Build();
}
