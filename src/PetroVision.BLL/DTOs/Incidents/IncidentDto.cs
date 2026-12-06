using System.Text.Json.Serialization;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class IncidentDto
{
    public int Id { get; set; }
    public IncidentType Type { get; set; }
    public IncidentStatus Status { get; set; }
    public double Confidence { get; set; }
    public string? EvidenceUrl { get; set; }
    public string? Note { get; set; }
    public string? ReportNote { get; set; }
    public int? SourceAlertId { get; set; }
    public int CameraId { get; set; }
    public string CameraName { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int? HandlerId { get; set; }
    public string? Handler { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    // Populated on workflow responses and IncidentUpdated broadcasts.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChangedById { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AuditAction? Change { get; set; }
}
