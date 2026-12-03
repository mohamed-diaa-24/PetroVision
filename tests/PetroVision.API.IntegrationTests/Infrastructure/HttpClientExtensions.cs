using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PetroVision.API.IntegrationTests.Infrastructure;

public static class HttpClientExtensions
{
    // Same JSON shape as the API: camelCase, enums as strings.
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<string> LoginAsync(this HttpClient client, (string Email, string Password) user)
    {
        var response = await client.PostAsJsonAsync("/api/Auth/login", new { identifier = user.Email, password = user.Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        return body!.Token;
    }

    public static HttpClient WithToken(this HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static HttpClient WithApiKey(this HttpClient client, string apiKey = PetroVisionApiFactory.ApiKey)
    {
        client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        return client;
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<T>(Json))!;

    // Camera ids come from the database, so tests look them up by name.
    public static async Task<int> GetCameraIdAsync(this HttpClient signedInClient, string name)
    {
        var cameras = await signedInClient.GetFromJsonAsync<List<CameraItem>>("/api/Cameras", Json);
        return cameras!.Single(c => c.Name == name).Id;
    }

    public sealed record LoginResponse(string Token, DateTime ExpiresAt);

    public sealed record CameraItem(int Id, string Name);
}
