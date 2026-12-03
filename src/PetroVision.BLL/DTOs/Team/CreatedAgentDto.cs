namespace PetroVision.BLL.DTOs;

public class CreatedAgentDto
{
    public AgentDto Agent { get; set; } = null!;

    // Shown once. The agent must change it at first login.
    public string TemporaryPassword { get; set; } = string.Empty;
}
