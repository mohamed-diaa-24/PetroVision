using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class ActivityQuery
{
    public AuditAction? Action { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? UserId { get; set; }          // team view only
    public int? DepartmentId { get; set; }    // owner only
    public int Take { get; set; } = 100;
    public int Page { get; set; } = 1;
}
