# План рефакторинга и полировки

Живой документ: фазы выполняются по порядку, каждая — отдельным коммитом
`refactor: ...`. После каждой фазы обязательны `dotnet build -c Release`
(целиком без предупреждений), `dotnet test` и обновление
`Docs/PROJECT_STRUCTURE.md`. Обратная совместимость не требуется
(см. `AGENTS.md`) — внутренние API можно менять без shim'ов и миграций.

Исходный baseline на момент составления плана: сборка Release — 0 предупреждений
и 0 ошибок, тестов — 313/313 зелёных, `TODO`/`FIXME` в коде приложения нет.

## Фаза 0. Baseline и guardrails — ✅ сделано

- Зафиксированы зелёные build и тесты до любых изменений.
- Правило: фаза не закрыта, пока не зелёные build+tests и не пройден ручной
  smoke (запуск от администратора → все 6 вкладок настроек → ховер островков →
  фокус-режим → одна голосовая команда).
- Изменения «заодно» вне текущей фазы не делаются.

## Фаза 1. SettingsWindow: partials по вкладкам — ✅ сделано

`SettingsWindow.xaml.cs` (было ~1060 строк, ~50 обработчиков на все вкладки)
разнесён по partial-файлам того же класса, XAML не тронут:

| Файл | Ответственность |
|---|---|
| `SettingsWindow.xaml.cs` | поля, конструктор, `ApplyAllSettingsToUi`, `SyncToggleStates`, Close/Help/Exit, выбор вкладки |
| `SettingsWindow.Capri.cs` | вкладка `[01] КАПРИ`: масштаб, таймер бездействия, напоминания (включая `FormatRemainingReminderTime`), фокус-режим |
| `SettingsWindow.Hud.cs` | вкладка `[02] ЭКРАН И HUD`: глитчи, монитор, островки и их якоря, прозрачность |
| `SettingsWindow.Audio.cs` | вкладка `[03] ГОЛОС И ЗВУК`: движок STT, микрофон и его усиление/тест, звук |
| `SettingsWindow.Media.cs` | вкладка `[04] МЕДИА`: провайдер музыки, Discord RPC |
| `SettingsWindow.System.cs` | вкладка `[05] СИСТЕМА`: OTA, автозапуск, USB-триггер, лимитер ресурсов, сброс, удаление, внешние ссылки |
| `SettingsWindow.Navigation.cs`, `SettingsWindow.Keybinds.cs` | без изменений: навигация с клавиатуры, вкладка `[06] БИНДЫ` |

Общий `InitializeMicrophoneAndMonitorSelectors` разрезан на
`InitializeMicrophoneSelector` (в `.Audio.cs`) и `InitializeMonitorSelector`
(в `.Hud.cs`); оба вызова (конструктор и `ApplyAllSettingsToUi`) обновлены,
порядок инициализации сохранён.

Проверка: build 0/0 (XAML-обработчики проверяются компилятором), тесты 313/313.

## Фаза 2. Группировка Services/ по подпапкам — ✅ сделано

61 файл из плоской папки `ProjectCapricorn/Services/` разложен через `git mv`
(история сохранена), namespace `ProjectCapricorn.Services` не менялся:

| Подпапка | Файлов | Что |
|---|---|---|
| `Services/Core/` | 17 | оркестрация (`AppCoordinator*`), порты к UI, `SettingsService`, `SingleInstanceGuard`, трей, хоткеи, фокус-режим, раскладка островков |
| `Services/Speech/` | 11 | STT-движки и фабрика, аудиоконвейер, WakeWord, диспетчер команд |
| `Services/Media/` | 3 | Spotify/SMTC, YouTube, Discord Rich Presence |
| `Services/Effects/` | 10 | звук, реплики, глитчи, физика перетаскивания, рендер Markdown |
| `Services/System/` | 20 | телеметрия, автозапуск/USB, обновления/удаление, очистка, громкость/питание, запуск программ, аудит |

