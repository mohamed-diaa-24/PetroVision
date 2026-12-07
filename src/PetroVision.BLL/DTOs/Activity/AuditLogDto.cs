using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public sealed record ActivityActorDto(int Id, string Name);

public class AuditLogDto
{
    public int Id { get; set; }
    public DateTime Time { get; set; }
    public int? UserId { get; set; }
    public string User { get; set; } = string.Empty;
    public AuditAction Action { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public int? EntityId { get; set; }
    public string Item { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? Department { get; set; }
}
