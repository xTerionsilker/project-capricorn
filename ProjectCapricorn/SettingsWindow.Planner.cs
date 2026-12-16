using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private sealed record ReminderListItem(Guid Id, string Title, string WhenLabel);
    private sealed record CalendarDayListItem(Guid Id, string Title, string Detail);

    private static readonly int[] CalendarDurationOptionsMinutes = [30, 60, 120, 240];
    private static readonly string[] CalendarDurationLabels = ["30 минут", "1 час", "2 часа", "4 часа"];
    private static readonly int[] CalendarRemindOptionsMinutes = [0, 5, 15, 30, 60, 1440];
    private static readonly string[] CalendarRemindLabels =
        ["В момент начала", "За 5 минут", "За 15 минут", "За 30 минут", "За 1 час", "За 1 день"];
    private static readonly CalendarRecurrence[] AllowedCalendarRecurrences =
        [CalendarRecurrence.None, CalendarRecurrence.Daily, CalendarRecurrence.Weekly, CalendarRecurrence.Monthly];

    private readonly IReminderService? _reminders;
    private readonly ICalendarService? _calendar;
    private Guid? _editingReminderId;
    private Guid? _editingEventId;
    private DateTime _calendarMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private DateTime _selectedCalendarDate = DateTime.Today;

    public void SelectTabIndex(int index)
    {
        if (index < 0 || index >= SettingsTabControl.Items.Count) return;
        SettingsTabControl.SelectedIndex = index;
        RefreshPlannerLists();
    }

    private void InitializePlannerTab()
    {
        CalendarDurationComboBox.ItemsSource = CalendarDurationLabels;
        CalendarDurationComboBox.SelectedIndex = 1;
        CalendarRecurrenceComboBox.ItemsSource = AllowedCalendarRecurrences.Select(CalendarRecurrenceInfo.GetLabel).ToArray();
        CalendarRecurrenceComboBox.SelectedIndex = 0;
        CalendarRemindComboBox.ItemsSource = CalendarRemindLabels;
        CalendarRemindComboBox.SelectedIndex = 2;

        DateTime defaultReminder = DateTime.Now.AddHours(1);
        SetReminderEditorDateTime(defaultReminder);
        DateTime defaultEvent = DateTime.Today.AddHours(18);
        SetCalendarEditorDateTime(_selectedCalendarDate, defaultEvent.TimeOfDay);

        if (_reminders is not null) _reminders.Changed += OnPlannerServiceChanged;
        if (_calendar is not null) _calendar.Changed += OnPlannerServiceChanged;

        RefreshPlannerLists();
    }

    private void OnPlannerServiceChanged()
    {
        if (Dispatcher.CheckAccess())
        {
            RefreshPlannerLists();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(RefreshPlannerLists));
        }
    }

    private void RefreshPlannerLists()
    {
        RefreshRemindersList();
        RefreshCalendarView();
    }

    private void RefreshRemindersList()
    {
        if (_reminders is null)
        {
            ReminderList.ItemsSource = Array.Empty<ReminderListItem>();
            EmptyRemindersText.Visibility = Visibility.Visible;
            EmptyRemindersText.Text = "Планировщик недоступен в этом окне.";
            return;
        }

        DateTime now = DateTime.Now;
        var items = _reminders.GetAll()
            .Select(item => new ReminderListItem(
                item.Id,
                item.Title,
                $"{PlannerTextFormatter.FormatWhen(item.EffectiveDueAt, now)} · {PlannerTextFormatter.FormatRelative(item.EffectiveDueAt, now)}"))
            .ToList();
        ReminderList.ItemsSource = items;
        EmptyRemindersText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshCalendarView()
    {
        if (_calendar is null)
        {
            CalendarGrid.Children.Clear();
            CalendarDayList.ItemsSource = Array.Empty<CalendarDayListItem>();
            CalendarMonthTitle.Text = _calendarMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
            EmptyCalendarDayText.Visibility = Visibility.Visible;
            EmptyCalendarDayText.Text = "Планировщик недоступен в этом окне.";
            return;
        }

        BuildCalendarGrid();
        RefreshCalendarDayList();
    }

    private void BuildCalendarGrid()
    {
        CalendarGrid.Children.Clear();
        CalendarMonthTitle.Text = _calendarMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        DateTime firstOfMonth = _calendarMonth;
        int offset = ((int)firstOfMonth.DayOfWeek + 6) % 7;
        DateTime gridStart = firstOfMonth.AddDays(-offset);
        DateTime today = DateTime.Today;

        for (int i = 0; i < 42; i++)
        {
            DateTime date = gridStart.AddDays(i);
            IReadOnlyList<CalendarOccurrence> dayOccurrences = _calendar!.GetOccurrences(
                date, date.AddDays(1).AddTicks(-1));

            var content = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
            var dayText = new TextBlock
            {
                Text = date.Day.ToString(CultureInfo.CurrentCulture),
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 11.5,
                FontWeight = date == today ? FontWeights.Bold : FontWeights.Normal
            };
            content.Children.Add(dayText);

            var dotsText = new TextBlock
            {
                Text = dayOccurrences.Count == 0 ? " " : new string('•', Math.Min(dayOccurrences.Count, 3)),
                HorizontalAlignment = HorizontalAlignment.Center,
                FontSize = 10,
                Foreground = CapriPalette.NeonGreen
            };
            content.Children.Add(dotsText);

            var button = new Button
            {
                Content = content,
                Height = 36,
                Margin = new Thickness(1),
                Padding = new Thickness(0),
                Tag = date,
                Cursor = System.Windows.Input.Cursors.Hand,
                Style = (Style)FindResource("CyberActionButtonPlainStyle")
            };
            AutomationProperties.SetName(button, date.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture));
            button.Click += CalendarDayButton_Click;

            if (date.Month != _calendarMonth.Month)
            {
                button.Opacity = 0.45;
            }

            if (date == today)
            {
                button.BorderBrush = CapriPalette.NeonGreen;
                button.BorderThickness = new Thickness(1.5);
                dayText.Foreground = CapriPalette.NeonGreen;
            }
            else if (date == _selectedCalendarDate)
            {
                button.BorderBrush = CapriPalette.ElectricBlue;
                button.BorderThickness = new Thickness(1.5);
                dayText.Foreground = CapriPalette.GhostWhite;
            }
            else
            {
                dayText.Foreground = CapriPalette.GhostWhite;
            }

            CalendarGrid.Children.Add(button);
        }
    }

    private void RefreshCalendarDayList()
    {
        CalendarDayTitle.Text = $"[СОБЫТИЯ] {_selectedCalendarDate:dd.MM.yyyy}";
        if (_calendar is null) return;

        DateTime now = DateTime.Now;
        var items = _calendar.GetOccurrences(
                _selectedCalendarDate, _selectedCalendarDate.AddDays(1).AddTicks(-1))
            .Select(occurrence => new CalendarDayListItem(
                occurrence.Event.Id,
                occurrence.Event.Title,
                FormatCalendarDayDetail(occurrence, now)))
            .ToList();
        CalendarDayList.ItemsSource = items;
        EmptyCalendarDayText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyCalendarDayText.Text = "В этот день событий нет. Создайте событие в редакторе ниже.";
    }

    private static string FormatCalendarDayDetail(CalendarOccurrence occurrence, DateTime now)
    {
        CalendarEvent item = occurrence.Event;
        string range = $"{occurrence.OccurrenceStart:HH:mm}–{occurrence.OccurrenceEnd:HH:mm}";
        string recurrence = item.Recurrence == CalendarRecurrence.None
            ? "без повтора"
            : CalendarRecurrenceInfo.GetLabel(item.Recurrence).ToLowerInvariant();
        string reminder = PlannerTextFormatter.FormatRemindBefore(item.RemindBeforeMinutes).ToLowerInvariant();
        string relative = occurrence.OccurrenceStart > now
            ? $" · {PlannerTextFormatter.FormatRelative(occurrence.OccurrenceStart, now)}"
            : string.Empty;
        return $"{range} · {recurrence} · {reminder}{relative}";
    }

    private void CalendarDayButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DateTime date }) return;
        _sound?.Play(SoundEffect.UiTick);
        _selectedCalendarDate = date.Date;
        _calendarMonth = new DateTime(date.Year, date.Month, 1);
        RefreshCalendarView();
    }

    private void PrevCalendarMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiTick);
        _calendarMonth = _calendarMonth.AddMonths(-1);
        RefreshCalendarView();
    }

    private void NextCalendarMonthButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiTick);
        _calendarMonth = _calendarMonth.AddMonths(1);
        RefreshCalendarView();
    }

    private void TodayCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiTick);
        _selectedCalendarDate = DateTime.Today;
        _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        RefreshCalendarView();
    }

    private void NewReminderButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _editingReminderId = null;
        ReminderTitleTextBox.Text = string.Empty;
        SetReminderEditorDateTime(DateTime.Now.AddHours(1));
        HideReminderStatus();
        ReminderTitleTextBox.Focus();
    }

    private void SaveReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reminders is null)
        {
            ShowReminderStatus("Планировщик недоступен.", error: true);
            return;
        }

        string title = ReminderTitleTextBox.Text.Trim();
        if (title.Length == 0)
        {
            ShowReminderStatus("Укажите текст напоминания.", error: true);
            return;
        }

        if (!TryParseDateTimeFields(ReminderDateTextBox.Text, ReminderTimeTextBox.Text, out DateTime dueAt, out string error))
        {
            ShowReminderStatus(error, error: true);
            return;
        }

        try
        {
            if (_editingReminderId is { } editingId && _reminders.Update(editingId, title, dueAt))
            {
                // правка существующего
            }
            else
            {
                ReminderItem added = _reminders.Add(title, dueAt);
                _editingReminderId = added.Id;
            }
        }
        catch (ArgumentException ex)
        {
            ShowReminderStatus(ex.Message, error: true);
            return;
        }

        _sound?.Play(SoundEffect.CmdOk);
        ShowReminderStatus($"Сохранено: {PlannerTextFormatter.FormatWhen(dueAt, DateTime.Now)}", error: false);
        RefreshRemindersList();
    }

    private void EditReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reminders is null || sender is not Button { Tag: Guid id }) return;
        ReminderItem? item = _reminders.GetById(id);
        if (item is null) return;

        _sound?.Play(SoundEffect.UiClick);
        _editingReminderId = item.Id;
        ReminderTitleTextBox.Text = item.Title;
        SetReminderEditorDateTime(item.DueAt);
        HideReminderStatus();
        ReminderTitleTextBox.Focus();
        ReminderTitleTextBox.SelectAll();
    }

    private void DeleteReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reminders is null || sender is not Button { Tag: Guid id }) return;
        _reminders.Delete(id);
        if (_editingReminderId == id)
        {
            _editingReminderId = null;
            ReminderTitleTextBox.Text = string.Empty;
        }

        _sound?.Play(SoundEffect.UiClick);
        HideReminderStatus();
        RefreshRemindersList();
    }

    private void CompleteReminderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_reminders is null || sender is not Button { Tag: Guid id }) return;
        _reminders.Complete(id);
        if (_editingReminderId == id) _editingReminderId = null;

        _sound?.Play(SoundEffect.CmdOk);
        RefreshRemindersList();
    }

    private void ReminderPlus10Button_Click(object sender, RoutedEventArgs e) =>
        SetReminderEditorDateTime(DateTime.Now.AddMinutes(10));

    private void ReminderPlus60Button_Click(object sender, RoutedEventArgs e) =>
        SetReminderEditorDateTime(DateTime.Now.AddHours(1));

    private void ReminderTomorrowButton_Click(object sender, RoutedEventArgs e) =>
        SetReminderEditorDateTime(DateTime.Now.Date.AddDays(1).AddHours(9));

    private void NewCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _editingEventId = null;
        CalendarTitleTextBox.Text = string.Empty;
        CalendarNotesTextBox.Text = string.Empty;
        SetCalendarEditorDateTime(_selectedCalendarDate, new TimeSpan(9, 0, 0));
        CalendarDurationComboBox.SelectedIndex = 1;
        CalendarRecurrenceComboBox.SelectedIndex = 0;
        CalendarRemindComboBox.SelectedIndex = 2;
        HideCalendarStatus();
        CalendarTitleTextBox.Focus();
    }

    private void SaveCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        if (_calendar is null)
        {
            ShowCalendarStatus("Планировщик недоступен.", error: true);
            return;
        }

        string title = CalendarTitleTextBox.Text.Trim();
        if (title.Length == 0)
        {
            ShowCalendarStatus("Укажите название события.", error: true);
            return;
        }

        if (!TryParseDateTimeFields(CalendarDateTextBox.Text, CalendarTimeTextBox.Text, out DateTime startAt, out string error))
        {
            ShowCalendarStatus(error, error: true);
            return;
        }

        int durationMinutes = CalendarDurationComboBox.SelectedIndex is >= 0 and < 4
            ? CalendarDurationOptionsMinutes[CalendarDurationComboBox.SelectedIndex]
            : 60;
        CalendarRecurrence recurrence = CalendarRecurrenceComboBox.SelectedIndex >= 0
            && CalendarRecurrenceComboBox.SelectedIndex < AllowedCalendarRecurrences.Length
            ? AllowedCalendarRecurrences[CalendarRecurrenceComboBox.SelectedIndex]
            : CalendarRecurrence.None;
        int remindBefore = CalendarRemindComboBox.SelectedIndex >= 0
            && CalendarRemindComboBox.SelectedIndex < CalendarRemindOptionsMinutes.Length
            ? CalendarRemindOptionsMinutes[CalendarRemindComboBox.SelectedIndex]
            : 15;

        try
        {
            Guid savedId;
            if (_editingEventId is { } editingId && _calendar.Update(
                    editingId, title, CalendarNotesTextBox.Text, startAt, startAt.AddMinutes(durationMinutes),
                    recurrence, remindBefore))
            {
                savedId = editingId;
            }
            else
            {
                CalendarEvent added = _calendar.Add(
                    title, CalendarNotesTextBox.Text, startAt, startAt.AddMinutes(durationMinutes),
                    recurrence, remindBefore);
                savedId = added.Id;
            }

            _editingEventId = savedId;
        }
        catch (ArgumentException ex)
        {
            ShowCalendarStatus(ex.Message, error: true);
            return;
        }

        _sound?.Play(SoundEffect.CmdOk);
        ShowCalendarStatus($"Сохранено: {PlannerTextFormatter.FormatWhen(startAt, DateTime.Now)}", error: false);
        _selectedCalendarDate = startAt.Date;
        _calendarMonth = new DateTime(startAt.Year, startAt.Month, 1);
        RefreshCalendarView();
    }

    private void EditCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        if (_calendar is null || sender is not Button { Tag: Guid id }) return;
        CalendarEvent? item = _calendar.GetById(id);
        if (item is null) return;

        _sound?.Play(SoundEffect.UiClick);
        _editingEventId = item.Id;
        CalendarTitleTextBox.Text = item.Title;
        CalendarNotesTextBox.Text = item.Notes ?? string.Empty;
        SetCalendarEditorDateTime(item.StartAt.Date, item.StartAt.TimeOfDay);

        int durationMinutes = (int)(item.EffectiveEndAt - item.StartAt).TotalMinutes;
        int durationIndex = 0;
        int bestDelta = int.MaxValue;
        for (int i = 0; i < CalendarDurationOptionsMinutes.Length; i++)
        {
            int delta = Math.Abs(CalendarDurationOptionsMinutes[i] - durationMinutes);
            if (delta < bestDelta)
            {
                bestDelta = delta;
                durationIndex = i;
            }
        }

        CalendarDurationComboBox.SelectedIndex = durationIndex;
        CalendarRecurrenceComboBox.SelectedIndex = (int)item.Recurrence;
        int remindIndex = Array.IndexOf(CalendarRemindOptionsMinutes, item.RemindBeforeMinutes);
        CalendarRemindComboBox.SelectedIndex = remindIndex >= 0 ? remindIndex : 2;
        HideCalendarStatus();
        CalendarTitleTextBox.Focus();
        CalendarTitleTextBox.SelectAll();
    }

    private void DeleteCalendarButton_Click(object sender, RoutedEventArgs e)
    {
        if (_calendar is null || sender is not Button { Tag: Guid id }) return;
        _calendar.Delete(id);
        if (_editingEventId == id)
        {
            _editingEventId = null;
            CalendarTitleTextBox.Text = string.Empty;
            CalendarNotesTextBox.Text = string.Empty;
        }

        _sound?.Play(SoundEffect.UiClick);
        HideCalendarStatus();
        RefreshCalendarView();
    }

    private void SetReminderEditorDateTime(DateTime value)
    {
        ReminderDateTextBox.Text = value.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture);
        ReminderTimeTextBox.Text = value.ToString("HH:mm", CultureInfo.CurrentCulture);
    }

    private void SetCalendarEditorDateTime(DateTime date, TimeSpan time)
    {
        CalendarDateTextBox.Text = date.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture);
        CalendarTimeTextBox.Text = new DateTime(date.Year, date.Month, date.Day, time.Hours, time.Minutes, 0)
            .ToString("HH:mm", CultureInfo.CurrentCulture);
    }

    private static bool TryParseDateTimeFields(string? dateText, string? timeText, out DateTime result, out string error)
    {
        result = default;
        error = string.Empty;

        string[] dateParts = (dateText ?? string.Empty).Trim().Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (dateParts.Length != 3
            || !int.TryParse(dateParts[0], out int day)
            || !int.TryParse(dateParts[1], out int month)
            || !int.TryParse(dateParts[2], out int year))
        {
            error = "Дата должна быть в формате ДД.ММ.ГГГГ.";
            return false;
        }

        if (year < 2000 || year > 2100 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            error = "Такой даты не существует.";
            return false;
        }

        string[] timeParts = (timeText ?? string.Empty).Trim().Split(':', StringSplitOptions.RemoveEmptyEntries);
        int hour = 0;
        int minute = 0;
        if (timeParts.Length is < 1 or > 2 || !int.TryParse(timeParts[0], out hour))
        {
            error = "Время должно быть в формате ЧЧ:ММ.";
            return false;
        }

        if (timeParts.Length == 2 && !int.TryParse(timeParts[1], out minute))
        {
            error = "Время должно быть в формате ЧЧ:ММ.";
            return false;
        }

        if (hour is < 0 or > 23 || minute is < 0 or > 59)
        {
            error = "Время вне диапазона 00:00–23:59.";
            return false;
        }

        result = new DateTime(year, month, day, hour, minute, 0);
        return true;
    }

    private void ShowReminderStatus(string text, bool error)
    {
        ReminderStatusText.Text = text;
        ReminderStatusText.Foreground = error ? CapriPalette.HazardRed : CapriPalette.NeonGreen;
        ReminderStatusText.Visibility = Visibility.Visible;
    }

    private void HideReminderStatus() => ReminderStatusText.Visibility = Visibility.Collapsed;

    private void ShowCalendarStatus(string text, bool error)
    {
        CalendarStatusText.Text = text;
        CalendarStatusText.Foreground = error ? CapriPalette.HazardRed : CapriPalette.NeonGreen;
        CalendarStatusText.Visibility = Visibility.Visible;
    }

    private void HideCalendarStatus() => CalendarStatusText.Visibility = Visibility.Collapsed;
}
