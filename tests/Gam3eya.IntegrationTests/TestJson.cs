using System.Net.Http.Json;
using System.Text.Json;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The API serializes with ASP.NET Core MVC's default (camelCase) naming
/// policy. Plain <see cref="JsonSerializerOptions.Default"/> is
/// case-sensitive and PascalCase-oriented, so deserializing a camelCase
/// response into these tests' (PascalCase) C# record properties without
/// this would silently leave every property at its default value instead
/// of failing loudly - worth a small shared helper to get right once
/// rather than risk per-test.
/// </summary>
public static class TestJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static Task<T?> ReadAsync<T>(this HttpContent content) =>
        content.ReadFromJsonAsync<T>(Options)!;

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, Options);

    /// <summary>
    /// For endpoints marked [Idempotent] (see IdempotentAttribute), which
    /// reject any request with no Idempotency-Key header outright (400)
    /// before the action - or its FluentValidation validator - ever runs.
    /// A fresh GUID per call is enough for these tests: nothing here
    /// exercises replaying the *same* key on purpose.
    /// </summary>
    public static async Task<HttpResponseMessage> PostIdempotentJsonAsync<T>(this HttpClient client, string url, T body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body, options: Options),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

        return await client.SendAsync(request);
    }
}
