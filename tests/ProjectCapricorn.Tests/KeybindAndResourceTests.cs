using System.Diagnostics;
using System.Runtime;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Tests;

public class KeybindAndResourceTests
{
    [Fact]
    public void AppSettings_Defaults_HaveEcoOffAndDefaultKeybinds()
    {
        var settings = new AppSettings();
        Assert.False(settings.ResourceLimitEnabled);
        Assert.NotNull(settings.Keybinds);
        AssertDefaultKeybinds(settings.Keybinds);
    }

    private static void AssertDefaultKeybinds(List<SettingKeybind> keybinds)
    {
        var modifiers = ModifierKeys.Control | ModifierKeys.Alt;
        Assert.Equal(4, keybinds.Count);
        Assert.Equal(
            [BindableSetting.ResourceLimit, BindableSetting.DiscordRpc, BindableSetting.FocusMode, BindableSetting.OpenPlanner],
            keybinds.Select(b => b.Setting).ToArray());
        Assert.All(keybinds, bind => Assert.Equal(modifiers, bind.Modifiers));
        Assert.Equal([Key.Space, Key.A, Key.Z, Key.P], keybinds.Select(b => b.Key).ToArray());
        Assert.Equal(4, keybinds.Select(b => b.Id).Distinct().Count());
        Assert.All(keybinds, bind => Assert.NotEqual(Guid.Empty, bind.Id));
    }

    [Theory]
    [InlineData(ModifierKeys.Control | ModifierKeys.Shift, Key.E, "Ctrl + Shift + E")]
    [InlineData(ModifierKeys.Alt, Key.F9, "Alt + F9")]
    [InlineData(ModifierKeys.None, Key.F10, "F10")]
    [InlineData(ModifierKeys.Control, Key.D1, "Ctrl + 1")]
    public void KeybindFormatter_FormatHotkey_FormatsReadableString(ModifierKeys modifiers, Key key, string expected)
    {
        Assert.Equal(expected, KeybindFormatter.FormatHotkey(modifiers, key));
    }

    [Fact]
    public void GlobalHotkeyService_TryConvertToWin32_ValidatesAndConvertsKeys()
    {
        Assert.False(GlobalHotkeyService.TryConvertToWin32(ModifierKeys.Control, Key.None, out _, out _));
        Assert.False(GlobalHotkeyService.TryConvertToWin32(ModifierKeys.Control, Key.LeftCtrl, out _, out _));

        bool ok = GlobalHotkeyService.TryConvertToWin32(
            ModifierKeys.Control | ModifierKeys.Shift,
            Key.E,
            out uint fsModifiers,
            out uint vk);

        Assert.True(ok);
        Assert.Equal(0x0002u | 0x0004u, fsModifiers);
        Assert.Equal((uint)KeyInterop.VirtualKeyFromKey(Key.E), vk);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void SuppressedEffects_CloseWindowOnce(bool focus, bool eco, bool fullscreen)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                WindowAnimationHelper.IsFocusModeSuppressed = focus;
                WindowAnimationHelper.IsLowResourceMode = eco;
                WindowAnimationHelper.IsFullscreenSuppressed = fullscreen;
                var window = new Window();
                new WindowInteropHelper(window).EnsureHandle();
                int closing = 0, closed = 0;
                window.Closing += (_, _) => closing++;
                window.Closed += (_, _) => closed++;
                WindowAnimationHelper.AttachGlitchAnimations(window, new(), new());
                window.Close();
                Assert.Equal(1, closing);
                Assert.Equal(1, closed);
            }
            catch (Exception ex) { error = ex; }
            finally
            {
                WindowAnimationHelper.IsFocusModeSuppressed = false;
                WindowAnimationHelper.IsLowResourceMode = false;
                WindowAnimationHelper.IsFullscreenSuppressed = false;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(error);
    }

