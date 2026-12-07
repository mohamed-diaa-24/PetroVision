namespace PetroVision.BLL.DTOs;

public class CameraEventsDto
{
    public int CameraId { get; set; }
    public string Camera { get; set; } = string.Empty;
    public int Events { get; set; }
    public int Alerts { get; set; }
    public int Incidents { get; set; }
}
