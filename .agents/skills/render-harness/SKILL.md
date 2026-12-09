---
name: render-harness
description: >-
  Renders Project Capricorn WPF windows to PNG via the dev-only RenderHarness
  (fake services, RenderTargetBitmap) for visual UI verification by an agent.
  Use after changing XAML, windows, islands or overlays, when asked to check
  how UI looks (проверь как выглядит, отрендери окно, visual check), verify
  layout/overflow/long text/transparency, or add a new render scenario.
---

# Рендер-харнесс Project Capricorn

`RenderHarness/` в корне репозитория — dev-only инструмент визуальной проверки UI: создаёт окна приложения с фейковыми сервисами и тестовыми данными и снимает PNG через `RenderTargetBitmap`. Это единственный способ для агента «увидеть» окно без ручного запуска приложения.

## Критичные факты

- **Вне решения:** `RenderHarness` не входит в `ProjectCapricorn.slnx`. `dotnet build ProjectCapricorn.slnx` его **не собирает** — ошибки в харнессе (например, после изменения `SettingsWindowRequest`) всплывают только при запуске харнесса.
- `AssemblyName=ProjectCapricorn.Tests` в `RenderHarness.csproj` — чтобы видеть internal-типы (`InternalsVisibleTo`).
- **Безопасен:** все сервисы — фейки (`FakeSound`, `FakeUpdateService`, …), сеть не ходит (`example.invalid`), UAC/админ не нужны, реальные настройки/файлы не трогаются. Результат — только PNG в выходной папке.
- **Требуется интерактивная сессия рабочего стола** (WPF, `[STAThread]`): окна в момент рендера кратковременно вспыхивают на экране (`Show → RenderTargetBitmap → Hide`) — это ожидаемо, не пугаться и не запускать в фоне/без window station.
- Выходная папка по умолчанию — `RenderHarness/renders/` (в `.gitignore`, в коммит не попадает). Старые PNG **не удаляются**: если сценарий упал до `Render`, в папке останется устаревший PNG — доверять только логу (`rendered …` — был в этом запуске) либо рендерить в свежую папку через `--out`.
- Коды выхода: `0` — все сценарии успешны, `1` — есть упавшие (или фатальный `crash.txt`), `2` — неверные аргументы/пустой выбор.
- Размер PNG зависит от DPI монитора (`ActualWidth × DpiScale`) — точные пиксельные размеры между машинами не сравнивать.
- Исключения из таймеров/анимаций перехватываются в `[UNHANDLED]` в лог и **не обязательно** делают сценарий `[FAIL]` — всегда смотреть PNG глазами и читать лог целиком.

## Запуск

Из корня репозитория (разделитель `--` перед аргументами приложения обязателен):

```powershell
# Список сценариев (50 шт.)
dotnet run --project RenderHarness -c Release -- --list

# Один/несколько сценариев: позиционные аргументы — префиксы имён
dotnet run --project RenderHarness -c Release -- settings-tab5 settings-tab5-bottom

# Префикс матчит группу целиком
dotnet run --project RenderHarness -c Release -- terminal update

# --only: через пробел, через '=', список через запятую, можно несколько раз
dotnet run --project RenderHarness -c Release -- --only=terminal,update --only help-commands

# Своя выходная папка (удобно для before/after: до и после правки — в разные папки)
dotnet run --project RenderHarness -c Release -- music --out C:\Temp\renders

# Все сценарии по очереди
dotnet run --project RenderHarness -c Release
```

Нюансы CLI (`RenderHarness/Program.cs`, `Main`):

- Матчинг — `StartsWith` (Ordinal, регистр важен): `settings-tab` выберет все вкладки настроек, `settings` — почти всё про настройки, `terminal` — все три терминала. Бери достаточно длинный префикс.
- Суффикс `*` в конце паттерна обрезается; пустые значения через запятую игнорируются.
- Неизвестный аргумент на `-` → usage и код `2`. Пустой выбор → список сценариев и код `2`.
- `--list`/`-l` и `--help`/`-h` печатают список/usage и завершаются с `0`, ничего не рендеря.
- `--out` без `--project`-тренировок: относительный путь разрешается от текущего каталога — запускай из корня репозитория.

## Чтение результата

1. Прочитай `<out>/harness-log.txt` (перезаписывается каждый запуск):
   - `[OK] имя` / `[FAIL] имя: ТипИсключения: сообщение` — по одному на сценарий; падение одного не останавливает остальные (окна прячутся через `HideAllWindows`).
   - `rendered имя.png WxH` — PNG реально снят в этом запуске.
   - `[UNHANDLED] …` — фоновые исключения (таймеры, анимации); сценарий при этом может быть `[OK]` — обязательно сверься с PNG.
   - Пользовательские `Log.Add(...)` строки `verify-*` сценариев (видимость панелей, счётчики биндов и т.п.).
   - Фатальный сбой вне сценариев → `crash.txt` в выходной папке + код `1`.
