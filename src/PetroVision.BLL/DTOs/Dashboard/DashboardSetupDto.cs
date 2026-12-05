namespace PetroVision.BLL.DTOs;

public class DashboardSetupDto
{
    public int CamerasAdded { get; set; }
    public int CamerasWithModels { get; set; }          // cameras with at least one enabled model
    public bool IsComplete => CamerasWithModels > 0;
}