Проверка: build 0/0, тесты 313/313 (SDK-style проект подхватывает подпапки glob'ом).

## Фаза 3. Островки: общий ховер/геометрия — 🟡 код готов, нужна живая проверка

Сделано: hover-collapse таймер (180 мс), tick-колбэк сворачивания и подписка
`AttachHoverTracking` вынесены из трёх окон в `Views/IslandHoverController.cs`
(семантика сохранена один в один: enter → Stop+expand, leave → Stop+Start,
hide → `CancelPendingCollapse`); пара «chamfer + угловые скобки» в SizeChanged
заменена одним `HudGeometryHelper.ApplyIslandChrome`. Доменная логика окон
(`SetExpandedMode`, обновления данных) не тронута.

Осталось: ручная визуальная проверка в интерактивной сессии — ховер раскрывает
островки только в высоту, якоря и прозрачность не пострадали (автотестами UI
не покрыт, только `IslandLayoutCalculatorTests`). Базовый класс окна с общей
реализацией `IIslandLayoutParticipant` осознанно не делаем без живого прогона —
вернуться, если дублирование plumbing'а начнёт мешать.

## Фаза 4. CommandDispatcher — 🟡 4a сделано, 4b отложена

Конструктор диспетчера — на 18 параметров (9 обязательны), см. 4b ниже.

- **4a — ✅ сделано:** `CommandDispatcher.SystemHandlers.cs` (~690 строк) разнесён
  по доменным partials того же класса: `.Cleanup.cs` (реестр/TEMP/браузеры),
  `.VolumePower.cs` (громкость и питание), `.Programs.cs` (launch/kill,
  pending-selection и общие хелперы `ExtractPrefixArgument`/`FormatNumberedList`,
  используемые несколькими доменами), `.YouTube.cs`. Роутинг на `FrozenSet`
  и поведение не менялись; проверка — build 0/0, тесты 313/313.
- **4b (отложенно):** handler-классы на узких портах; optional `Func`/`Action`
  колбэки (`checkUpdates`, `shutdownApp`, `executePowerWithAnimation`,
  `onDetailedOutput`) заменить интерфейсами; `youTube`/`focusMode`/`performance`
  сделать обязательными или null-object. Перед 4b добить покрытие парсеров
  громкости/питания в `CommandDispatcherTests`.

## Фаза 5. Узел AppCoordinator — ⏳ только с тестами

Сейчас: три partial файла суммарно ~1170 строк, ~20 обработчиков `On*Changed`,
`WakeWordDetector` создаётся внутри, `CommandDispatcher` конструируется в
координаторе в обход Composition Root; `SettingsWindowRequest` содержит ~25
`Action`-колбэков, `AppCoordinatorServices` — 27 зависимостей; прямых тестов
на координатор нет.

Порядок, если браться: сначала characterization-тесты прокидывания изменений
настроек на фейках портов → затем группировка колбэков по вкладкам и вынос
`On*Changed` в `SettingsChangeApplier` → конструкцию диспетчера перенести
в `App.xaml` (циркулярные колбэки заменить узкими портами). Большой взрыв
без тестов не делать.

## Осознанные не-цели

- Не склеивать мелкие интерфейсы/модели в большие файлы ради количества файлов.
- Не дробить `CapriPhrases.cs` (данные; правило «строго 5 вариантов» прикрыто
  тестом), `MainWindow.Animations.cs` (таймлайны привязаны к элементам окна),
  `SettingsWindow.xaml` (разрезание сломает name scopes).
- Не вводить MVVM и DI-контейнер: ручной Composition Root работает,
  сборка без предупреждений.
- Не «чинить» пустые `catch {}` вокруг Dispose — это легитимный best-effort
  cleanup; вернуться к `DiscordRichPresenceService`, только если появятся
  жалобы на тихие дисконнекты.
- Два `async void` обработчика кнопок — нормальный WPF-паттерн, не трогаем.
