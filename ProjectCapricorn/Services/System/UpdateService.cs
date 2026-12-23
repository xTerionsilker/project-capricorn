using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IUpdateService
{
    Task<UpdateInfo?> CheckForUpdatesAsync(
        string currentVersion,
        string? skippedVersion = null,
        bool ignoreSkipped = false,
        CancellationToken ct = default);
    Task<IReadOnlyList<ReleaseHistoryItem>> GetReleaseHistoryAsync(
        string? currentVersion = null,
        CancellationToken ct = default);
    Task<string> DownloadUpdateAsync(
        UpdateInfo update,
        IProgress<double>? progress = null,
        CancellationToken ct = default);
    Task PrepareUpdateAsync(string zipPath, CancellationToken ct = default);
    void ApplyUpdateAndRestart(string zipPath, Action? beforeShutdown = null, Action? shutdownApp = null);
}

public class UpdateService : IUpdateService
{
    public const string ReleasesApiUrl =
        "https://api.github.com/repos/xTerionsilker/project-capricorn/releases?per_page=10";
    public const string ReleaseHistoryApiUrl =
        "https://api.github.com/repos/xTerionsilker/project-capricorn/releases?per_page=50";
    public const string ExpectedAssetName = "ProjectCapricorn.zip";
    public static readonly TimeSpan AutoCheckInterval = TimeSpan.FromHours(12);

    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private readonly IElevationHelper _elevationHelper;

    public UpdateService(IElevationHelper? elevationHelper = null)
    {
        _elevationHelper = elevationHelper ?? new ElevationHelper();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ProjectCapricorn");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static bool ShouldAutoCheck(AppSettings settings, DateTime utcNow)
    {
        if (!settings.AutoCheckUpdates) return false;
        if (settings.LastUpdateCheckUtc is null) return true;
        return utcNow - settings.LastUpdateCheckUtc.Value >= AutoCheckInterval;
    }

    public async Task<UpdateInfo?> CheckForUpdatesAsync(
        string currentVersion,
        string? skippedVersion = null,
        bool ignoreSkipped = false,
        CancellationToken ct = default)
    {
        using var response = await SharedHttpClient.GetAsync(ReleasesApiUrl, ct);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(ct);
        return ParseLatestUpdateFromJson(json, currentVersion, skippedVersion, ignoreSkipped);
    }

    public async Task<IReadOnlyList<ReleaseHistoryItem>> GetReleaseHistoryAsync(
        string? currentVersion = null,
        CancellationToken ct = default)
    {
        using var response = await SharedHttpClient.GetAsync(ReleaseHistoryApiUrl, ct);
        response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(ct);
        return ParseReleaseHistoryFromJson(json, currentVersion);
    }

    public static IReadOnlyList<ReleaseHistoryItem> ParseReleaseHistoryFromJson(
        string json,
        string? currentVersion = null)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];

