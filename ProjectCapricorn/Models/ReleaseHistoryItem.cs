namespace ProjectCapricorn.Models;

public sealed record ReleaseHistoryItem(
    string TagName,
    string Title,
    string PublishedDateText,
    bool IsPrerelease,
    bool IsCurrent,
    string ReleaseNotes);
