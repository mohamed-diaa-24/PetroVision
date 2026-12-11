using Microsoft.Extensions.Options;
using PetroVision.API.Services;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Settings;

namespace PetroVision.API.Extensions;

public static class EmailExtensions
{
    // Real SMTP when Email:Username and Email:Password are set (docker compose reads them from .env);
    // otherwise e-mails go to the log, so development and the tests need no mail account.
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.AddOptions<SignupEmailSettings>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .Validate(settings => settings.HasValidSignInUrl, "Email:SignInUrl must be an absolute HTTP or HTTPS URL without credentials.")
            .ValidateOnStart();

        services.AddSingleton<IEmailSender>(sp =>
            sp.GetRequiredService<IOptions<EmailOptions>>().Value.IsConfigured
                ? ActivatorUtilities.CreateInstance<SmtpEmailSender>(sp)
                : ActivatorUtilities.CreateInstance<LoggingEmailSender>(sp));

        return services;
    }
}