2. Открой PNG инструментом чтения изображений и проверь визуально: переполнение/обрезку текста, выравнивание, нижнюю часть скроллящихся вкладок (сценарии `*-bottom`), прозрачность, срезы углов, контраст. Один сценарий может дать несколько PNG (суффиксы `-collapsed`/`-expanded` и т.д.) — имя PNG задаётся вызовом `Render(w, "…")` внутри сценария и не обязано совпадать с именем сценария.
3. Не сообщать «проверил визуально», не открыв PNG.

## Карта сценариев (50)

Реестр — `BuildScenarios()` в `Program.cs`; тела — в partial-файлах того же класса.

| Префикс | Что рендерит |
|---|---|
| `settings-tab1`…`settings-tab7` | Все 7 вкладок `SettingsWindow` с дефолтными данными (индексы 0–6 = `[01]`…`[07]`) |
| `settings-tab2-bottom`, `settings-tab5-bottom` | Те же вкладки, прокрученные до конца (`ScrollVisibleToEnd`) |
| `settings-edge-tab1`…`tab7`, `settings-edge-tab6-bottom` | Edge-данные: длинные названия мониторов/микрофонов/USB, gain 3.0, все бинды с failed-id, длинные имена пресетов и поисковых запросов |
| `settings-transparent-tab2` | Вкладка `[02]` при `App.ApplyTransparency(true, true)` (восстанавливает в `finally`) |
| `verify-autostart-fail` | Автозапуск отклонён колбэком: статус виден, чекбокс откачен (+строка в логе) |
| `verify-preset-flow` | Грязный редактор пресета: панель подтверждения, close-guard при закрытии (+строки в логе) |
| `verify-bind-delete` | Удаление бинда через confirm-панель, счётчик до/после (+строки в логе) |
| `help-commands` | `HelpWindow`, вкладка команд свёрнута/развёрнута |
| `help-versions`, `help-versions-empty`, `help-versions-error` | Релизы: список, длинные заметки, пустой список, ошибка сети (`FakeUpdateService.ReleaseError`) |
| `terminal`, `terminal-help`, `terminal-long` | Терминал: пустой, с выводом `help`, длинные строки без пробелов |
| `update-normal`, `update-long`, `update-downloading` | Диалог OTA: обычный, с длинными тегом/заметками, прогресс загрузки (инжектится вручную) |
| `bubble-short`, `bubble-long` | Облачко реплик: короткая/длинная реплика, длинный заголовок/статус |
| `transcript-idle`, `transcript-short`, `transcript-long` | Плашка расшифровки речи |
| `music-playing`, `music-paused-long` | Музыкальный островок collapsed+expanded; во втором — экстремально длинные исполнитель/трек на паузе |
| `performance-normal`, `performance-overheated`, `performance-gpu-null` | Телеметрия: история CPU, перегрев 87° (индикация `HOT`), GPU/температура отсутствуют |
| `battery-empty`, `battery-typical`, `battery-many-long` | Батарея: пусто, типичные устройства (низкий заряд → бейдж), 8 длинных имён |
| `power-shutdown`, `power-lock` | CRT-оверлей питания (синтетические bounds 900×600, колбэк-пустышка) |
| `screen-glitch`, `glitch-trail`, `lightning` | Оверлеи глитчей/следов/молнии (артефакты вызываются вручную) |
| `main-window` | Главное окно с `FakeCoordinator` |

## Как устроен сценарий

Шаблон (все сценарии — `private static void` в partial `Program`):

```csharp
private static void MyScenario()
{
    var w = new SomeWindow(...фейки...);
    w.Show();
    Pump(450);                                      // дать окну/анимациям отрисоваться
    // состояние: Find<T>(w, "XamlName") / InvokePrivate(w, "Method", args)
    Pump(200);
    Render(w, "my-png-name");                       // → my-png-name.png в выходной папке
    w.Hide();
}
```

Файлы харнесса:

- `Program.cs` — CLI, реестр сценариев, фейки, `RunAll` (грузит `CapricornTheme.xaml` + `AppResources.xaml` — новые ресурс-ключи окна должны быть в теме), хелперы.
- `SettingsScenarios.cs` — сценарии `SettingsWindow`; запрос собирается в `BuildRequest(edge, keybinds, presets, usbDrives, failedIds, onAutoStartChanged)` именованными аргументами с no-op колбэками. Разовые правки — `BuildRequest(...) with { Поле = значение }` (`edge: true` выключает фокус/звук/напоминания/Discord и все Discord-опции).
- `WindowScenarios.cs` — Help/Terminal/Update/Bubble/Transcript/Power/оверлеи/MainWindow.
- `IslandScenarios.cs` — островков́ые окна; раскрытие — `InvokePrivate(w, "SetExpandedMode", true)`.

