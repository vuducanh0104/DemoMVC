using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DemoMVC.Authorization;
using DemoMVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Data;

public static class IdentitySeedData
{
    private static readonly string[] DefaultRoles = ["Admin", "Manager", "User"];

    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger)
    {
        var adminUserName = GetRequiredSetting(configuration, "IdentitySeed:AdminUserName").Trim();
        var adminEmail = GetRequiredSetting(configuration, "IdentitySeed:AdminEmail").Trim();

        if (!new EmailAddressAttribute().IsValid(adminEmail))
        {
            throw new InvalidOperationException(
                "Configuration 'IdentitySeed:AdminEmail' must contain a valid email address.");
        }

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var normalizedUserName = userManager.NormalizeName(adminUserName);
        var normalizedEmail = userManager.NormalizeEmail(adminEmail);

        var adminByEmail = await userManager.FindByEmailAsync(adminEmail);
        var adminByUserName = await userManager.FindByNameAsync(adminUserName);
        if (adminByEmail is not null &&
            !string.Equals(
                userManager.NormalizeName(adminByEmail.UserName),
                normalizedUserName,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The configured Admin email belongs to an account with a different username.");
        }

        if (adminByUserName is not null &&
            !string.Equals(
                userManager.NormalizeEmail(adminByUserName.Email),
                normalizedEmail,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The configured Admin username belongs to an account with a different email.");
        }

        if (adminByEmail is not null &&
            adminByUserName is not null &&
            adminByEmail.Id != adminByUserName.Id)
        {
            throw new InvalidOperationException(
                "The configured Admin username and email belong to different accounts.");
        }

        var admin = adminByEmail ?? adminByUserName;
        var candidate = new ApplicationUser
        {
            UserName = adminUserName,
            Email = adminEmail,
            EmailConfirmed = true
        };

        string? adminPassword = null;
        if (admin is null)
        {
            adminPassword = GetRequiredSetting(configuration, "IdentitySeed:AdminPassword");
            foreach (var validator in userManager.PasswordValidators)
            {
                EnsureSucceeded(
                    await validator.ValidateAsync(userManager, candidate, adminPassword),
                    "The configured Admin password does not meet the Identity password policy.");
            }

            foreach (var validator in userManager.UserValidators)
            {
                EnsureSucceeded(
                    await validator.ValidateAsync(userManager, candidate),
                    "The configured Admin username or email is invalid.");
            }
        }

        var dbContext = services.GetRequiredService<ApplicationDbcontext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync();

        foreach (var roleName in DefaultRoles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                EnsureSucceeded(result, $"Could not create role '{roleName}'.");
            }
        }

        var managerRole = await roleManager.FindByNameAsync("Manager")
            ?? throw new InvalidOperationException("The default Manager role could not be loaded.");
        var managerClaims = await roleManager.GetClaimsAsync(managerRole);
        foreach (var permission in ApplicationPermissions.ManagerDefaults)
        {
            if (!managerClaims.Any(claim =>
                    claim.Type == ApplicationPermissions.ClaimType &&
                    claim.Value == permission))
            {
                var result = await roleManager.AddClaimAsync(
                    managerRole,
                    new Claim(ApplicationPermissions.ClaimType, permission));
                EnsureSucceeded(result, $"Could not grant permission '{permission}' to Manager.");
            }
        }

        var userRole = await roleManager.FindByNameAsync("User")
            ?? throw new InvalidOperationException("The default User role could not be loaded.");
        var userClaims = await roleManager.GetClaimsAsync(userRole);
        foreach (var permission in ApplicationPermissions.UserDefaults)
        {
            if (!userClaims.Any(claim =>
                    claim.Type == ApplicationPermissions.ClaimType &&
                    claim.Value == permission))
            {
                var result = await roleManager.AddClaimAsync(
                    userRole,
                    new Claim(ApplicationPermissions.ClaimType, permission));
                EnsureSucceeded(result, $"Could not grant permission '{permission}' to User.");
            }
        }

        var adminAlreadyExists = admin is not null;
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminUserName,
                Email = adminEmail,
                EmailConfirmed = true
            };
            var createResult = await userManager.CreateAsync(
                admin,
                adminPassword ?? throw new InvalidOperationException(
                    "The Admin password was not validated for account creation."));
            EnsureSucceeded(createResult, "Could not create the configured Admin account.");
        }

        if (!await userManager.IsInRoleAsync(admin, "Admin"))
        {
            if (adminAlreadyExists)
            {
                logger.LogWarning(
                    "The matching Admin account is not assigned the Admin role; the existing account was left unchanged.");
            }
            else
            {
                var roleResult = await userManager.AddToRoleAsync(admin, "Admin");
                EnsureSucceeded(roleResult, "Could not assign the Admin role to the newly created account.");
            }
        }

        await transaction.CommitAsync();
        logger.LogInformation("Identity bootstrap completed.");
    }

    private static string GetRequiredSetting(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Required configuration '{key}' is missing. Provide it through User Secrets or environment variables.");
        }

        return value;
    }

    private static void EnsureSucceeded(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"{message} {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }
}
