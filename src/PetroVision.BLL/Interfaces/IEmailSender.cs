using PetroVision.BLL.Email;

namespace PetroVision.BLL.Interfaces;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
