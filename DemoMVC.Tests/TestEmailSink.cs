using System.Collections.Concurrent;
using DemoMVC.Services;

namespace DemoMVC.Tests;

internal sealed record CapturedEmail(string Recipient, string Subject, string HtmlBody);

internal sealed class TestEmailSink : IEmailService
{
    private readonly ConcurrentQueue<CapturedEmail> _messages = new();

    public IReadOnlyCollection<CapturedEmail> Messages => _messages.ToArray();

    public Task SendAsync(string recipient, string subject, string htmlBody)
    {
        _messages.Enqueue(new CapturedEmail(recipient, subject, htmlBody));
        return Task.CompletedTask;
    }
}
