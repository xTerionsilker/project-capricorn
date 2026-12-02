# Архитектура и структура Project Capricorn

Документ описывает структуру репозитория, назначение каждого файла и каталога, а также технические особенности конфигурации проекта.

---

## 1. Общие сведения и технологический стек

- **Платформа:** .NET 11 Windows (`net11.0-windows10.0.22000.0`, `win-x64`)
- **UI Framework:** WPF (Windows Presentation Foundation)
- **Язык разработки:** C# 13+
- **Особые требования:** Обязательный запуск от имени администратора (`requireAdministrator` в UAC-манифесте)
- **Управление зависимостями и сборкой:** .NET SDK (формат решения `.slnx`, проект в стиле SDK), скрипты `build.ps1` / `build.bat`
- **Аудио и STT:** `NAudio` (3.3.x), `Vosk` (0.3.x), `Whisper.net` (1.9.x), `org.k2fsa.sherpa.onnx` (2.0.x)
- **Интеграции и OTA:** `DiscordRichPresence` (1.6.x), GitHub Releases API (проверка и обновление с подтверждением пользователя)

---

## 2. Структура проекта

```text
project-capricorn/
├── .agents/                 # Локальные навыки (skills) для агентов Antigravity
│   └── skills/
│       ├── analyzing-dotnet-performance/ # Анализ производительности .NET
│       ├── clean-architecture/           # Принципы Clean Architecture и SOLID
│       ├── csharp-refactoring/           # Безопасный рефакторинг C#/.NET
│       ├── frontend-design/              # Гайд по визуальному дизайну UI
│       ├── init-capricorn/SKILL.md       # Инициализация контекста: чтение Docs/PROJECT_STRUCTURE.md и всех файлов в Docs/
│       ├── release-capricorn/SKILL.md    # Сборка, черновик релиза GitHub (gh) и push
│       ├── trello-release-sync/SKILL.md  # Перенос и форматирование карточек релиза в Trello
│       └── web-design-guidelines/        # Аудит UI и UX по гайдлайнам
├── ProjectCapricorn.slnx    # Решение .NET (XML Solution)
├── README.md                # Описание проекта и инструкция по запуску
├── AGENTS.md                # Правила работы и визуальный стиль
├── LICENSE                  # Лицензия проекта
├── build.ps1 / build.bat    # Скрипты релизной сборки и упаковки в ProjectCapricorn.zip
├── Docs/                    # Документация архитектуры
│   └── PROJECT_STRUCTURE.md
├── tests/                   # Набор автоматических тестов (xUnit)
│   └── ProjectCapricorn.Tests/
│       ├── ProjectCapricorn.Tests.csproj
│       ├── AudioAndDisplayTests.cs
│       ├── AutoStartServiceTests.cs
│       ├── BrowserCleanupServiceTests.cs
│       ├── CapriPrankServiceTests.cs
│       ├── CharacterVisualsTests.cs
│       ├── CommandDispatcherTests.cs
│       ├── DeviceBatteryServiceTests.cs
│       ├── DragThrowPhysicsTests.cs
│       ├── KeybindAndResourceTests.cs
│       ├── MarkdownFlowDocumentRendererTests.cs
│       ├── ModAssetServiceTests.cs
│       ├── ProgramAndProcessServiceTests.cs
│       ├── RegistryAuditServiceTests.cs
│       ├── ScreenGlitchServiceTests.cs
│       ├── SettingsTests.cs
│       ├── SingleInstanceGuardTests.cs
│       ├── SoundServiceTests.cs
│       ├── SpeechBubbleServiceTests.cs
│       ├── SystemVolumeServiceTests.cs
│       ├── TempCleanupServiceTests.cs
│       ├── UninstallServiceTests.cs
│       ├── UpdateServiceTests.cs
│       ├── UsbTriggerServiceTests.cs
│       └── WakeWordDetectorTests.cs
└── ProjectCapricorn/        # Основной проект WPF
    ├── ProjectCapricorn.csproj # Конфигурация сборки, версия и зависимости
    ├── app.manifest         # UAC-манифест (requireAdministrator)
    ├── App.xaml(.cs)        # Точка входа, общие ресурсы (кисти прозрачности HUD/островков, CRT-полосы, ScrollBar) и версия сборки
    ├── MainWindow.xaml(.cs) # Главное окно (оверлей персонажа)
    ├── SettingsWindow.xaml(.cs) # Окно настроек (ПКМ по персонажу или иконке в трее)
    ├── AssemblyInfo.cs      # Атрибуты сборки и темы
    ├── Views/               # Пользовательские окна и представления
    │   ├── SpeechBubbleWindow.xaml(.cs)       # Текстовое HUD-облачко ответов
    │   ├── SpeechTranscriptWindow.xaml(.cs)   # HUD-оверлей расшифровки речи рядом с Капри (после триггер-слова)
    │   ├── LightningOverlayWindow.xaml(.cs)   # Оверлей анимации красной молнии
    │   ├── ScreenGlitchOverlayWindow.xaml(.cs)# Полноэкранный click-through оверлей глитчей
    │   ├── GlitchTrailOverlayWindow.xaml(.cs) # Оверлей глитч-следов и трейсеров при перетаскивании/броске Капри
    │   ├── BatteryIslandWindow.xaml(.cs)      # Островок заряда Bluetooth-девайсов в правом верхнем углу
    │   ├── CommandTerminalWindow.xaml(.cs)    # Терминал текстового ввода команд
    │   ├── HelpWindow.xaml(.cs)               # Окно справки по всем командам и псевдонимам
    │   ├── MusicIslandWindow.xaml(.cs)        # Фиксированный музыкальный островок вверху экрана
    │   ├── UpdateDialogWindow.xaml(.cs)       # Окно подтверждения и загрузки OTA-обновления
    │   ├── WinlockerOverlayWindow.xaml(.cs)   # Полноэкранный оверлей пранк-винлокера с мини-игрой взлома матрицы узлов
    │   ├── PowerTransitionOverlayWindow.xaml(.cs) # Полноэкранный CRT-оверлей анимации перед операциями питания/сессии
    │   └── WpfHudWindowHost.cs               # WPF-адаптер порта IHudWindowHost для управления окнами и Application
    ├── Models/              # Модели данных (AppSettings, KeybindModels, ScreenBounds, UpdateInfo, ReleaseHistoryItem)
    ├── Constants/           # Константы и шаблоны реплик (CapriPhrases)
    ├── Services/            # Сервисы бизнес-логики и интеграций
    │   ├── AppCoordinator.cs                 # Оркестрация сервисов, таймеров, STT и дочерних окон (через порты без прямой привязки к WPF)
    │   ├── AppCoordinatorServices.cs         # Набор зависимостей координатора, собираемый в App.xaml.cs (Composition Root)
    │   ├── ICharacterView.cs                 # Порт главного окна персонажа для инверсии зависимостей
    │   ├── IHudCoordinator.cs                # Порт координатора для взаимодействия со стороны MainWindow
    │   ├── IHudWindowHost.cs                 # Порт UI-оболочки (окна, островки, прозрачность, завершение приложения)
    │   ├── IScreenGlitchService.cs           # Порт сервиса экранных глитчей и оверлея IScreenGlitchOverlay
    │   ├── IUiDispatcher.cs                  # Абстракция диспетчера и таймеров UI-потока (IUiDispatcher / IUiTimer)
    │   ├── WpfUiDispatcher.cs                # WPF-реализация IUiDispatcher и WpfUiTimer
    │   ├── AudioInputDeviceHelper.cs         # Список и выбор микрофонов (NAudio WaveIn)
    │   ├── AutoStartService.cs               # Автозагрузка Windows через Планировщик заданий (Task Scheduler)
    │   ├── CapriPrankService.cs              # Временные пранки Капри (мышь, реестр Диспетчера задач, переворот экрана, блокировка ввода/сети/звука, краши, фейк-ошибки, смена раскладки)
    │   ├── Win32PrankSystemAdapter.Extended.cs # Win32-реализация хуков клавиатуры/мыши, отключения сети, краша процессов и фейковых системных ошибок
    │   ├── Win32PrankSystemAdapter.KeyboardLayout.cs # Win32-реализация временной смены раскладки клавиатуры на китайскую и арабскую с восстановлением
    │   ├── DisplayMonitorHelper.cs           # Перечисление мониторов и DPI-границ (Win32)
    │   ├── DragThrowPhysics.cs               # Расчёт инерции броска Drag&Drop и ухода от края экрана
    │   ├── FullscreenAppDetector.cs          # Детекция полноэкранных игр/приложений для авто-паузы эффектов
    │   ├── GlobalHotkeyService.cs            # Глобальные бинды (Win32 RegisterHotKey / WM_HOTKEY)
    │   ├── ResourceLimiterService.cs         # Режим жёсткого ограничения ресурсов (EcoQoS, приоритет, сжатие памяти)
    │   ├── SettingsService.cs                # Хранение настроек в %AppData%/ProjectCapricorn
    │   ├── SingleInstanceGuard.cs            # Защита от повторного запуска приложения (Mutex + пробуждение)
    │   ├── SoundService.cs                   # Воспроизведение 16-битных звуковых эффектов (NAudio, ISoundPlayer)
    │   ├── SpeechBubbleService.cs            # Управление HUD-облачком через ISpeechBubbleView / ISpeechBubblePresenter с приоритетами сообщений
    │   ├── ScreenGlitchService.cs            # Управление полноэкранными глитчами и их интенсивностью
    │   ├── MusicMediaService.cs              # Управление музыкой (Spotify + YouTube Music, SMTC)
    │   ├── DiscordRichPresenceService.cs     # Интеграция с Discord Rich Presence
    │   ├── RegistryAuditService.cs           # Поиск битых/аномальных/мусорных путей в реестре
    │   ├── TempCleanupService.cs             # Очистка временных файлов из TEMP и %TEMP%
    │   ├── BrowserCleanupService.cs          # Очистка кэша, истории поиска и автозаполнения в браузерах
    │   ├── SystemVolumeService.cs            # Управление системной громкостью ПК (NAudio CoreAudio)
    │   ├── SystemPowerService.cs             # Управление питанием ПК (выключение, перезагрузка, блокировка)
    │   ├── ProgramLauncherService.cs         # Поиск и запуск программ на ПК (ярлыки, App Paths, утилиты)
    │   ├── RussianPhoneticTranscriber.cs     # Фонетическая RU→EN транскрипция для поиска программ и процессов
    │   ├── ProcessKillerService.cs           # Поиск и завершение запущенных процессов ПК
    │   ├── WakeWordDetector.cs               # Детектор триггер-фраз («Капри»/«Каприкорн»)
    │   ├── WinlockerBreachGame.cs            # Логика 4-раундовой мини-игры взлома для винлокера
    │   ├── CommandDispatcher.cs              # Парсинг и диспетчеризация команд с алиасами
    │   ├── DeviceBatteryService.cs           # Опрос заряда Bluetooth-устройств (SetupAPI + WinRT)
    │   ├── ISpeechRecognitionService.cs      # Общий интерфейс движков распознавания речи и ISpeechRecognitionFactory
    │   ├── SpeechRecognitionFactory.cs       # Фабрика движков распознавания речи (Vosk, Whisper, Sherpa, GigaAM)
    │   ├── ModelDownloadHelper.cs            # Загрузка и распаковка моделей STT
    │   ├── VoskSpeechRecognitionService.cs   # Распознавание речи через Vosk
    │   ├── WhisperSpeechRecognitionService.cs# Распознавание речи через Whisper.net
    │   ├── SherpaSpeechRecognitionService.cs # Распознавание речи через Sherpa-ONNX
    │   ├── GigaAmSpeechRecognitionService.cs # Распознавание речи через GigaAM-v4 CTC E2E (Sherpa-ONNX OfflineRecognizer)
    │   ├── TrayIconService.cs                # Интеграция с системным треем (Shell_NotifyIcon)
    │   ├── UninstallService.cs               # Полное автоудаление настроек, моделей STT, задачи планировщика и приложения
    │   ├── UpdateService.cs                  # Проверка релизов GitHub, загрузка и перезапуск
    │   ├── UsbTriggerService.cs              # Независимый скрипт и задача Планировщика для запуска/автозавершения Капри по USB-флешке
    │   ├── MarkdownFlowDocumentRenderer.cs   # Рендеринг Markdown-описаний релизов в WPF FlowDocument
    │   ├── ModAssetService.cs                # Разрешение пользовательских модов спрайтов и звуков из %AppData%/ProjectCapricorn/mods/
    │   ├── WindowAnimationHelper.cs          # Единые глитч-анимации открытия/закрытия и периодические микро-глитчи окон WPF
    │   └── WindowClickThroughHelper.cs       # Включение click-through (WS_EX_TRANSPARENT), скрытие из Alt+Tab/Win+Tab и hover-трекинг курсора
    ├── Resources/           # Системные ресурсы (app.ico)
    └── Assets/
        ├── Data/            # Встроенные JSON-данные (help_commands.json — справочник команд)
        ├── Sprites/         # Графика и спрайты персонажа
        └── Sounds/          # 16-битные звуковые эффекты (.wav)
```

