using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Infrastructure;

// Small builders that insert the rows a test needs, nothing more.
public static class TestData
{
    public const string Password = "Passw0rd!";

    private static int _counter;
    private static int Next() => Interlocked.Increment(ref _counter);

    // One hash for every test user: BCrypt is slow on purpose.
    private static readonly Lazy<string> PasswordHash = new(() => BCrypt.Net.BCrypt.HashPassword(Password));

    public static async Task<Department> AddDepartmentAsync(PetroVisionDbContext db)
    {
        var department = new Department { Name = $"Unit {Next()}" };
        db.Departments.Add(department);
        await db.SaveChangesAsync();
        return department;
    }

    public static CameraModelConfig Model(DetectionType type, double threshold = 0.7, int cooldownMinutes = 2,
        bool enabled = true)
        => new() { Type = type, ConfidenceThreshold = threshold, CooldownMinutes = cooldownMinutes, IsEnabled = enabled };

    public static async Task<Camera> AddCameraAsync(PetroVisionDbContext db, Department department,
        params CameraModelConfig[] models)
    {
        var camera = new Camera
        {
            Name = $"Cam {Next()}",
            Location = "Zone A",
            StreamUrl = "rtsp://test/stream",
            DepartmentId = department.Id,
            Health = CameraHealth.Offline,
            ModelConfigs = models.ToList()
        };
        db.Cameras.Add(camera);
        await db.SaveChangesAsync();
        return camera;
    }

    public static async Task<User> AddUserAsync(PetroVisionDbContext db, UserRole role, Department? department,
        UserStatus status = UserStatus.Active)
    {
        var n = Next();
        var user = new User
        {
            FullName = $"User {n}",
            EmployeeCode = $"E{n:D5}",
            Email = $"user{n}@petrovision.test",
            PasswordHash = PasswordHash.Value,
            Role = role,
            Status = status,
            DepartmentId = department?.Id
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<Alert> AddAlertAsync(PetroVisionDbContext db, Camera camera, DetectionType type,
        DateTime createdAt, AlertStatus status = AlertStatus.New)
    {
        var alert = new Alert
        {
            CameraId = camera.Id,
            Type = type,
            Level = type == DetectionType.Smoke ? AlertLevel.High : AlertLevel.Medium,
            Status = status,
            Reason = type == DetectionType.Smoke ? "Smoke detected" : "Missing PPE",
            Confidence = 0.9,
            CreatedAt = createdAt
        };
        db.Alerts.Add(alert);
        await db.SaveChangesAsync();
        return alert;
    }
}
