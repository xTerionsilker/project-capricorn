# Архитектура и структура Project Capricorn

Документ описывает технологический стек, файловую структуру репозитория и назначение основных модулей, чтобы быстро ориентироваться в кодовой базе.

---

## 1. Технологический стек и конфигурация

- **Платформа:** `.NET 11` (`net11.0-windows10.0.22000.0`, `win-x64`), C# 15 (версия языка по умолчанию для SDK, `LangVersion` не закреплён), `Nullable` и `ImplicitUsings` включены.
- **UI:** WPF (Windows Presentation Foundation), тема тёмного ретро-футуризма (описана в `AGENTS.md`). Дизайн-система «SPINE DECK»: фирменная палитра и диагональная пара срезов углов (в окнах 980×640/880×640 — 28 px, в 720×480/560×460 — 24 px), красная шина 6 px по левому краю каркасных окон, левая акцентная кромка 3 px у карточек и кнопок (у кнопок реализована утолщённой левой стороной рамки в шаблонах `Capricorn.Button`/`CyberHudButtonStyle` — `BorderThickness="3,1,1,1"`, а не вложенным элементом, чтобы не было висячего «тика» в паддинге; для иконочных кнопок — крестик, `[↻]` обновления USB — plain-варианты `Capricorn.ButtonPlain`/`CyberHudButtonPlainStyle`/`CyberActionButtonPlainStyle` без кромки), укрупнённые заголовки-«деки» 20 px и рид-ауты значений. Солидные акцентные кнопки (RUN терминала, «ОБНОВИТЬ» OTA) используют отдельный `CyberHudButtonSolidStyle` с тёмной шиной и ховером в плотный зелёный, чтобы яркий фон не смывался прозрачным синим базового шаблона. Размеры островков (312×48, expanded 120/128, формула высоты батареи) и их колонки баров не менялись — редизайн островков выполнен только внутри этих боксов (белый индекс, шире позвоночник 5 px); полноэкранные оверлеи-only канва (`GlitchTrail`/`Lightning`/`ScreenGlitch`) компоновки не имеют, их визуал рисуется кодом. Актуальная палитра — фактические цвета Капри из `AGENTS.md` (чёрный `#040014` сохранён; остальные: `#f7f7f7`, `#285fe0`, `#75fc7c`, `#e8364c` и добавленный `#7438e5` Ultraviolet); фиолетовый используется как вторичный интерактивный акцент — слайдеры настроек, скроллбар, уголки каркасных окон, hover/focus-подсветки кнопок и комбобоксов, трек прогресса, тема перезагрузки в power-оверлее, а также в ауре/глитч-эффектах (`CapriPalette`), тогда как синий остался цветом информационных меток и метрик. Эффекты ухода/прихода Капри и молния переработаны вокруг мотива «шва экрана»: геометрия молнии предгенерируется один раз на удар и раскрывается по длине ствола (фиолетовый ствол, белый центр, приглушённая мятная вторичная дуга, хроматические эхо-стволы на пике, двойное эхо-кольцо ударной волны, выгорание от конца и фаза «шрама» трещин у края; виды `LightningKind.Depart/Arrive/Teleport` вместо флага прицела), уход — предчувствие со схлопыванием ауры в фиолет и срыв сквозь шов на ближайшем краю со сжатием только у точки края, приход — шов на краю, лидер к точке и явление в точке удара срезом-раскрытием спрайта (аура на время среза скрыта, на стабилизации снапится в покой без дёргания тела); экранные глитч-бёрсты ухода/прихода локализованы у точки шва (`TriggerBurst` с origin+radius в `ScreenGlitchService`), глобальный бёрст остался у first-run intrusion.
- **Права доступа:** запуск без повышения (`asInvoker` в `ProjectCapricorn/app.manifest`); операции с меткой `[ADMIN]` исполняет ленивый повышенный демон `CapricornAdminHelper.exe` через `ElevationHelper` (один запрос UAC на сессию приложения, см. п. 3).
- **Решение и сборка:** `ProjectCapricorn.slnx`, `ProjectCapricorn/ProjectCapricorn.csproj` (версия `2.9.0-release`), скрипты релизной упаковки `build.ps1` / `build.bat`.
- **NuGet-зависимости приложения:**
  - `NAudio` (`3.3.0`) — захват микрофона, воспроизведение звуков, управление системной громкостью.
  - `org.k2fsa.sherpa.onnx` (`2.0.3`) — оффлайн-распознавание речи (Sherpa-ONNX, GigaAM-v4).
  - `DiscordRichPresence` (`1.6.1.70`) — статус текущего трека и активности в Discord.
- **Тестирование:** `xUnit` (`2.9.3`), `Microsoft.NET.Test.Sdk` (`17.14.1`), `xunit.runner.visualstudio` (`3.1.5`), `coverlet.collector` (`6.0.4`).
- **Комментарии:** XML-doc `///` не используется; полезные `//`-комментарии оставляем только для неочевидных причин, Win32/WinRT-деталей, fallback и edge cases.

---

## 2. Файловая структура репозитория