---
## 3. Компоненты приложения (ProjectCapricorn)

- **`ProjectCapricorn.csproj`**  
  Основной файл проекта .NET:
  - Нацелен на `net11.0-windows10.0.22000.0` (`win-x64`) с включенным `<UseWPF>true</UseWPF>` и версией сборки `<Version>`.
  - Регистрирует манифест с правами администратора и иконку приложения.
  - Подключает NuGet-пакеты `NAudio`, `Vosk`, `Whisper.net`, `Whisper.net.Runtime`, `org.k2fsa.sherpa.onnx` и `DiscordRichPresence`.

- **`MainWindow.xaml` / `MainWindow.xaml.cs`**  
  Главное окно приложения: прозрачный оверлей со спрайтом персонажа (`Topmost="True"`), с плавным неблокирующим перетаскиванием и инерцией броска (`DragThrowPhysics`), аурой, глитчами, CRT-анимациями запуска/прилёта/улёта и закрытия (`ShutdownWithAnimation`). Делегирует управление сервисами, распознаванием речи, окнами и таймерами в `AppCoordinator`.

- **`Views/SpeechBubbleWindow.xaml` / `SpeechBubbleWindow.xaml.cs`**  
  Плавающее безрамочное HUD-окно ответов и реплик персонажа:
  - Оформлено в фирменной палитре (`#040014`, `#f0f1f5`, `#4280f1`, `#0fff55`, `#fe092b`) со скошенными углами (chamfer), красной рамкой и CRT-полосами.
  - `ShowActivated="False"`: не перехватывает фокус ввода у активных программ.
  - Автоматически синхронизирует позицию относительно персонажа и скрывается по таймеру.

