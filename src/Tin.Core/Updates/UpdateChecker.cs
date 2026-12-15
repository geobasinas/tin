using System.Text.Json;

namespace Tin.Core.Updates;

public sealed record UpdateInfo(Version Latest, Uri? DownloadPage, bool IsNewer);

/// <summary>
/// The only network code in Tin. It makes one GET request to the one configured address, and only
/// when the user asks. The address must return JSON such as
/// <c>{ "version": "1.2.0", "url": "https://example.com/tin/download" }</c>.
/// </summary>
public static class UpdateChecker
{
    public static async Task<UpdateInfo?> CheckAsync(Uri manifest, Version current, HttpMessageHandler? handler = null, CancellationToken cancellation = default)
    {
        // Redirects are not followed: only the configured address is ever contacted.
        using var ownHandler = handler is null ? new HttpClientHandler { AllowAutoRedirect = false } : null;
        using var client = new HttpClient(handler ?? ownHandler!, disposeHandler: false);
        client.Timeout = TimeSpan.FromSeconds(10);
        using var response = await client.GetAsync(manifest, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
        return Parse(json, current);
    }

    public static UpdateInfo? Parse(string json, Version current)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var v)) return null;
            if (v.ValueKind != JsonValueKind.String || !Version.TryParse(v.GetString()?.TrimStart('v', 'V'), out var latest)) return null;
            Uri? page = null;
            if (root.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String && Uri.TryCreate(u.GetString(), UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps)
                page = parsed;
            return new UpdateInfo(latest, page, latest > current);
        }
        catch (JsonException) { return null; }
    }
}
