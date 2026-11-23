# Архитектура и структура Project Capricorn

Документ описывает структуру репозитория, назначение каждого файла и каталога, а также технические особенности конфигурации проекта.

---

## 1. Общие сведения и технологический стек

- **Платформа:** .NET 11 Windows (`net11.0-windows`)
- **UI Framework:** WPF (Windows Presentation Foundation)
- **Язык разработки:** C# 13+
- **Особые требования:** Обязательный запуск от имени администратора (`requireAdministrator` в UAC-манифесте)
- **Управление зависимостями и сборкой:** .NET SDK (формат решения `.slnx`, проект в стиле SDK)

---

## 2. Структура проекта

```text
project-capricorn/
├── ProjectCapricorn.slnx    # Решение .NET (XML Solution)
├── Docs/                    # Документация архитектуры
└── ProjectCapricorn/        # Основной проект WPF
    ├── ProjectCapricorn.csproj # Конфигурация сборки и ресурсы
    ├── app.manifest         # UAC-манифест (requireAdministrator)
    ├── App.xaml(.cs)        # Точка входа приложения
    ├── MainWindow.xaml(.cs) # Главное окно (оверлей персонажа)
    ├── SettingsWindow.xaml(.cs) # Окно настроек размера (ПКМ)
    ├── AssemblyInfo.cs      # Атрибуты сборки и темы
    ├── Models/              # Модели данных (AppSettings)
    ├── Services/            # Сервисы (SettingsService в AppData)
    ├── Resources/           # Системные ресурсы (app.ico)
    └── Assets/Sprites/      # Графика и спрайты персонажа
```

---

## 3. Компоненты приложения (ProjectCapricorn)

Содержит исходный код основного исполняемого модуля:

- **`ProjectCapricorn.csproj`**  
  Основной файл проекта .NET:
  - Нацелен на `net11.0-windows` с включенным `<UseWPF>true</UseWPF>`.
  - Регистрирует UAC-манифест через `<ApplicationManifest>app.manifest</ApplicationManifest>`.
  - Задает иконку приложения через `<ApplicationIcon>Resources\app.ico</ApplicationIcon>`.
  - Включает иконку и изображения спрайтов в сборку как встроенные ресурсы:
    - `<Resource Include="Resources\app.ico" />`
    - `<Resource Include="Assets\**\*.png" />`

- **`app.manifest`**  
  Манифест приложения Windows. Задает уровень контроля учетных записей (UAC):
  `<requestedExecutionLevel level="requireAdministrator" uiAccess="false" />`.  
  Гарантирует, что процесс всегда запрашивает повышенные привилегии при старте.

- **`App.xaml` / `App.xaml.cs`**  
  Класс `ProjectCapricorn.App`. Точка входа в WPF-приложение, определяет глобальные ресурсы и стартовое окно (`StartupUri="MainWindow.xaml"`).

- **`MainWindow.xaml` / `MainWindow.xaml.cs`**  
  Главное окно приложения: прозрачный оверлей со спрайтом персонажа (`Topmost="True"`), перемещаемый по ЛКМ и открывающий окно настроек по ПКМ.

- **`SettingsWindow.xaml` / `SettingsWindow.xaml.cs`**  
  Безрамочное окно настроек (`WindowStyle="None"`, `ResizeMode="NoResize"`), открываемое по центру экрана со слайдером дискретного масштаба персонажа (25% - 250%).

- **`Models/AppSettings.cs`**  
  Модель сохраняемых параметров приложения (текущий масштаб персонажа).

- **`Services/SettingsService.cs`**  
  Сервис сохранения и загрузки конфигурации в формате JSON по пути `%AppData%/ProjectCapricorn/settings.json`.

- **`AssemblyInfo.cs`**  
  Определяет атрибуты сборки, в том числе `ThemeInfo` для корректного поиска словарей стилей и тем в WPF.

---

## 4. Ресурсы и Ассеты

- **`Resources/app.ico`**  
  Многослойная иконка приложения. Используется одновременно в двух качествах:
  1. Win32-иконка исполняемого `.exe`-файла в проводнике Windows.
  2. Иконка главного окна WPF в заголовке и меню Alt+Tab.

- **`Assets/Sprites/Character/` (`1.png` - `6.png`)**  
  Набор спрайтов персонажа (разрешение 512×512, формат PNG с 32-битным цветом и прозрачным альфа-каналом).
  - Спрайты вшиты в сборку как `Resource`.
  - Доступны в XAML через относительный путь: `Source="Assets/Sprites/Character/1.png"`.
  - Доступны в C# через Pack URI: `new BitmapImage(new Uri("pack://application:,,,/Assets/Sprites/Character/1.png"))`.

---

## 5. Сборка, запуск и развитие проекта

### Команды консоли

```powershell
# Сборка всего решения
dotnet build

# Запуск приложения (потребует подтверждения прав администратора UAC)
dotnet run --project ProjectCapricorn
```

### Рекомендации по дальнейшему масштабированию

По мере роста проекта рекомендуется структурировать код внутри `ProjectCapricorn/`:
- `ViewModels/` — классы моделей представления (при использовании паттерна MVVM).
- `Views/` или `Controls/` — дополнительные окна, диалоги и пользовательские элементы управления.
- `Models/` — доменные сущности и структуры данных.
- `Services/` — сервисы работы с логикой (управление персонажем, файловая система, системные API).
- При необходимости написания тестов создать проект `tests/ProjectCapricorn.Tests` на уровне корня решения.
