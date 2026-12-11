using System.IO;
using System.Text;

namespace ProjectCapricorn.Services;

public interface IDefenderExclusionService
{
    string AppFolderPath { get; }
    bool TryAddExclusion(string folderPath, out string? errorMessage);
    bool TryRemoveExclusion(string folderPath, out string? errorMessage);
}

// Добавляет и снимает исключение папки приложения в Microsoft Defender
// (Add-MpPreference / Remove-MpPreference -ExclusionPath).
// Операции требуют повышения: скрипт выполняется через IElevationHelper (повышенный демон CapricornAdminHelper, один UAC на сессию).
public sealed class DefenderExclusionService : IDefenderExclusionService
{
    private readonly IElevationHelper _elevationHelper;

    public DefenderExclusionService(IElevationHelper? elevationHelper = null)
    {
        _elevationHelper = elevationHelper ?? new ElevationHelper();
    }

    public string AppFolderPath => GetAppFolderPath();

    public static string GetAppFolderPath() =>
        AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public bool TryAddExclusion(string folderPath, out string? errorMessage) =>
        TryRunExclusionScript(folderPath, BuildAddExclusionScript, requireExistingFolder: true, out errorMessage);

    // Снятие не требует существующей папки: запись исключения удаляется и после сноса каталога.
    public bool TryRemoveExclusion(string folderPath, out string? errorMessage) =>
        TryRunExclusionScript(folderPath, BuildRemoveExclusionScript, requireExistingFolder: false, out errorMessage);

    private bool TryRunExclusionScript(
        string folderPath,
        Func<string, string> buildScript,
        bool requireExistingFolder,
        out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            errorMessage = "Не указан путь к папке приложения.";
            return false;
        }

        string folder;
        try
        {
            folder = Path.GetFullPath(folderPath.Trim())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }

        if (requireExistingFolder && !Directory.Exists(folder))
        {
            errorMessage = $"Папка приложения не найдена: {folder}";
            return false;
        }

        string scriptPath = Path.Combine(Path.GetTempPath(), $"capricorn-defender-{Guid.NewGuid():N}.ps1");
        try
        {
            File.WriteAllText(scriptPath, buildScript(folder), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            return _elevationHelper.TryRunPowerShellScript(scriptPath, wait: true, out errorMessage);
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
        finally
        {
            try { if (File.Exists(scriptPath)) File.Delete(scriptPath); } catch { }
        }
    }

    public static string BuildAddExclusionScript(string folderPath)
    {
        static string Esc(string p) => p.Replace("'", "''");
        string folder = folderPath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return $$"""
            $ErrorActionPreference = 'Stop'
            $folder = '{{Esc(folder)}}'
            $preferences = Get-MpPreference -ErrorAction Stop
            if ($preferences.ExclusionPath -notcontains $folder) {
                Add-MpPreference -ExclusionPath $folder -ErrorAction Stop
            }
            """;
    }

    public static string BuildRemoveExclusionScript(string folderPath)
    {
        static string Esc(string p) => p.Replace("'", "''");
        string folder = folderPath.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return $$"""
            $ErrorActionPreference = 'Stop'
            $folder = '{{Esc(folder)}}'
            $preferences = Get-MpPreference -ErrorAction Stop
            if ($preferences.ExclusionPath -contains $folder) {
                Remove-MpPreference -ExclusionPath $folder -ErrorAction Stop
            }
            """;
    }
}