```text
project-capricorn/
├── .agents/skills/                    # Локальные навыки агентов
│   ├── dotnet-best-practices/         # Стандарты и практики .NET/C#
│   ├── frontend-design/               # Визуальный дизайн UI
│   ├── init-capricorn/                # Инициализация контекста проекта
│   ├── release-capricorn/             # Сборка, черновик релиза и синхронизация GitHub Projects
│   ├── render-harness/                # Визуальная проверка UI: рендер окон в PNG через RenderHarness
│   ├── github-project-release-sync/   # Перенос готовых задач в релизную колонку GitHub Projects
│   └── web-design-guidelines/         # Аудит UI/UX по гайдлайнам
├── Docs/
│   └── PROJECT_STRUCTURE.md           # Этот документ
├── ProjectCapricorn.slnx              # Решение .NET
├── ElevationProtocol/                 # Общие JSON-типы и безопасный запуск процессов для admin helper
│   ├── ElevationProtocol.csproj
│   └── ElevationMessages.cs
├── README.md                          # Пользовательская документация
├── AGENTS.md                          # Правила работы с кодом и палитра UI
├── LICENSE                            # Лицензия MIT
├── build.ps1 / build.bat              # Тесты, публикация и упаковка ProjectCapricorn.zip
├── tools/
│   └── generate_capri_sounds.py       # Процедурный генератор всех звуков Капри (57 .wav): pip install numpy, затем запуск пересоздаёт Assets/Sounds/
├── tests/ProjectCapricorn.Tests/      # Модульные тесты (xUnit)
│   ├── ProjectCapricorn.Tests.csproj
│   ├── AudioAndDisplayTests.cs
│   ├── AutoStartServiceTests.cs
│   ├── BrowserCleanupServiceTests.cs
│   ├── CharacterVisualsTests.cs
│   ├── CommandDispatcherTests.cs
│   ├── DefenderExclusionServiceTests.cs # Скрипт Add-MpPreference и поток через фейковый IElevationHelper (без настоящего Defender)
│   ├── DeviceBatteryServiceTests.cs
│   ├── DragThrowPhysicsTests.cs
│   ├── ElevationHelperTests.cs        # Маршрутизация повышения, классификация schtasks, pipe timeout и процессы
│   ├── ElevationDaemonIntegrationTests.cs # Настоящий daemon-режим helper'а: два запроса на одном демоне, выход при смерти родителя
│   ├── ExternalUrlOpenerServiceTests.cs
│   ├── FocusModeServiceTests.cs
│   ├── IslandLayoutCalculatorTests.cs # Раскладка по 8 точкам крепления, зазоры, отсутствие пересечений
│   ├── KeybindAndResourceTests.cs
│   ├── MarkdownFlowDocumentRendererTests.cs
│   ├── MusicMediaServiceTests.cs      # Play/Pause/Next/Prev через инжектированный sendCommand (без живого Spotify)
│   ├── PerformanceServiceTests.cs
│   ├── PlannerAlertsTests.cs          # Расчёт due-алертов плана и ближайшего срабатывания, форматирование «когда», пулы фраз (строго по 10)
│   ├── PollIntervalCalculatorTests.cs # Таблица интервалов опроса: обычный/полноэкранный/жёсткий режимы, игра/пауза медиа
│   ├── PlannerTimeParserTests.cs      # Голосовой разбор дат/времени/повторов/длительностей планировщика
│   ├── CalendarServiceTests.cs        # Раскладка вхождений календаря (daily/weekly/monthly), хранение, alert-состояние
│   ├── ReminderServiceTests.cs        # Хранение напоминаний, snooze/complete/fire-состояние, повреждённый файл
│   ├── ProgramAndProcessServiceTests.cs
│   ├── RegistryAuditServiceTests.cs
│   ├── ScreenGlitchServiceTests.cs
│   ├── SettingsTests.cs
│   ├── SingleInstanceGuardTests.cs
│   ├── SoundServiceTests.cs
│   ├── SoundServiceIntegrationTests.cs # Настоящий WaveOut: пересоздание выхода после остановки потока (Category=Integration)
│   ├── SpeechBubbleServiceTests.cs
│   ├── SystemVolumeServiceTests.cs
│   ├── TempCleanupServiceTests.cs
│   ├── UninstallServiceTests.cs
│   ├── UpdateServiceTests.cs
│   ├── UsbTriggerServiceTests.cs
│   ├── WakeWordDetectorTests.cs
│   ├── VoiceTextNormalizerTests.cs      # Нормализация, фонетический скелет, стемы, расстояние Дамерау–Левенштейна
│   └── VoiceAliasMemoryServiceTests.cs  # Память персональных алиасов: запоминание, замена, лимит, битый файл
├── RenderHarness/                     # Dev-only рендер-харнесс UI (вне решения): PNG окон по сценариям, см. RenderHarness/README.md и скилл render-harness
│   ├── RenderHarness.csproj
│   ├── Program.cs                     # CLI (--list/--only/--out), реестр сценариев, фейки сервисов, хелперы рендера
│   ├── SettingsScenarios.cs           # Сценарии SettingsWindow: вкладки, edge-данные, verify-*
│   ├── WindowScenarios.cs             # Help/Terminal/Update/Bubble/Transcript/Power/оверлеи/MainWindow
│   └── IslandScenarios.cs             # Островки музыки/батареи/телеметрии (collapsed+expanded)
├── AdminHelper/                       # Helper повышения прав: CapricornAdminHelper.exe (one-shot JSON + daemon по именованной трубе)
│   ├── CapricornAdminHelper.csproj
│   └── Program.cs                     # ExecuteJson разбирает запросы из файла и именованной трубы. RunAndWait обрабатывает вывод и таймаут schtasks и PowerShell при ожидании результата.
└── ProjectCapricorn/                  # Основное приложение WPF
    ├── ProjectCapricorn.csproj        # Конфигурация сборки, версия и пакеты
    ├── app.manifest                   # Манифест уровня asInvoker (без обязательного повышения)
    ├── App.xaml(.cs)                  # Точка входа, ресурсы UI, Composition Root
    ├── AssemblyInfo.cs                # Атрибуты темы WPF и InternalsVisibleTo для тестов
    ├── MainWindow.xaml(.cs)           # Оверлей персонажа (+ Animations.cs, Input.cs, Perch.cs)
    ├── SettingsWindow.xaml(.cs)       # Окно настроек (+ .Capri/.Hud/.Audio/.Media/.System.cs по вкладкам, Navigation.cs, Keybinds.cs, Presets.cs, Planner.cs)
    ├── Constants/
    │   ├── CapriPalette.cs            # Замороженные кисти фирменной палитры HUD
    │   └── CapriPhrases.cs            # Шаблоны реплик и заголовков Капри (строго по 10 вариантов, переписаны с нуля без неактуальных функций)
    ├── Models/
    │   ├── AppSettings.cs             # Модель настроек приложения
    │   ├── IslandAnchor.cs           # 8 точек крепления островков, подписи и независимые расположения
    │   ├── KeybindModels.cs           # Модели глобальных горячих клавиш
    │   ├── LaunchPreset.cs            # Пресет быстрого запуска: имя и список приложений (поисковые запросы)
    │   ├── PerformanceSnapshot.cs     # Мгновенный снимок нагрузки системы для телеметрического HUD-островка и голосовой сводки (CPU/GPU/RAM/диск/сеть/t°, перегрев > 80 °C)
    │   ├── PlannerModels.cs           # ReminderItem, CalendarEvent (+CalendarRecurrence/CalendarOccurrence), PlannerAlert
    │   ├── ReleaseHistoryItem.cs      # Элемент истории релизов GitHub
    │   ├── ScreenBounds.cs            # Границы и DPI монитора
    │   └── UpdateInfo.cs              # Данные доступного OTA-обновления
    ├── Views/
    │   ├── BatteryIslandWindow.xaml(.cs)         # Островок заряда Bluetooth-устройств (модуль правой HUD-рейки; сегменты бара «осаживаются» при обновлении)
    │   ├── CommandTerminalWindow.xaml(.cs)       # Текстовый терминал команд (плавный скролл вывода, `clear` — глитч-стирание)
    │   ├── GlitchTrailOverlayWindow.xaml(.cs)    # Оверлей следов при перетаскивании
    │   ├── HelpWindow.xaml(.cs)                  # Окно справки (Команды и Версии — сворачиваемые списки с общим HUD-шаблоном; раскрытие анимируется по высоте)
    │   ├── HudGeometryHelper.cs                  # Общая геометрия скошенных углов и HUD-скоб (+ ApplyIslandChrome — пара одним вызовом)
    │   ├── IIslandLayoutParticipant.cs           # Порт островка для общей раскладки рейки
    │   ├── IslandLayoutCoordinator.cs            # Подписка на размер/видимость и пересчёт позиций по точкам крепления
    │   ├── IslandHoverController.cs              # Общий hover-collapse таймер островков (180 мс) и AttachHoverTracking
    │   ├── LightningOverlayWindow.xaml(.cs)      # Оверлей разряда молнии при уходе/прилёте
    │   ├── MusicIslandWindow.xaml(.cs)           # Музыкальный островок (Spotify), модуль рейки; обложка — глитч-тик, прогресс свипится между опросами
    │   ├── PerformanceIslandWindow.xaml(.cs)     # Островок телеметрии (CPU/GPU/RAM/диск/сеть/t°), модуль рейки; бары плавно догоняют опрос
    │   ├── PowerTransitionOverlayWindow.xaml(.cs)# CRT-оверлей перед операциями питания
    │   ├── FirstRunIntrusionOverlayWindow.xaml(.cs)# Полноэкранная сцена «взлома» первого запуска (лог, ACCESS DENIED→patched, сборка спрайта; скип кликом/клавишей)
    │   ├── ReminderAlertWindow.xaml(.cs)         # Агрессивное окно срабатывания напоминания/события: ГОТОВО / отложить / открыть план, повторный звук 15 с
    │   ├── ScreenGlitchOverlayWindow.xaml(.cs)   # Полноэкранный click-through оверлей глитчей
    │   ├── SpeechBubbleWindow.xaml(.cs)          # HUD-облачко реплик и ответов (текст декодируется глитч-статикой слева направо)
    │   ├── SpeechTranscriptWindow.xaml(.cs)      # Оверлей живой расшифровки речи (новые слова вспыхивают зелёным и затухают)
    │   ├── UpdateDialogWindow.xaml(.cs)          # Диалог подтверждения и загрузки OTA (фазовые статус-сообщения декодируются глитч-статикой)
    │   └── WpfHudWindowHost.cs                   # WPF-реализация порта IHudWindowHost
    ├── Themes/
    │   └── CapricornTheme.xaml              # Общая дизайн-система HUD: токены палитры, типографика, стили карточек/кнопок/полей/прогресс-бара/тултипов
    ├── Resources/
    │   └── app.ico                    # Иконка приложения и окна
    ├── Assets/
    │   ├── Data/help_commands.json    # Справочник команд и псевдонимов для HelpWindow
    │   ├── Sprites/Character/         # Спрайты персонажа (1.png – 6.png)
    │   └── Sounds/                    # 57 звуковых эффектов (.wav, mono 16-bit PCM, 44.1 кГц): по 3–5 вариантов на каждый SoundEffect, генерируются tools/generate_capri_sounds.py
    └── Services/                      # Сервисы, порты и Win32/WinRT-адаптеры; у всех namespace ProjectCapricorn.Services
        ├── Core/                      # Оркестрация и порты к UI (22 файла)
        │   ├── AppCoordinator.cs      # Главный оркестратор (+ .SettingsAndPolling.cs, .SpeechAndUpdates.cs)
        │   ├── AppCoordinatorServices.cs # Контейнер зависимостей для AppCoordinator
        │   ├── ICharacterView.cs      # Порт главного окна персонажа
        │   ├── IHudCoordinator.cs     # Порт координатора для MainWindow
        │   ├── IHudWindowHost.cs      # Порт управления дочерними окнами и островками
        │   ├── IUiDispatcher.cs       # Абстракция UI-потока и таймеров (+ WpfUiDispatcher.cs)
        │   ├── ReminderService.cs     # Пользовательские напоминания: reminders.json, snooze/complete/fire-состояние, событие Changed
        │   ├── CalendarService.cs     # Календарь: calendar.json, раскладка вхождений (None/Daily/Weekly/Monthly), alert-состояние вхождений
        │   ├── PlannerTimeParser.cs   # Чистый голосовой парсер дат: «через N», сегодня/завтра, день-мес, день недели, повторы, длительность
        │   ├── PlannerAlerts.cs       # PlannerAlertCalculator (due-алерты) и PlannerTextFormatter (русские «когда»/длительности)
        │   └── ...                    # SettingsService, SingleInstanceGuard, FocusModeService (+ IFocusModeService.cs), IslandLayoutCalculator, PollIntervalCalculator (таблица интервалов опроса по режимам), TrayIconService, GlobalHotkeyService, ExternalUrlOpenerService
        ├── Speech/                    # STT и команды (20 файлов): Sherpa/GigaAM, SpeechAudioPipeline, WakeWordDetector, VoiceTextNormalizer, FuzzyIntentMatcher, VoiceAliasMemoryService, CommandDispatcher (+ .Cleanup/.Conversation/.VolumePower/.Programs/.YouTube/.Planner/.Fuzzy.cs)
        ├── Media/                     # Музыка и интеграции (3 файла): MusicMediaService, YouTubeService, DiscordRichPresenceService
        ├── Effects/                   # Звук, реплики, глитчи, физика: SoundService, SpeechBubbleService, ScreenGlitchService (+ IScreenGlitchService.cs), DragThrowPhysics, CapriPerchCalculator, PerchSurface, PerchBehaviorController, ForegroundWindowDetector, MarkdownFlowDocumentRenderer
        └── System/                    # Система и обслуживание (23 файла): PerformanceService (+ .Native.cs, .Format.cs, IPerformanceService.cs), AutoStart/UsbTrigger + ElevationHelper/ElevationDaemonTransport, Update/Uninstall, очистка, громкость/питание, DefenderExclusionService
```

