using System.Net;
using System.Text;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Email;

// Branded e-mails. The HTML is table-based with inline styles because that is what Gmail, Outlook and
// mobile mail apps render reliably (no <style> blocks, flexbox or web fonts).
public static class EmailTemplates
{
    // Brand colours from the Figma design and the logo.
    private const string Navy = "#0e4c6b";
    private const string Flame = "#d9781a";
    private const string Ink = "#1f2a30";
    private const string Muted = "#5c6b74";
    private const string Page = "#eef2f5";
    private const string Soft = "#e7eff3";
    private const string Line = "#d6e0e6";
    private const string Font = "'IBM Plex Sans','Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    public static EmailMessage PasswordResetCode(string to, string fullName, string code, TimeSpan validFor)
    {
        var minutes = (int)validFor.TotalMinutes;
        var name = WebUtility.HtmlEncode(fullName);
        var spacedCode = WebUtility.HtmlEncode(code);

        var text = new StringBuilder()
            .AppendLine($"Hello {fullName},")
            .AppendLine()
            .AppendLine($"Your PetroVision 360 password reset code is {code}. It expires in {minutes} minutes.")
            .AppendLine()
            .AppendLine("Enter it on the \"Create a new password\" screen together with your new password.")
            .AppendLine()
            .AppendLine("Did not ask for this? Ignore this email and your password stays the same.")
            .AppendLine("Never share this code. PetroVision staff will never ask you for it.")
            .ToString();

        var body = $"""
            {Heading("Reset your password")}
            {Paragraph($"Hello {name},")}
            {Paragraph($"Use this code to create a new password for your PetroVision&nbsp;360 account. It expires in <strong style=\"color:{Ink};\">{minutes}&nbsp;minutes</strong>.")}
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0 24px;">
              <tr>
                <td align="center" style="background:{Soft};border:1px solid {Line};border-radius:10px;padding:22px 12px;">
                  <div style="font-family:{Font};font-size:13px;line-height:18px;color:{Muted};margin-bottom:6px;">Your reset code</div>
                  <div style="font-family:'Courier New',Courier,monospace;font-size:34px;line-height:40px;font-weight:700;letter-spacing:10px;color:{Navy};padding-left:10px;">{spacedCode}</div>
                </td>
              </tr>
            </table>
            {Paragraph("Enter it on the <strong style=\"color:" + Ink + ";\">Create a new password</strong> screen together with your new password.")}
            {Note("Did not ask for this? Ignore this email and your password stays the same. Never share this code: PetroVision staff will never ask you for it.")}
            """;

        return new EmailMessage(to, "Your PetroVision 360 password reset code", text,
            Layout(title: "Reset your password", preheader: $"Your reset code is {code}. It expires in {minutes} minutes.", body));
    }

    public static EmailMessage SignupApproved(string to, string fullName, UserRole role, string? department, Uri? signInUrl)
    {
        var roleName = role == UserRole.Manager ? "Safety Manager" : "Safety Agent";
        var name = WebUtility.HtmlEncode(fullName);
        var departmentLine = string.IsNullOrWhiteSpace(department) ? null : $"Department: {department}";
        var link = signInUrl?.AbsoluteUri;
        const string instructions = "Sign in with your work email or employee ID and the password you chose when you signed up.";

        var text = new StringBuilder()
            .AppendLine($"Hello {fullName},")
            .AppendLine()
            .AppendLine("Your PetroVision 360 access request was approved. Your account is active, and you can sign in now.")
            .AppendLine()
            .AppendLine($"Role: {roleName}");
        if (departmentLine is not null)
            text.AppendLine(departmentLine);
        text
            .AppendLine()
            .AppendLine(instructions);
        if (link is not null)
            text.AppendLine().AppendLine($"Sign in: {link}");

        var body = $"""
            {Heading("Your account is ready")}
            {Paragraph($"Hello {name},")}
            {Paragraph("Your access request was approved. Your account is active, and you can sign in now.")}
            {Paragraph($"<strong>Role:</strong> {roleName}" + (departmentLine is null ? "" : $"<br><strong>Department:</strong> {WebUtility.HtmlEncode(department)}"))}
            {Paragraph(instructions)}
            {(link is null ? "" : SignInButton(WebUtility.HtmlEncode(link)))}
            """;

        return new EmailMessage(to, "Your PetroVision 360 account is ready", text.ToString(),
            Layout(title: "Your account is ready", preheader: "Your sign-up request was approved.", body));
    }

