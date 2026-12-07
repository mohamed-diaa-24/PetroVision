using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using SkiaSharp;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class AccountSettingsTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    private const string Me = "/api/Auth/me";
    private const string Photo = Me + "/photo";

    [Fact]
    public async Task Photo_upload_normalizes_image_and_only_exposes_it_to_the_account_owner()
    {
        using var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        using var other = factory.CreateClient();
        other.WithToken(await other.LoginAsync(DemoUsers.Agent));
        using var anonymous = factory.CreateClient();

        using var bitmap = new SKBitmap(700, 500);
        bitmap.Erase(SKColors.Teal);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var validPhoto = Upload(png.ToArray());

        var saved = await manager.PutAsync(Photo, validPhoto);
        saved.EnsureSuccessStatusCode();
        var version = (await saved.ReadAsync<UserDto>()).ProfilePhotoVersion;
        Assert.NotNull(version);
        Assert.Equal(version, (await (await manager.GetAsync(Me)).ReadAsync<UserDto>()).ProfilePhotoVersion);

        using var image = await manager.GetAsync(Photo);
        image.EnsureSuccessStatusCode();
        Assert.True(image.Headers.CacheControl?.NoStore == true);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType?.MediaType);
        using var result = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        Assert.Equal(384, result.Width);
        Assert.Equal(384, result.Height);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(Photo)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Photo)).StatusCode);

        using var invalidPhoto = Upload("<svg/>"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsync(Photo, invalidPhoto)).StatusCode);
        Assert.Equal(version, (await (await manager.GetAsync(Me)).ReadAsync<UserDto>()).ProfilePhotoVersion);

        var removed = await manager.DeleteAsync(Photo);
        removed.EnsureSuccessStatusCode();
        Assert.Null((await removed.ReadAsync<UserDto>()).ProfilePhotoVersion);
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(Photo)).StatusCode);
    }

    [Fact]
    public async Task Profile_email_changes_require_password_and_password_change_replaces_the_token()
    {
        using var client = factory.CreateClient();
        var token = await client.LoginAsync(DemoUsers.Owner);
        client.WithToken(token);

        var request = new { fullName = "  Facility   Owner ", email = "settings-owner@example.com", currentPassword = DemoUsers.Owner.Password };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(Me, request with { currentPassword = "" })).StatusCode);
        var profile = await client.PutAsJsonAsync(Me, request);
        profile.EnsureSuccessStatusCode();
        var saved = await profile.ReadAsync<UserDto>();
        Assert.Equal("Facility Owner", saved.FullName);
        Assert.Equal(request.email, saved.Email);

        const string route = "/api/Auth/change-password";
        var password = new { currentPassword = DemoUsers.Owner.Password, newPassword = "UpdatedPass82!" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(route, password with { newPassword = "weakpassword" })).StatusCode);
        var changed = await client.PostAsJsonAsync(route, password);
        changed.EnsureSuccessStatusCode();
        var login = await changed.ReadAsync<LoginResponseDto>();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.WithToken(login.Token).GetAsync(Me)).StatusCode);
    }

    private static MultipartFormDataContent Upload(byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "photo", "photo.png");
        return form;
    }
}
