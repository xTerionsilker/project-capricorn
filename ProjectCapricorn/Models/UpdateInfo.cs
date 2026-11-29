namespace ProjectCapricorn.Models;

public sealed record UpdateInfo(
    string Version,
    string TagName,
    string ReleaseNotes,
    string DownloadUrl,
    string AssetName,
    long FileSizeBytes);

public sealed record ReleaseHistoryItem(
    string TagName,
    string Title,
    string PublishedDateText,
    bool IsPrerelease,
    bool IsCurrent,
    string ReleaseNotes);
