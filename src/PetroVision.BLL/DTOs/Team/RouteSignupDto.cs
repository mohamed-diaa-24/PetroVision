using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class RouteSignupDto
{
    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }
}
