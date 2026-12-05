using PetroVision.BLL.Email;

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
}
