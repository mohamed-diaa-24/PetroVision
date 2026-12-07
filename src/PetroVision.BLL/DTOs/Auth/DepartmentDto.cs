namespace PetroVision.BLL.DTOs;

public class DepartmentDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ActiveManagers { get; set; }
    public int ActiveAgents { get; set; }
    public int Cameras { get; set; }
    public bool CanDelete { get; set; }
}
