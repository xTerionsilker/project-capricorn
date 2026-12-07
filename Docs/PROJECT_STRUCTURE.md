# Архитектура и структура Project Capricorn

Документ описывает технологический стек, файловую структуру репозитория и назначение основных модулей, чтобы быстро ориентироваться в кодовой базе.

---

## 1. Технологический стек и конфигурация

- **Платформа:** `.NET 11` (`net11.0-windows10.0.22000.0`, `win-x64`), C# 15 (версия языка по умолчанию для SDK, `LangVersion` не закреплён), `Nullable` и `ImplicitUsings` включены.
- **UI:** WPF (Windows Presentation Foundation), тема тёмного ретро-футуризма (описана в `AGENTS.md`).
- **Права доступа:** обязательный запуск от имени администратора (`requireAdministrator` в `ProjectCapricorn/app.manifest`).
- **Решение и сборка:** `ProjectCapricorn.slnx`, `ProjectCapricorn/ProjectCapricorn.csproj` (версия `1.10.0-release`), скрипты релизной упаковки `build.ps1` / `build.bat`.
- **NuGet-зависимости приложения:**
  - `NAudio` (`3.3.0`) — захват микрофона, воспроизведение звуков, управление системной громкостью.
  - `Vosk` (`0.3.38`), `Whisper.net` + `Whisper.net.Runtime` (`1.9.1`), `org.k2fsa.sherpa.onnx` (`2.0.3`) — оффлайн-распознавание речи (Vosk, Whisper, Sherpa-ONNX, GigaAM-v4).
  - `DiscordRichPresence` (`1.6.1.70`) — статус текущего трека и активности в Discord.
  - `System.Speech` (`11.0.0`) — SAPI-движок локального TTS (fallback, если нет natural-голосов Windows).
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
│   ├── release-capricorn/             # Сборка и публикация релиза на GitHub
│   ├── trello-release-sync/           # Синхронизация релизных карточек в Trello
│   └── web-design-guidelines/         # Аудит UI/UX по гайдлайнам
├── Docs/
│   └── PROJECT_STRUCTURE.md           # Этот документ
├── ProjectCapricorn.slnx              # Решение .NET
├── README.md                          # Пользовательская документация
├── AGENTS.md                          # Правила работы с кодом и палитра UI
├── LICENSE                            # Лицензия MIT
├── build.ps1 / build.bat              # Тесты, публикация и упаковка ProjectCapricorn.zip
├── tests/ProjectCapricorn.Tests/      # Модульные тесты (xUnit)
│   ├── ProjectCapricorn.Tests.csproj
│   ├── AudioAndDisplayTests.cs
│   ├── AutoStartServiceTests.cs
│   ├── BrowserCleanupServiceTests.cs
│   ├── CapriPrankServiceTests.cs
│   ├── CharacterVisualsTests.cs
│   ├── CommandDispatcherTests.cs
│   ├── DeviceBatteryServiceTests.cs
│   ├── DragThrowPhysicsTests.cs
│   ├── FocusModeServiceTests.cs
│   ├── IslandLayoutCalculatorTests.cs # Раскладка по 8 точкам крепления, зазоры, отсутствие пересечений
│   ├── KeybindAndResourceTests.cs
│   ├── MarkdownFlowDocumentRendererTests.cs
│   ├── ModAssetServiceTests.cs
│   ├── ModPackServiceTests.cs      # Манифесты, совместимость, зависимости, импорт/экспорт ZIP
│   ├── PerformanceServiceTests.cs
│   ├── ProgramAndProcessServiceTests.cs
│   ├── RegistryAuditServiceTests.cs
│   ├── ScreenGlitchServiceTests.cs
│   ├── SettingsTests.cs
│   ├── SingleInstanceGuardTests.cs
│   ├── SoundServiceTests.cs
│   ├── SpeechBubbleServiceTests.cs
│   ├── SpeechSynthesisServiceTests.cs
│   ├── SystemVolumeServiceTests.cs
│   ├── TempCleanupServiceTests.cs
│   ├── UninstallServiceTests.cs
│   ├── UpdateServiceTests.cs
│   ├── UsbTriggerServiceTests.cs
│   └── WakeWordDetectorTests.cs
└── ProjectCapricorn/                  # Основное приложение WPF
    ├── ProjectCapricorn.csproj        # Конфигурация сборки, версия и пакеты
    ├── app.manifest                   # UAC-манифест (requireAdministrator)
    ├── App.xaml(.cs)                  # Точка входа, ресурсы UI, Composition Root
    ├── AssemblyInfo.cs                # Атрибуты темы WPF и InternalsVisibleTo для тестов
    ├── MainWindow.xaml(.cs)           # Оверлей персонажа (+ Animations.cs, Input.cs)
    ├── SettingsWindow.xaml(.cs)       # Окно настроек (+ Navigation.cs, KeybindsAndPranks.cs)
    ├── Constants/
    │   ├── CapriPalette.cs            # Замороженные кисти фирменной палитры HUD
    │   └── CapriPhrases.cs            # Шаблоны реплик и заголовков Капри (строго по 5 вариантов)
    ├── Models/
    │   ├── AppSettings.cs             # Модель настроек приложения и пранков
    │   ├── IslandAnchor.cs           # 8 точек крепления островков, подписи и независимые расположения
    │   ├── KeybindModels.cs           # Модели глобальных горячих клавиш
    │   ├── ModManifest.cs             # Манифест мод-пака (schema, id, версия, автор, зависимости, превью)
    │   ├── ModPackInfo.cs             # Установленный пак, его статус и порядок загрузки
    │   ├── ModPackageResult.cs        # Результат импорта/экспорта ZIP с паками
    │   ├── PerformanceSnapshot.cs     # Мгновенный снимок нагрузки системы для телеметрического HUD-островка и голосовой сводки (CPU/GPU/RAM/диск/сеть/t°, перегрев > 80 °C)
    │   ├── ReleaseHistoryItem.cs      # Элемент истории релизов GitHub
    │   ├── ScreenBounds.cs            # Границы и DPI монитора
    │   ├── SpeechVoiceInfo.cs         # Голос TTS (`SpeechVoiceInfo`), окраска `SpeechTone` (обычный/шёпот/злой), выбор лучшего голоса `SpeechVoiceSelection`
    │   └── UpdateInfo.cs              # Данные доступного OTA-обновления
    ├── Views/
    │   ├── BatteryIslandWindow.xaml(.cs)         # Островок заряда Bluetooth-устройств (модуль правой HUD-рейки)
    │   ├── CommandTerminalWindow.xaml(.cs)       # Текстовый терминал команд
    │   ├── GlitchTrailOverlayWindow.xaml(.cs)    # Оверлей следов при перетаскивании
    │   ├── HelpWindow.xaml(.cs)                  # Окно справки (Команды и Версии — сворачиваемые списки с общим HUD-шаблоном; инструкция по созданию мода)
    │   ├── HudGeometryHelper.cs                  # Общая геометрия скошенных углов и HUD-скоб
    │   ├── IIslandLayoutParticipant.cs           # Порт островка для общей раскладки рейки
    │   ├── IslandLayoutCoordinator.cs            # Подписка на размер/видимость и пересчёт позиций по точкам крепления
    │   ├── LightningOverlayWindow.xaml(.cs)      # Оверлей разряда молнии при уходе/прилёте
    │   ├── MusicIslandWindow.xaml(.cs)           # Музыкальный островок (Spotify / YT Music), модуль рейки
    │   ├── PerformanceIslandWindow.xaml(.cs)     # Островок телеметрии (CPU/GPU/RAM/диск/сеть/t°), модуль рейки
    │   ├── PowerTransitionOverlayWindow.xaml(.cs)# CRT-оверлей перед операциями питания
    │   ├── ScreenGlitchOverlayWindow.xaml(.cs)   # Полноэкранный click-through оверлей глитчей
    │   ├── SpeechBubbleWindow.xaml(.cs)          # HUD-облачко реплик и ответов
    │   ├── SpeechTranscriptWindow.xaml(.cs)      # Оверлей живой расшифровки речи
    │   ├── UpdateDialogWindow.xaml(.cs)          # Диалог подтверждения и загрузки OTA
    │   ├── WinlockerOverlayWindow.xaml(.cs)      # Полноэкранный пранк-винлокер
    │   └── WpfHudWindowHost.cs                   # WPF-реализация порта IHudWindowHost
    ├── Themes/
    │   └── CapricornTheme.xaml              # Общая дизайн-система HUD: токены палитры, типографика, стили карточек/кнопок/полей/прогресс-бара/тултипов
    ├── Resources/
    │   └── app.ico                    # Иконка приложения и окна
    ├── Assets/
    │   ├── Data/help_commands.json    # Справочник команд и псевдонимов для HelpWindow
    │   ├── Sprites/Character/         # Спрайты персонажа (1.png – 6.png)
    │   └── Sounds/                    # 43 звуковых эффекта (.wav, 16-bit PCM)
    └── Services/                      # Сервисы, порты и Win32/WinRT-адаптеры
        ├── AppCoordinator.cs          # Главный оркестратор (+ SettingsAndPolling.cs, SpeechAndUpdates.cs)
        ├── AppCoordinatorServices.cs  # Контейнер зависимостей для AppCoordinator
        ├── FocusModeService.cs        # Режим «Фокус / Не беспокоить» (+ IFocusModeService.cs)
        ├── PerformanceService.cs      # Телеметрия CPU/GPU/RAM/диск/сеть/t° (+ .Native.cs, .Format.cs, IPerformanceService.cs)
        ├── SpeechSynthesisService.cs  # Локальный TTS: WinRT natural-голоса + SAPI fallback (+ .Backends.cs, ISpeechOutput.cs)
        ├── ICharacterView.cs          # Порт главного окна персонажа
        ├── IHudCoordinator.cs         # Порт координатора для MainWindow
        ├── IHudWindowHost.cs          # Порт управления дочерними окнами и островками
        ├── IslandLayoutCalculator.cs  # Чистая бесконфликтная раскладка по точкам крепления (углы и середины сторон)
        ├── IScreenGlitchService.cs    # Порт экранных глитчей и IScreenGlitchOverlay
        ├── IUiDispatcher.cs           # Абстракция UI-потока и таймеров
        ├── WpfUiDispatcher.cs         # WPF-реализация IUiDispatcher
        └── ...                        # Доменные сервисы (см. раздел 3)
