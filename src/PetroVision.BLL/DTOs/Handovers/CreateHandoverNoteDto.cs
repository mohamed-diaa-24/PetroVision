using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class CreateHandoverNoteDto
{
    [Required, StringLength(150, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Details { get; set; } = string.Empty;
}
