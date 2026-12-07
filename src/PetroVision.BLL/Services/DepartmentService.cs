using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public sealed class DepartmentService(PetroVisionDbContext db, IAuditLogger audit) : IDepartmentService
{
    private IQueryable<DepartmentDto> Details => db.Departments.AsNoTracking().Select(department => new DepartmentDto
    {
        Id = department.Id,
        Name = department.Name,
        ActiveManagers = db.Users.Count(user => user.DepartmentId == department.Id &&
            user.Role == UserRole.Manager && user.Status == UserStatus.Active),
        ActiveAgents = db.Users.Count(user => user.DepartmentId == department.Id &&
            user.Role == UserRole.Agent && user.Status == UserStatus.Active),
        Cameras = db.Cameras.Count(camera => camera.DepartmentId == department.Id && !camera.IsDeleted),
        CanDelete = !db.Users.Any(user => user.DepartmentId == department.Id) &&
            !db.Cameras.Any(camera => camera.DepartmentId == department.Id) &&
            !db.CameraRequests.Any(request => request.DepartmentId == department.Id) &&
            !db.AuditLogs.Any(log => log.DepartmentId == department.Id) &&
            !db.Announcements.Any(note => note.DepartmentId == department.Id) &&
            !db.HandoverNotes.Any(note => note.DepartmentId == department.Id) &&
            !db.TeamMessages.Any(message => message.DepartmentId == department.Id)
    });

    public Task<List<DepartmentDto>> GetAllAsync() => Details.OrderBy(department => department.Name).ToListAsync();

    public async Task<DepartmentDto> GetByIdAsync(int id)
        => await Details.SingleOrDefaultAsync(department => department.Id == id)
           ?? throw new NotFoundException("Department not found.");

    public async Task<DepartmentDto> CreateAsync(string name)
    {
        name = ValidateName(name);
        await CheckNameAsync(name);
        var department = new Department { Name = name };
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Departments.Add(department);
            await db.SaveChangesAsync();
            audit.Add(AuditAction.DepartmentCreated, nameof(Department), department.Id, name);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await CheckNameAsync(name);
            throw;
        }
        return await GetByIdAsync(department.Id);
    }

    public async Task<DepartmentDto> RenameAsync(int id, string name)
    {
        name = ValidateName(name);
        var department = await LoadAsync(id);
        if (department.Name == name) return await GetByIdAsync(id);

        await CheckNameAsync(name, id);
        var original = department.Name;
        department.Name = name;
        audit.Add(AuditAction.DepartmentRenamed, nameof(Department), id, name, $"Previous name: {original}");
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            await CheckNameAsync(name, id);
            if (!await db.Departments.AnyAsync(row => row.Id == id))
                throw new NotFoundException("Department not found.");
            throw;
        }
        return await GetByIdAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        var details = await GetByIdAsync(id);
        if (!details.CanDelete)
            throw new ConflictException("This department still has linked staff, cameras or records.");

        var department = await LoadAsync(id);
        db.Departments.Remove(department);
        audit.Add(AuditAction.DepartmentDeleted, nameof(Department), id, details.Name);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new NotFoundException("Department not found.");
        }
        catch (DbUpdateException)
        {
            if (!(await GetByIdAsync(id)).CanDelete)
                throw new ConflictException("This department still has linked staff, cameras or records.");
            throw;
        }
    }

    private async Task<Department> LoadAsync(int id)
        => await db.Departments.FindAsync(id) ?? throw new NotFoundException("Department not found.");

    private async Task CheckNameAsync(string name, int? excluding = null)
    {
        var normalized = name.ToUpperInvariant();
        if (await db.Departments.AnyAsync(department =>
            department.Name.ToUpper() == normalized && (excluding == null || department.Id != excluding.Value)))
            throw new ConflictException("A department with this name already exists.");
    }

    private static string ValidateName(string name)
    {
        name = name.Trim();
        if (name.Length is < 2 or > 100)
            throw new BadRequestException("Enter a department name between 2 and 100 characters.");
        return name;
    }
}
