using System;
using System.Diagnostics;
using System.IO;
using ProjectCapricorn.Services;
using ProjectCapricorn.ElevationProtocol;
using Xunit;

namespace ProjectCapricorn.Tests;

// Интеграция с настоящим CapricornAdminHelper.exe в daemon-режиме.
// Демон стартует без runas (та же целостность, что тест-процесс) — UAC в тестах не нужен.
// По умолчанию пропускается: запускает настоящие процессы и schtasks (только /Query несуществующих задач).
[Trait("Category", "Integration")]
public class ElevationDaemonIntegrationTests
{
    private static string FindHelperExe()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 10 && dir != null; depth++, dir = dir.Parent)
        {
            foreach (string configuration in new[] { "Release", "Debug" })
            {
                string candidate = Path.Combine(
                    dir.FullName,
                    "AdminHelper", "bin", configuration,
                    "net11.0-windows10.0.22000.0", "win-x64",
                    ElevationHelper.HelperExeFileName);
                if (File.Exists(candidate)) return candidate;
            }
        }

        throw new InvalidOperationException(
            "CapricornAdminHelper.exe не найден (AdminHelper/bin/**/win-x64). Сначала соберите решение: dotnet build ProjectCapricorn.slnx");
    }

    private static bool PlainDaemonStarter(
        string helperExePath,
        string pipeName,
        int parentPid,
        out Process? process,
        out string? errorMessage)
    {
        errorMessage = null;
        process = Process.Start(new ProcessStartInfo(helperExePath, $"--daemon \"{pipeName}\" {parentPid}")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        });
        return process != null;
    }

    [Fact]
    public void Daemon_ExecutesSchtasksQueryAndServesSecondRequestOnSameDaemon()
    {
        if (!IntegrationTestGate.IsOptedIn) return;

        string helperExe = FindHelperExe();
        using var transport = new DaemonElevatedTransport(
            helperPathProvider: () => helperExe,
            daemonStarter: PlainDaemonStarter);

        var first = new ElevationRequest(
            ElevationHelper.OperationSchtasks,
            "/Query /TN \"DefinitelyMissingCapriTask\" /XML",
            null,
            Wait: true);
        Assert.True(transport.Execute(first, out ElevationResult? firstResult, out string? firstError), firstError);
        Assert.Equal(1, firstResult!.ExitCode);

        var second = new ElevationRequest(
            ElevationHelper.OperationSchtasks,
            "/Query /TN \"AnotherMissingCapriTask\" /XML",
            null,
            Wait: true);
        Assert.True(transport.Execute(second, out ElevationResult? secondResult, out string? secondError), secondError);
        Assert.Equal(1, secondResult!.ExitCode);
    }

    [Fact]
    public void Daemon_ExitsWhenParentProcessExits()
    {
        if (!IntegrationTestGate.IsOptedIn) return;

        string helperExe = FindHelperExe();
        string pipeName = $"CapricornAdminHelper.test-{Guid.NewGuid():N}";

        using var dummyParent = Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 > nul")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException("Не удалось запустить dummy-родителя.");

        using var daemon = Process.Start(new ProcessStartInfo(helperExe, $"--daemon \"{pipeName}\" {dummyParent.Id}")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException("Не удалось запустить daemon.");

        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline && !daemon.HasExited)
        {
            System.Threading.Thread.Sleep(200);
        }

        Assert.True(daemon.HasExited, "Daemon должен завершиться после смерти родительского процесса.");
    }
}
