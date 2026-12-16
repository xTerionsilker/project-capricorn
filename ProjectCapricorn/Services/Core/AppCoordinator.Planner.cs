using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class AppCoordinator
{
    private void InitializePlanner()
    {
        _reminders.Changed += OnPlannerDataChanged;
        _calendar.Changed += OnPlannerDataChanged;
        _plannerTimer.Tick += PlannerTimer_Tick;
        _plannerTimer.Start();
        SyncPlannerAlerts();
    }

    // Таймер планировщика не опрашивает списки каждую секунду: после каждой проверки
    // он ставится ровно на ближайшее срабатывание (потолок — контрольная проверка
    // PlannerRecheckMax на случай смены часов). Точность срабатываний не меняется.
    private void ScheduleNextPlannerCheck()
    {
        if (_disposed || _isShuttingDown)
        {
            _plannerTimer.Stop();
            return;
        }

        PollIntervals intervals = PollIntervals.Calculate(
            _settings.ResourceLimitEnabled,
            _isFullscreenAppActive,
            _isMusicPlaying ? MusicPollState.Playing : MusicPollState.Idle);

        DateTime? next = PlannerAlertCalculator.GetNextAlertTime(
            _reminders.GetAll(),
            _calendar.GetAll(),
            DateTime.Now);

        TimeSpan delay = intervals.PlannerRecheckMax;
        if (next is { } nextAt)
        {
            delay = nextAt - DateTime.Now;
            if (delay < TimeSpan.FromMilliseconds(250)) delay = TimeSpan.FromMilliseconds(250);
            if (delay > intervals.PlannerRecheckMax) delay = intervals.PlannerRecheckMax;
        }

        _plannerTimer.Interval = delay;
        if (!_plannerTimer.IsEnabled) _plannerTimer.Start();
    }

    private void OnPlannerDataChanged()
    {
        if (_isShuttingDown || _disposed) return;
        if (!_dispatcher.IsAvailable) return;
        _dispatcher.Invoke(SyncPlannerAlerts);
    }

    private void PlannerTimer_Tick(object? sender, EventArgs e)
    {
        if (_isShuttingDown || _disposed) return;
        SyncPlannerAlerts();
    }

    private void SyncPlannerAlerts()
    {
        try
        {
            SyncPlannerAlertsCore();
        }
        finally
        {
            ScheduleNextPlannerCheck();
        }
    }

    private void SyncPlannerAlertsCore()
    {
        if (_isShuttingDown || _disposed) return;

        if (_activePlannerAlert is not null)
        {
            if (IsPlannerAlertStillDue(_activePlannerAlert)) return;
            CloseActivePlannerAlert();
        }

        IReadOnlyList<PlannerAlert> dueAlerts = PlannerAlertCalculator.GetDueAlerts(
            _reminders.GetAll(),
            _calendar.GetAll(),
            DateTime.Now);
        if (dueAlerts.Count == 0) return;

        PlannerAlert alert = dueAlerts[0];
        _activePlannerAlert = alert;

        if (alert.Kind == PlannerAlertKind.Reminder)
        {
            _reminders.MarkFired(alert.ItemId);
        }

        DateTime now = DateTime.Now;
        string phrase = alert.Kind == PlannerAlertKind.Reminder
            ? CapriPhrases.ReminderFired(alert.Title)
            : CapriPhrases.CalendarFired(alert.Title,
                PlannerTextFormatter.FormatWhen(alert.OccurrenceStart ?? alert.ScheduledAt, now));
        _window.ArriveWithLightning(
            phrase,
            "[PLAN//ALERT]",
            alert.Kind == PlannerAlertKind.Reminder ? "REMINDER" : "EVENT",
            5);

        ScreenGlitchLevel burstLevel = _settings.ScreenGlitchLevel == ScreenGlitchLevel.Off
            ? ScreenGlitchLevel.Weak
            : _settings.ScreenGlitchLevel;
        _screenGlitchService.TriggerBurst(burstLevel, 900);

        _windowHost.ShowReminderAlert(
            alert,
            _soundService,
            () => AcknowledgePlannerAlert(alert),
            delay => SnoozePlannerAlert(alert, delay),
            OpenSettingsToPlannerTab);
    }

    private bool IsPlannerAlertStillDue(PlannerAlert alert)
    {
        IReadOnlyList<PlannerAlert> dueAlerts = PlannerAlertCalculator.GetDueAlerts(
            _reminders.GetAll(),
            _calendar.GetAll(),
            DateTime.Now);
        return dueAlerts.Any(candidate =>
            candidate.Kind == alert.Kind
            && candidate.ItemId == alert.ItemId
            && candidate.OccurrenceStart == alert.OccurrenceStart);
    }

    private void AcknowledgePlannerAlert(PlannerAlert alert)
    {
        if (alert.Kind == PlannerAlertKind.Reminder)
        {
            _reminders.Complete(alert.ItemId);
            _bubbleService.Show(CapriPhrases.ReminderCompleted(alert.Title), "[PLAN//DONE]", "DONE", 4);
        }
        else
        {
            _calendar.MarkAlerted(alert.ItemId, alert.OccurrenceStart ?? alert.ScheduledAt);
            _bubbleService.Show($"Событие «{alert.Title}» отмечено. Календарь под контролем~",
                "[PLAN//DONE]", "DONE", 4);
        }

        if (ReferenceEquals(_activePlannerAlert, alert)) _activePlannerAlert = null;
        _windowHost.CloseReminderAlert();
        SyncPlannerAlerts();
    }

    private void SnoozePlannerAlert(PlannerAlert alert, TimeSpan delay)
    {
        string spanText = PlannerTextFormatter.FormatSpan(delay);
        if (alert.Kind == PlannerAlertKind.Reminder)
        {
            _reminders.Snooze(alert.ItemId, delay);
            _bubbleService.Show(CapriPhrases.ReminderSnoozed(alert.Title, spanText), "[PLAN//SNOOZE]", "LATER", 4);
        }
        else
        {
            _calendar.SnoozeOccurrence(alert.ItemId, alert.OccurrenceStart ?? alert.ScheduledAt, delay);
            _bubbleService.Show($"Событие «{alert.Title}» отложила на {spanText}. Я вернусь~",
                "[PLAN//SNOOZE]", "LATER", 4);
        }

        if (ReferenceEquals(_activePlannerAlert, alert)) _activePlannerAlert = null;
        _windowHost.CloseReminderAlert();
        SyncPlannerAlerts();
    }

    private bool HandlePlannerAlertVoiceResponse(PlannerAlertResponse response, TimeSpan delay)
    {
        if (_activePlannerAlert is null || _isShuttingDown || _disposed) return false;

        if (response == PlannerAlertResponse.Acknowledge)
        {
            AcknowledgePlannerAlert(_activePlannerAlert);
        }
        else
        {
            SnoozePlannerAlert(_activePlannerAlert, delay);
        }

        return true;
    }

    private void CloseActivePlannerAlert()
    {
        _activePlannerAlert = null;
        _windowHost.CloseReminderAlert();
    }

    public void OpenSettingsToPlannerTab() => OpenSettingsWindowWithTab(PlannerTabIndex);

    private void OpenSettingsWindowWithTab(int tabIndex) =>
        _windowHost.ShowOrActivateSettingsWindow(BuildSettingsWindowRequest(tabIndex));

    private const int PlannerTabIndex = 7;
}
