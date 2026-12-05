using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// Manager + Agent: one department
public class DashboardDto
{
    public string DepartmentName { get; set; } = string.Empty;

    // Setup is done once at least one camera runs at least one enabled model (until then nothing is monitored).
    public DashboardSetupDto Setup { get; set; } = new();
    public bool NeedsSetup { get; set; }                // = !Setup.IsComplete (manager: checklist, agent: waiting screen)

    public int ActiveAlerts { get; set; }               // status New
    public AlertLevelCountsDto ActiveAlertsByLevel { get; set; } = new();

    public int OpenIncidents { get; set; }              // Active + Acknowledged (not closed)
    public EventDto? ActiveIncident { get; set; }       // newest incident nobody has acknowledged yet (red banner)

    public int CamerasOnline { get; set; }
    public int CamerasTotal { get; set; }

    // Detection models (PPE, Fall, Fire, Smoke) enabled on at least one online camera: "3 · PPE · Fall · Fire".
    public int ModelsRunning { get; set; }
    public List<DetectionType> ModelTypes { get; set; } = new();

    public List<EventDto> LatestEvents { get; set; } = new();
    public List<DashboardCameraDto> Cameras { get; set; } = new();

    // Managers only (null for agents): requests waiting for them.
    public DashboardAttentionDto? Attention { get; set; }
}
