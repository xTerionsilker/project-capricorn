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
        public string? LastMonitorDeviceName { get; private set; }
        public int MouseSetCalls { get; private set; }
        public int ScreenFlipCalls { get; private set; }
        public int ScreenRestoreCalls { get; private set; }
        public int TaskMgrSetCalls { get; private set; }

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
    public void TryStartPrank_Winlocker_GeneratesRandomPasswordWith10To30sDurationAndClosesOnRestore()
    {
        var adapter = new FakePrankSystemAdapter();
        using var service = new CapriPrankService(adapter, new Random(42));
        var passwords = new System.Collections.Generic.List<string>();
        TimeSpan capturedDuration = default;
        int closeCalls = 0;

        service.WinlockerRequested += (_, duration, password) =>
        {
            capturedDuration = duration;
            passwords.Add(password);
        };
        service.WinlockerCloseRequested += () => closeCalls++;

        bool started = service.TryStartPrank(CapriPrankType.Winlocker, null, out var result);
        Assert.True(started);
        Assert.Equal(CapriPrankType.Winlocker, result.Type);
        Assert.InRange(result.Duration.TotalSeconds, 10, 30);
        Assert.Equal(result.Duration, capturedDuration);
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
    public void GetPrankPhrase_ReturnsNonEmptyPhraseForAllPrankTypes()
    {
        var rng = new Random(1);
        foreach (CapriPrankType type in Enum.GetValues<CapriPrankType>())
        {
            string phrase = CapriPhrases.GetPrankPhrase(type, rng);
            Assert.False(string.IsNullOrWhiteSpace(phrase));
        }
    }
}
