using System.Collections.Frozen;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly FrozenSet<string> YouTubeSelectionVerbTokens =
        FreezeSet("открой", "открыть", "включи", "включить", "запусти", "запустить", "посмотри", "посмотреть", "смотри", "смотреть", "open", "play", "watch");

    private bool TryHandleYouTubeCommand(string trimmed, string cmd, out bool result)
    {
        result = false;
        if (YouTubeHomeAliases.Contains(cmd))
        {
            result = OpenYouTubePage(YouTubeService.HomeUrl, CapriPhrases.YouTubeHome, "HOME");
            return true;
        }

        if (YouTubeHistoryAliases.Contains(cmd))
        {
            result = OpenYouTubePage(YouTubeService.HistoryUrl, CapriPhrases.YouTubeHistory, "HISTORY");
            return true;
        }

        string? query = ExtractPrefixArgument(trimmed, YouTubeSearchPrefixes);
        if (query == null) return false;

        _sound?.Play(SoundEffect.UiTick);
        _bubble.Show(CapriPhrases.YouTubeSearching(query), "[CMD::YOUTUBE]", "SEARCHING", 5);
        _ = RunYouTubeSearchAsync(query);
        result = true;
        return true;
    }

    private bool OpenYouTubePage(string url, string phrase, string statusTag)
    {
        try
        {
            _urlOpener.Open(url);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(phrase, "[CMD::YOUTUBE]", statusTag, 4);
            return true;
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeOpenFailed, "[CMD::YOUTUBE]", "FAILED", 4);
            return false;
        }
    }

    private async Task RunYouTubeSearchAsync(string query)
    {
        try
        {
            IReadOnlyList<YouTubeVideoCandidate> matches = await _youTube.SearchTopVideosAsync(query, 5);
            if (matches.Count == 0)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(CapriPhrases.YouTubeNotFound(query), "[CMD::YOUTUBE]", "NOT FOUND", 4);
                return;
            }

            lock (_selectionLock)
            {
                _pendingSelection = new PendingSelection(
                    PendingSelectionKind.YouTube,
                    null,
                    null,
                    matches,
                    DateTime.UtcNow + SelectionTimeout);
            }

            string listText = FormatNumberedList(matches.Select(FormatYouTubeCandidateLine));
            _sound?.Play(SoundEffect.UiOpen);
            _bubble.Show(CapriPhrases.YouTubeSearchList(listText), "[CMD::YOUTUBE]", "SELECT 1-5", 20);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeSearchFailed(query), "[CMD::YOUTUBE]", "FAILED", 4);
        }
    }

    internal static string FormatYouTubeCandidateLine(YouTubeVideoCandidate candidate)
    {
        const int maxTitleLength = 42;
        string title = candidate.Title.Length > maxTitleLength
            ? string.Concat(candidate.Title.AsSpan(0, maxTitleLength - 1), "…")
            : candidate.Title;

        return string.IsNullOrWhiteSpace(candidate.DurationText)
            ? title
            : $"{title} [{candidate.DurationText}]";
    }

    private void ExecuteYouTubeSelection(YouTubeVideoCandidate candidate)
    {
        try
        {
            _urlOpener.Open(candidate.Url);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.YouTubeOpeningVideo(candidate.Title), "[CMD::YOUTUBE]", "PLAY", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeOpenFailed, "[CMD::YOUTUBE]", "FAILED", 4);
        }
    }
}
