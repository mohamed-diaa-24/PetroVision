namespace PetroVision.BLL.DTOs;

public class EventDto
{
    public int Id { get; set; }
    public string Kind { get; set; } = string.Empty;   // "Alert" or "Incident"
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;   // "Cam 2 · Zone A"
    public string Level { get; set; } = string.Empty;  // LOW / MEDIUM / HIGH / INCIDENT
    // Alert: New / Acknowledged / Dismissed. Incident: Active / Acknowledged / Closed.
    public string Status { get; set; } = string.Empty;
    public int CameraId { get; set; }
    public DateTime Time { get; set; }
}
