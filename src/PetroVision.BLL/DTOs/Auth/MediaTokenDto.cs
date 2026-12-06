namespace PetroVision.BLL.DTOs;

// For ?access_token= on pictures and video only (evidence, snapshots, live views). Renew before ExpiresAt.
public class MediaTokenDto
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
