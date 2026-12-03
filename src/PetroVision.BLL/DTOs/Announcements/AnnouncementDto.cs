namespace PetroVision.BLL.DTOs;

public class AnnouncementDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsPinned { get; set; }
    public int AuthorId { get; set; }
    public string Author { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int SeenCount { get; set; }
    public int TeamSize { get; set; }              // "5 of 8 seen"
    public bool SeenByMe { get; set; }
}
