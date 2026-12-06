namespace PetroVision.BLL.DTOs;

// The agent profile screen: the list row plus what only the profile shows.
public class AgentDetailDto : AgentDto
{
    public string? Department { get; set; }
    public int HandledIncidents { get; set; }   // incidents this agent was the handler of
}
