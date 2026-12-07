using PetroVision.BLL.DTOs;

namespace PetroVision.BLL.Interfaces;

public interface IManagerService
{
    Task<List<ManagerDto>> GetAllAsync();
    Task<ManagerDto> GetByIdAsync(int id);
    Task<ManagerDto> CreateAsync(SaveManagerDto dto);
    Task<ManagerDto> UpdateAsync(int id, SaveManagerDto dto);
    Task<ManagerDto> SetActiveAsync(int id, bool active);
}
