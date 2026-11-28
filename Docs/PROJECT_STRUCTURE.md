# Архитектура и структура Project Capricorn

Документ описывает структуру репозитория, назначение каждого файла и каталога, а также технические особенности конфигурации проекта.

---

## 1. Общие сведения и технологический стек

- **Платформа:** .NET 11 Windows (`net11.0-windows`)
- **UI Framework:** WPF (Windows Presentation Foundation)
- **Язык разработки:** C# 13+
- **Особые требования:** Обязательный запуск от имени администратора (`requireAdministrator` в UAC-манифесте)
- **Управление зависимостями и сборкой:** .NET SDK (формат решения `.slnx`, проект в стиле SDK)
- **Аудио и STT:** Vosk API (`Vosk` 0.3.x) + NAudio (`NAudio` 3.3.x)

---

## 2. Структура проекта

```text
project-capricorn/
├── ProjectCapricorn.slnx    # Решение .NET (XML Solution)
├── Docs/                    # Документация архитектуры
│   └── PROJECT_STRUCTURE.md
├── tests/                   # Набор автоматических тестов
│   └── ProjectCapricorn.Tests/
│       ├── ProjectCapricorn.Tests.csproj
│       ├── SettingsTests.cs
│       └── WakeWordDetectorTests.cs
└── ProjectCapricorn/        # Основной проект WPF
    ├── ProjectCapricorn.csproj # Конфигурация сборки и зависимости (Vosk, NAudio)
    ├── app.manifest         # UAC-манифест (requireAdministrator)
    ├── App.xaml(.cs)        # Точка входа приложения
    ├── MainWindow.xaml(.cs) # Главное окно (оверлей персонажа)
    ├── SettingsWindow.xaml(.cs) # Окно настроек размера и таймера ухода (ПКМ)
    ├── AssemblyInfo.cs      # Атрибуты сборки и темы
    ├── Views/               # Пользовательские окна и представления
    │   ├── SpeechBubbleWindow.xaml(.cs)     # Текстовое HUD-облачко ответов
    │   ├── LightningOverlayWindow.xaml(.cs) # Оверлей анимации красной молнии
    │   └── ScreenGlitchOverlayWindow.xaml(.cs) # Полноэкранный click-through оверлей глитчей
    ├── Models/              # Модели данных (AppSettings)
    ├── Services/            # Сервисы бизнес-логики и интеграций
    │   ├── SettingsService.cs           # Хранение настроек в AppData
    │   ├── SoundService.cs              # Воспроизведение 16-битных звуковых эффектов (NAudio)
    │   ├── SpeechBubbleService.cs       # Управление HUD-облачком на UI-потоке
    │   ├── ScreenGlitchService.cs       # Управление полноэкранными глитчами и их интенсивностью
    │   ├── SpotifyMediaService.cs       # Управление Spotify (Win32 + URI)
    │   ├── WakeWordDetector.cs          # Детектор триггер-фраз («Капри»/«Каприкорн»)
    │   ├── CommandDispatcher.cs         # Парсинг и диспетчеризация команд с алиасами
    │   ├── VoskSpeechRecognitionService.cs # Локальное распознавание русской речи
    │   └── TrayIconService.cs           # Интеграция с системным треем (Shell_NotifyIcon)
    ├── Resources/           # Системные ресурсы (app.ico)
    └── Assets/
        ├── Sprites/         # Графика и спрайты персонажа
        └── Sounds/          # 16-битные звуковые эффекты (.wav)
```

---
## 3. Компоненты приложения (ProjectCapricorn)

- **`ProjectCapricorn.csproj`**  
  Основной файл проекта .NET:
  - Нацелен на `net11.0-windows` с включенным `<UseWPF>true</UseWPF>`.
  - Регистрирует манифест с правами администратора и иконку приложения.
  - Подключает NuGet-пакеты `Vosk` (оффлайн-модель речи) и `NAudio` (захват микрофона).

- **`MainWindow.xaml` / `MainWindow.xaml.cs`**  
  Главное окно приложения: прозрачный оверлей со спрайтом персонажа (`Topmost="True"`), перемещаемый по ЛКМ и открывающий окно настроек по ПКМ. Координирует службы распознавания речи, позиционирования облачка и выполнения команд.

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
  - Обрабатывает ЛКМ (мгновенный призыв/отзыв Капри) и ПКМ (открытие окна настроек `SettingsWindow` по центру экрана).

- **`SettingsWindow.xaml` / `SettingsWindow.xaml.cs`**  
  Окно конфигурации со скошенным корпусом и CRT-полосами: слайдер дискретного масштабирования (25% - 250%) и выбор таймера бездействия для ухода (3, 5, 10 секунд).

- **`Services/SpeechBubbleService.cs`**  
  Фасад взаимодействия с HUD-облачком, инкапсулирующий вызовы через WPF `Dispatcher`.

- **`Services/WakeWordDetector.cs`**  
  Фильтр голосовых обращений:
  - Проверяет триггеры «Капри», «Каприкорн», «Capri», «Capricorn».
  - Поддерживает как немедленное выполнение слитных фраз (*«Капри, пауза»*), так и диалоговый режим (окно активности 5 секунд после произнесения имени).
  - Защищает от ложных срабатываний при фоновых разговорах.

- **`Services/CommandDispatcher.cs`**  
  Маршрутизатор голосовых команд:
  - Сопоставляет фразы со словарями синонимов и псевдонимов (Пауза, Играй, Следующий, Предыдущий).
  - Выделяет поисковые запросы для команды *«Найди трек {запрос}»*.
  - Транслирует статус выполнения в текстовое облачко.

- **`Services/SpotifyMediaService.cs`**  
  Служба интеграции с плеером Spotify:
  - Управление воспроизведением через адресные сообщения `WM_APPCOMMAND` окну Spotify с резервным вызовом `keybd_event` (Win32).
  - Поиск и запуск композиций через протокол Windows Shell `spotify:search:`.

- **`Services/VoskSpeechRecognitionService.cs`**  
  Низкоуровневый движок распознавания русской речи:
  - Потоковый захват звука с микрофона через `NAudio.Wave.WaveIn` (16 кГц / 16 бит / Моно).
  - Обработка через `Vosk.VoskRecognizer`.
  - Автоматическая загрузка компактной русской модели `vosk-model-small-ru-0.22` (~45 МБ) при первом запуске в `%AppData%/ProjectCapricorn/models/`.

---
## 4. Ресурсы и Ассеты

- **`Resources/app.ico`**  
  Многослойная иконка приложения. Используется одновременно как Win32-иконка исполняемого `.exe`-файла и иконка окна в Alt+Tab.

- **`Assets/Sprites/Character/` (`1.png` - `6.png`)**  
  Набор спрайтов персонажа (512×512, PNG, 32-bit color с альфа-каналом), встроенных в сборку как `Resource`.

- **`Assets/Sounds/` (`*.wav`)**  
  Набор 16-битных звуковых эффектов (44.1 kHz, Mono, PCM 16-bit), встроенных в сборку как `Resource` (`arrive_lightning.wav`, `depart_lightning.wav`, `wake_ping.wav`, `cmd_ok.wav`, `cmd_error.wav`, `glitch_burst.wav`, `bubble_blip.wav`, `ui_open.wav`, `ui_close.wav`, `ui_click.wav`, `ui_tick.wav`).

---

## 5. Тестирование, сборка и запуск

```powershell
# Сборка всего решения
dotnet build

# Запуск модульных тестов
dotnet test

# Запуск приложения (потребует подтверждения прав администратора UAC)
dotnet run --project ProjectCapricorn
```