- **`Views/LightningOverlayWindow.xaml` / `LightningOverlayWindow.xaml.cs`**  
  Полноэкранный прозрачный оверлей для отрисовки динамической кибер-молнии цвета Hazard Red (`#fe092b`):
  - Генерирует ломаную линию с физическими изломами и мерцанием при уходе и появлении персонажа.
  - Автоматически закрывается по завершении разряда.

- **`Services/TrayIconService.cs`**  
  Служба интеграции с системным треем Windows через `Shell_NotifyIcon`:
  - Отображает иконку приложения в Notification Area.
  - Обрабатывает ЛКМ (мгновенный призыв/отзыв Капри), ПКМ (открытие окна настроек `SettingsWindow` по центру экрана) и отправку уведомлений в Центр уведомлений Windows (`ShowBalloonNotification` / `BalloonClicked`).

- **`SettingsWindow.xaml` / `SettingsWindow.xaml.cs`**  
  Окно конфигурации (`880×560`, 4-угловые HUD-скобы, телеметрия `SYS://WIN11_X64 · ADMIN`) с 7 перегруппированными вкладками (`[01] КАПРИ`, `[02] ЭКРАН И HUD`, `[03] ГОЛОС И ЗВУК`, `[04] МЕДИА`, `[05] СИСТЕМА`, `[06] БИНДЫ`, `[07] ПРАНКИ`) в 2-колоночной сетке карточек, едиными XAML-стилями, скошенным корпусом, CRT-полосами и клавиатурной навигацией (стрелки, `Enter`, `Esc`): персонаж (масштаб 25%–250%, таймер бездействия 3/5/10 сек, напоминание о себе с диапазоном и обратным отсчётом), экран и HUD (выбор монитора, ограничение эффектов монитором, глитчи экрана, островки музыки и заряда Bluetooth с порогом, раздельная прозрачность островков и окон), голос и звук (движок речи `VOSK`/`WHISPER`/`SHERPA`, микрофон, 16-bit звук), медиа (музыкальный сервис `Spotify`/`YouTube Music`, настройки Discord Rich Presence в 2 колонки), система (автозагрузка Windows, запуск по USB-флешке, OTA-обновления, режим экономии ресурсов, панель инструментов, полное автоудаление с подтверждением), глобальные бинды (`[06] БИНДЫ`) и консоль ручного запуска пранков в 2-колоночной сетке с восстановлением Диспетчера задач (`[07] ПРАНКИ`).

