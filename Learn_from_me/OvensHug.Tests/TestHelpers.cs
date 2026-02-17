using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OvensHug.Tests;

public static class TestHelpers
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static async Task<string> GetAuthTokenAsync(HttpClient client, string email, string password)
    {
        var loginResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            Email = email,
            Password = password
        });

        loginResponse.EnsureSuccessStatusCode();

        var content = await loginResponse.Content.ReadAsStringAsync();
        var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(content, JsonOptions);

        return tokenResponse?.Token ?? throw new InvalidOperationException("Failed to get token");
    }

    public static void SetAuthToken(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public static async Task AuthenticateAsAsync(HttpClient client, string email, string password)
    {
        var token = await GetAuthTokenAsync(client, email, password);
        SetAuthToken(client, token);
    }

    public static void ClearAuth(HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = null;
    }

    private class TokenResponse
    {
        public string Token { get; set; } = string.Empty;
    }
}
