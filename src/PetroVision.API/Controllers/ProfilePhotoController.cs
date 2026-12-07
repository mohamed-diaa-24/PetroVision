using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PetroVision.API.Extensions;
using PetroVision.API.Services;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.API.Controllers;

[Authorize]
[ApiController]
[Route("api/Auth/me/photo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfilePhotoController(
    PetroVisionDbContext db, IAuthService auth, IAuditLogger audit) : ControllerBase
{
    private int UserId => int.Parse(User.FindFirst("sub")!.Value);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var jpeg = await db.ProfilePhotos.Where(photo => photo.UserId == UserId)
            .Select(photo => photo.Jpeg).SingleOrDefaultAsync(cancellationToken);

        if (jpeg is null)
            return NotFound();

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(jpeg, "image/jpeg");
    }

    [HttpPut]
    [EnableRateLimiting(RateLimits.Auth)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ProfilePhotoImage.MaxUploadBytes + 16 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ProfilePhotoImage.MaxUploadBytes)]
    public async Task<UserDto> Upload(IFormFile photo, CancellationToken cancellationToken)
    {
        if (photo.Length is <= 0 or > ProfilePhotoImage.MaxUploadBytes)
            throw new BadRequestException("Choose a JPEG or PNG up to 4 MB.");

        await using var input = photo.OpenReadStream();
        var jpeg = ProfilePhotoImage.Normalize(input);
        return await Save(jpeg, cancellationToken);
    }

    [HttpDelete]
    [EnableRateLimiting(RateLimits.Auth)]
    public Task<UserDto> Remove(CancellationToken cancellationToken) => Save(null, cancellationToken);

    private async Task<UserDto> Save(byte[]? jpeg, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(user => user.Id == UserId, cancellationToken)
            ?? throw new NotFoundException("User not found.");
        var photo = await db.ProfilePhotos.FindAsync([user.Id], cancellationToken);

        if (jpeg is null && photo is null)
            return await auth.GetProfileAsync(user.Id);

        if (jpeg is null)
            db.ProfilePhotos.Remove(photo!);
        else if (photo is null)
            db.ProfilePhotos.Add(new ProfilePhoto { UserId = user.Id, Jpeg = jpeg });
        else
            photo.Jpeg = jpeg;

        user.ProfilePhotoVersion = jpeg is null ? null : Guid.NewGuid();
        audit.Add(AuditAction.ProfileUpdated, nameof(User), user.Id, user.FullName,
            details: jpeg is null ? "Profile photo removed" : "Profile photo updated");

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Your photo changed in another session. Try again.");
        }
        catch (DbUpdateException) when (jpeg is not null && photo is null)
        {
            if (await db.ProfilePhotos.AnyAsync(row => row.UserId == user.Id, cancellationToken))
                throw new ConflictException("Your photo changed in another session. Try again.");
            throw;
        }

        return await auth.GetProfileAsync(user.Id);
    }
}