- **`Views/MusicIslandWindow.xaml` / `Views/MusicIslandWindow.xaml.cs`**  
  Фиксированный HUD-островок по центру вверху выбранного монитора (`ShowActivated="False"`, скошенные углы, угловые скобы и CRT-полосы): поддерживает компактный режим по умолчанию и плавный переход в полный режим при наведении курсора (обложка, название, исполнитель, статус воспроизведения/паузы, прогресс-бар, таймер и мини-кнопки `⏮`/`⏯`/`⏭`).

- **`Views/BatteryIslandWindow.xaml` / `Views/BatteryIslandWindow.xaml.cs`**  
  Фиксированный HUD-островок заряда Bluetooth-устройств (мышь, клавиатура, наушники) в правом верхнем углу выбранного монитора: компактный режим по умолчанию, плавное раскрытие в полный режим при наведении курсора и пульсирующая индикация `#fe092b` при падении заряда ниже заданного порога.

- **`Services/DeviceBatteryService.cs`**  
  Служба опроса заряда подключённых Bluetooth-устройств через нативный Win32 `setupapi.dll` (`DEVPKEY_Device_BatteryPercentage`, `DEVPKEY_Device_Class`) и WinRT `DeviceInformation` с классификацией по категориям (`Mouse`, `Keyboard`, `Headphones`) и дедупликацией.

