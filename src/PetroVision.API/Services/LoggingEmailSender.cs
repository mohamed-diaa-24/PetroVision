using PetroVision.BLL.Email;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Used when no SMTP account is configured (development, tests): writes the e-mail to the log instead of sending it.
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _logger;

    public LoggingEmailSender(ILogger<LoggingEmailSender> logger) => _logger = logger;

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL to {To} | {Subject}\n{Body}", message.To, message.Subject, message.TextBody);
        return Task.CompletedTask;
    }
}
