using System.Text.RegularExpressions;
using PetroVision.BLL.Interfaces;

namespace PetroVision.BLL.Tests.Fakes;

public sealed partial class FakeEmailSender : IEmailSender
{
    public List<(string To, string Subject, string Body)> Sent { get; } = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Sent.Add((to, subject, body));
        return Task.CompletedTask;
    }

    // The 6-digit password reset code in the last email.
    public string LastResetCode => ResetCode().Match(Sent[^1].Body).Groups[1].Value;

    [GeneratedRegex(@"code is (\d{6})")]
    private static partial Regex ResetCode();
}