- **`Services/WindowAnimationHelper.cs`**  
  Общий хелпер глитч-анимаций открытия/закрытия (`Opacity`, `TranslateTransform.X`, `ScaleTransform.ScaleY`, звуки `UiOpen`/`UiClose`) и ненавязчивых периодических микро-глитчей с паузами (`AttachAmbientGlitch`), используемый в `SettingsWindow`, `HelpWindow`, `CommandTerminalWindow`, `UpdateDialogWindow`, `SpeechBubbleWindow`, `MusicIslandWindow` и `BatteryIslandWindow`.

- **`Views/CommandTerminalWindow.xaml` / `Views/CommandTerminalWindow.xaml.cs`**  
  HUD-окно текстового терминала для ввода команд без микрофона: поддерживает лог вывода, команды справки `help`/`?` и очистки `clear`/`cls`, а также маршрутизацию команд в `CommandDispatcher`.

- **`Views/HelpWindow.xaml` / `Views/HelpWindow.xaml.cs`**  
  HUD-окно справки с тремя вкладками (`[01] КОМАНДЫ` — 6 сворачиваемых категорий со счётчиком команд, тегами-псевдонимами, примерами вызова и описаниями, загружаемыми из встроенного ресурса `Assets/Data/help_commands.json`; `[02] ВЕРСИИ` — история релизов с описанием изменений, загружаемая парсингом GitHub Releases API через `UpdateService` и рендерингом Markdown через `MarkdownFlowDocumentRenderer`; `[03] МОДЫ` — инструкция по замене и добавлению спрайтов и звуков через `%AppData%/ProjectCapricorn/mods/`). Открывается кнопкой `[HELP] Справка` в `SettingsWindow`.

