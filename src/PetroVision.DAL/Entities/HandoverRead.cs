namespace PetroVision.DAL.Entities;

// One row per user who opened it.
public class HandoverRead
{
    public int Id { get; set; }
    public int HandoverNoteId { get; set; }
    public int UserId { get; set; }
    public DateTime ReadAt { get; set; } = DateTime.UtcNow;

    public HandoverNote HandoverNote { get; set; } = null!;
    public User User { get; set; } = null!;
}
