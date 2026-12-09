using System.IO;
using System.Text;

namespace ProjectCapricorn.Services;

public interface IDefenderExclusionService
{
    string AppFolderPath { get; }
    bool TryAddExclusion(string folderPath, out string? errorMessage);
}

// Добавляет папку приложения в исключения Microsoft Defender (Add-MpPreference -ExclusionPath).
// Операция требует повышения: скрипт выполняется через IElevationHelper (повышенный демон CapricornAdminHelper, один UAC на сессию).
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

    public bool TryAddExclusion(string folderPath, out string? errorMessage)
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

        if (!Directory.Exists(folder))
        {
            errorMessage = $"Папка приложения не найдена: {folder}";
            return false;
        }

        string scriptPath = Path.Combine(Path.GetTempPath(), $"capricorn-defender-{Guid.NewGuid():N}.ps1");
        try
        {
            File.WriteAllText(scriptPath, BuildAddExclusionScript(folder), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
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
}
