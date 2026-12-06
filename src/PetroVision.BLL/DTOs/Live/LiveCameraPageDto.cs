namespace PetroVision.BLL.DTOs;

public class LiveCameraPageDto
{
    public List<LiveCameraDto> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalItems { get; set; }       // for the current filter and search
    public int TotalPages { get; set; }
    public LiveCameraCountsDto Counts { get; set; } = new();
}

// How many cameras each filter would show (with the current search): the numbers on the filter tabs.
public class LiveCameraCountsDto
{
    public int All { get; set; }
    public int Warning { get; set; }
    public int Incident { get; set; }
    public int Offline { get; set; }
}

public class CameraOverviewDto
{
    public LiveCameraDto Camera { get; set; } = new();
    public List<EventDto> LatestEvents { get; set; } = new();   // this camera's last alerts and incidents
}
