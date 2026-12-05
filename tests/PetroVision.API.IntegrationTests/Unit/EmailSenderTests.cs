using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PetroVision.API.Extensions;
using PetroVision.API.Services;
using PetroVision.BLL.Email;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.IntegrationTests.Unit;

public sealed class EmailSenderTests
{
    private static IEmailSender Resolve(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging().AddEmail(configuration);
        return services.BuildServiceProvider().GetRequiredService<IEmailSender>();
    }

    [Fact]
    public void Without_credentials_emails_go_to_the_log()
        => Assert.IsType<LoggingEmailSender>(Resolve(new()));

    [Fact]
    public void With_credentials_emails_go_through_smtp()
        => Assert.IsType<SmtpEmailSender>(Resolve(new() { ["Email:Username"] = "petrovision@example.com", ["Email:Password"] = "abcd efgh ijkl mnop" }));

    [Fact]
    public void Smtp_message_has_text_and_html_with_the_inline_logo()
    {
        var sender = new SmtpEmailSender(Options.Create(new EmailOptions { Username = "petrovision@example.com", Password = "x" }),
            NullLogger<SmtpEmailSender>.Instance);

        using var mail = sender.Build(EmailTemplates.PasswordResetCode("mona@petrovision.test", "Mona", "123456", TimeSpan.FromMinutes(15)));

        Assert.Equal("PetroVision 360", mail.From!.DisplayName);
        Assert.Equal("petrovision@example.com", mail.From.Address);
        Assert.Equal("mona@petrovision.test", Assert.Single(mail.To).Address);
        Assert.True(string.IsNullOrEmpty(mail.Body));   // otherwise it becomes a duplicate text/plain part
        Assert.Equal(2, mail.AlternateViews.Count);
        Assert.Equal("text/plain", mail.AlternateViews[0].ContentType.MediaType);
        var html = mail.AlternateViews[1];
        Assert.Equal("text/html", html.ContentType.MediaType);
        Assert.Equal(EmailMessage.LogoContentId, Assert.Single(html.LinkedResources).ContentId);
    }
}
