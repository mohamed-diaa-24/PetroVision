using PetroVision.BLL.Email;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Email;

public sealed class EmailTemplatesTests
{
    [Fact]
    public void Password_reset_email_has_the_code_in_both_versions()
    {
        var email = EmailTemplates.PasswordResetCode("mona@petrovision.test", "Mona K.", "048213", TimeSpan.FromMinutes(15));

        Assert.Equal("mona@petrovision.test", email.To);
        Assert.Contains("048213", email.TextBody);
        Assert.Contains("15 minutes", email.TextBody);
        Assert.Contains(">048213<", email.HtmlBody);
        Assert.Contains($"cid:{EmailMessage.LogoContentId}", email.HtmlBody);
    }

    [Fact]
    public void Names_are_html_encoded()
    {
        var email = EmailTemplates.PasswordResetCode("x@petrovision.test", "<script>alert(1)</script>", "123456", TimeSpan.FromMinutes(15));

        Assert.DoesNotContain("<script>", email.HtmlBody);
        Assert.Contains("&lt;script&gt;", email.HtmlBody);
    }

    [Fact]
    public void A_rejection_email_carries_the_managers_reason_html_encoded()
    {
        var email = EmailTemplates.SignupRejected("nour@petrovision.test", "Nour A.", "<b>ID</b> does not match", attemptsLeft: 1);

        Assert.Contains("<b>ID</b> does not match", email.TextBody);
        Assert.Contains("&lt;b&gt;ID&lt;/b&gt; does not match", email.HtmlBody);
        Assert.Contains("once more", email.TextBody);
    }

    [Fact]
    public void An_approval_email_encodes_the_department_and_sign_in_link()
    {
        var link = new Uri("https://petrovision.example.com/sign-in?region=eg&lang=en");
        var email = EmailTemplates.SignupApproved("nour@petrovision.test", "Nour A.", UserRole.Agent, "Operations & Safety", link);

        Assert.Contains("Role: Safety Agent", email.TextBody);
        Assert.Contains("Department: Operations & Safety", email.TextBody);
        Assert.Contains("Operations &amp; Safety", email.HtmlBody);
        Assert.Contains("href=\"https://petrovision.example.com/sign-in?region=eg&amp;lang=en\"", email.HtmlBody);
        Assert.Contains(link.AbsoluteUri, email.TextBody);
    }
}
