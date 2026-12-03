using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

// Runs on every authenticated request: decides whether a valid JWT still belongs to a live session.
public sealed class SessionValidatorTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();

    public void Dispose() => _database.Dispose();

    private async Task<User> UserAsync(UserStatus status = UserStatus.Active)
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        return await TestData.AddUserAsync(db, UserRole.Agent, department, status);
    }

    private async Task<bool> ValidateAsync(int userId, string? stamp)
    {
        await using var db = _database.CreateContext();
        return await new SessionValidator(db, _time).ValidateAsync(userId, stamp);
    }

    private async Task<DateTime?> LastActiveAsync(int userId)
    {
        await using var db = _database.CreateContext();
        return (await db.Users.SingleAsync(u => u.Id == userId)).LastActiveAt;
    }

    [Fact]
    public async Task Active_user_with_the_current_stamp_is_valid()
    {
        var user = await UserAsync();

        Assert.True(await ValidateAsync(user.Id, user.SecurityStamp));
    }

    [Fact]
    public async Task Old_stamp_is_rejected()
    {
        var user = await UserAsync();

        Assert.False(await ValidateAsync(user.Id, "an-old-stamp"));
        Assert.False(await ValidateAsync(user.Id, null));
    }

    [Theory]
    [InlineData(UserStatus.Expired)]
    [InlineData(UserStatus.Pending)]
    [InlineData(UserStatus.Rejected)]
    public async Task Inactive_user_is_rejected(UserStatus status)
    {
        var user = await UserAsync(status);

        Assert.False(await ValidateAsync(user.Id, user.SecurityStamp));
    }

    [Fact]
    public async Task Last_activity_is_written_at_most_once_a_minute()
    {
        var user = await UserAsync();
        var start = _time.UtcNow();

        await ValidateAsync(user.Id, user.SecurityStamp);
        _time.Advance(TimeSpan.FromSeconds(30));
        await ValidateAsync(user.Id, user.SecurityStamp);
        Assert.Equal(start, await LastActiveAsync(user.Id));

        _time.Advance(TimeSpan.FromSeconds(31));
        await ValidateAsync(user.Id, user.SecurityStamp);
        Assert.Equal(_time.UtcNow(), await LastActiveAsync(user.Id));
    }
}
