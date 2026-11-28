namespace ProjectCapricorn.Models;

public sealed record UpdateInfo(
    string Version,
    string TagName,
    string ReleaseNotes,
    string DownloadUrl,
    string AssetName,
    long FileSizeBytes);
