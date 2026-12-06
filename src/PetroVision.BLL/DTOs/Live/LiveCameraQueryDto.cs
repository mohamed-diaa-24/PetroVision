using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public enum LiveCameraFilter
{
    All,
    Warning,     // has alerts nobody has handled yet
    Incident,    // has an incident that is not closed
    Offline
}

// GET /api/Cameras/live?page=1&pageSize=9&filter=Warning&search=gate
public class LiveCameraQueryDto
{
    public const int MaxPageSize = 48;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = 9;

    [EnumDataType(typeof(LiveCameraFilter))]
    public LiveCameraFilter Filter { get; set; } = LiveCameraFilter.All;

    [StringLength(100)]
    public string? Search { get; set; }
}
