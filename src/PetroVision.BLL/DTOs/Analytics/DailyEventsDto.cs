namespace PetroVision.BLL.DTOs;

public class DailyEventsDto
{
    public DateOnly Date { get; set; }
    public int Alerts { get; set; }
    public int Incidents { get; set; }
}
