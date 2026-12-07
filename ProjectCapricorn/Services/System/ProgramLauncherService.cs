using System.Collections.Frozen;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public sealed record ProgramCandidate(string DisplayName, string TargetPath, string SourceTag);

public interface IProgramLauncherService
{
    IReadOnlyList<ProgramCandidate> SearchTopMatches(string query, int limit = 5);
    void Launch(ProgramCandidate candidate);
}

public sealed class ProgramLauncherService : IProgramLauncherService
{
    internal static readonly FrozenDictionary<string, string[]> RussianAppSynonyms =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["блокнот"] = ["notepad"],
        ["калькулятор"] = ["calc", "calculator"],
        ["проводник"] = ["explorer"],
        ["диспетчер задач"] = ["taskmgr", "task manager"],
        ["диспетчер"] = ["taskmgr"],
        ["терминал"] = ["wt", "windows terminal", "cmd", "powershell"],
        ["консоль"] = ["cmd", "powershell", "wt"],
        ["командная строка"] = ["cmd"],
        ["пауэршелл"] = ["powershell"],
        ["пэинт"] = ["mspaint", "paint"],
        ["пейнт"] = ["mspaint", "paint"],
        ["ножницы"] = ["snippingtool", "snipping tool"],
        ["настройки"] = ["ms-settings:", "settings"],
        ["параметры"] = ["ms-settings:", "settings"],
        ["хром"] = ["chrome", "google chrome"],
        ["гугл хром"] = ["chrome", "google chrome"],
        ["эдж"] = ["msedge", "microsoft edge"],
        ["браузер"] = ["chrome", "msedge", "firefox", "opera", "yandex"],
        ["дискорд"] = ["discord"],
        ["телеграм"] = ["telegram"],
        ["телеграмм"] = ["telegram"],
        ["спотифай"] = ["spotify"],
        ["стим"] = ["steam"],
        ["код"] = ["code", "visual studio code", "vscode"],
        ["вс код"] = ["visual studio code", "code"],
        ["вскод"] = ["visual studio code", "code"],
        ["вижуал студио"] = ["visual studio", "devenv"],
        ["обс"] = ["obs", "obs64"],
        ["ворд"] = ["winword", "word"],
        ["эксель"] = ["excel"],
        ["паверпоинт"] = ["powerpnt", "powerpoint"],
        ["фаерфокс"] = ["firefox"],
        ["файрфокс"] = ["firefox"],
        ["опера"] = ["opera"],
        ["яндекс"] = ["yandex", "browser"],
        ["брейв"] = ["brave"],
        ["майнкрафт"] = ["minecraft"],
        ["дота"] = ["dota", "dota2"],
        ["кс"] = ["cs2", "csgo"],
        ["кс2"] = ["cs2"],
        ["зум"] = ["zoom"],
        ["тимс"] = ["teams", "ms-teams"],
        ["влц"] = ["vlc"],
        ["гитхаб"] = ["github", "github desktop"],
        ["кубиторрент"] = ["qbittorrent"],
        ["юторрент"] = ["utorrent"],
        ["торрент"] = ["qbittorrent", "utorrent", "bittorrent"],
        ["райдер"] = ["rider", "rider64"],
        ["скайп"] = ["skype"]
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly (string DisplayName, string TargetPath)[] BuiltInUtilities =
    [
        ("Блокнот (Notepad)", "notepad.exe"),
        ("Калькулятор (Calc)", "calc.exe"),
        ("Командная строка (CMD)", "cmd.exe"),
        ("PowerShell", "powershell.exe"),
        ("Проводник (Explorer)", "explorer.exe"),
        ("Диспетчер задач (TaskMgr)", "taskmgr.exe"),
        ("Paint (mspaint)", "mspaint.exe"),
        ("Параметры Windows", "ms-settings:")
    ];

    internal readonly record struct CompiledSearchTerm(string Term, string[]? Words);

