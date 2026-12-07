using System.ComponentModel.DataAnnotations;

namespace PetroVision.DAL.Entities;

public sealed class ProfilePhoto
{
    [Key]
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public byte[] Jpeg { get; set; } = [];
}