```

---
## 3. Где что искать: путеводитель по подсистемам

### Точка входа, архитектура и оркестрация
Приложение построено вокруг явного Composition Root и разделения логики от WPF через порты (интерфейсы):
- **`App.xaml(.cs)`** — проверяет единственный экземпляр (`SingleInstanceGuard`), собирает все зависимости в `AppCoordinatorServices`, инициализирует `MainWindow` и общие XAML-ресурсы (цвета, CRT-полосы, стили скроллбара).
- **`Services/AppCoordinator.cs`** (+ `AppCoordinator.SettingsAndPolling.cs`, `AppCoordinator.SpeechAndUpdates.cs`) — управляет запуском/завершением сервисов, таймерами опроса (медиа, батарея, напоминания), переключением STT-движков, OTA-проверками и открытием окон без прямой зависимости от WPF-типов.
- **Порты (`ICharacterView`, `IHudCoordinator`, `IHudWindowHost`, `IScreenGlitchService`, `IUiDispatcher`)** — изолируют `AppCoordinator` и сервисы от `System.Windows` для модульного тестирования; WPF-реализации сосредоточены в `Views/WpfHudWindowHost.cs` и `Services/WpfUiDispatcher.cs`.

### Главное окно и настройки
- **`MainWindow.xaml(.cs)`** (+ `MainWindow.Animations.cs`, `MainWindow.Input.cs`) — прозрачный `Topmost`-оверлей Капри: анимации прилёта/улёта, аура, Drag&Drop с инерцией (`DragThrowPhysics`), реакция на команды и дискретный индикатор `[FOCUS//DND]` фокус-режима.
- **`SettingsWindow.xaml(.cs)`** (+ `SettingsWindow.Navigation.cs`, `SettingsWindow.KeybindsAndPranks.cs`) — окно настроек (`880×560`) с 8 вкладками:
  1. `[01] КАПРИ` — масштаб, таймер бездействия, частота напоминаний, режим «Фокус / Не беспокоить».
  2. `[02] ЭКРАН И HUD` — монитор, глитчи, островки музыки, батареи и телеметрии, их точки крепления (углы и середины сторон), полупрозрачность островков и окон, эффекты только на выбранном мониторе.
  3. `[03] ГОЛОС И ЗВУК` — движок STT, выбор микрофона, усиление (`10%–300%`) и тест прослушивания микрофона, локальный TTS (вкл/выкл, выбор женского голоса и скорость речи 80–200 %, по умолчанию 125 %), звуковые эффекты.
  4. `[04] МЕДИА` — провайдер (`Spotify` / `YouTube Music`), параметры Discord Rich Presence.
  5. `[05] СИСТЕМА` — автозапуск, USB-триггер, OTA-обновления (включая чекбокс тихой загрузки/установки без окна подтверждения), лимитер ресурсов, панель инструментов, полное удаление.
  6. `[06] БИНДЫ` — глобальные горячие клавиши.
  7. `[07] ПРАНКИ` — управление пранками, ручной запуск и разблокировка Диспетчера задач.
  8. `[08] МОДЫ` — список мод-паков со статусом совместимости и превью, импорт/экспорт ZIP, включение и отключение паков.

### Расположение HUD-островков
- `BatteryIslandWindow`, `MusicIslandWindow`, `PerformanceIslandWindow` — три модуля с общим индексным заголовком, кромочным «позвоночником», сегментированными шкалами и CRT-полосами за текстом. При наведении модуль раскрывается только в высоту.
- Каждый островок имеет независимую точку крепления (`IslandAnchor`): четыре угла и середины четырёх сторон рабочей области монитора. Значения хранятся в `AppSettings` (`MusicIslandAnchor`, `BatteryIslandAnchor`, `PerformanceIslandAnchor`), выбираются во вкладке `[02] ЭКРАН И HUD` и применяются через `IHudWindowHost.ApplyIslandAnchors`.
- `IslandLayoutCoordinator` подписывается на изменение размера и видимости островков и через чистый `IslandLayoutCalculator` пересчитывает позиции: островки в одной точке укладываются в колонку с зазором и выравниванием по стороне, зазоры сжимаются при нехватке места, а колонки из разных точек при пересечении сдвигаются относительно друг друга. По умолчанию все три островка закреплены в правом верхнем углу (прежняя правая HUD-рейка). Тесты раскладки — `IslandLayoutCalculatorTests`.

### Речь (STT) и обработка команд (`Services/`)
- `ISpeechRecognitionService.cs`, `SpeechRecognitionFactory.cs` — единый контракт и фабрика движков.
- `VoskSpeechRecognitionService.cs`, `WhisperSpeechRecognitionService.cs`, `SherpaSpeechRecognitionService.cs`, `GigaAmSpeechRecognitionService.cs` — реализации локального распознавания; общие потоковые каналы и RMS VAD с `ArrayPool<float>` вынесены в `SpeechAudioPipeline.cs`.
- `AudioInputDeviceHelper.cs`, `MicrophoneMonitorService.cs` — перечисление, выбор и самопрослушивание микрофонов с живым усилением (`MicrophoneGain`).
- `ModelDownloadHelper.cs` — скачивание и распаковка моделей в `%AppData%/ProjectCapricorn/models/`.
- `WakeWordDetector.cs` — распознавание обращения («Капри» / «Каприкорн» / «Capri» / «Capricorn») и окно диалога.
- `CommandDispatcher.cs` (+ `CommandDispatcher.SystemHandlers.cs`) — разбор голосовых и текстовых команд (`FrozenSet`), алиасы, маршрутизация в сервисы и ответы в облачко; команды `фокус`/`паника` и `нагрузка` (телеметрия).
- `FocusModeService.cs` — единый флаг режима «Фокус / Не беспокоить»: подавление напоминаний, пранков, глитчей и островков, сохранение в `AppSettings`, событие `StateChanged` для оркестратора; откат — команда «паника», бинд или средний клик по трею.

### Эффекты, звук, анимации и моды (`Services/`)
- `SpeechBubbleService.cs` — управление очередью и приоритетами реплик в `SpeechBubbleWindow`.
- `SoundService.cs` — воспроизведение 43 встроенных 16-битных `.wav`-эффектов без повтора подряд.
- `ModAssetService.cs` (+ `ModAssetService.Catalog.cs`, `ModAssetService.Packages.cs`) — загрузка пользовательских спрайтов и звуков **только** из мод-паков `%AppData%/ProjectCapricorn/mods/packs/`, discovery и проверка паков, импорт/экспорт ZIP. Разрозненные файлы в `mods/sprites/` и `mods/sounds/` не поддерживаются. Статусы паков: `OK` (загружен), `OFF` (отключён), `VER` (несовместимая версия), `DEP` (проблема с зависимостью), `CYC` (цикл зависимостей), `ERR` (ошибка манифеста).
- `ModManifestValidator.cs`, `ModVersion.cs` — валидация `manifest.json` (schema, id, версия, автор, зависимости, превью), диапазона совместимости и сравнение версий; применение порядка загрузки «сначала зависимости» и отключенных/несовместимых паков.
- `ScreenGlitchService.cs` — интенсивность и расписание экранных глитчей, отдельный запрет на время фокус-режима.
- `SpeechSynthesisService.cs` (+ `SpeechSynthesisService.Backends.cs`, `ISpeechOutput.cs`) — локальный TTS для реплик Капри: WinRT natural-голос (приоритет женского русского) с fallback на SAPI, SSML-окраски «обычный/шёпот/злой», скорость речи 80–200 % (по умолчанию 125 %) и отмена предыдущей речи; вызывается из `SpeechBubbleService`.
- `PerformanceService.cs` (+ `PerformanceService.Native.cs`, `PerformanceService.Format.cs`) — телеметрия: счётчики CPU/GPU/температуры, Win32 `GlobalMemoryStatusEx`/`GetDiskFreeSpaceEx`, дельта сетевых счётчиков `NetworkInterface`, форматирование сводки.
- `WindowAnimationHelper.cs`, `WindowClickThroughHelper.cs` — глитч-анимации окон, режим click-through (`WS_EX_TRANSPARENT`), скрытие из Alt+Tab.
- `DragThrowPhysics.cs` — физика броска, отскока и ухода персонажа от краёв экрана.
- `DisplayMonitorHelper.cs`, `FullscreenAppDetector.cs` — границы/DPI мониторов и авто-пауза при полноэкранных играх.
- `MarkdownFlowDocumentRenderer.cs` — рендеринг Markdown-описаний релизов в `FlowDocument`.

### Медиа, устройства и интеграции (`Services/`)
- `MusicMediaService.cs` — управление воспроизведением и метаданными Spotify / YouTube Music через WinRT SMTC (`WM_APPCOMMAND` / `keybd_event` как fallback).
- `YouTubeService.cs` — открытие главной/истории YouTube и парсинг топ-5 видео по поисковому запросу.
- `DeviceBatteryService.cs` — опрос заряда Bluetooth-устройств (SetupAPI + WinRT `DeviceInformation`).
- `DiscordRichPresenceService.cs` — публикация статуса трека, модели STT и версии в Discord.
- `TrayIconService.cs` — иконка в системном трее (`Shell_NotifyIcon`), системные уведомления и средний клик как «паника-кнопка» фокус-режима.
- `GlobalHotkeyService.cs` — глобальные бинды (`RegisterHotKey` / `WM_HOTKEY`).

### Система, обслуживание и жизненный цикл (`Services/`)
- `SettingsService.cs`, `SingleInstanceGuard.cs` — хранение JSON-настроек в `%AppData%/ProjectCapricorn` и защита от двойного запуска (`Mutex`).
- `AutoStartService.cs`, `UsbTriggerService.cs` (+ `TaskSchedulerHelper.cs`) — автозапуск через Планировщик заданий и триггер запуска/выхода по USB-флешке.
- `ResourceLimiterService.cs` — режим экономии ресурсов (EcoQoS, приоритет процесса, сжатие памяти).
- `UpdateService.cs`, `UninstallService.cs` — проверка/загрузка релизов GitHub и полное автоудаление приложения.
- `SystemVolumeService.cs`, `SystemPowerService.cs` — громкость ПК (CoreAudio) и выключение/перезагрузка/блокировка (с `PowerTransitionOverlayWindow`).
- `ProgramLauncherService.cs`, `RussianPhoneticTranscriber.cs`, `ProcessKillerService.cs` — поиск/запуск программ (с RU→EN транскрипцией) и завершение процессов.
- `RegistryAuditService.cs`, `TempCleanupService.cs`, `BrowserCleanupService.cs` (+ `FileCleanupHelper.cs`) — аудит реестра (только чтение), очистка `TEMP` и кэша/истории браузеров.

### Пранки и мини-игра (`Services/`)
- `CapriPrankService.cs` — оркестрация временных пранков (с шансом срабатывания при напоминании и гарантированным откатом `RestoreAll`).
- `Win32PrankSystemAdapter.cs`, `Win32PrankSystemAdapter.InputAndProcess.cs`, `Win32PrankSystemAdapter.KeyboardLayout.cs` — Win32-адаптеры: инверсия мыши, переворот экрана, Диспетчер задач, хуки ввода, сеть, звук, краш процессов, фейк-ошибки, временная смена раскладки.
- `WinlockerBreachGame.cs` — логика 4-раундовой мини-игры взлома для `WinlockerOverlayWindow`.

---

## 4. Сборка, тесты и запуск

```powershell
# Сборка решения
dotnet build ProjectCapricorn.slnx -c Release

# Запуск всех модульных тестов (29 тестовых наборов xUnit)
dotnet test tests\ProjectCapricorn.Tests\ProjectCapricorn.Tests.csproj -c Release

# Запуск приложения (потребует подтверждения UAC)
dotnet run --project ProjectCapricorn

# Релизная публикация и упаковка ProjectCapricorn.zip
.\build.ps1
```