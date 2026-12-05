namespace PetroVision.BLL.DTOs;

public class DashboardAttentionDto
{
    public int PendingSignups { get; set; }             // agents of the department waiting for approval
    public int PendingCameraRequests { get; set; }
    public List<string> CameraRequesters { get; set; } = new();   // newest first, at most 3 names
}
