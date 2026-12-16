namespace ProjectCapricorn.Services;

// Состояние медиапотока для адаптивного опроса SMTC: пока трек играет,
// нужен относительно частый опрос ради прогресса; на паузе/без трека
// изменения лучше прилетают по событиям сессий, опрос — лишь редкий fallback.
public enum MusicPollState
{
    Playing,
    Idle
}

// Единая таблица интервалов всех периодических опросов координатора.
// Обычный режим, полноэкранное подавление и жёсткое ограничение ресурсов
// отличаются только этими интервалами; планировщик поверх таблицы ставит
// таймер ровно на ближайшее срабатывание (PlannerRecheckMax — лишь потолок
// контрольной проверки на случай смены часов или пропущенного события).
public readonly record struct PollIntervals(
    TimeSpan Media,
    TimeSpan Battery,
    TimeSpan Performance,
    TimeSpan FullscreenCheck,
    TimeSpan UsbWatch,
    TimeSpan PlannerRecheckMax)
{
    public static PollIntervals Calculate(bool resourceLimit, bool fullscreenActive, MusicPollState mediaState)
    {
        if (resourceLimit)
        {
            return new PollIntervals(
                Media: mediaState == MusicPollState.Playing ? TimeSpan.FromSeconds(10) : TimeSpan.FromSeconds(60),
                Battery: TimeSpan.FromSeconds(300),
                Performance: TimeSpan.FromSeconds(20),
                FullscreenCheck: TimeSpan.FromSeconds(10),
                UsbWatch: TimeSpan.FromSeconds(30),
                PlannerRecheckMax: TimeSpan.FromMinutes(5));
        }

        if (fullscreenActive)
        {
            return new PollIntervals(
                Media: mediaState == MusicPollState.Playing ? TimeSpan.FromSeconds(5) : TimeSpan.FromSeconds(30),
                Battery: TimeSpan.FromSeconds(120),
                Performance: TimeSpan.FromSeconds(5),
                FullscreenCheck: TimeSpan.FromSeconds(2),
                UsbWatch: TimeSpan.FromSeconds(3),
                PlannerRecheckMax: TimeSpan.FromSeconds(60));
        }

        return new PollIntervals(
            Media: mediaState == MusicPollState.Playing ? TimeSpan.FromSeconds(2) : TimeSpan.FromSeconds(30),
            Battery: TimeSpan.FromSeconds(60),
            Performance: TimeSpan.FromSeconds(2),
            FullscreenCheck: TimeSpan.FromSeconds(2),
            UsbWatch: TimeSpan.FromSeconds(3),
            PlannerRecheckMax: TimeSpan.FromSeconds(60));
    }
}