        var items = new List<ReleaseHistoryItem>();
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draftProp) && draftProp.GetBoolean())
                continue;

            string? tagName = release.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(tagName)) continue;

            string? rawName = release.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            string title = string.IsNullOrWhiteSpace(rawName) ? tagName.Trim() : rawName.Trim();
            bool isPrerelease = release.TryGetProperty("prerelease", out var preProp) && preProp.GetBoolean();

            string publishedText = string.Empty;
            if (release.TryGetProperty("published_at", out var pubProp)
                && pubProp.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(pubProp.GetString(), out var publishedAt))
            {
                publishedText = publishedAt.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            }

            string notes = release.TryGetProperty("body", out var bodyProp)
                ? (bodyProp.GetString() ?? string.Empty).Trim()
                : string.Empty;

            bool isCurrent = !string.IsNullOrWhiteSpace(currentVersion)
                && CompareVersions(NormalizeVersion(tagName), currentVersion) == 0;

            items.Add(new ReleaseHistoryItem(tagName.Trim(), title, publishedText, isPrerelease, isCurrent, notes));
        }

        return items;
    }

    public static UpdateInfo? ParseLatestUpdateFromJson(
        string json,
        string currentVersion,
        string? skippedVersion,
        bool ignoreSkipped)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;

        UpdateInfo? best = null;
        foreach (var release in doc.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draftProp) && draftProp.GetBoolean())
                continue;

            string? tagName = release.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(tagName) || !TryParseSemVer(tagName, out _))
                continue;
            if (!TryFindZipAsset(release, out string? downloadUrl, out string? assetName, out long size))
                continue;

            string normalizedVersion = NormalizeVersion(tagName);
            if (best == null || CompareVersions(normalizedVersion, best.Version) > 0)
            {
                string notes = release.TryGetProperty("body", out var bodyProp)
                    ? (bodyProp.GetString() ?? string.Empty)
                    : string.Empty;
                best = new UpdateInfo(normalizedVersion, tagName, notes.Trim(), downloadUrl!, assetName!, size);
            }
        }

        if (best == null) return null;
        if (CompareVersions(best.Version, currentVersion) <= 0) return null;
        if (!ignoreSkipped && !string.IsNullOrWhiteSpace(skippedVersion)
            && CompareVersions(best.Version, skippedVersion) == 0)
        {
            return null;
        }

        return best;
    }

    private static bool TryFindZipAsset(
        JsonElement release,
        out string? downloadUrl,
        out string? assetName,
        out long size)
    {
        downloadUrl = null;
        assetName = null;
        size = 0;

        if (!release.TryGetProperty("assets", out var assetsProp) || assetsProp.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var asset in assetsProp.EnumerateArray())
        {
            string? name = asset.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            string? url = asset.TryGetProperty("browser_download_url", out var urlProp) ? urlProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;
            if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;

            long assetSize = asset.TryGetProperty("size", out var sizeProp) ? sizeProp.GetInt64() : 0;
            if (string.Equals(name, ExpectedAssetName, StringComparison.OrdinalIgnoreCase))
            {
                downloadUrl = url;
                assetName = name;
                size = assetSize;
                return true;
            }

            if (downloadUrl == null)
            {
                downloadUrl = url;
                assetName = name;
                size = assetSize;
            }
        }

        return downloadUrl != null;
    }

    public async Task<string> DownloadUpdateAsync(
        UpdateInfo update,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        string workDir = GetUpdateWorkDir();
        if (Directory.Exists(workDir)) Directory.Delete(workDir, recursive: true);
        Directory.CreateDirectory(workDir);

        string zipPath = Path.Combine(workDir, "update.zip");
        using var response = await SharedHttpClient.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? update.FileSizeBytes;
        await using var source = await response.Content.ReadAsStreamAsync(ct);
        await using var destination = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

        byte[] buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;
        while ((bytesRead = await source.ReadAsync(buffer, ct)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
            totalRead += bytesRead;
            if (totalBytes > 0)
            {
                progress?.Report(Math.Clamp((double)totalRead / totalBytes, 0.0, 1.0));
            }
        }

        progress?.Report(1.0);
        return zipPath;
    }

    public async Task PrepareUpdateAsync(string zipPath, CancellationToken ct = default)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        ct.ThrowIfCancellationRequested();
        string workDir = Path.GetDirectoryName(zipPath) ?? GetUpdateWorkDir();
        string stagingDir = Path.Combine(workDir, "staging");
        if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, recursive: true);
        await ZipFile.ExtractToDirectoryAsync(zipPath, stagingDir, overwriteFiles: true, cancellationToken: ct);

        string targetDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string exePath = Environment.ProcessPath ?? Path.Combine(targetDir, "ProjectCapricorn.exe");
        string scriptPath = Path.Combine(workDir, "apply_update.ps1");

        string script = BuildUpdateScript(Environment.ProcessId, stagingDir, targetDir, exePath, workDir);
        await File.WriteAllTextAsync(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), ct);
    }

    public void ApplyUpdateAndRestart(string zipPath, Action? beforeShutdown = null, Action? shutdownApp = null)
    {
        string scriptPath = Path.Combine(Path.GetDirectoryName(zipPath) ?? GetUpdateWorkDir(), "apply_update.ps1");

        beforeShutdown?.Invoke();

        if (!_elevationHelper.TryRunPowerShellScript(scriptPath, wait: false, out string? errorMessage))
        {
            throw new InvalidOperationException(errorMessage ?? "Не удалось запустить установку обновления с повышенными правами.");
        }

        shutdownApp?.Invoke();
    }

    private static string GetUpdateWorkDir() =>
        Path.Combine(Path.GetTempPath(), "ProjectCapricornUpdate");

    private static string BuildUpdateScript(int pid, string stagingDir, string targetDir, string exePath, string workDir)
    {
        static string Esc(string p) => p.Replace("'", "''");
        return $$"""
            $ErrorActionPreference = 'Stop'
            Wait-Process -Id {{pid}} -Timeout 30 -ErrorAction SilentlyContinue
            Start-Sleep -Milliseconds 300
            Copy-Item -Path '{{Esc(stagingDir)}}\*' -Destination '{{Esc(targetDir)}}' -Recurse -Force
            Start-Process -FilePath '{{Esc(exePath)}}' -WorkingDirectory '{{Esc(targetDir)}}'
            Remove-Item -Path '{{Esc(workDir)}}' -Recurse -Force -ErrorAction SilentlyContinue
            """;
    }

    public static string NormalizeVersion(string raw)
    {
        string trimmed = raw.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V')) trimmed = trimmed[1..];
        int plus = trimmed.IndexOf('+');
        return plus >= 0 ? trimmed[..plus] : trimmed;
    }

    public static int CompareVersions(string a, string b)
    {
        if (!TryParseSemVer(a, out var va) || !TryParseSemVer(b, out var vb))
            return StringComparer.OrdinalIgnoreCase.Compare(NormalizeVersion(a), NormalizeVersion(b));

        int cmp = va.Major.CompareTo(vb.Major);
        if (cmp != 0) return cmp;
        cmp = va.Minor.CompareTo(vb.Minor);
        if (cmp != 0) return cmp;
        cmp = va.Patch.CompareTo(vb.Patch);
        if (cmp != 0) return cmp;

        if (string.IsNullOrEmpty(va.Pre) && string.IsNullOrEmpty(vb.Pre)) return 0;
        if (string.IsNullOrEmpty(va.Pre)) return 1;
        if (string.IsNullOrEmpty(vb.Pre)) return -1;

        string[] pa = va.Pre.Split('.');
        string[] pb = vb.Pre.Split('.');
        for (int i = 0; i < Math.Min(pa.Length, pb.Length); i++)
        {
            bool aNum = int.TryParse(pa[i], out int ai);
            bool bNum = int.TryParse(pb[i], out int bi);
            cmp = (aNum, bNum) switch
            {
                (true, true) => ai.CompareTo(bi),
                (true, false) => -1,
                (false, true) => 1,
                _ => StringComparer.Ordinal.Compare(pa[i], pb[i])
            };
            if (cmp != 0) return cmp;
        }
        return pa.Length.CompareTo(pb.Length);
    }

    private static bool TryParseSemVer(string raw, out (int Major, int Minor, int Patch, string? Pre) ver)
    {
        ver = default;
        string s = NormalizeVersion(raw);
        if (string.IsNullOrEmpty(s)) return false;

        int dash = s.IndexOf('-');
        string core = dash >= 0 ? s[..dash] : s;
        string? pre = dash >= 0 ? s[(dash + 1)..] : null;
        string[] parts = core.Split('.');
        if (parts.Length < 2 || parts.Length > 3) return false;
        if (!int.TryParse(parts[0], out int maj) || !int.TryParse(parts[1], out int min)) return false;
        int pat = 0;
        if (parts.Length == 3 && !int.TryParse(parts[2], out pat)) return false;

        ver = (maj, min, pat, pre);
        return true;
    }
}
