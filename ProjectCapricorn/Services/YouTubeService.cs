using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace ProjectCapricorn.Services;

/// <summary>
/// Найденное видео на YouTube для интерактивного выбора (1–5).
/// </summary>
public sealed record YouTubeVideoCandidate(
    string VideoId,
    string Title,
    string ChannelName,
    string DurationText,
    string Url);

public interface IYouTubeService
{
    Task<IReadOnlyList<YouTubeVideoCandidate>> SearchTopVideosAsync(
        string query,
        int limit = 5,
        CancellationToken ct = default);
}

public sealed class YouTubeService : IYouTubeService
{
    public const string HomeUrl = "https://www.youtube.com/";
    public const string HistoryUrl = "https://www.youtube.com/feed/history";
    private const int DefaultLimit = 5;

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ru-RU,ru;q=0.9,en-US;q=0.8,en;q=0.7");
        client.DefaultRequestHeaders.Add("Cookie", "CONSENT=YES+cb.20210328-17-p0.en+FX+999; SOCS=CAI");
        return client;
    }

    public static string BuildSearchUrl(string query) =>
        $"https://www.youtube.com/results?search_query={Uri.EscapeDataString(query.Trim())}";

    public async Task<IReadOnlyList<YouTubeVideoCandidate>> SearchTopVideosAsync(
        string query,
        int limit = DefaultLimit,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query) || limit <= 0) return [];

        using var response = await SharedHttpClient.GetAsync(BuildSearchUrl(query), ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        string html = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return ParseSearchResultsFromHtml(html, limit);
    }

    public static IReadOnlyList<YouTubeVideoCandidate> ParseSearchResultsFromHtml(string html, int limit = DefaultLimit)
    {
        if (string.IsNullOrWhiteSpace(html) || limit <= 0) return [];

        string? json = ExtractInitialDataJson(html);
        if (string.IsNullOrEmpty(json)) return [];

        try
        {
            return ParseSearchResultsFromJson(json, limit);
        }
        catch
        {
            return [];
        }
    }

    internal static string? ExtractInitialDataJson(string html)
    {
        ReadOnlySpan<string> markers =
        [
            "var ytInitialData = ",
            "window[\"ytInitialData\"] = ",
            "ytInitialData = "
        ];

        int startObj = -1;
        foreach (string marker in markers)
        {
            int idx = html.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) continue;

            int braceIdx = html.IndexOf('{', idx + marker.Length);
            if (braceIdx >= 0)
            {
                startObj = braceIdx;
                break;
            }
        }

        if (startObj < 0) return null;

        int depth = 0;
        bool inString = false;
        bool escaped = false;
        for (int i = startObj; i < html.Length; i++)
        {
            char c = html[i];
            if (inString)
            {
                if (escaped) escaped = false;
                else if (c == '\\') escaped = true;
                else if (c == '"') inString = false;
                continue;
            }

            if (c == '"')
            {
                inString = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return html[startObj..(i + 1)];
                }
            }
        }

        return null;
    }

    public static IReadOnlyList<YouTubeVideoCandidate> ParseSearchResultsFromJson(string json, int limit = DefaultLimit)
    {
        if (string.IsNullOrWhiteSpace(json) || limit <= 0) return [];

        using var doc = JsonDocument.Parse(json);
        var results = new List<YouTubeVideoCandidate>(limit);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        CollectVideoRenderers(doc.RootElement, results, seenIds, limit);
        return results;
    }

    private static void CollectVideoRenderers(
        JsonElement element,
        List<YouTubeVideoCandidate> results,
        HashSet<string> seenIds,
        int limit)
    {
        if (results.Count >= limit) return;

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    if (results.Count >= limit) return;
                    if (string.Equals(prop.Name, "videoRenderer", StringComparison.Ordinal)
                        && prop.Value.ValueKind == JsonValueKind.Object)
                    {
                        if (TryReadVideoRenderer(prop.Value, out var candidate) && seenIds.Add(candidate.VideoId))
                        {
                            results.Add(candidate);
                        }
                        continue;
                    }
                    CollectVideoRenderers(prop.Value, results, seenIds, limit);
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (results.Count >= limit) return;
                    CollectVideoRenderers(item, results, seenIds, limit);
                }
                break;
        }
    }

    private static bool TryReadVideoRenderer(JsonElement renderer, out YouTubeVideoCandidate candidate)
    {
        candidate = null!;
        if (!renderer.TryGetProperty("videoId", out var idProp) || idProp.ValueKind != JsonValueKind.String)
            return false;

        string? videoId = idProp.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(videoId)) return false;

        string title = renderer.TryGetProperty("title", out var titleProp) ? ExtractYouTubeText(titleProp) : string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return false;

        string channel = string.Empty;
        if (renderer.TryGetProperty("ownerText", out var ownerProp)) channel = ExtractYouTubeText(ownerProp);
        if (string.IsNullOrWhiteSpace(channel) && renderer.TryGetProperty("longBylineText", out var longProp))
            channel = ExtractYouTubeText(longProp);
        if (string.IsNullOrWhiteSpace(channel) && renderer.TryGetProperty("shortBylineText", out var shortProp))
            channel = ExtractYouTubeText(shortProp);

        string duration = renderer.TryGetProperty("lengthText", out var lenProp) ? ExtractYouTubeText(lenProp) : string.Empty;
        string url = $"https://www.youtube.com/watch?v={Uri.EscapeDataString(videoId)}";
        candidate = new YouTubeVideoCandidate(videoId, title, channel, duration, url);
        return true;
    }

    private static string ExtractYouTubeText(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object) return string.Empty;
        if (node.TryGetProperty("simpleText", out var simpleProp) && simpleProp.ValueKind == JsonValueKind.String)
            return simpleProp.GetString()?.Trim() ?? string.Empty;

        if (node.TryGetProperty("runs", out var runsProp) && runsProp.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var run in runsProp.EnumerateArray())
            {
                if (run.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                    sb.Append(textProp.GetString());
            }
            return sb.ToString().Trim();
        }
        return string.Empty;
    }
}