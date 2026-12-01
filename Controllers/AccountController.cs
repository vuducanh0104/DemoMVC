using System.Data;
using System.Net.Mail;
using System.Text;
using DemoMVC.Configuration;
using DemoMVC.Data;
using DemoMVC.Models;
using DemoMVC.Services;
using DemoMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class AccountController(
    ApplicationDbcontext dbContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IEmailService emailService,
    IOptions<AuthenticationLinkSettings> authenticationLinkSettings,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = model.UserNameOrEmail.Contains('@')
            ? await userManager.FindByEmailAsync(model.UserNameOrEmail.Trim())
            : await userManager.FindByNameAsync(model.UserNameOrEmail.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl!)
                : RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Tài khoản đã bị khóa tạm thời do đăng nhập sai quá nhiều lần.");
        }
        else if (result.IsNotAllowed)
        {
            ModelState.AddModelError(string.Empty, "Vui lòng xác thực email trước khi đăng nhập.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Email/tên đăng nhập hoặc mật khẩu không chính xác.");
        }

        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register() => View();

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var publicOrigin = authenticationLinkSettings.Value.GetPublicOrigin();

        if (await userManager.FindByEmailAsync(model.Email) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
            return View(model);
        }

        if (await userManager.FindByNameAsync(model.UserName) is not null)
        {
            ModelState.AddModelError(nameof(model.UserName), "Tên đăng nhập này đã được sử dụng.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.UserName,
            Email = model.Email
        };
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            HttpContext.RequestAborted);
        var createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, "User");
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(HttpContext.RequestAborted);
            AddIdentityErrors(roleResult);
            return View(model);
        }

        await transaction.CommitAsync(HttpContext.RequestAborted);
        var sent = await SendConfirmationEmailAsync(user, publicOrigin);
        TempData["StatusMessage"] = sent
            ? "Tài khoản đã được tạo. Hãy mở email để xác thực trước khi đăng nhập."
            : "Tài khoản đã được tạo nhưng email xác thực chưa gửi được. Hãy cấu hình SMTP hoặc gửi lại email xác thực.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ConfirmEmail(string? userId, string? code) =>
        View(new ConfirmEmailViewModel
        {
            UserId = userId ?? string.Empty,
            Code = code ?? string.Empty
        });

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Succeeded = false;
            return View(model);
        }

        var user = await userManager.FindByIdAsync(model.UserId);
        var result = user is null
            ? IdentityResult.Failed()
            : await userManager.ConfirmEmailAsync(user, model.Code);
        model.Succeeded = result.Succeeded;
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResendConfirmationEmail() => View();

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendConfirmationEmail(ResendConfirmationEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var publicOrigin = authenticationLinkSettings.Value.GetPublicOrigin();
        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && !await userManager.IsEmailConfirmedAsync(user))
        {
            await SendConfirmationEmailAsync(user, publicOrigin);
        }

        TempData["StatusMessage"] = "Nếu email thuộc tài khoản chưa xác thực, hướng dẫn xác thực sẽ được gửi.";
        return RedirectToAction(nameof(ResendConfirmationEmail));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPassword() => View();

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var publicOrigin = authenticationLinkSettings.Value.GetPublicOrigin();
        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is not null && await userManager.IsEmailConfirmedAsync(user))
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var callbackUrl = CreatePublicActionUrl(
                publicOrigin,
                nameof(ResetPassword),
                new { email = user.Email, token = encodedToken });
            if (callbackUrl is not null)
            {
                await TrySendEmailAsync(
                    user.Email!,
                    "Đặt lại mật khẩu",
                    $"<p>Để đặt lại mật khẩu, hãy <a href=\"{EmailService.Encode(callbackUrl)}\">nhấn vào liên kết này</a>.</p>");
            }
        }

        TempData["StatusMessage"] = "Nếu email thuộc tài khoản đã xác thực, hướng dẫn đặt lại mật khẩu sẽ được gửi.";
        return RedirectToAction(nameof(ForgotPasswordConfirmation));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ForgotPasswordConfirmation() => View();

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
            return View(new ResetPasswordViewModel());
        }

        try
        {
            return View(new ResetPasswordViewModel
            {
                Email = email,
                Token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token))
            });
        }
        catch (FormatException)
        {
            ModelState.AddModelError(string.Empty, "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.");
            return View(new ResetPasswordViewModel());
        }
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is null)
        {
            return View("ResetPasswordConfirmation");
        }

        var result = await userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (result.Succeeded)
        {
            return View("ResetPasswordConfirmation");
        }

        AddIdentityErrors(result);
        return View(model);
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Forbid();
        }

        var result = await userManager.ChangePasswordAsync(
            user,
            model.CurrentPassword,
            model.NewPassword);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(model);
        }

        await signInManager.RefreshSignInAsync(user);
        TempData["StatusMessage"] = "Mật khẩu đã được cập nhật.";
        return RedirectToAction(nameof(ChangePassword));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private async Task<bool> SendConfirmationEmailAsync(ApplicationUser user, Uri publicOrigin)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var callbackUrl = CreatePublicActionUrl(
            publicOrigin,
            nameof(ConfirmEmail),
            new { userId = user.Id, code = token });
        return callbackUrl is not null &&
               await TrySendEmailAsync(
                   user.Email!,
                   "Xác thực tài khoản DemoMVC",
                   $"<p>Để xác thực tài khoản, hãy <a href=\"{EmailService.Encode(callbackUrl)}\">nhấn vào liên kết này</a>.</p>");
    }

    private string? CreatePublicActionUrl(Uri publicOrigin, string action, object routeValues) =>
        Url.Action(action, "Account", routeValues, publicOrigin.Scheme, publicOrigin.Authority);

    private async Task<bool> TrySendEmailAsync(string recipient, string subject, string body)
    {
        try
        {
            await emailService.SendAsync(recipient, subject, body);
            return true;
        }
        catch (SmtpException exception)
        {
            logger.LogError(exception, "Could not send account email.");
            return false;
        }
        catch (InvalidOperationException exception)
        {
            logger.LogError(exception, "Could not send account email because SMTP is not configured.");
            return false;
        }
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
