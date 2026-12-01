namespace DemoMVC.Services;

public interface IEmailService
{
    Task SendAsync(string recipient, string subject, string htmlBody);
}