    private static readonly RegistryKey[] AppPathsHives = [Registry.LocalMachine, Registry.CurrentUser];
    private static readonly TimeSpan CatalogCacheTtl = TimeSpan.FromMinutes(5);
    private readonly Lock _catalogCacheLock = new();
    private List<ProgramCandidate>? _cachedCatalog;
    private long _catalogCachedAtTick;

    public IReadOnlyList<ProgramCandidate> SearchTopMatches(string query, int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(query) || limit <= 0)
        {
            return [];
        }

        List<CompiledSearchTerm> searchTerms = CompileSearchTerms(BuildSearchTerms(query));
        IReadOnlyList<ProgramCandidate> candidates = GetOrBuildCatalog();
        return RankCandidates(candidates, searchTerms, limit);
    }

    private List<ProgramCandidate> GetOrBuildCatalog()
    {
        long now = Environment.TickCount64;
        lock (_catalogCacheLock)
        {
            if (_cachedCatalog != null && (now - _catalogCachedAtTick) < (long)CatalogCacheTtl.TotalMilliseconds)
            {
                return _cachedCatalog;
            }
        }

        var candidates = new List<ProgramCandidate>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        CollectStartMenuShortcuts(candidates, seenPaths);
        CollectDesktopShortcuts(candidates, seenPaths);
        CollectAppPathsFromRegistry(candidates, seenPaths);
        CollectBuiltInUtilities(candidates, seenPaths);

        lock (_catalogCacheLock)
        {
            _cachedCatalog = candidates;
            _catalogCachedAtTick = Environment.TickCount64;
        }

        return candidates;
    }

    public void Launch(ProgramCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        Process.Start(new ProcessStartInfo(candidate.TargetPath) { UseShellExecute = true });
    }

    public static List<string> BuildSearchTerms(string rawQuery)
    {
        string normalized = rawQuery.Trim().ToLowerInvariant();
        var terms = new List<string>();

        void AddTerm(string term)
        {
            if (!string.IsNullOrWhiteSpace(term) && !terms.Contains(term, StringComparer.OrdinalIgnoreCase))
            {
                terms.Add(term);
            }
        }

        AddTerm(normalized);

        if (RussianAppSynonyms.TryGetValue(normalized, out string[]? mapped))
        {
            foreach (string term in mapped)
            {
                AddTerm(term);
            }
        }

        string[] words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 1)
        {
            var mappedWords = new string[words.Length];
            bool anyWordMapped = false;
            for (int i = 0; i < words.Length; i++)
            {
                if (RussianAppSynonyms.TryGetValue(words[i], out string[]? wordMapped) && wordMapped.Length > 0)
                {
                    mappedWords[i] = wordMapped[0];
                    anyWordMapped = true;
                }
                else
                {
                    IReadOnlyList<string> wordTrans = RussianPhoneticTranscriber.Transcribe(words[i]);
                    mappedWords[i] = wordTrans.Count > 0 ? wordTrans[0] : words[i];
                }
            }

            if (anyWordMapped)
            {
                AddTerm(string.Join(" ", mappedWords));
            }
        }

        foreach (string transcribed in RussianPhoneticTranscriber.Transcribe(normalized))
        {
            AddTerm(transcribed);
        }

        return terms;
    }

    internal static List<CompiledSearchTerm> CompileSearchTerms(IReadOnlyList<string> rawTerms)
    {
        var compiled = new List<CompiledSearchTerm>(rawTerms.Count);
        foreach (string term in rawTerms)
        {
            string[] words = term.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            compiled.Add(new CompiledSearchTerm(term, words.Length > 1 ? words : null));
        }
        return compiled;
    }

    internal static int ComputeMatchScore(string candidateName, string? secondaryText, IReadOnlyList<CompiledSearchTerm> searchTerms)
    {
        string secondary = secondaryText ?? string.Empty;
        int bestScore = 0;

        foreach (CompiledSearchTerm entry in searchTerms)
        {
            string term = entry.Term;
            if (candidateName.Equals(term, StringComparison.OrdinalIgnoreCase)
                || secondary.Equals(term, StringComparison.OrdinalIgnoreCase))
            {
                bestScore = Math.Max(bestScore, 100);
                continue;
            }

            if (candidateName.StartsWith(term, StringComparison.OrdinalIgnoreCase)
                || secondary.StartsWith(term, StringComparison.OrdinalIgnoreCase))
            {
                bestScore = Math.Max(bestScore, 80);
                continue;
            }

            if (candidateName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || secondary.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                bestScore = Math.Max(bestScore, 60);
                continue;
            }

            if (entry.Words is { } words
                && words.All(w => candidateName.Contains(w, StringComparison.OrdinalIgnoreCase)
                    || secondary.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                bestScore = Math.Max(bestScore, 45);
            }
        }

        return bestScore;
    }

    private static List<ProgramCandidate> RankCandidates(
        IEnumerable<ProgramCandidate> candidates,
        IReadOnlyList<CompiledSearchTerm> searchTerms,
        int limit)
    {
        return candidates
            .Select(c => new
            {
                Candidate = c,
                Score = ComputeMatchScore(
                    c.DisplayName,
                    Path.GetFileNameWithoutExtension(c.TargetPath),
                    searchTerms)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Candidate.DisplayName.Length)
            .ThenBy(x => x.Candidate.DisplayName, StringComparer.OrdinalIgnoreCase)
            .GroupBy(x => x.Candidate.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First().Candidate)
            .Take(limit)
            .ToList();
    }

    private static void CollectStartMenuShortcuts(List<ProgramCandidate> candidates, HashSet<string> seenPaths)
    {
        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs)
        ];

        foreach (string root in roots)
        {
            CollectShortcutsFromDirectory(root, SearchOption.AllDirectories, "Пуск", candidates, seenPaths);
        }
    }

    private static void CollectDesktopShortcuts(List<ProgramCandidate> candidates, HashSet<string> seenPaths)
    {
        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        ];

        foreach (string root in roots)
        {
            CollectShortcutsFromDirectory(root, SearchOption.TopDirectoryOnly, "Рабочий стол", candidates, seenPaths);
        }
    }

    private static void CollectShortcutsFromDirectory(
        string? directory,
        SearchOption option,
        string sourceTag,
        List<ProgramCandidate> candidates,
        HashSet<string> seenPaths)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, "*.*", option))
            {
                string ext = Path.GetExtension(file);
                if (!ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".url", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string name = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(name) ||
                    name.Contains("uninstall", StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("удалить", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (seenPaths.Add(file))
                {
                    candidates.Add(new ProgramCandidate(name, file, sourceTag));
                }
            }
        }
        catch
        {
            // Недоступные подкаталоги пропускаем
        }
    }

    private static void CollectAppPathsFromRegistry(List<ProgramCandidate> candidates, HashSet<string> seenPaths)
    {
        const string subKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        foreach (RegistryKey hive in AppPathsHives)
        {
            try
            {
                using RegistryKey? appPaths = hive.OpenSubKey(subKeyPath);
                if (appPaths == null) continue;

                foreach (string subName in appPaths.GetSubKeyNames())
                {
                    using RegistryKey? entry = appPaths.OpenSubKey(subName);
                    string? rawPath = entry?.GetValue(null) as string;
                    if (string.IsNullOrWhiteSpace(rawPath)) continue;

                    string cleanPath = rawPath.Trim().Trim('"');
                    if (seenPaths.Add(cleanPath))
                    {
                        string display = Path.GetFileNameWithoutExtension(subName);
                        candidates.Add(new ProgramCandidate(display, cleanPath, "AppPaths"));
                    }
                }
            }
            catch
            {
                // Игнорируем недоступные ветки реестра
            }
        }
    }

    private static void CollectBuiltInUtilities(List<ProgramCandidate> candidates, HashSet<string> seenPaths)
    {
        foreach (var (displayName, targetPath) in BuiltInUtilities)
        {
            if (seenPaths.Add(targetPath))
            {
                candidates.Add(new ProgramCandidate(displayName, targetPath, "Система"));
            }
        }
    }
}