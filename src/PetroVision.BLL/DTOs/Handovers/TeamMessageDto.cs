using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public sealed record TeamMessageDto(int Id, int AuthorId, string Author, string Message, DateTime CreatedAt);

public sealed class SendTeamMessageDto
{
    public Guid ClientId { get; set; }

    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;
}
