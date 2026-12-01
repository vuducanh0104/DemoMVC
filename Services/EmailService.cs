using System.Net;
using System.Net.Mail;
using System.Text.Encodings.Web;
using DemoMVC.Configuration;
using Microsoft.Extensions.Options;

namespace DemoMVC.Services;

public sealed class EmailService(IOptions<EmailSettings> options) : IEmailService
{
    private readonly EmailSettings _settings = options.Value;

    public async Task SendAsync(string recipient, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpServer) ||
            string.IsNullOrWhiteSpace(_settings.SenderEmail) ||
            string.IsNullOrWhiteSpace(_settings.UserName) ||
            string.IsNullOrWhiteSpace(_settings.Password))
        {
            throw new InvalidOperationException(
                "SMTP is not configured. Set the Email configuration values before sending email.");
        }

        if (_settings.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("SMTP port must be between 1 and 65535.");
        }

        MailAddress sender;
        MailAddress destination;
        try
        {
            sender = new MailAddress(_settings.SenderEmail, _settings.SenderName);
            destination = new MailAddress(recipient);
        }
        catch (Exception exception) when (exception is FormatException or ArgumentException)
        {
            throw new InvalidOperationException("SMTP sender or recipient address is invalid.", exception);
        }

        using var message = new MailMessage
        {
            From = sender,
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(destination);

        using var client = new SmtpClient(_settings.SmtpServer, _settings.Port)
        {
            EnableSsl = _settings.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_settings.UserName, _settings.Password)
        };

        await client.SendMailAsync(message);
    }

    public static string Encode(string value) => HtmlEncoder.Default.Encode(value);
}