Хелперы (`Program.cs`, нижняя часть):

- `Pump(ms)` — прогон Dispatcher на N мс; обязателен после `Show`, смены вкладки, раскрытия, обновления данных (типично 150–700 мс). Слишком малый — пустой/недотрисованный кадр.
- `Render(w, name)` — `UpdateLayout` + `RenderTargetBitmap` в DPI-размере окна; бросает, если размер 0 (окно не показано/не разложено).
- `Find<T>(w, name)` — элемент по `x:Name` (бросает, если нет); `FindAll<T>(root)` — обход визуального дерева (Expander'ы, ScrollViewer'ы).
- `InvokePrivate(obj, method, args)` — вызов непубличного метода рефлексией (`SetExpandedMode`, `SubmitCurrentCommand`, клик-хендлеры с синтетическим `Button { Tag = … }`).
- `ScrollVisibleToEnd(w)` — первый видимый `ScrollViewer` → в конец страницы.
- `FreezeBadgeOpacity(w, name)` (`IslandScenarios.cs`) — останавливает анимацию прозрачности и фиксирует `Opacity=1`; копируй паттерн для любых анимированных бейджей/индикаторов, иначе на PNG — полупрозрачный полукадр.
- `Log.Add(...)` — свои ассерты/диагностика в `harness-log.txt`.

Фейки лежат в начале `Program.cs`: `FakeSound`, `FakeUrlOpener`, `FakeUpdateService` (`Releases`, `ReleaseError`), `FakeDefenderExclusion`, `FakeMusic`, `FakeGlitch`, `FakeBubble`, `FakeCoordinator`. Селекторы микрофонов/мониторов в настройках могут перечислять реальные устройства хоста — при важности детерминизма сценарий заменяет `ItemsSource/SelectedIndex` вручную (см. `EdgeTab2`/`EdgeTab3`).

## Типичные ловушки

1. **Забыт `--`** — аргументы уходят в `dotnet run`, фильтрации нет (рендерится всё) или ошибка MSBuild.
2. **Устаревший PNG** — при падении сценария старый файл в `renders/` остаётся; сверяться с `rendered …` в логе или использовать свежую папку `--out` и before/after в разные папки.
3. **`[UNHANDLED]` при `[OK]`** — фоновое исключение не обязательно роняет сценарий; PNG при этом может быть битым. Лог читать целиком.
4. **`zero size` в `[FAIL]`** — окно не показано или не разложено: нужен `Show()` + `Pump` перед `Render` (островкам без `Show` нужен явный размер/данные).
5. **Анимации в полукадре** — глитчи, бейджи, молния: сценарии вызывают артефакты вручную и/или замораживают прозрачность; для своих анимированных элементов — аналогично, плюс `lightning` специально ждёт середину удара `Pump(800)`.
6. **Харнесс не собран решением** — после смены `SettingsWindowRequest`/`AppCoordinatorServices` сначала падает харнесс; чини `BuildRequest` в `SettingsScenarios.cs` (именованные аргументы).
7. **Лок сборки** — если предыдущий запуск/приложение висит, `dll` может быть занята; закрыть зависшие окна харнесса и повторить.

## Добавление нового сценария

1. Метод — в partial-файл по назначению (Settings → `SettingsScenarios.cs`, прочие окна → `WindowScenarios.cs`, островки → `IslandScenarios.cs`, фейки/CLI/хелперы → `Program.cs`).
2. При необходимости — новый фейк в `Program.cs` (no-op реализация интерфейса) и/или параметры `BuildRequest`.
3. Зарегистрировать в `BuildScenarios()`: `("my-window-state", MyScenario)` — имя одновременно является префиксом для фильтра.
4. Тело по шаблону выше; в конце — `w.Hide()` (при исключении окна прячет `Scenario`-catch).
5. Проверка: запуск узким префиксом → PNG открыт глазами, в логе `[OK]`, нет `[UNHANDLED]`, код выхода `0`.

## Рабочий процесс агента после правок UI

1. Сначала обычная сборка решения (`dotnet build ProjectCapricorn.slnx -c Release`) — компиляция и XAML.
2. Подобрать префиксы затронутых окон (соответствующая группа из карты выше; для настроек — нужный `settings-tabN` плюс при скролле `*-bottom`).
3. Запустить харнесс; при сравнении «стало/было» — до и после в разные `--out`.
4. Прочитать `harness-log.txt` и открыть каждый PNG; зафиксировать, что проверено визуально (переполнение, обрезка, контраст, прозрачность — по факту).
5. Если сценария на нужное состояние нет — добавить (раздел выше), а не ограничиваться чужими сценариями.
