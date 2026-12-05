using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using Microsoft.Extensions.Options;
using PetroVision.BLL.Email;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Sends through an SMTP server (Gmail by default). Each message carries a plain-text part and, when the
// template has one, an HTML part with the logo attached inline (cid:), so it shows without loading remote images.
public class SmtpEmailSender : IEmailSender
{
    private const string LogoResource = "PetroVision.API.Assets.email-logo.png";

    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;
    private readonly byte[]? _logo;

    public SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
        _logo = ReadLogo();
    }

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var mail = Build(message);

        // SmtpClient is not thread-safe: one per message.
        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            // Google shows App Passwords in groups of four ("abcd efgh ..."): the spaces are not part of it.
            Credentials = new NetworkCredential(_options.Username, _options.Password.Replace(" ", "")),
            Timeout = _options.TimeoutSeconds * 1000,
        };

        await client.SendMailAsync(mail, ct);
        _logger.LogInformation("Email \"{Subject}\" sent to {To}", message.Subject, message.To);
    }

    // Public for tests: the MIME structure is the part worth checking without a mail server.
    public MailMessage Build(EmailMessage message)
    {
        var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress ?? _options.Username, _options.FromName),
            Subject = message.Subject,
            SubjectEncoding = System.Text.Encoding.UTF8,
            BodyEncoding = System.Text.Encoding.UTF8,
        };
        mail.To.Add(message.To);

        if (message.HtmlBody is null)
        {
            mail.Body = message.TextBody;
        }
        else
        {
            // Only alternate views: setting Body as well would add a second text/plain part.
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.TextBody, System.Text.Encoding.UTF8, MediaTypeNames.Text.Plain));

            var html = AlternateView.CreateAlternateViewFromString(message.HtmlBody, System.Text.Encoding.UTF8, MediaTypeNames.Text.Html);
            if (_logo is not null && message.HtmlBody.Contains($"cid:{EmailMessage.LogoContentId}"))
            {
                html.LinkedResources.Add(new LinkedResource(new MemoryStream(_logo), MediaTypeNames.Image.Png)
                {
                    ContentId = EmailMessage.LogoContentId,
                    TransferEncoding = TransferEncoding.Base64,
                });
            }
            mail.AlternateViews.Add(html);
        }

        return mail;
    }

    private static byte[]? ReadLogo()
    {
        using var stream = typeof(SmtpEmailSender).Assembly.GetManifestResourceStream(LogoResource);
        if (stream is null) return null;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
