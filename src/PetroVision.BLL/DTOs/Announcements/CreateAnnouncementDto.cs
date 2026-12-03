using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class CreateAnnouncementDto
{
    [Required, StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;

    public bool IsPinned { get; set; }
}
