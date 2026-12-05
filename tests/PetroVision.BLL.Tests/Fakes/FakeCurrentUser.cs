using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Fakes;

public sealed class FakeCurrentUser : ICurrentUser
{
    public int UserId { get; init; }
    public string Role { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
    public IReadOnlyCollection<PermissionType> Permissions { get; init; } = [];

    public bool HasPermission(PermissionType permission) => Permissions.Contains(permission);

    public static FakeCurrentUser Anonymous { get; } = new();

    public static FakeCurrentUser For(User user, params PermissionType[] permissions)
        => new() { UserId = user.Id, Role = user.Role.ToString(), DepartmentId = user.DepartmentId, Permissions = permissions };
}
