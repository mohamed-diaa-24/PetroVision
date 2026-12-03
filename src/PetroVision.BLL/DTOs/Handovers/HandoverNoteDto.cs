namespace PetroVision.BLL.DTOs;

public class HandoverNoteDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public int AuthorId { get; set; }
    public string Author { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool ReadByMe { get; set; }
    public List<string> ReadBy { get; set; } = new();
}
