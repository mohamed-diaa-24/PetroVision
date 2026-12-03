namespace PetroVision.BLL.DTOs;

public class ConnectionTestResultDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public long? LatencyMs { get; set; }
}
