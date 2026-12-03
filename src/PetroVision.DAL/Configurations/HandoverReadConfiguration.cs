using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetroVision.DAL.Entities;

namespace PetroVision.DAL.Configurations;

public class HandoverReadConfiguration : IEntityTypeConfiguration<HandoverRead>
{
    public void Configure(EntityTypeBuilder<HandoverRead> b)
    {
        b.HasIndex(x => new { x.HandoverNoteId, x.UserId }).IsUnique();

        b.HasOne(x => x.HandoverNote)
         .WithMany(x => x.Reads)
         .HasForeignKey(x => x.HandoverNoteId)
         .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(x => x.User).WithMany()
         .HasForeignKey(x => x.UserId)
         .OnDelete(DeleteBehavior.Restrict);
    }
}