- **`Services/AppCoordinator.cs`**  
  Координатор жизненного цикла сервисов, таймеров опроса (`_mediaPollTimer`, `_batteryPollTimer`, `_selfReminderTimer`), STT-движков, автообновлений (с отправкой уведомления в Центр уведомлений Windows и открытием `UpdateDialogWindow` по клику), трея и дочерних окон (`SettingsWindow`, `CommandTerminalWindow`, `UpdateDialogWindow`, `MusicIslandWindow`, `BatteryIslandWindow`).

- **`Constants/CapriPhrases.cs`**  
  Статический справочник реплик, статусных заголовков и шаблонов сообщений Капри для HUD-облачка.

- **`Services/AutoStartService.cs`**  
  Служба управления автозапуском приложения через Планировщик заданий Windows (`schtasks.exe` с `HighestAvailable` и `LogonTrigger`).

- **`Services/CapriPrankService.cs`** (и `Services/Win32PrankSystemAdapter.Extended.cs`)  
  Служба пранков Капри (вероятность 66% при срабатывании напоминания о себе, а также ручной вызов через вкладку `[07] ПРАНКИ`, с возможностью общего и индивидуального отключения через `PrankOptions`): инверсия кнопок мыши (`SwapMouseButton`, 5–13 сек), переворот экрана на 180° (`EnumDisplaySettingsEx` / `ChangeDisplaySettingsEx`, 5–13 сек), отключение Диспетчера задач через реестр (`DisableTaskMgr`, 1–10 мин) с принудительной разблокировкой, полноэкранный винлокер (`WinlockerOverlayWindow`, с видимым «слабацким» паролем и 4-раундовой мини-игрой `WinlockerBreachGame`), блокировка клавиатуры (`WH_KEYBOARD_LL`, 7–11 сек), блокировка мыши (`WH_MOUSE_LL`, 3–17 сек), отключение интернета (`netsh`, 3–17 сек), выключение системного звука (`SystemVolumeService`, 3–17 сек), краш приложений (Spotify, Steam, Discord, браузеры), фейковые критические системные ошибки (`MessageBoxW`) и случайные поисковые запросы про Капри в браузере, с гарантированным восстановлением при выходе (`RestoreAll`).

- **`Views/UpdateDialogWindow.xaml` / `Views/UpdateDialogWindow.xaml.cs`**  
  HUD-окно подтверждения обновления: отображает текущую и новую версию, changelog релиза с рендерингом Markdown (`MarkdownFlowDocumentRenderer` -> `FlowDocumentScrollViewer`), размер архива, прогресс загрузки и кнопки `[ОБНОВИТЬ]`, `[ПОЗЖЕ]`, `[ПРОПУСТИТЬ]`.

