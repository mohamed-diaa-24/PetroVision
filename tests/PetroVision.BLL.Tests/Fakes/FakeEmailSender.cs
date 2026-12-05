using System.Text.RegularExpressions;
using PetroVision.BLL.Email;
using PetroVision.BLL.Interfaces;

namespace PetroVision.BLL.Tests.Fakes;

public sealed partial class FakeEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = new();

    // Simulates an SMTP outage (wrong app password, Gmail down...).
    public bool Fail { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (Fail) throw new InvalidOperationException("SMTP is down");
        Sent.Add(message);
        return Task.CompletedTask;
    }

    // The 6-digit password reset code in the last email.
    public string LastResetCode => ResetCode().Match(Sent[^1].TextBody).Groups[1].Value;

    [GeneratedRegex(@"code is (\d{6})")]
    private static partial Regex ResetCode();
}
