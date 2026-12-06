using PetroVision.BLL.DTOs;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Interfaces;

// Manager: the agents of their own department.
public interface IAgentService
{
    Task<List<AgentDto>> GetAllAsync(UserStatus? status);
    Task<AgentDetailDto> GetByIdAsync(int id);
    Task<CreatedAgentDto> CreateAsync(CreateAgentDto dto);
    Task<AgentDto> SetPermissionsAsync(int id, List<PermissionType> permissions);
    Task<List<AgentDto>> SetTeamPermissionsAsync(UpdateTeamPermissionsDto dto);
    Task<AgentDto> EndServiceAsync(int id);
    Task<AgentDto> ReactivateAsync(int id);
}
