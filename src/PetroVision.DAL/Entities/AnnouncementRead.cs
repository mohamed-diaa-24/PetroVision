namespace PetroVision.DAL.Entities;

// One row per user who opened it.
public class AnnouncementRead
{
    public int Id { get; set; }
    public int AnnouncementId { get; set; }
    public int UserId { get; set; }
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;

    public Announcement Announcement { get; set; } = null!;
    public User User { get; set; } = null!;
}
