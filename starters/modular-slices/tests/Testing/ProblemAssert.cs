using System.Text.Json;

namespace ModularSlices.Testing;

/// <summary>Reads the stable "code" extension from a ProblemDetails response.</summary>
public static class ProblemAssert
{
    public static async Task<string?> CodeAsync(HttpResponseMessage response, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(response);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
