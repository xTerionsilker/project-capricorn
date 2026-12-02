using System.Diagnostics;

namespace ProjectCapricorn.Services;

public sealed record ProcessCandidate(
    string ProcessName,
    string DisplayTitle,
    int ProcessCount,
    int[] ProcessIds)
{
    public string FormattedLabel =>
        ProcessCount > 1
            ? $"{DisplayTitle} ({ProcessName}, {ProcessCount} проц.)"
            : string.Equals(DisplayTitle, ProcessName, StringComparison.OrdinalIgnoreCase)
                ? ProcessName
                : $"{DisplayTitle} ({ProcessName})";
}

public interface IProcessKillerService
{
    IReadOnlyList<ProcessCandidate> SearchTopMatches(string query, int limit = 5);
    int Kill(ProcessCandidate candidate);
}

public sealed class ProcessKillerService : IProcessKillerService
{
    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "System",
        "Idle",
        "Registry",
        "smss",
        "csrss",
        "wininit",
        "services",
        "lsass",
        "svchost",
        "dwm",
        "winlogon",
        "fontdrvhost",
        "ProjectCapricorn"
    };

    public IReadOnlyList<ProcessCandidate> SearchTopMatches(string query, int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(query) || limit <= 0)
        {
            return [];
        }

        int currentPid = Environment.ProcessId;
        Process[] allProcesses = Process.GetProcesses();
        try
        {
            var snapshots = new List<(int Id, string Name, string Title)>();
            foreach (Process proc in allProcesses)
            {
                try
                {
                    if (proc.Id == currentPid || ProtectedProcesses.Contains(proc.ProcessName))
                    {
                        continue;
                    }

                    string title = string.Empty;
                    try
                    {
                        title = proc.MainWindowTitle?.Trim() ?? string.Empty;
                    }
                    catch
                    {
                        // У некоторых процессов недоступен заголовок окна
                    }

                    snapshots.Add((proc.Id, proc.ProcessName, title));
                }
                catch
                {
                    // Процесс уже мог завершиться
                }
            }

            return SearchFromSnapshots(snapshots, query, limit);
        }
        finally
        {
            foreach (Process proc in allProcesses)
            {
                proc.Dispose();
            }
        }
    }

    public static IReadOnlyList<ProcessCandidate> SearchFromSnapshots(
        IEnumerable<(int Id, string Name, string Title)> snapshots,
        string query,
        int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(query) || limit <= 0)
        {
            return [];
        }

        List<ProgramLauncherService.CompiledSearchTerm> searchTerms =
            ProgramLauncherService.CompileSearchTerms(ProgramLauncherService.BuildSearchTerms(query));

        return snapshots
            .Where(s => !ProtectedProcesses.Contains(s.Name))
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                string bestTitle = group
                    .Select(x => x.Title)
                    .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t)) ?? group.Key;
                int[] ids = group.Select(x => x.Id).Distinct().ToArray();
                var candidate = new ProcessCandidate(group.Key, bestTitle, ids.Length, ids);
                int score = ProgramLauncherService.ComputeMatchScore(bestTitle, group.Key, searchTerms);
                return new { Candidate = candidate, Score = score };
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Candidate.ProcessCount)
            .ThenBy(x => x.Candidate.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.Candidate)
            .Take(limit)
            .ToList();
    }

    public int Kill(ProcessCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        int killed = 0;
        foreach (int pid in candidate.ProcessIds)
        {
            try
            {
                using Process proc = Process.GetProcessById(pid);
                if (!proc.HasExited)
                {
                    proc.Kill(entireProcessTree: true);
                    killed++;
                }
            }
            catch
            {
                // Процесс уже завершился или недоступен
            }
        }

        return killed;
    }
}