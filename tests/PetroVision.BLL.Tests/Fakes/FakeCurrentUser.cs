using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Entities;

namespace PetroVision.BLL.Tests.Fakes;

public sealed class FakeCurrentUser : ICurrentUser
{
    public int UserId { get; init; }
    public string Role { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }

    public static FakeCurrentUser Anonymous { get; } = new();

    public static FakeCurrentUser For(User user)
        => new() { UserId = user.Id, Role = user.Role.ToString(), DepartmentId = user.DepartmentId };
}
