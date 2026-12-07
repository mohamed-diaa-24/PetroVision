using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public sealed class ManagerService(PetroVisionDbContext db, IAuditLogger audit, IOpenSessionRevoker sessions, TimeProvider time)
    : IManagerService
{
    private IQueryable<User> Managers => db.Users.Where(user =>
        user.Role == UserRole.Manager && (user.Status == UserStatus.Active || user.Status == UserStatus.Expired));

    public async Task<List<ManagerDto>> GetAllAsync()
    {
        var managers = await Managers.AsNoTracking().Include(user => user.Department)
            .OrderBy(user => user.Status).ThenBy(user => user.FullName).ThenBy(user => user.Id).ToListAsync();
        return managers.Select(ToDto).ToList();
    }

    public async Task<ManagerDto> GetByIdAsync(int id)
        => ToDto(await Managers.AsNoTracking().Include(user => user.Department).SingleOrDefaultAsync(user => user.Id == id)
            ?? throw new NotFoundException("Manager not found."));

    public async Task<ManagerDto> CreateAsync(SaveManagerDto dto)
    {
        var department = await FindDepartmentAsync(dto.DepartmentId);
        var (name, code, email) = Normalize(dto);
        await CheckIdentityAsync(code, email);
        var manager = new User
        {
            FullName = name,
            EmployeeCode = code,
            Email = email,
            Role = UserRole.Manager,
            Status = UserStatus.Active,
            DepartmentId = department.Id,
            // Only the email-based reset flow can set the initial password.
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(24))),
            MustChangePassword = true,
            CreatedAt = time.GetUtcNow().UtcDateTime
        };

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.Users.Add(manager);
            await db.SaveChangesAsync();
            audit.Add(AuditAction.ManagerCreated, nameof(User), manager.Id, ManagerLabel(manager), $"Assigned to {department.Name}");
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await CheckIdentityAsync(code, email);
            await FindDepartmentAsync(dto.DepartmentId);
            throw;
        }

        return await GetByIdAsync(manager.Id);
    }

    public async Task<ManagerDto> UpdateAsync(int id, SaveManagerDto dto)
    {
        var manager = await LoadAsync(id);
        var department = await FindDepartmentAsync(dto.DepartmentId);
        var (name, code, email) = Normalize(dto);
        if (manager.FullName == name && manager.EmployeeCode == code && manager.Email == email &&
            manager.DepartmentId == department.Id) return ToDto(manager);

        await CheckIdentityAsync(code, email, id);
        var detail = manager.DepartmentId != department.Id
            ? $"Department changed from {manager.Department?.Name ?? "unassigned"} to {department.Name}"
            : $"Details updated in {department.Name}";
        if (manager.Email != email) ClearReset(manager);

        manager.FullName = name;
        manager.EmployeeCode = code;
        manager.Email = email;
        manager.DepartmentId = department.Id;
        RotateSession(manager);
        audit.Add(AuditAction.ManagerUpdated, nameof(User), manager.Id, ManagerLabel(manager), detail);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This manager changed while you were editing. Reload and try again.");
        }
        catch (DbUpdateException)
        {
            await CheckIdentityAsync(code, email, id);
            await FindDepartmentAsync(dto.DepartmentId);
            throw;
        }

        sessions.Revoke(manager.Id);
        return await GetByIdAsync(manager.Id);
    }

    public async Task<ManagerDto> SetActiveAsync(int id, bool active)
    {
        var manager = await LoadAsync(id);
        var status = active ? UserStatus.Active : UserStatus.Expired;
        if (manager.Status == status) return ToDto(manager);
        if (active && manager.Department is null)
            throw new BadRequestException("Assign this manager to a department before restoring access.");

        manager.Status = status;
        ClearReset(manager);
        RotateSession(manager);
        audit.Add(active ? AuditAction.ManagerReactivated : AuditAction.ManagerDeactivated,
            nameof(User), manager.Id, ManagerLabel(manager), manager.Department?.Name);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This manager changed while you were editing. Reload and try again.");
        }

        sessions.Revoke(manager.Id);
        return ToDto(manager);
    }

    private async Task<User> LoadAsync(int id)
        => await Managers.Include(user => user.Department).SingleOrDefaultAsync(user => user.Id == id)
           ?? throw new NotFoundException("Manager not found.");

    private async Task<Department> FindDepartmentAsync(int id)
        => await db.Departments.AsNoTracking().SingleOrDefaultAsync(department => department.Id == id)
           ?? throw new BadRequestException("Select a department that exists.");

    private async Task CheckIdentityAsync(string code, string email, int? excluding = null)
    {
        var normalizedCode = code.ToUpperInvariant();
        var others = db.Users.Where(user => excluding == null || user.Id != excluding.Value);
        if (await others.AnyAsync(user => user.EmployeeCode.ToUpper() == normalizedCode))
            throw new ConflictException("This employee ID is already registered.");
        if (await others.AnyAsync(user => user.Email == email))
            throw new ConflictException("This email is already registered.");
    }

    private static (string Name, string Code, string Email) Normalize(SaveManagerDto dto)
    {
        var name = dto.FullName.Trim();
        if (name.Length < 3) throw new BadRequestException("Enter a name with at least three characters.");
        return (name, dto.EmployeeCode.Trim(), dto.Email.Trim().ToLowerInvariant());
    }

    private static void ClearReset(User user)
    {
        user.PasswordResetCodeHash = null;
        user.PasswordResetExpiresAt = null;
        user.PasswordResetAttempts = 0;
    }

    private static void RotateSession(User user)
    {
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.LastActiveAt = null;
    }

    private static string ManagerLabel(User user) => $"{user.FullName} ({user.EmployeeCode})";

    private static ManagerDto ToDto(User user) => new(user.Id, user.FullName, user.EmployeeCode, user.Email,
        user.DepartmentId, user.Department?.Name, user.Status.ToString(), user.LastActiveAt, user.MustChangePassword);
}