    // attemptsLeft: how many more requests this person may send (0 = none).
    public static EmailMessage SignupRejected(string to, string fullName, string reason, int attemptsLeft)
    {
        var name = WebUtility.HtmlEncode(fullName);
        var next = attemptsLeft switch
        {
            <= 0 => "You cannot send another request. Please contact your department manager.",
            1 => "You can fix this and send a new request from the Sign up page once more.",
            _ => $"You can fix this and send a new request from the Sign up page ({attemptsLeft} requests left)."
        };

        var text = new StringBuilder()
            .AppendLine($"Hello {fullName},")
            .AppendLine()
            .AppendLine("Your PetroVision 360 sign-up request was not approved.")
            .AppendLine()
            .AppendLine($"Reason: {reason}")
            .AppendLine()
            .AppendLine(next)
            .ToString();

        var body = $"""
            {Heading("Sign-up request not approved")}
            {Paragraph($"Hello {name},")}
            {Paragraph("Your sign-up request was not approved. Your manager gave this reason:")}
            {Note(WebUtility.HtmlEncode(reason))}
            <div style="height:16px;"></div>
            {Paragraph(WebUtility.HtmlEncode(next))}
            """;

        return new EmailMessage(to, "Your PetroVision 360 sign-up request", text,
            Layout(title: "Sign-up request not approved", preheader: "Your sign-up request was not approved.", body));
    }

    // ---------- building blocks ----------

    private static string Heading(string text) =>
        $"""<h1 style="margin:0 0 16px;font-family:{Font};font-size:24px;line-height:32px;font-weight:600;color:{Navy};">{text}</h1>""";

    private static string Paragraph(string html) =>
        $"""<p style="margin:0 0 16px;font-family:{Font};font-size:16px;line-height:24px;color:{Muted};">{html}</p>""";

    private static string SignInButton(string url) =>
        $"""
        <table role="presentation" cellpadding="0" cellspacing="0" border="0">
          <tr>
            <td bgcolor="{Navy}" style="border-radius:8px;">
              <a href="{url}" style="display:inline-block;padding:12px 20px;border-radius:8px;font-family:{Font};font-size:16px;font-weight:600;color:#ffffff;text-decoration:none;">Sign in to PetroVision 360</a>
            </td>
          </tr>
        </table>
        """;

    private static string Note(string html) =>
        $"""
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:8px;">
          <tr>
            <td style="border-left:3px solid {Flame};background:#fdf6ee;border-radius:0 8px 8px 0;padding:12px 16px;font-family:{Font};font-size:14px;line-height:21px;color:{Ink};">{html}</td>
          </tr>
        </table>
        """;

    private static string Layout(string title, string preheader, string body) => $"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="color-scheme" content="light">
          <meta name="supported-color-schemes" content="light">
          <title>{WebUtility.HtmlEncode(title)}</title>
        </head>
        <body style="margin:0;padding:0;background:{Page};">
          <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:{Page};">{WebUtility.HtmlEncode(preheader)}</div>
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background:{Page};">
            <tr>
              <td align="center" style="padding:32px 16px;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:560px;background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid {Line};">
                  <tr>
                    <td style="padding:22px 32px 18px;border-bottom:3px solid {Flame};">
                      <table role="presentation" cellpadding="0" cellspacing="0" border="0">
                        <tr>
                          <td style="vertical-align:middle;padding-right:12px;">
                            <img src="cid:{EmailMessage.LogoContentId}" width="44" height="34" alt="PetroVision 360" style="display:block;border:0;">
                          </td>
                          <td style="vertical-align:middle;font-family:{Font};font-size:17px;font-weight:700;letter-spacing:1.5px;color:{Navy};">PETRO VISION 360</td>
                        </tr>
                      </table>
                    </td>
                  </tr>
                  <tr>
                    <td style="padding:32px 32px 28px;">
                      {body}
                    </td>
                  </tr>
                  <tr>
                    <td style="background:{Navy};padding:18px 32px;font-family:{Font};font-size:13px;line-height:20px;color:#c9dbe4;">
                      <strong style="color:#ffffff;">PetroVision 360</strong> &nbsp;AI safety monitoring for refineries<br>
                      This is an automated message. Replies to it are not read.
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </body>
        </html>
        """;
}
