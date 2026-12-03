namespace PetroVision.BLL.DTOs;

public class EventDto
{
    public int Id { get; set; }
    public string Kind { get; set; } = string.Empty;   // "Alert" or "Incident"
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;  // LOW / MEDIUM / INCIDENT
    public DateTime Time { get; set; }
}
