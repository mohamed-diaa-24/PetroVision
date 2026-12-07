using PetroVision.BLL.DTOs;

namespace PetroVision.BLL.Interfaces;

public interface IDepartmentService
{
    Task<List<DepartmentDto>> GetAllAsync();
    Task<DepartmentDto> GetByIdAsync(int id);
    Task<DepartmentDto> CreateAsync(string name);
    Task<DepartmentDto> RenameAsync(int id, string name);
    Task DeleteAsync(int id);
}
