namespace PetroVision.BLL.DTOs;

public class OwnerDashboardDto
{
    public int Departments { get; set; }
    public int ManagersPending { get; set; }
    public int MajorIncidents { get; set; }
    public int IncidentsRequiringAttention { get; set; }
    public int DevicesOnline { get; set; }
    public int DevicesTotal { get; set; }
    public int PendingRequests { get; set; }
    public List<ManagerRequestDto> ManagerRequests { get; set; } = new();
    public List<OwnerIncidentDto> RecentIncidents { get; set; } = new();
}
