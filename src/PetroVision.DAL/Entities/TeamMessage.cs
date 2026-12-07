namespace PetroVision.DAL.Entities;

public sealed class TeamMessage
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public int AuthorId { get; set; }
    public Guid ClientId { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public Department Department { get; set; } = null!;
    public User Author { get; set; } = null!;
}
