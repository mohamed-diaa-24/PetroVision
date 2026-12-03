using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetroVision.DAL.Entities;

namespace PetroVision.DAL.Configurations;

public class AnnouncementReadConfiguration : IEntityTypeConfiguration<AnnouncementRead>
{
    public void Configure(EntityTypeBuilder<AnnouncementRead> b)
    {
        b.HasIndex(x => new { x.AnnouncementId, x.UserId }).IsUnique();

        b.HasOne(x => x.Announcement)
         .WithMany(x => x.Reads)
         .HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.User).WithMany()
         .HasForeignKey(x => x.UserId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
