namespace PetroVision.BLL.DTOs;

public class AnalyticsDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int Days { get; set; }

    public int Warnings { get; set; }
    public int PreviousWarnings { get; set; }
    public double? WarningsChangePercent { get; set; }   // vs the previous period of the same length
    public int Incidents { get; set; }
    public int OpenIncidents { get; set; }
    public int FalseAlarms { get; set; }
    public double FalseAlarmRate { get; set; }            // % of warnings dismissed
    public double? AvgAcknowledgeSeconds { get; set; }    // alerts and incidents, creation -> first handling
    public int ResponseSampleCount { get; set; }

    public List<DailyEventsDto> EventsPerDay { get; set; } = new();
    public List<CategoryShareDto> Categories { get; set; } = new();
    public List<CameraEventsDto> TopCameras { get; set; } = new();
}