[Доска проекта](https://github.com/users/xTerionsilker/projects/3/views/1) открывается кнопкой `[ДОСКА]` в системных настройках. Колонки задаёт поле `Status`, категории задач — поле `Метки` с множественным выбором.

После проверки черновика релиза и архива `release-capricorn` автоматически вызывает `github-project-release-sync` для того же тега. Навык переносит задачи из «Готово (Done)» в колонку релиза. Для карточек `DraftIssue` он составляет самостоятельные описания без добавления ссылок на Trello. Если готовых задач нет, колонка не создаётся. При сбое можно повторить только синхронизацию с тем же тегом.

Сайт проекта живёт в отдельном репозитории `ProjectCapricorn.github.io` (в это решение не входит): одностраничный лендинг в палитре `AGENTS.md`, его структура и принципы отбора достоверных сведений описаны в `README.md` сайта.

---
## 3. Где что искать: путеводитель по подсистемам

### Точка входа, архитектура и оркестрация
Приложение построено вокруг явного Composition Root и разделения логики от WPF через порты (интерфейсы):
- **`App.xaml(.cs)`** — проверяет единственный экземпляр (`SingleInstanceGuard`), собирает все зависимости в `AppCoordinatorServices`, инициализирует `MainWindow` и общие XAML-ресурсы (цвета, CRT-полосы, стили скроллбара).
- **`Services/Core/AppCoordinator.cs`** (+ `AppCoordinator.SettingsAndPolling.cs`, `AppCoordinator.SpeechAndUpdates.cs`) — управляет запуском/завершением сервисов, таймерами опроса (интервалы — `PollIntervalCalculator`, планировщик — на ближайшее срабатывание), переключением STT-движков, OTA-проверками и открытием окон без прямой зависимости от WPF-типов.
- **Порты (`ICharacterView`, `IHudCoordinator`, `IHudWindowHost`, `IScreenGlitchService`, `IUiDispatcher`)** — изолируют `AppCoordinator` и сервисы от `System.Windows` для модульного тестирования; WPF-реализации сосредоточены в `Views/WpfHudWindowHost.cs` и `Services/Core/WpfUiDispatcher.cs`.

### Главное окно и настройки
- **`MainWindow.xaml(.cs)`** (+ `MainWindow.Animations.cs`, `MainWindow.Input.cs`) — прозрачный `Topmost`-оверлей Капри: анимации прилёта/улёта, аура, Drag&Drop с инерцией (`DragThrowPhysics`), реакция на команды и дискретный индикатор `[FOCUS//DND]` фокус-режима. В покое Капри «дышит» на внутреннем `BreathScale` и пассивно покачивается на отдельном `SwayContainer` (гейт тот же, что у глитч-таймера): спрайт с глитч-пятнами слабо наклоняется и дрейфует с разными периодами; аура остаётся фоновым статичным силуэтом. При появлении MainWindow.Perch.cs выбирает верх активного окна или внутреннюю кромку видимой панели задач выбранного монитора. Поворот и короткое сжатие применяются к BreathContainer вместе с аурой. После срыва возможны три попытки вернуться. Первый запуск (`AppSettings.FirstRunCompleted == false`) показывает `FirstRunIntrusionOverlayWindow`, после чего `AppCoordinator.CompleteFirstRunIntrusion` сохраняет завершение сцены.
- **`SettingsWindow.xaml(.cs)`** (+ `SettingsWindow.Capri.cs`, `SettingsWindow.Hud.cs`, `SettingsWindow.Audio.cs`, `SettingsWindow.Media.cs`, `SettingsWindow.System.cs` — обработчики по вкладкам, `SettingsWindow.Navigation.cs`, `SettingsWindow.Keybinds.cs`, `SettingsWindow.Presets.cs`, `SettingsWindow.Planner.cs`) — окно настроек (`980×640`) с 8 вкладками; контент вкладки при переключении появляется коротким fade/slide (`PlayContentEnter`, 140 мс; тот же приём — у вкладок справки):
  1. `[01] КАПРИ` — масштаб, таймер бездействия (3/5/10 с или ∞ — никогда не уходит по бездействию), частота напоминаний, режим «Фокус / Не беспокоить».
  2. `[02] ЭКРАН И HUD` — монитор, глитчи, островки музыки, батареи и телеметрии, их точки крепления (углы и середины сторон), эффекты только на выбранном мониторе.
  3. `[03] ГОЛОС И ЗВУК` — движок STT, выбор микрофона, усиление (`10%–300%`), тест прослушивания микрофона, тумблер `[FUZZY_VOICE]` нечёткого распознавания команд, звуковые эффекты.
  4. `[04] МЕДИА` — музыкальный сервис `Spotify`, параметры Discord Rich Presence.
  5. `[05] СИСТЕМА` — автозапуск, USB-триггер, OTA-обновления (включая чекбокс тихой загрузки/установки без окна подтверждения), лимитер ресурсов, панель инструментов, полное удаление; операции, требующие прав администратора (автозапуск, USB-триггер, тихая установка обновления, добавление папки приложения в исключения Defender, полное удаление), помечены тегом `[ADMIN]` (он же — у кнопки «ОБНОВИТЬ» в OTA-диалоге); из невышененного процесса их исполняет `CapricornAdminHelper.exe` через `ElevationHelper` (schtasks — прямая попытка с повтором повышенным при неудаче изменяющей команды, скрипты обновления/удаления — всегда повышенно; отказ в UAC — ошибка без повышения).
  6. `[06] БИНДЫ` — глобальные горячие клавиши.
  7. `[07] ПРЕСЕТЫ` — пресеты быстрого запуска: создание, переименование и удаление наборов приложений; приложения задаются списком поисковых запросов (по одному на строку). Дефолты в `AppSettings.LaunchPresets`: «Хикка» (спотифай, дискорд, стим, телеграм) и «Тыж программист» (вс код, спотифай, браузер).
  8. `[08] ПЛАН` — пользовательские напоминания и календарь (`SettingsWindow.Planner.cs`): списки с действиями «готово/изменить/удалить», редакторы с датой/временем текстом и быстрыми кнопками, сетка месяца календаря (сегодня/выбранный день подсвечены, точки событий), список событий дня, повтор и раннее напоминание. Сервисы приходят в окно через необязательные поля запроса `Reminders`/`Calendar`; `InitialTabIndex` открывает окно сразу на нужной вкладке (голос «открой календарь», бинд `OpenPlanner` — дефолт `Ctrl+Alt+P`).
- **Скролл вкладок (единый паттерн для всех 8 вкладок):** `ScrollViewer VerticalScrollBarVisibility="Auto" Padding="0,0,4,0"` → `StackPanel` → карточки `CyberCardBorderStyle`. `ScrollViewer` меряет `StackPanel` с бесконечной высотой, клипает контент по высоте области вкладки (окно 980×640, `ResizeMode="NoResize"`) и показывает scrollbar только при превышении вьюпорта; extent заканчивается на `Margin` последней карточки — прокрутки в пустоту после последнего элемента нет. В `[06]`/`[07]` список (`KeybindsList`/`PresetList`) лежит прямо в карточке того же `StackPanel` без вложенного `ScrollViewer` и без фиксированного редактора сверху, поэтому редактор уезжает вместе со страницей.

### Расположение HUD-островков
- `BatteryIslandWindow`, `MusicIslandWindow`, `PerformanceIslandWindow` — три модуля с общим индексным заголовком, кромочным «позвоночником», сегментированными шкалами и CRT-полосами за текстом. При наведении модуль раскрывается только в высоту. В компактном режиме телеметрии подписи колонок (`CPU/GPU/RAM/DSK/NET/T°`) отделены от значений: значения центрируются по колонке и усекаются при переполнении, скорость сети выводится сокращённо (`Кбит/с` → `K`, `Мбит/с` → `M`); в раскрытом режиме шкалы и значения `RAM/DSK` используют формат `использовано/всего ГБ`. Общий hover-collapse вынесен в `IslandHoverController`, пара chamfer+скобки — в `HudGeometryHelper.ApplyIslandChrome`.
- Каждый островок имеет независимую точку крепления (`IslandAnchor`): четыре угла и середины четырёх сторон рабочей области монитора. Значения хранятся в `AppSettings` (`MusicIslandAnchor`, `BatteryIslandAnchor`, `PerformanceIslandAnchor`), выбираются во вкладке `[02] ЭКРАН И HUD` и применяются через `IHudWindowHost.ApplyIslandAnchors`.
- `IslandLayoutCoordinator` подписывается на изменение размера и видимости островков и через чистый `IslandLayoutCalculator` пересчитывает позиции: островки в одной точке укладываются в колонку с зазором и выравниванием по стороне, зазоры сжимаются при нехватке места, а колонки из разных точек при пересечении сдвигаются относительно друг друга. По умолчанию музыкальный островок закреплён в верхнем центре, островок батареи — в правом верхнем углу, телеметрии — в левом верхнем углу. Тесты раскладки — `IslandLayoutCalculatorTests`.

### Ресурсы: обычный режим и жёсткое ограничение

- **Единая таблица интервалов (`Services/Core/PollIntervalCalculator.cs`):** все периодические опросы координатора (медиа, батарея, телеметрия, проверка полноэкранного приложения, USB-watch) берут интервалы из `PollIntervals.Calculate(resourceLimit, fullscreenActive, mediaState)`. Обычный режим: медиа 2 с при играющем треке / 30 с на паузе и без трека (смены ловит событие `TrackChanged` SMTC, опрос — только fallback и прогресс позиции), батарея 60 с, телеметрия 2 с, fullscreen-проверка 2 с. Полноэкранное приложение замедляет медиа/батарею/телеметрию до 5/120/5 с. Жёсткое ограничение (`ResourceLimitEnabled`): медиа 10/60 с, батарея 300 с, телеметрия 20 с, fullscreen 10 с, USB-watch 30 с; поверх таблицы — остановка речи, отключённые экранные глитчи и мгновенные open/close-анимации окон.
- **Постоянные потребители в обычном режиме:** экранный глитч рисуется короткими бёрстами с паузами по уровню (Weak — 2–5 кадров и пауза 4–9 с; событийные `TriggerBurst` остаются непрерывными), стриминговый Sherpa пропускает тишину RMS-гейтом с pre-roll чанком (как VAD у GigaAM), планировщик просыпается ровно на ближайшее срабатывание (`PlannerAlertCalculator.GetNextAlertTime`, потолок контрольной проверки 60 с / 5 мин в жёстком режиме), а `PerformanceService` перечитывает дорогие GPU/thermal PDH-счётчики не чаще раза в 10 с (CPU/RAM/диск/сеть — на каждый снимок).
- **Фоновые операции**. Окно настроек независимо запрашивает состояние автозапуска и список USB через `Task.Run`. При сбросе и закрытии версии запросов меняются, устаревшие результаты отбрасываются. `DeviceBatteryService` совмещает SetupAPI и WinRT с раздельными списками, затем объединяет показания в порядке SetupAPI → WinRT. После ожидания медиа и батареи координатор повторно проверяет фокус и завершение приложения.
- **Жёсткое ограничение (`ResourceLimiterService`):** приоритет `BelowNormal` (сохраняет более низкий `Idle`, при выключении возвращает исходный класс) + EcoQoS, `GCSettings.LatencyMode = SustainedLowLatency` на время режима (исходный восстанавливается при выключении), оптимизирующая сборка и трим рабочего набора (`EmptyWorkingSet`) в момент включения.

### Планировщик: напоминания и календарь (`Services/Core/`, вкладка `[08] ПЛАН`)
- В `CommandDispatcher.Planner.cs` метод `FindPlannerTarget` ищет запись по номеру или первому совпадению части названия без учёта регистра. При удалении без аргумента `PromptPlannerDeletion` сохраняет до девяти вариантов с идентификаторами, чтобы ответ по номеру относился к показанному списку.
- **Модели (`Models/PlannerModels.cs`):** `ReminderItem` (DueAt, snooze/complete/fire-состояние) и `CalendarEvent` (StartAt/EndAt, `CalendarRecurrence` None/Daily/Weekly/Monthly, `RemindBeforeMinutes`, alert-состояние последнего подтверждённого/отложенного вхождения). Время — локальное «wall clock» без смещения.
- **Хранение:** `ReminderService` → `%AppData%/ProjectCapricorn/reminders.json`, `CalendarService` → туда же `calendar.json`; оба — потокобезопасные списки в памяти с записью на каждую мутацию и событием `Changed` (подписки координатора и открытого окна настроек), строгая валидация при загрузке в духе `SettingsService`: повреждённый/невалидный файл сбрасывается к пустому списку с перезаписью. Сброс настроек (`ResetAllSettings`) данные плана не трогает; полное удаление приложения сносит всю папку.
- **Раскладка календаря:** `CalendarService.Expand/GetOccurrences/FirstOccurrenceAtOrAfter` — чистые вхождения в диапазоне; Monthly считается от якоря (`AddMonths(k)` от StartAt: 31 января → 28 февраля → 31 марта). Часы берутся из `Func<DateTime>`-клокa сервиса для тестируемости.
- **Срабатывание (`PlannerAlertCalculator` + `AppCoordinator.Planner.cs`):** таймер планировщика ставится на ближайшее будущее срабатывание (`GetNextAlertTime`; потолок — контрольная проверка 60 с, в жёстком ограничении 5 мин), а не тикает каждую секунду; due-напоминания (включая просроченные и пропущенные, пока приложение было закрыто) и события в окне «напомнить заранее» (пропуск не старше 24 ч) поднимают `ReminderAlertWindow` (`[ГОТОВО]`/`+10 мин`/`+1 час`/`[ОТКРЫТЬ ПЛАН]`; Esc/[X] = отложить на 10 мин), Капри прилетает с молнией и репликой, экранный глитч-бёрст, звук повторяется раз в 15 с синхронно с глитч-пульсом окна и миганием тега `FIRE` (`PlayRepeatPulse` в `ReminderAlertWindow`), окно — `Topmost`. В фокус-режиме алерты плана **не подавляются** (в отличие от само-напоминаний Капри). Очередь — по одному: подтверждение/откладывание сразу показывает следующий due-алерт; голосом активный алерт закрывают «готово» / «отложи на …» через колбэк диспетчера. Окно живёт в `WpfHudWindowHost.ShowReminderAlert/CloseReminderAlert` (silent-close при завершении, без snooze).
- **Голос и терминал (`CommandDispatcher.Planner.cs`, парсер `PlannerTimeParser`):** создание напоминаний («напомни через 10 минут …», «завтра в 9», «в 18:30», «5 мая в 12», «в пятницу в 10», числа словами), событий с повтором и длительностью («каждую неделю в среду в 14 … на час»), списки и запросы («что у меня завтра?»), удаление по номеру/названию или pending-selection по номеру (виды `ReminderDelete`/`CalendarDelete`), перенос напоминания голосом, завершение напоминания, «открой календарь». Подсказки при выборе живут 30 с, как у программ/процессов. Пулы реплик плана в `CapriPhrases` — строго по 10 вариантов, справочник — раздел `[08]` в `help_commands.json`.
- **Тесты:** `PlannerTimeParserTests`, `ReminderServiceTests`, `CalendarServiceTests`, `PlannerAlertsTests` и голосовые кейсы в `CommandDispatcherTests` (реальные сервисы на временных файлах с фиксированными часами).

### Речь (STT) и обработка команд (`Services/Speech/`, фокус-режим — в `Services/Core/`)
- `ISpeechRecognitionService.cs`, `SpeechRecognitionFactory.cs` — единый контракт и фабрика движков.
- `SherpaSpeechRecognitionService.cs`, `GigaAmSpeechRecognitionService.cs` — реализации локального распознавания; общие потоковые каналы и RMS VAD с `ArrayPool<float>` вынесены в `SpeechAudioPipeline.cs`. Стриминговый Sherpa дополнительно пропускает тишину до начала реплики тем же RMS-гейтом (`SpeechAudioPipeline.IsSpeechLevel`, последний тихий чанк — pre-roll), чтобы zipformer не декодировал пустой звук непрерывно; внутри реплики поток кормится полностью до endpoint.
- `AudioInputDeviceHelper.cs`, `MicrophoneMonitorService.cs` — перечисление, выбор и самопрослушивание микрофонов с живым усилением (`MicrophoneGain`).
- `ModelDownloadHelper.cs` — скачивание и распаковка моделей в `%AppData%/ProjectCapricorn/models/`.
- `WakeWordDetector.cs` — распознавание обращения («Капри» / «Каприкорн» / «Capri» / «Capricorn», а также никнеймы «любимая» / «милая») и окно диалога. При включённом нечётком распознавании обращение матчится фонетически (скелет/расстояние Дамерау–Левенштейна), включая разорванные («кап ри») и склеенные с командой («каприпауза») формы STT.
- `CommandDispatcher.cs` (+ `CommandDispatcher.Cleanup.cs`, `CommandDispatcher.Conversation.cs`, `CommandDispatcher.VolumePower.cs`, `CommandDispatcher.Programs.cs`, `CommandDispatcher.YouTube.cs` — обработчики по доменам, общие хелперы выбора — в `.Programs.cs`) — разбор голосовых и текстовых команд (`FrozenSet`), алиасы, маршрутизация в сервисы и ответы в облачко; разговорные триггеры в `.Conversation.cs` без побочных действий (обращения «любимая»/«моя любимая»/«ты моя любимая», признания «я тебя люблю», комплименты «красивая»/«умница»/«молодец»/«лучшая», приветствия и «как дела» — реплики `CapriPhrases.Beloved/LoveDeclaration/Compliment/Greeting/HowAreYou`, по 10 вариантов каждый); команды `фокус`/`паника`, `нагрузка` (телеметрия) и пресеты быстрого запуска (`быстрый запуск <имя>` / `пресет <имя>` — обработчик в `.Programs.cs`, список пресетов поступает через провайдер из `AppSettings.LaunchPresets`, каждое приложение запускается по лучшему совпадению `IProgramLauncherService`, отсутствующие и ошибочные перечисляются в итоговой реплике).
- `FocusModeService.cs` — единый флаг режима «Фокус / Не беспокоить»: подавление напоминаний, глитчей и островков, сохранение в `AppSettings`, событие `StateChanged` для оркестратора; откат — команда «паника», бинд или средний клик по трею.
- **Нечёткое распознавание команд (`VoiceTextNormalizer.cs`, `FuzzyIntentMatcher.cs`, `CommandDispatcher.Fuzzy.cs`)** — работает только как fallback после точной цепочки алиасов/префиксов и только при включённом `AppSettings.VoiceFuzzyMatchingEnabled` (тумблер `[FUZZY_VOICE]` во вкладке `[03] ГОЛОС И ЗВУК`, по умолчанию включён; тот же флаг отключает нечёткий wake-word). Конвейер: единая нормализация (lowercase, `ё→е`, пунктуация) → выученные алиасы → уверенный фонетический матч целой фразы (скелет согласных классов с оглушением и аканьем, стемы окончаний, расстояние Дамерау–Левенштейна, выравнивание токенов с отрывом от второго кандидата) → нечёткие токеновые префиксы с сохранением аргумента (запуск/убийство программ, громкость с числом, планировщик, поиск) → ключевые основы однозначных интентов («следующ…», «громче…»). Уверенный матч безопасных/средних интентов исполняется и запоминается в `VoiceAliasMemoryService` (`%AppData%/ProjectCapricorn/voice_aliases.json`, лимит 200, сброс настроек память не трогает); неоднозначный матч и любые нечёткие опасные команды (питание, выход) не исполняются, а уходят в pending-подтверждение на 15 сек (`CapriPhrases.ConfirmAskDangerous`/`FuzzySuggest`, пулы строго по 10) — «да»/«нет» принимается и после окна wake-word через `TryHandlePendingConfirmationInput` в `AppCoordinator.OnSpeechRecognized`.

### Эффекты, звук и анимации (`Services/Effects/`)
- `SpeechBubbleService.cs` — управление очередью и приоритетами реплик в `SpeechBubbleWindow`. Текст реплики окно выводит декодом: сначала глитч-статика (блоки/символы один-в-один вместо букв, пробелы на месте — моноширинное облачко сразу имеет финальный размер), слева направо идёт фронт `█`, на пунктуации — паузы-биты, хвост перерандомливается каждый тик (30 мс); длительность масштабируется от длины (280–850 мс), автоскрытие продлевается на время декода, `LiveSetting` на время анимации выключен. При подавленных эффектах (`WindowAnimationHelper.AreEffectsSuppressed`) текст показывается мгновенно.
- `SoundService.cs` — воспроизведение 57 встроенных 16-битных `.wav`-эффектов без повтора подряд. У каждого `SoundEffect` строго 3–5 вариантов (прикрыто `SoundServiceTests` вместе с существованием файлов и непустым звуком): варианты различаются контуром/ритмом, а не транспозицией одного патча. Звуковая ДНК Капри (генератор — `tools/generate_capri_sounds.py`, правки звука вносим туда, файлы не рисуем руками): голосоподобные chirp-подъёмы с вибрато и фирменный wink-chirp в конце успешных звуков, глитч-статтеры у `GlitchBurst`/`CmdError`, трескучая молния (crackle + zap-свип + «приземляющий» chirp у `ArriveLightning`, прощальный писк у `DepartLightning`), насмешливый wah вместо жёсткого баззера у `CmdError`, протестный писк перед щелчком выключения у `ShutdownPowerOff`; `StartupBoot` заканчивается фирменным двойным пингом `WakePing`. Выходной `WaveOut` не долгоживущий: при смене дефолтного render-устройства (уведомления `MMDeviceNotificationClient` только выставляют флаг), остановке потока (`PlaybackStopped`/`PlaybackState`) или отсутствии устройства на старте миксер и кэш звуков сохраняются, а устройство пересоздаётся лениво на следующем `Play()` — звук возвращается после выключения/включения наушников без перезапуска приложения (регрессия прикрыта фейковым плеером в `SoundServiceTests` и настоящим `WaveOut` в `SoundServiceIntegrationTests`, `Category=Integration`).
- `ScreenGlitchService.cs` — интенсивность и расписание экранных глитчей, отдельный запрет на время фокус-режима. Постоянный уровень рисуется бёрстами кадров с паузами по профилю уровня (оверлей между бёрстами пуст, но не пересоздаётся), событийные бёрсты `TriggerBurst` — непрерывно до своего таймера; границы оверлея синхронизируются только при создании/смене монитора, не на каждый кадр.
- При подавленных эффектах `AttachGlitchAnimations` разрешает исходное закрытие WPF без повторного вызова `Close()` внутри `Closing`. При обычной анимации проверяется, не закрылось ли окно до завершения эффекта. Проверка несохранённых пресетов предшествует анимации.
- `WindowAnimationHelper.cs`, `WindowClickThroughHelper.cs` — единый язык движения для всех бескадровых окон, режим click-through (`WS_EX_TRANSPARENT`), скрытие из Alt+Tab. `PlaySeamOpen`/`PlaySeamClose` (200/160 мс; 120 мс для облачка и расшифровки) открывают и закрывают окно по мотиву «шва» Капри: окно отрывается от ближайшего края с хроматическими эхо-полосами (фиолет/красный/синий), наложенными через `Adorner` поверх любого корневого контента, и схлопывается обратно в шов в последние миллисекунды. `PlayIslandBoot`/`PlayIslandShutdown` (240/180 мс) — появление/уход островков: позвоночник снизу вверх → индекс → контент срезом → скобки; `PlayIslandModeTick` даёт короткую полоску на смене компакт/expanded (вызывается из `IslandHoverController`). `AttachAmbientGlitch` рисует «системный сбой» (разрыв строки, выпадение цветового канала, шов у кромки) на отдельном `GlitchShift`, чтобы не конфликтовать с `WindowTranslate` анимаций открытия; событийные бёрсты — `TriggerGlitch(window)` при смене трека, LOW_BATT/перегреве и новом алерте. Все эффекты гасятся единым набором флагов `IsLowResourceMode`, `IsFullscreenSuppressed`, `IsFocusModeSuppressed` (последние два выставляет `AppCoordinator`) и `SystemParameters.ClientAreaAnimation` (суммарный `AreEffectsSuppressed` публичен — его же читает декод текста облачка). Полноэкранные сцены `FirstRunIntrusion`/`PowerTransition` имеют собственную режиссуру и этот хелпер не используют.
- `DragThrowPhysics.cs` — физика броска, отскока и ухода персонажа от краёв экрана.
- `CapriPerchCalculator.cs` рассчитывает рамку, контакт и поворот по четырём кромкам. Спрайты 1/4 сидят, 2/5 лежат. На тонкой панели опора сдвигается к нижнему контуру силуэта, чтобы ноги не уходили за экран.
- `ForegroundWindowDetector.cs` сверяет HWND основной панели с ABM_GETTASKBARPOS, дополнительные панели ищет по Shell_SecondaryTrayWnd. В обоих случаях проверяет монитор, автоскрытие и фактическую видимость. `PerchSurface.cs` хранит физическую геометрию, PID и HMONITOR и переводит координаты в DIP.
- `PerchBehaviorController.cs` выбирает другую позу через 25–55 с, сохраняет паузы и ограничивает возврат тремя попытками с интервалами 3–7,5 с. `MainWindow.Perch.cs` сопровождает HWND одним таймером (16 мс, ожидание возврата 250 мс, подавление 500 мс). Монитор обновляется раз в секунду и при изменении DPI. Повторный drag отменяет возврат. Пулы `PerchEdgeSlip`, `PerchDraggedOff`, `PerchReturn` содержат по 10 фраз без повтора подряд. Сворачивание и автоскрытие проходят без реплик.
- `DisplayMonitorHelper.cs`, `FullscreenAppDetector.cs` — границы/DPI мониторов и авто-пауза при полноэкранных играх.
- `MarkdownFlowDocumentRenderer.cs` — рендеринг Markdown-описаний релизов в `FlowDocument`.

### Медиа, устройства и интеграции (`Services/Media/`; батарея — в `Services/System/`, трей и хоткеи — в `Services/Core/`)
- `MusicMediaService.cs` — управление воспроизведением и метаданными Spotify через WinRT SMTC (`WM_APPCOMMAND` / `keybd_event` как fallback); на изменения сессии/трека/воспроизведения поднимает событие `TrackChanged` (подписки на `SessionsChanged` менеджера и `PlaybackInfoChanged`/`MediaPropertiesChanged` выбранной сессии), по нему координатор перечитывает состояние внеочередного опроса.
- `YouTubeService.cs` — открытие главной/истории YouTube и парсинг топ-5 видео по поисковому запросу.
- `DeviceBatteryService.cs` — опрос заряда Bluetooth-устройств (SetupAPI + WinRT `DeviceInformation`).
- `DiscordRichPresenceService.cs` — публикация статуса трека, модели STT и версии в Discord.
- `TrayIconService.cs` — иконка в системном трее (`Shell_NotifyIcon`), системные уведомления и средний клик как «паника-кнопка» фокус-режима.
- `GlobalHotkeyService.cs` — глобальные бинды (`RegisterHotKey` / `WM_HOTKEY`).

### Система, обслуживание и жизненный цикл (`Services/System/`)
- `SettingsService.Save` сериализует снимок до передачи в фоновую задачу. Один писатель вызывает `File.WriteAllTextAsync`, объединяя промежуточные изменения. До завершения записи `Load` возвращает последний снимок. `FlushAsync` используется перед удалением данных и при завершении приложения.
- `SettingsService.cs`, `SingleInstanceGuard.cs` — хранение JSON-настроек в `%AppData%/ProjectCapricorn` и защита от двойного запуска (`Mutex`). Загрузка настроек строгая (`UnmappedMemberHandling.Disallow`, проверка `Enum.IsDefined` всех persisted enum, непустого `Keybinds` и валидности `LaunchPresets` — непустые уникальные имена и непустые списки приложений): повреждённый или несовместимый `settings.json` не мигрируется, а целиком сбрасывается к настройкам по умолчанию с перезаписью файла; отсутствующий файл — первый запуск с дефолтами. Флаг `FirstRunCompleted` (дефолт `false`; в старых файлах отсутствует → сцена первого запуска один раз показывается всем после обновления) открывает доступ к сцене взлома из `MainWindow_Loaded`. Дефолтные бинды (`AppSettings.Keybinds`): `Ctrl+Alt+Space` → `ResourceLimit`, `Ctrl+Alt+A` → `DiscordRpc`, `Ctrl+Alt+Z` → `FocusMode`; валидный существующий файл загружается как есть, бинды в него не подмешиваются.
- `AutoStartService.cs`, `UsbTriggerService.cs` (+ `TaskSchedulerHelper.cs`) — автозапуск через Планировщик заданий и триггер запуска/выхода по USB-флешке. Команды schtasks по умолчанию выполняет `ElevationHelper` (см. ниже).
- `ResourceLimiterService.cs` — жёсткое ограничение ресурсов: снижение приоритета до `BelowNormal` с сохранением `Idle` и восстановлением исходного класса при выключении, EcoQoS, `GCSettings.LatencyMode = SustainedLowLatency` на время режима с восстановлением исходного при выключении, при включении — оптимизирующая сборка мусора и трим рабочего набора (`EmptyWorkingSet`); координатор поверх этого останавливает речь, гасит экранные глитчи и замедляет все опросы по таблице `PollIntervalCalculator`.
- Для ручного и тихого OTA после `DownloadUpdateAsync` вызывается `PrepareUpdateAsync` (фоновая распаковка ZIP и асинхронная запись скрипта), затем `ApplyUpdateAndRestart`. Закрытие диалога отменяет загрузку и подготовку. Тест использует временный ZIP без запуска скрипта.
- `UpdateService.cs`, `UninstallService.cs` — проверка/загрузка релизов GitHub и полное автоудаление приложения: удаление задач автозапуска/USB-триггера, снятие исключения Defender, `%AppData%\ProjectCapricorn`, `%TEMP%\ProjectCapricornUpdate`, sweep осиротевших `capricorn-autostart-*/capricorn-usb-*/capricorn-defender-*/capricorn-uninstall-*` во временной папке и повышенный скрипт самоудаления папки приложения с retry-циклом сноса (до 30 с — демон повышения может ещё держать свой exe). Ошибки шагов собираются в `UninstallResult.Errors` (включая отказ UAC при запуске скрипта — сам скрипт при этом удаляется), а не глотаются: `AppCoordinator.PerformFullUninstall` показывает их облачком `[SYS//UNINSTALL]` и откладывает завершение приложения на 5 секунд; `CanDeleteApplicationDirectory` по-прежнему запрещает снос dev-папки/корня диска/Windows (этот случай тоже попадает в ошибки). Применение обновления и скрипт самоудаления запускаются повышенно через `ElevationHelper`.
- `SystemVolumeService.cs`, `SystemPowerService.cs` — громкость ПК (CoreAudio) и выключение/перезагрузка/блокировка (с `PowerTransitionOverlayWindow`).
- `ProgramLauncherService.cs`, `RussianPhoneticTranscriber.cs`, `ProcessKillerService.cs` — поиск/запуск программ (с RU→EN транскрипцией) и завершение процессов.
- `RegistryAuditService.cs`, `TempCleanupService.cs`, `BrowserCleanupService.cs` (+ `FileCleanupHelper.cs`) — аудит реестра (только чтение), очистка `TEMP` и кэша/истории браузеров.
- `PerformanceService.cs` (+ `PerformanceService.Native.cs`, `PerformanceService.Format.cs`, `IPerformanceService.cs`) — телеметрия: счётчики CPU/GPU/температуры, Win32 `GlobalMemoryStatusEx`/`GetDiskFreeSpaceEx`, дельта сетевых счётчиков `NetworkInterface`, форматирование сводки. Дорогие GPU/thermal PDH-счётчики перечитываются не чаще раза в 10 с (`SlowCounterMinInterval`, между чтениями отдаётся кэш), снимок сериализован локом на случай одновременных вызовов от островка и голосовой сводки.
- `ElevationHelper.cs` (+ `IElevationHelper`, `ElevationDaemonTransport.cs`, отдельный `AdminHelper/CapricornAdminHelper.exe`, общий проект `ElevationProtocol/`) — исполнение `[ADMIN]`-операций из невышенного процесса через ленивого повышенного демона: демон стартует один раз при первой операции, требующей повышения (`Verb=runas`, один запрос UAC на сессию приложения), дальше все операции идут по именованной трубе (JSON-строка запроса/ответа, GUID-имя трубы; трубу слушает невышенное приложение, демон подключается клиентом — иначе Windows режет доступ по ACL/MIC, приложение проверяет PID демона, демон сам завершается при завершении приложения); ответ ограничен таймаутом 185 с. Изменяющая команда schtasks определяется по первому токену аргументов с учётом кавычек; команды `/Create`, `/Delete`, `/Run`, `/End` сначала пробуются напрямую и при неудаче повторяются через демона. Процессы собирают stdout/stderr параллельно и при таймауте завершаются вместе с дочерним деревом. PowerShell-скрипты обновления/удаления демон запускает всегда повышенно и без ожидания (скрипт ждёт завершения приложения сам); уже повышенный процесс исполняет всё напрямую. Повторные попытки подключения демона используют ограниченную экспоненциальную паузу. Отказ в UAC (Win32 1223) и отсутствие helper'а рядом с exe — ошибка для вызывающего (облачко/диалог), приложение продолжает работать без повышения.
- `DefenderExclusionService.cs` — добавление и снятие исключения папки приложения (`AppContext.BaseDirectory`) в Microsoft Defender: временный `.ps1` с `Get-MpPreference`-guard'ом (`ExclusionPath -notcontains` для добавления, `-contains` для снятия `Remove-MpPreference -ExclusionPath`) выполняется повышенно через `ElevationHelper` (`wait: true`), файл скрипта удаляется после завершения; уже исключённая папка повторно не добавляется, снятие работает и при отсутствующей папке и вызывается при полном удалении приложения (колбэк `removeDefenderExclusion` в `UninstallService.ExecuteUninstall`). Кнопка `[ДОБАВИТЬ В DEFENDER] [ADMIN]` — карточка `[DEFENDER_PROTOCOL]` во вкладке `[05] СИСТЕМА`, результат пишется в статус-текст карточки (успех — зелёным, ошибка/`UAC`-отказ — красным с текстом из демона). Тесты скрипта и потока — `DefenderExclusionServiceTests` с фейковым `IElevationHelper`, настоящий Defender в тестах не трогается.

---

## 4. Сборка, тесты и запуск

```powershell
# Сборка решения
dotnet build ProjectCapricorn.slnx -c Release

# Запуск всех модульных тестов (xUnit)
dotnet test tests\ProjectCapricorn.Tests\ProjectCapricorn.Tests.csproj -c Release

# Интеграционные тесты (Trait Category=Integration) изолированы по умолчанию и не выполняются:
# настоящий демон повышения прав с schtasks /Query, реальный приоритет процесса тест-хоста.
# Обычный прогон их пропускает; запуск вручную — только с явным opt-in:
$env:CAPRICORN_INTEGRATION_TESTS = "1"
dotnet test tests\ProjectCapricorn.Tests\ProjectCapricorn.Tests.csproj -c Release --filter "Category=Integration"

# Рендер окон в PNG для визуальной проверки UI (выборочно — префиксы сценариев; --list — список)
dotnet run --project RenderHarness -c Release -- --list
dotnet run --project RenderHarness -c Release -- settings-tab5 update-normal
# Покадровая проверка новых анимаций и глитчей окон (пик/сеттл, ховер, подавление)
dotnet run --project RenderHarness -c Release -- seam island-boot island-shutdown window-glitch island-hover-tick suppressed-open

# Запуск приложения (без повышения; UAC — только для [ADMIN]-операций через CapricornAdminHelper.exe)
dotnet run --project ProjectCapricorn

# Релизная публикация и упаковка ProjectCapricorn.zip
.\build.ps1
```