    // Интеграционный: реально меняет приоритет и EcoQoS тест-процесса, поэтому по умолчанию пропускается.
    [Fact]
    [Trait("Category", "Integration")]
    public void ResourceLimiterService_Apply_TogglesPriorityAndRestoresOriginal()
    {
        if (!IntegrationTestGate.IsOptedIn) return;

        var limiter = new ResourceLimiterService();
        using var process = Process.GetCurrentProcess();
        var originalPriority = process.PriorityClass;
        var originalLatency = GCSettings.LatencyMode;

        try
        {
            process.PriorityClass = ProcessPriorityClass.Normal;
            limiter.Apply(true);
            limiter.Apply(true);
            Assert.True(limiter.IsEnabled);
            process.Refresh();
            Assert.Equal(ProcessPriorityClass.BelowNormal, process.PriorityClass);
            Assert.Equal(GCLatencyMode.SustainedLowLatency, GCSettings.LatencyMode);

            limiter.Apply(false);
            Assert.False(limiter.IsEnabled);
            process.Refresh();
            Assert.Equal(ProcessPriorityClass.Normal, process.PriorityClass);
            Assert.Equal(originalLatency, GCSettings.LatencyMode);

            process.PriorityClass = ProcessPriorityClass.Idle;
            limiter.Apply(true);
            process.Refresh();
            Assert.Equal(ProcessPriorityClass.Idle, process.PriorityClass);
            limiter.Apply(false);
            process.Refresh();
            Assert.Equal(ProcessPriorityClass.Idle, process.PriorityClass);
        }
        finally
        {
            try { process.PriorityClass = originalPriority; } catch { }
            try { GCSettings.LatencyMode = originalLatency; } catch { }
        }
    }

    [Fact]
    public void GlobalHotkeyService_SyncHotkeysBeforeAttach_AppliesWhenAttached()
    {
        Exception? threadError = null;
        var thread = new Thread(() =>
        {
            try
            {
                var window1 = new Window();
                var window2 = new Window();
                new WindowInteropHelper(window1).EnsureHandle();
                new WindowInteropHelper(window2).EnsureHandle();

                var validBind = new SettingKeybind
                {
                    Setting = BindableSetting.SoundEnabled,
                    Modifiers = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift,
                    Key = Key.F12
                };
                var invalidBind = new SettingKeybind
                {
                    Setting = BindableSetting.MusicIsland,
                    Modifiers = ModifierKeys.Control,
                    Key = Key.None
                };
                var duplicateBind = new SettingKeybind
                {
                    Setting = BindableSetting.BatteryIsland,
                    Modifiers = validBind.Modifiers,
                    Key = validBind.Key
                };

                // Фейковый глобальный реестр комбинаций: настоящие RegisterHotKey в тестах не вызываются,
                // повторная регистрация той же комбинации падает, как в Win32.
                var byId = new Dictionary<int, (uint Modifiers, uint Vk)>();
                Func<IntPtr, int, uint, uint, bool> fakeRegister = (_, id, modifiers, vk) =>
                {
                    if (byId.Values.Contains((modifiers, vk))) return false;
                    byId[id] = (modifiers, vk);
                    return true;
                };
                Func<IntPtr, int, bool> fakeUnregister = (_, id) => byId.Remove(id);

                using var service1 = new GlobalHotkeyService(fakeRegister, fakeUnregister);
                using var service2 = new GlobalHotkeyService(fakeRegister, fakeUnregister);

                // Симуляция порядка запуска в App.xaml.cs: SyncHotkeys до Attach
                service1.SyncHotkeys([validBind, invalidBind]);
                Assert.Empty(service1.FailedBindIds);

                service1.Attach(window1);
                Assert.DoesNotContain(validBind.Id, service1.FailedBindIds);
                Assert.Contains(invalidBind.Id, service1.FailedBindIds);

                // Комбинация уже занята в «глобальном» реестре service1 — service2 должен получить ошибку.
                service2.SyncHotkeys([duplicateBind]);
                service2.Attach(window2);
                Assert.Contains(duplicateBind.Id, service2.FailedBindIds);

                window1.Close();
                window2.Close();
            }
            catch (Exception ex)
            {
                threadError = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(threadError);
    }
}