- **`Services/UpdateService.cs`**  
  Служба OTA-обновлений через GitHub Releases API:
  - Проверяет теги (SemVer с поддержкой `Pre-release`) и ассет `ProjectCapricorn.zip`.
  - Скачивает обновление только после подтверждения пользователя в `%TEMP%\ProjectCapricornUpdate\`, распаковывает и запускает скрытый PowerShell-скрипт замены файлов после завершения процесса.

- **`Services/DiscordRichPresenceService.cs`**  
  Интеграция с Discord Rich Presence: отображает текущий трек (`MusicMediaService`) или статус ожидания, таймер прогресса трека, выбранную STT-модель, версию Капри, кнопку скачивания и иконки с возможностью выборочного включения каждого элемента.

- **`Services/RegistryAuditService.cs`**  
  Сервис аудита реестра Windows (строго только чтение): проверяет ветки автозагрузки, `App Paths`, `Uninstall`, `Services` и `SharedDLLs` на битые, аномальные и мусорные пути.

- **`Services/TempCleanupService.cs`**  
  Сервис очистки временных файлов: удаляет содержимое каталогов `TEMP` и `%TEMP%` с безопасным пропуском заблокированных системой файлов.

- **`Services/BrowserCleanupService.cs`**  
  Сервис очистки браузеров (Chromium-семейство, Opera/Opera GX и Firefox/Gecko): находит установленные профили и удаляет кэш, историю поиска и данные автозаполнения с безопасным пропуском файлов, заблокированных запущенными процессами.

- **`Services/SystemVolumeService.cs`**  
  Сервис управления системной громкостью ПК через `NAudio.CoreAudioApi` (`MMDeviceEnumerator` / `AudioEndpointVolume`) с парсингом цифр и русских числительных.

- **`Services/SystemPowerService.cs`** (и `Views/PowerTransitionOverlayWindow.xaml(.cs)`)  
  Сервис управления питанием ПК: выключение (`shutdown /s /t 0`), перезагрузка (`shutdown /r /t 0`) и блокировка сеанса (`LockWorkStation`). При вызове через `CommandDispatcher` предварительно воспроизводится полноэкранный CRT-оверлей `PowerTransitionOverlayWindow` (~1.3 сек) с глитч-импульсом, прогресс-баром и схлопыванием луча, и лишь затем выполняется операция питания/сессии.

- **`Services/ProgramLauncherService.cs`**  
  Сервис поиска и запуска программ на ПК: ищет совпадения (до 5 позиций) среди ярлыков Меню «Пуск», Рабочего стола, `App Paths` реестра и системных утилит с поддержкой русскоязычных синонимов и фонетической RU→EN транскрипции (`RussianPhoneticTranscriber`).

- **`Services/ProcessKillerService.cs`**  
  Сервис поиска и завершения запущенных процессов ПК: группирует процессы по имени (до 5 позиций), исключает системные процессы и `ProjectCapricorn`, завершает дерево процессов выбранного элемента.

- **`Services/SpeechBubbleService.cs`**  
  Фасад взаимодействия с HUD-облачком, инкапсулирующий вызовы через WPF `Dispatcher`.

- **`Services/WakeWordDetector.cs`**  
  Фильтр голосовых обращений:
  - Проверяет триггеры «Капри», «Каприкорн», «Capri», «Capricorn».
  - Поддерживает как немедленное выполнение слитных фраз (*«Капри, пауза»*), так и диалоговый режим (окно активности 5 секунд после произнесения имени).
  - Защищает от ложных срабатываний при фоновых разговорах.

- **`Services/CommandDispatcher.cs`**  
  Маршрутизатор голосовых и текстовых команд:
  - Сопоставляет фразы со словарями синонимов и псевдонимов (Пауза, Играй, Следующий, Предыдущий, Обновление).
  - Выделяет поисковые запросы для команды *«Гугл {запрос}»* (с псевдонимами `загугли`, `погугли`, `найди в гугле`, `google` и др.) и открывает браузер по умолчанию.
  - Выделяет поисковые запросы для команды *«Найди трек {запрос}»* (Spotify / YouTube Music).
  - Запускает ручную проверку OTA-обновлений по команде *«Обновление»* (`обнови`, `update` и др.).
  - Запускает аудит реестра по команде *«Реестр»* и очистку `TEMP`/`%TEMP%` по команде *«Отчистить»*.
  - Запускает очистку кэша, истории и автозаполнения браузеров по команде *«Браузер кэш/история/данные»* (и псевдонимам).
  - Завершает работу Капри по команде *«Уйди»* (и псевдонимам).
  - Управляет громкостью ПК (mute/unmute/уровень/шаг) и питанием ПК (*«Питание Выключить/Перезагрузить/Блокировать»*).
  - Ищет и запускает программы (*«Запусти {программа}»*, `открой`, `launch`, `start`) и завершает процессы (*«Убей {программа}»*, `убить`, `закрой`, `kill`) с интерактивным выбором из списка до 5 позиций (номер 1–5 или отмена).
  - Транслирует статус выполнения в текстовое облачко.

- **`Services/MusicMediaService.cs`**  
  Служба интеграции с музыкальными сервисами (Spotify и YouTube Music):
  - Управление воспроизведением (Spotify через адресные сообщения `WM_APPCOMMAND` и fallback `keybd_event`, YouTube Music в браузере/PWA через WinRT SMTC `TryPlayAsync`/`TryPauseAsync`/`TrySkipNextAsync`/`TrySkipPreviousAsync` и fallback `keybd_event`).
  - Получение текущего трека, статуса воспроизведения, таймлайна и кэшированной обложки (`ThumbnailBytes`) через WinRT SMTC в зависимости от выбранного `MusicProvider` (`Spotify` или `YouTubeMusic`, с fallback на заголовок окна для Spotify).
  - Поиск и запуск композиций через `spotify:search:` (Spotify) или `https://music.youtube.com/search?q=` (YouTube Music).

