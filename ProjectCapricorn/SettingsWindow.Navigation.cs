using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_isCapturingKeybind)
        {
            HandleKeybindCapture(e);
            return;
        }

        if (Keyboard.FocusedElement is ComboBox combo && combo.IsDropDownOpen) return;

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _sound?.Play(SoundEffect.UiClick);
            RequestWindowClose();
            return;
        }

        if (Keyboard.FocusedElement is TabItem)
        {
            HandleTabItemKeyDown(e);
            return;
        }

        HandleContentKeyDown(e);
    }

    private void HandleTabItemKeyDown(KeyEventArgs e)
    {
        int count = SettingsTabControl.Items.Count;
        if (count == 0) return;

        if (e.Key is Key.Up or Key.Down)
        {
            int delta = e.Key == Key.Down ? 1 : -1;
            SettingsTabControl.SelectedIndex = (SettingsTabControl.SelectedIndex + delta + count) % count;
            Dispatcher.BeginInvoke(() => (SettingsTabControl.SelectedItem as UIElement)?.Focus());
            e.Handled = true;
        }
        else if (e.Key is Key.Right or Key.Enter)
        {
            if (SettingsTabControl.SelectedContent is UIElement content)
            {
                content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                _sound?.Play(SoundEffect.UiTick);
            }
            e.Handled = true;
        }
    }

    private void HandleContentKeyDown(KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is not DependencyObject focused) return;

        if (e.Key is Key.Up or Key.Down && focused is not Slider)
        {
            var direction = e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous;
            (focused as UIElement)?.MoveFocus(new TraversalRequest(direction));
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Right && focused is Button)
        {
            (focused as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Left && focused is not Slider)
        {
            if (focused is Button btn && ReferenceEquals(btn.Name, "ExitButton"))
            {
                (focused as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
            }
            else
            {
                (SettingsTabControl.SelectedItem as UIElement)?.Focus();
            }
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (focused is CheckBox checkBox)
            {
                checkBox.IsChecked = !(checkBox.IsChecked == true);
                e.Handled = true;
            }
            else if (focused is ComboBox comboBox)
            {
                comboBox.IsDropDownOpen = true;
                e.Handled = true;
            }
        }
    }
}
