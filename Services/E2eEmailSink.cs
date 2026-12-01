using System.Collections.Concurrent;

namespace DemoMVC.Services;

internal sealed record E2eEmailMessage(string Recipient, string Subject, string HtmlBody);

internal sealed class E2eEmailSink : IEmailService
{
    private readonly ConcurrentQueue<E2eEmailMessage> _messages = new();

    public IReadOnlyCollection<E2eEmailMessage> Messages => _messages.ToArray();

    public Task SendAsync(string recipient, string subject, string htmlBody)
    {
        _messages.Enqueue(new E2eEmailMessage(recipient, subject, htmlBody));
        return Task.CompletedTask;
    }
}
