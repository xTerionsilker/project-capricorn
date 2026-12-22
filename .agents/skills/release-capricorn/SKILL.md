---
name: release-capricorn
description: >-
  Automates Project Capricorn releases: drafts release notes from recent GitHub
  releases via gh, runs build.ps1 (tests + publish + ProjectCapricorn.zip),
  pushes commits, creates a GitHub draft release with the zip attached,
  then automatically runs github-project-release-sync for the same version.
  Use when the user asks to prepare, build, or create a new release.
---

# Release Project Capricorn

## 1. Проверка версии и состояния Git

1. Определи целевую версию `v<x.x.x-xxx>` (если не указана пользователем — спроси или предложи следующую по аналогии с последним релизом).
2. Сверь версию в двух местах:
   - `ProjectCapricorn/ProjectCapricorn.csproj` → `<Version>...</Version>`
   - `ProjectCapricorn/App.xaml.cs` → fallback в `GetAppVersion()`
   Если версия не обновлена, обнови её до сборки.
3. Проверь состояние репозитория и коммиты с последнего тега:
   ```powershell
   git status
   $lastTag = git describe --tags --abbrev=0
   git log "$lastTag..HEAD" --oneline
   ```
   Убедись, что нет незакоммиченных правок (или закоммить их перед сборкой релиза).

## 2. Шаблон и черновик текста релиза

1. Получи последние 2–3 релиза через `gh`, чтобы взять актуальный стиль и структуру:
   ```powershell
   gh release list --limit 3
   gh release view $lastTag
   ```
2. Напиши release notes на русском языке для конечных пользователей по шаблону прошлых релизов (без внутренних имён классов, файлов и счётчиков тестов):
   ```markdown
   ## Project Capricorn v<x.x.x-xxx>

   ### Что нового
   - **<Короткое понятное название>** — <живое описание изменения понятным для пользователя языком>.
   - **<Следующее изменение>** — <краткое описание без технических деталей реализации>.
   ```
   Сохрани черновик во временный файл (например, `$env:TEMP\capricorn-release-notes.md` в UTF-8 без BOM) или передай через `--notes-file`.

## 3. Сборка и тестирование (`build.ps1`)

Запусти скрипт сборки из корня репозитория (с `-ExecutionPolicy Bypass`, если политика выполнения скриптов ограничена):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Скрипт выполняет:
1. `dotnet test "tests\ProjectCapricorn.Tests\ProjectCapricorn.Tests.csproj" -c Release`
2. `dotnet publish` (`Release`, `win-x64`, `--self-contained false`) в `publish/`
3. Упаковку `publish\*` в `ProjectCapricorn.zip`

Проверь, что команда завершилась с кодом `0`, запомни число пройденных тестов для release notes и убедись, что `ProjectCapricorn.zip` существует и не пуст. Если тесты упали — останови релиз.

## 4. Отправка коммитов в удалённый репозиторий

Отправь локальные коммиты в `origin`:
```powershell
git push
```
Убедись, что текущая ветка синхронизирована с `origin` (`git status -sb`).

## 5. Создание черновика релиза на GitHub

Создай **черновик** (`--draft`) с прикреплённым `ProjectCapricorn.zip`:
```powershell
gh release create "v<x.x.x-xxx>" "ProjectCapricorn.zip" `
  --draft `
  --prerelease `
  --title "Project Capricorn v<x.x.x-xxx>" `
  --notes-file "$env:TEMP\capricorn-release-notes.md"
```
> Примечание: флаг `--prerelease` указывай для пре-релизов (`-alpha`, `-beta`, `-rc`); для стабильного релиза опусти его.

## 6. Проверка результата

1. Проверь созданный черновик и прикреплённый архив:
   ```powershell
   gh release view "v<x.x.x-xxx>"
   ```
   Убедись, что `draft: true` и в `asset:` присутствует `ProjectCapricorn.zip`.
2. Удали временный файл заметок (`Remove-Item "$env:TEMP\capricorn-release-notes.md" -ErrorAction SilentlyContinue`).
3. После проверки черновика и архива переходи к синхронизации доски. Если проверка не прошла, оставь доску без изменений.

## 7. Синхронизация GitHub Projects

1. Автоматически вызови `$github-project-release-sync` для того же тега, который проверен на шаге 6. Прочитай и выполни [инструкции навыка](../github-project-release-sync/SKILL.md). Отдельная просьба об обновлении доски не нужна. Пропусти шаг, если пользователь явно исключил синхронизацию.
2. Если «Готово (Done)» пуста, заверши релиз без создания пустой колонки. При ошибке синхронизации сохрани черновик и архив. Для повтора запусти только `$github-project-release-sync` с тем же тегом.
3. Сообщи ссылку на черновик и результат синхронизации со ссылкой на доску. При частичном выполнении укажи, какие задачи остались и что помешало переносу.