- **`Services/ISpeechRecognitionService.cs` и движки STT (`Vosk`, `Whisper`, `Sherpa`, `GigaAM-v4`)**  
  Локальное распознавание речи с потоковым захватом микрофона через `NAudio` (16 кГц / 16 бит / Моно):
  - `VoskSpeechRecognitionService.cs` — движок на базе `Vosk.VoskRecognizer` (модель `vosk-model-small-ru-0.22`).
  - `WhisperSpeechRecognitionService.cs` — движок на базе `Whisper.net`.
  - `SherpaSpeechRecognitionService.cs` — движок на базе `org.k2fsa.sherpa.onnx` (`OnlineRecognizer`, Zipformer2).
  - `GigaAmSpeechRecognitionService.cs` — движок на базе `org.k2fsa.sherpa.onnx` (`OfflineRecognizer`, `nemo_ctc`, модель `GigaAM-v4` RU+EN E2E CTC INT8 с нарезкой фраз по RMS VAD).
  - `ModelDownloadHelper.cs` — загрузка и распаковка моделей речи в `%AppData%/ProjectCapricorn/models/`.

---
## 4. Ресурсы и Ассеты

- **`Resources/app.ico`**  
  Многослойная иконка приложения. Используется одновременно как Win32-иконка исполняемого `.exe`-файла и иконка окна в Alt+Tab.

- **`Assets/Sprites/Character/` (`1.png` - `6.png`)**  
  Набор спрайтов персонажа (512×512, PNG, 32-bit color с альфа-каналом), встроенных в сборку как `Resource`.

- **`Assets/Sounds/` (`*.wav`)**  
  Набор из 43 синтезированных 16-битных звуковых эффектов (44.1 kHz, Mono, PCM 16-bit), встроенных в сборку как `Resource` с выбором вариаций без повтора подряд в `SoundService`: `arrive_lightning` (1–3), `depart_lightning` (1–3), `wake_ping` (1–4), `cmd_ok` (1–4), `cmd_error` (1–3), `glitch_burst` (1–4), `bubble_blip` (1–4), `ui_open` (1–2), `ui_close` (1–2), `ui_click` (1–4), `ui_tick` (1–3), `tab_switch` (1–3), `startup_boot` (1–2) и `shutdown_poweroff` (1–2).

---

## 5. Тестирование, сборка и запуск

```powershell
# Сборка всего решения
dotnet build

# Запуск модульных тестов
dotnet test

# Запуск приложения (потребует подтверждения прав администратора UAC)
dotnet run --project ProjectCapricorn

# Релизная публикация и упаковка в ProjectCapricorn.zip
.\build.ps1
```
