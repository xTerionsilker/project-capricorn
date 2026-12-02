using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace ProjectCapricorn.Services;

internal static class ModelDownloadHelper
{
    private static readonly HttpClient SharedHttpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });

    public static string GetModelsRoot()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "ProjectCapricorn", "models");
    }

    public static async Task DownloadFileAsync(string url, string destinationPath, CancellationToken ct)
    {
        string parentDir = Path.GetDirectoryName(destinationPath)!;
        Directory.CreateDirectory(parentDir);

        string tempPath = destinationPath + ".tmp";
        try
        {
            using var response = await SharedHttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await response.Content.CopyToAsync(fileStream, ct);
            }

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            throw;
        }
    }

    public static async Task DownloadAndExtractZipAsync(string url, string extractParentDir, CancellationToken ct)
    {
        Directory.CreateDirectory(extractParentDir);
        string zipPath = Path.Combine(extractParentDir, $"model_{Guid.NewGuid():N}.zip");
        try
        {
            await DownloadFileAsync(url, zipPath, ct);
            ZipFile.ExtractToDirectory(zipPath, extractParentDir, overwriteFiles: true);
        }
        finally
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
        }
    }

    public static async Task DownloadAndExtractTarBz2Async(string url, string extractParentDir, CancellationToken ct)
    {
        Directory.CreateDirectory(extractParentDir);
        string archivePath = Path.Combine(extractParentDir, $"model_{Guid.NewGuid():N}.tar.bz2");
        try
        {
            await DownloadFileAsync(url, archivePath, ct);

            var psi = new ProcessStartInfo
            {
                FileName = "tar",
                Arguments = $"-xjf \"{archivePath}\" -C \"{extractParentDir}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить tar для распаковки модели.");
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(ct);
            try
            {
                await process.WaitForExitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                throw;
            }
            string err = await stderrTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Ошибка распаковки tar (код {process.ExitCode}): {err}");
            }
        }
        finally
        {
            if (File.Exists(archivePath))
            {
                try { File.Delete(archivePath); } catch { }
            }
        }
    }
}
