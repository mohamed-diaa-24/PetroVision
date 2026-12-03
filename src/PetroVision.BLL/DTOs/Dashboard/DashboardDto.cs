using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// Manager + Agent: one department
public class DashboardDto
{
    public string DepartmentName { get; set; } = string.Empty;
    public bool NeedsSetup { get; set; }               // no cameras yet (shown to Manager only by the frontend)
    public int ActiveAlerts { get; set; }
    public int OpenIncidents { get; set; }
    public int CamerasOnline { get; set; }
    public int CamerasTotal { get; set; }
    public int ModelsRunning { get; set; }
    public List<DetectionType> ModelTypes { get; set; } = new();
    public List<EventDto> LatestEvents { get; set; } = new();
    public List<CameraDto> Cameras { get; set; } = new();
}
