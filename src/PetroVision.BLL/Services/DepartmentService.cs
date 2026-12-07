using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Exceptions;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Context;

namespace PetroVision.BLL.Services;

public class DepartmentService : IDepartmentService
{
    private readonly PetroVisionDbContext _db;

    public DepartmentService(PetroVisionDbContext db) => _db = db;

    public Task<List<DepartmentDto>> GetAllAsync()
        => _db.Departments
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto { Id = d.Id, Name = d.Name })
            .ToListAsync();

    public async Task<DepartmentDto> CreateAsync(string name)
    {
        name = name.Trim();
        if (name.Length is < 2 or > 100)
            throw new BadRequestException("Enter a department name between 2 and 100 characters.");

        var normalized = name.ToUpperInvariant();
        var exists = () => _db.Departments.AnyAsync(d => d.Name.ToUpper() == normalized);
        if (await exists())
            throw new ConflictException("A department with this name already exists.");

        var department = new Department { Name = name };
        _db.Departments.Add(department);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (await exists())
                throw new ConflictException("A department with this name already exists.");
            throw;
        }

        return new DepartmentDto { Id = department.Id, Name = department.Name };
    }
}
