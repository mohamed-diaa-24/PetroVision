namespace PetroVision.BLL.Email;

// One e-mail. Text is always sent (clients that block HTML, screen readers); HTML is the designed version.
public sealed record EmailMessage(string To, string Subject, string TextBody, string? HtmlBody = null)
{
    // The HTML templates show the logo as <img src="cid:petrovision-logo">; the SMTP sender attaches it inline.
    public const string LogoContentId = "petrovision-logo";
}
