using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using PetroVision.DAL.Entities;

namespace PetroVision.DAL.Context;

public class PetroVisionDbContext : DbContext
{
    public PetroVisionDbContext(DbContextOptions<PetroVisionDbContext> options) : base(options) { }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ProfilePhoto> ProfilePhotos => Set<ProfilePhoto>();
    public DbSet<AgentPermission> AgentPermissions => Set<AgentPermission>();
    public DbSet<Camera> Cameras => Set<Camera>();
    public DbSet<CameraModelConfig> CameraModelConfigs => Set<CameraModelConfig>();
    public DbSet<CameraRequest> CameraRequests => Set<CameraRequest>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementRead> AnnouncementReads => Set<AnnouncementRead>();
    public DbSet<HandoverNote> HandoverNotes => Set<HandoverNote>();
    public DbSet<HandoverRead> HandoverReads => Set<HandoverRead>();
    public DbSet<TeamMessage> TeamMessages => Set<TeamMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PetroVisionDbContext).Assembly);
        modelBuilder.Entity<ProfilePhoto>().HasOne(photo => photo.User)
            .WithOne().HasForeignKey<ProfilePhoto>(photo => photo.UserId);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQL Server returns DateTime with Kind=Unspecified; mark everything as UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    private class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter()
            : base(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
    }
}
