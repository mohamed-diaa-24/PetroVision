namespace PetroVision.API.Services;

// SMTP settings (section "Email"). Defaults are for Gmail; only Username and Password must be set.
// With no Username/Password the API keeps writing e-mails to the log (development, tests).
public class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = "smtp.gmail.com";

    // 587 = STARTTLS (EnableSsl upgrades the connection before logging in).
    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string Username { get; set; } = string.Empty;

    // For Gmail: a 16-character App Password (Google account > Security > App passwords), not the account password.
    public string Password { get; set; } = string.Empty;

    // Defaults to Username.
    public string? FromAddress { get; set; }

    public string FromName { get; set; } = "PetroVision 360";

    public int TimeoutSeconds { get; set; } = 15;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
