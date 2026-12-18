using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Navigation;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public sealed record HelpCommandItem(string Name, string Aliases, string Description, string? Example = null)
{
    public string AliasesText => $"Псевдонимы: {Aliases}";
    public bool HasExample => !string.IsNullOrWhiteSpace(Example);
    public IReadOnlyList<string> AliasTokens =>
        Aliases.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record HelpCommandCategory(string Title, IReadOnlyList<HelpCommandItem> Commands)
{
    public string CountBadge => $"{Commands.Count} CMD";
}

public partial class HelpWindow : Window, IDisposable
{
    private readonly ISoundPlayer? _sound;
    private readonly IUpdateService _updateService;
    private readonly IExternalUrlOpenerService _urlOpener;
    private CancellationTokenSource? _versionsCts;
    private bool _versionsLoaded;
    private bool _isLoadingVersions;
    private bool _disposed;

    public HelpWindow(ISoundPlayer? sound, IUpdateService updateService, IExternalUrlOpenerService urlOpener)
    {
        ArgumentNullException.ThrowIfNull(updateService);
        ArgumentNullException.ThrowIfNull(urlOpener);
        InitializeComponent();
        _sound = sound;
        _updateService = updateService;
        _urlOpener = urlOpener;
        CategoriesItemsControl.ItemsSource = GetCategories();
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, RootContentGrid);
    }

    private static readonly JsonSerializerOptions HelpJsonOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly Lazy<IReadOnlyList<HelpCommandCategory>> CachedCategories = new(LoadCategories);

    public static IReadOnlyList<HelpCommandCategory> GetCategories() => CachedCategories.Value;

    private static List<HelpCommandCategory> LoadCategories()
    {
        const string resourceSuffix = ".Assets.Data.help_commands.json";
        Assembly assembly = typeof(HelpWindow).Assembly;
        string? resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(resourceSuffix, StringComparison.OrdinalIgnoreCase));
        if (resourceName is null)
        {
            throw new InvalidOperationException($"Не найден встроенный ресурс команд справки ({resourceSuffix}).");
        }

        using Stream? stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Не удалось открыть поток ресурса {resourceName}.");
        }

        var categories = JsonSerializer.Deserialize<List<HelpCommandCategory>>(stream, HelpJsonOptions);
        return categories ?? [];
    }



    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }

        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
        {
            var scrollViewer = FindVisibleScrollViewer();
            if (scrollViewer == null) return;

            switch (e.Key)
            {
                case Key.Up: scrollViewer.LineUp(); break;
                case Key.Down: scrollViewer.LineDown(); break;
                case Key.PageUp: scrollViewer.PageUp(); break;
                case Key.PageDown: scrollViewer.PageDown(); break;
                case Key.Home: scrollViewer.ScrollToHome(); break;
                case Key.End: scrollViewer.ScrollToEnd(); break;
            }

            e.Handled = true;
        }
    }

    private ScrollViewer? FindVisibleScrollViewer()
    {
        foreach (var candidate in FindVisuals<ScrollViewer>(this))
        {
            if (candidate.ActualHeight > 0) return candidate;
        }

        return null;
    }

    private static IEnumerable<T> FindVisuals<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed) yield return typed;
            foreach (var descendant in FindVisuals<T>(child)) yield return descendant;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        Close();
    }

    private void CategoryExpander_Toggled(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (sender is Expander expander) AnimateExpanderSite(expander);
    }

    private void Expander_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Expander expander) SyncExpanderSite(expander);
    }

    private void HelpTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, HelpTabControl)) return;
        if (IsLoaded) _sound?.Play(SoundEffect.TabSwitch);
        if (IsLoaded && HelpTabControl.SelectedContent is UIElement content)
        {
            WindowAnimationHelper.PlayContentEnter(content);
        }

        if (ReferenceEquals(HelpTabControl.SelectedItem, VersionsTabItem) && !_versionsLoaded && !_isLoadingVersions)
        {
            _ = LoadVersionsAsync();
        }
    }

    private void RetryVersionsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (!_isLoadingVersions)
        {
            _ = LoadVersionsAsync();
        }
    }

    private async Task LoadVersionsAsync()
    {
        _isLoadingVersions = true;
        _versionsCts?.Cancel();
        _versionsCts?.Dispose();
        _versionsCts = new CancellationTokenSource();
        CancellationToken ct = _versionsCts.Token;

        VersionsStatusPanel.Visibility = Visibility.Visible;
        RetryVersionsButton.Visibility = Visibility.Collapsed;
        VersionsStatusText.Foreground = CapriPalette.ElectricBlue;
        VersionsStatusText.Text = "Загрузка списка релизов с GitHub…";

        try
        {
            IReadOnlyList<ReleaseHistoryItem> releases = await _updateService.GetReleaseHistoryAsync(App.AppVersion, ct);
            if (_disposed) return;

            ReleasesItemsControl.ItemsSource = releases;
            _versionsLoaded = true;
            if (releases.Count == 0)
            {
                VersionsStatusText.Text = "Опубликованные релизы не найдены.";
            }
            else
            {
                VersionsStatusPanel.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (_disposed) return;
            VersionsStatusText.Foreground = CapriPalette.HazardRed;
            VersionsStatusText.Text = $"Не удалось загрузить релизы: {ex.Message}";
            RetryVersionsButton.Visibility = Visibility.Visible;
        }
        finally
        {
            _isLoadingVersions = false;
        }
    }

    private void ReleaseExpander_Toggled(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (sender is Expander expander) AnimateExpanderSite(expander);
    }

    // Начальное состояние (например, текущий релиз сразу раскрыт): без анимации.
    private void SyncExpanderSite(Expander expander)
    {
        if (expander.Template.FindName("ExpandSite", expander) is not ContentPresenter site) return;
        site.BeginAnimation(FrameworkElement.HeightProperty, null);
        site.BeginAnimation(UIElement.OpacityProperty, null);
        site.ClearValue(FrameworkElement.HeightProperty);
        site.Opacity = 1.0;
        site.Visibility = expander.IsExpanded ? Visibility.Visible : Visibility.Collapsed;
    }

    // Высота ExpandSite анимируется от измеренной: список раскрывается, а не прыгает.
    private void AnimateExpanderSite(Expander expander)
    {
        if (expander.Template.FindName("ExpandSite", expander) is not ContentPresenter site) return;

        if (WindowAnimationHelper.AreEffectsSuppressed)
        {
            SyncExpanderSite(expander);
            return;
        }

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        if (expander.IsExpanded)
        {
            site.Visibility = Visibility.Visible;
            double width = expander.ActualWidth > 32 ? expander.ActualWidth - 32 : 600;
            site.Measure(new Size(width, double.PositiveInfinity));
            double target = site.DesiredSize.Height;
            if (target <= 0) return;

            var height = new DoubleAnimation(0.0, target, TimeSpan.FromMilliseconds(180)) { EasingFunction = easeOut };
            height.Completed += (_, _) =>
            {
                if (!expander.IsExpanded) return;
                site.BeginAnimation(FrameworkElement.HeightProperty, null);
                site.ClearValue(FrameworkElement.HeightProperty);
                site.BeginAnimation(UIElement.OpacityProperty, null);
                site.Opacity = 1.0;
            };
            site.Height = 0;
            site.BeginAnimation(FrameworkElement.HeightProperty, height);
            site.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(160)) { EasingFunction = easeOut });
        }
        else
        {
            double current = site.ActualHeight > 0 ? site.ActualHeight : site.DesiredSize.Height;
            if (current <= 0)
            {
                SyncExpanderSite(expander);
                return;
            }

            var height = new DoubleAnimation(current, 0.0, TimeSpan.FromMilliseconds(150))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn },
            };
            height.Completed += (_, _) =>
            {
                if (expander.IsExpanded) return;
                site.Visibility = Visibility.Collapsed;
                site.BeginAnimation(FrameworkElement.HeightProperty, null);
                site.ClearValue(FrameworkElement.HeightProperty);
                site.BeginAnimation(UIElement.OpacityProperty, null);
                site.Opacity = 1.0;
            };
            site.BeginAnimation(FrameworkElement.HeightProperty, height);
            site.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(150)));
        }
    }

    private void OnReleaseNotesNavigate(object sender, RequestNavigateEventArgs e)
    {
        if (e.Uri.Scheme != Uri.UriSchemeHttp && e.Uri.Scheme != Uri.UriSchemeHttps) return;
        _urlOpener.Open(e.Uri.AbsoluteUri);
        e.Handled = true;
    }

    private void ReleaseNotesBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is RichTextBox box && !Equals(box.Tag, "url-navigation-attached"))
        {
            box.Tag = "url-navigation-attached";
            box.AddHandler(
                Hyperlink.RequestNavigateEvent,
                new RequestNavigateEventHandler(OnReleaseNotesNavigate));
        }

        RenderReleaseNotes(sender);
    }

    private void ReleaseNotesBox_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        RenderReleaseNotes(sender);
    }

    private static void RenderReleaseNotes(object sender)
    {
        if (sender is RichTextBox box && box.DataContext is ReleaseHistoryItem item)
        {
            box.Document = MarkdownFlowDocumentRenderer.Render(item.ReleaseNotes);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _versionsCts?.Cancel();
        _versionsCts?.Dispose();
        _versionsCts = null;
        GC.SuppressFinalize(this);
    }
}