using System;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CapriPrankServiceTests
{
    private sealed class FakePrankSystemAdapter : IPrankSystemAdapter
    {
        public bool MouseSwapped { get; set; }
        public bool TaskManagerDisabled { get; set; }
        public uint ScreenOrientation { get; set; }
        public bool KeyboardLocked { get; set; }
        public bool MouseLocked { get; set; }
        public bool AudioMuted { get; set; }
        public bool InternetDisconnected { get; set; }
        public bool CrashResult { get; set; } = true;
        public System.Collections.Generic.List<string> LastCrashedProcesses { get; } = [];
        public System.Collections.Generic.List<(string Title, string Message)> ShownFakeErrors { get; } = [];
        public int FakeErrorsClosedCalls { get; private set; }
        public string? LastOpenedUrl { get; private set; }
        public string? LastMonitorDeviceName { get; private set; }
        public int MouseSetCalls { get; private set; }
        public int ScreenFlipCalls { get; private set; }
        public int ScreenRestoreCalls { get; private set; }
        public int TaskMgrSetCalls { get; private set; }
        public bool KeyboardLayoutsSwapped { get; set; }
        public int KeyboardLayoutsRestoreCalls { get; private set; }

        public bool IsMouseSwapped() => MouseSwapped;

        public bool SetMouseSwapped(bool swap)
        {
            MouseSetCalls++;
            MouseSwapped = swap;
            return true;
        }

        public bool TryFlipScreen180(string? deviceName, out uint previousOrientation)
        {
            ScreenFlipCalls++;
            LastMonitorDeviceName = deviceName;
            previousOrientation = ScreenOrientation;
            ScreenOrientation = (ScreenOrientation + 2) % 4;
            return true;
        }

        public bool TryRestoreScreenOrientation(string? deviceName, uint orientation)
        {
            ScreenRestoreCalls++;
            LastMonitorDeviceName = deviceName;
            ScreenOrientation = orientation;
            return true;
        }

        public bool IsTaskManagerDisabled() => TaskManagerDisabled;

        public bool TrySetTaskManagerDisabled(bool disabled)
        {
            TaskMgrSetCalls++;
            TaskManagerDisabled = disabled;
            return true;
        }

        public bool TrySetKeyboardLocked(bool locked)
        {
            KeyboardLocked = locked;
            return true;
        }

        public bool TrySetMouseLocked(bool locked)
        {
            MouseLocked = locked;
            return true;
        }

        public bool TryCrashProcesses(System.Collections.Generic.IReadOnlyList<string> processNames)
        {
            LastCrashedProcesses.Clear();
            LastCrashedProcesses.AddRange(processNames);
            return CrashResult;
        }

        public bool TryDisconnectInternet(out System.Collections.Generic.IReadOnlyList<string> disabledAdapters)
        {
            InternetDisconnected = true;
            disabledAdapters = ["Ethernet"];
            return true;
        }

        public void RestoreInternet(System.Collections.Generic.IReadOnlyList<string> disabledAdapters)
        {
            InternetDisconnected = false;
        }

        public bool IsAudioMuted() => AudioMuted;

        public bool TrySetAudioMuted(bool muted)
        {
            AudioMuted = muted;
            return true;
        }

        public bool TryShowFakeSystemErrors(System.Collections.Generic.IReadOnlyList<(string Title, string Message)> errors)
        {
            ShownFakeErrors.AddRange(errors);
            return true;
        }

        public void CloseFakeSystemErrors() => FakeErrorsClosedCalls++;

        public bool TryOpenBrowserUrl(string url)
        {
            LastOpenedUrl = url;
            return true;
        }

        public bool TrySwapKeyboardLayouts(out KeyboardLayoutBackup? backup)
        {
            KeyboardLayoutsSwapped = true;
            backup = new KeyboardLayoutBackup(
                [new KeyboardLayoutEntry(new IntPtr(0x0409), "00000409")],
                new IntPtr(0x0409),
                [new IntPtr(0x0804), new IntPtr(0x0401)]);
            return true;
        }

        public void RestoreKeyboardLayouts(KeyboardLayoutBackup backup)
        {
            KeyboardLayoutsSwapped = false;
            KeyboardLayoutsRestoreCalls++;
        }
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(65, true)]
    [InlineData(66, false)]
    [InlineData(99, false)]
    public void ShouldTriggerPrank_Matches66PercentBoundary(int roll, bool expected)
    {
        Assert.Equal(expected, CapriPrankService.ShouldTriggerPrank(roll));
    }

    [Fact]
    public void TryStartPrank_MouseInversion_SwapsAndRestoresOnRestoreAll()
    {
        var adapter = new FakePrankSystemAdapter { MouseSwapped = false };
        using var service = new CapriPrankService(adapter, new Random(42));

        bool started = service.TryStartPrank(CapriPrankType.MouseInversion, null, out var result);

        Assert.True(started);
        Assert.Equal(CapriPrankType.MouseInversion, result.Type);
        Assert.InRange(result.Duration.TotalSeconds, 5, 13);
        Assert.True(adapter.MouseSwapped);

        service.RestoreAll();
        Assert.False(adapter.MouseSwapped);
    }

    [Fact]
    public void TryStartPrank_ScreenFlip_Flips180AndRestoresOriginalOrientation()
    {
        var adapter = new FakePrankSystemAdapter { ScreenOrientation = 0 };
        using var service = new CapriPrankService(adapter, new Random(42));

        bool started = service.TryStartPrank(CapriPrankType.ScreenFlip, @"\\.\DISPLAY1", out var result);

        Assert.True(started);
        Assert.Equal(CapriPrankType.ScreenFlip, result.Type);
        Assert.InRange(result.Duration.TotalSeconds, 5, 13);
        Assert.Equal(2u, adapter.ScreenOrientation);
        Assert.Equal(@"\\.\DISPLAY1", adapter.LastMonitorDeviceName);

        service.RestoreAll();
        Assert.Equal(0u, adapter.ScreenOrientation);
        Assert.Equal(1, adapter.ScreenRestoreCalls);
    }

    [Fact]
    public void TryStartPrank_DisableTaskManager_DisablesAndCanBeEnabledManually()
    {
        var adapter = new FakePrankSystemAdapter { TaskManagerDisabled = false };
        using var service = new CapriPrankService(adapter, new Random(42));
        bool? lastEventState = null;
        service.TaskManagerStateChanged += state => lastEventState = state;

        bool started = service.TryStartPrank(CapriPrankType.DisableTaskManager, null, out var result);

        Assert.True(started);
        Assert.Equal(CapriPrankType.DisableTaskManager, result.Type);
        Assert.InRange(result.Duration.TotalMinutes, 1, 10);
        Assert.True(adapter.TaskManagerDisabled);
        Assert.True(lastEventState);

        Assert.True(service.EnableTaskManager());
        Assert.False(adapter.TaskManagerDisabled);
        Assert.False(lastEventState);
    }

    [Fact]
    public void TryStartPrank_Winlocker_GeneratesRandomPasswordWithoutCountdownAndClosesOnRestore()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));
        var passwords = new System.Collections.Generic.List<string>();
        int closeCalls = 0;

        service.WinlockerRequested += (_, password) => passwords.Add(password);
        service.WinlockerCloseRequested += () => closeCalls++;

        bool started = service.TryStartPrank(CapriPrankType.Winlocker, null, out var result);
        Assert.True(started);
        Assert.Equal(CapriPrankType.Winlocker, result.Type);
        Assert.Equal(TimeSpan.Zero, result.Duration);
        Assert.Single(passwords);
        Assert.False(string.IsNullOrWhiteSpace(passwords[0]));
        Assert.False(service.TryStartPrank(CapriPrankType.Winlocker, null, out _));

        service.RestoreAll();
        Assert.Equal(1, closeCalls);

        Assert.True(service.TryStartPrank(CapriPrankType.Winlocker, null, out _));
        Assert.Equal(2, passwords.Count);
        Assert.NotEqual(passwords[0], passwords[1]);
    }

    [Fact]
    public void WinlockerBreachGame_CompletesAllFourRoundsAndResetsToRoundOneOnMiss()
    {
        var game = new WinlockerBreachGame(new Random(7));
        Assert.Equal(1, game.CurrentRound);
        Assert.Equal(4, game.TotalRounds);
        Assert.Equal(4, game.CurrentSequence.Count);

        // Проходим 1-й раунд и ошибаемся во 2-м раунде — прогресс должен сброситься на 1-й раунд
        foreach (int node in System.Linq.Enumerable.ToArray(game.CurrentSequence))
        {
            game.SubmitNode(node);
        }
        Assert.Equal(2, game.CurrentRound);
        Assert.Equal(5, game.CurrentSequence.Count);

        int wrongNode = (game.CurrentSequence[0] + 1) % WinlockerBreachGame.NodeCount;
        Assert.Equal(BreachStepResult.Miss, game.SubmitNode(wrongNode));
        Assert.Equal(0, game.InputIndex);
        Assert.Equal(1, game.CurrentRound);
        Assert.Equal(4, game.CurrentSequence.Count);

        for (int round = 1; round <= 4; round++)
        {
            Assert.Equal(round, game.CurrentRound);
            int expectedLength = round + 3;
            Assert.Equal(expectedLength, game.CurrentSequence.Count);

            var seq = System.Linq.Enumerable.ToArray(game.CurrentSequence);
            for (int i = 0; i < seq.Length; i++)
            {
                BreachStepResult step = game.SubmitNode(seq[i]);
                if (i < seq.Length - 1)
                    Assert.Equal(BreachStepResult.Hit, step);
                else if (round < 4)
                    Assert.Equal(BreachStepResult.RoundCleared, step);
                else
                    Assert.Equal(BreachStepResult.GameWon, step);
            }
        }

        Assert.True(game.IsCompleted);
        Assert.Equal(BreachStepResult.Ignored, game.SubmitNode(0));
    }

    [Fact]
    public void GetPrankPhrase_ReturnsNonEmptyPhraseForAllPrankTypes()
    {
        var rng = new Random(1);
        foreach (CapriPrankType type in Enum.GetValues<CapriPrankType>())
        {
            string phrase = CapriPhrases.GetPrankPhrase(type, rng);
            Assert.False(string.IsNullOrWhiteSpace(phrase));
        }
    }

    [Fact]
    public void SetOptions_WhenMasterDisabled_BlocksPranksAndRestoresActive()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(1));

        Assert.True(service.TryStartPrank(CapriPrankType.MouseInversion, null, out _));
        Assert.True(adapter.MouseSwapped);

        service.SetOptions(new ProjectCapricorn.Models.PrankOptions(false, true, true, true, true));

        Assert.False(adapter.MouseSwapped);
        Assert.False(service.TryStartPrank(CapriPrankType.MouseInversion, null, out _));
        Assert.False(service.TryTriggerRandomPrank(null, out _));
    }

    [Fact]
    public void SetOptions_WhenSpecificPrankDisabled_BlocksOnlyDisabledPrank()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(1));

        service.SetOptions(new ProjectCapricorn.Models.PrankOptions(
            Enabled: true,
            MouseInversionEnabled: false,
            ScreenFlipEnabled: true,
            DisableTaskManagerEnabled: false,
            WinlockerEnabled: false));

        Assert.False(service.TryStartPrank(CapriPrankType.MouseInversion, null, out _));
        Assert.False(service.TryStartPrank(CapriPrankType.DisableTaskManager, null, out _));
        Assert.False(service.TryStartPrank(CapriPrankType.Winlocker, null, out _));
        Assert.True(service.TryStartPrank(CapriPrankType.ScreenFlip, @"\\.\DISPLAY1", out var result));
        Assert.Equal(CapriPrankType.ScreenFlip, result.Type);
    }

    [Fact]
    public void GetUpdateNotification_ReturnsValidNotificationContainingTag()
    {
        var rng = new Random(0);
        var titles = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 30; i++)
        {
            (string title, string message) = CapriPhrases.GetUpdateNotification("v1.1.0-release", rng);
            Assert.Contains("v1.1.0-release", title);
            Assert.Contains("v1.1.0-release", message);
            titles.Add(title);
        }

        Assert.Equal(5, titles.Count);
    }

    [Fact]
    public void TryStartPrank_KeyboardAndMouseLock_UseExpectedDurationsAndRestore()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));

        Assert.True(service.TryStartPrank(CapriPrankType.KeyboardLock, null, out var kbResult));
        Assert.InRange(kbResult.Duration.TotalSeconds, 7, 11);
        Assert.True(adapter.KeyboardLocked);

        Assert.True(service.TryStartPrank(CapriPrankType.MouseLock, null, out var mouseResult));
        Assert.InRange(mouseResult.Duration.TotalSeconds, 3, 17);
        Assert.True(adapter.MouseLocked);

        service.RestoreAll();
        Assert.False(adapter.KeyboardLocked);
        Assert.False(adapter.MouseLocked);
    }

    [Fact]
    public void TryStartPrank_DisconnectInternetAndMuteSound_Use3To17sAndRestore()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));

        Assert.True(service.TryStartPrank(CapriPrankType.DisconnectInternet, null, out var netResult));
        Assert.InRange(netResult.Duration.TotalSeconds, 3, 17);
        Assert.True(adapter.InternetDisconnected);

        Assert.True(service.TryStartPrank(CapriPrankType.MuteSound, null, out var muteResult));
        Assert.InRange(muteResult.Duration.TotalSeconds, 3, 17);
        Assert.True(adapter.AudioMuted);

        service.RestoreAll();
        Assert.False(adapter.InternetDisconnected);
        Assert.False(adapter.AudioMuted);
    }

    [Theory]
    [InlineData(CapriPrankType.CrashSpotify, "Spotify")]
    [InlineData(CapriPrankType.CrashSteam, "steam")]
    [InlineData(CapriPrankType.CrashDiscord, "Discord")]
    [InlineData(CapriPrankType.CrashBrowser, "chrome")]
    public void TryStartPrank_CrashApp_TargetsExpectedProcessNames(CapriPrankType prankType, string expectedProcess)
    {
        var adapter = new FakePrankSystemAdapter { CrashResult = true };
        using var service = new CapriPrankService(adapter, new Random(42));

        Assert.True(service.TryStartPrank(prankType, null, out var result));
        Assert.Equal(prankType, result.Type);
        Assert.Equal(TimeSpan.Zero, result.Duration);
        Assert.Contains(expectedProcess, adapter.LastCrashedProcesses);
    }

    [Fact]
    public void TryStartPrank_FakeSystemErrorsAndBrowserSearch_WorkAndCanBeDisabled()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));

        Assert.True(service.TryStartPrank(CapriPrankType.FakeSystemErrors, null, out var errResult));
        Assert.Equal(TimeSpan.Zero, errResult.Duration);
        Assert.InRange(adapter.ShownFakeErrors.Count, 3, 4);

        Assert.True(service.TryStartPrank(CapriPrankType.BrowserSearch, null, out var searchResult));
        Assert.Equal(TimeSpan.Zero, searchResult.Duration);
        Assert.StartsWith("https://www.google.com/search?q=", adapter.LastOpenedUrl);

        service.RestoreAll();
        Assert.Equal(1, adapter.FakeErrorsClosedCalls);

        service.SetOptions(new ProjectCapricorn.Models.PrankOptions(
            Enabled: true,
            MouseInversionEnabled: true,
            ScreenFlipEnabled: true,
            DisableTaskManagerEnabled: true,
            WinlockerEnabled: true,
            FakeSystemErrorsEnabled: false,
            BrowserSearchEnabled: false));
        Assert.False(service.TryStartPrank(CapriPrankType.FakeSystemErrors, null, out _));
        Assert.False(service.TryStartPrank(CapriPrankType.BrowserSearch, null, out _));
    }

    [Fact]
    public void TryStartPrank_KeyboardLayoutSwap_SwapsAndRestoresOnRestoreAll()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));

        Assert.True(service.TryStartPrank(CapriPrankType.KeyboardLayoutSwap, null, out var result));
        Assert.Equal(CapriPrankType.KeyboardLayoutSwap, result.Type);
        Assert.InRange(result.Duration.TotalSeconds, 11, 37);
        Assert.True(adapter.KeyboardLayoutsSwapped);

        // Повторный запуск пока пранк активен не допускается.
        Assert.False(service.TryStartPrank(CapriPrankType.KeyboardLayoutSwap, null, out _));

        service.RestoreAll();
        Assert.False(adapter.KeyboardLayoutsSwapped);
        Assert.Equal(1, adapter.KeyboardLayoutsRestoreCalls);

        service.SetOptions(new ProjectCapricorn.Models.PrankOptions(
            Enabled: true,
            MouseInversionEnabled: true,
            ScreenFlipEnabled: true,
            DisableTaskManagerEnabled: true,
            WinlockerEnabled: true,
            KeyboardLayoutEnabled: false));
        Assert.False(service.TryStartPrank(CapriPrankType.KeyboardLayoutSwap, null, out _));
    }
}
