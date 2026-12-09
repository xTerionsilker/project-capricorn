# RenderHarness

Временный (dev-only) харнесс для визуальной проверки UI: создаёт окна приложения
с фейковыми сервисами и тестовыми данными и снимает PNG через `RenderTargetBitmap`.
В `ProjectCapricorn.slnx` не входит — собирается отдельно по пути проекта.
`AssemblyName=ProjectCapricorn.Tests` — чтобы видеть internal-типы (InternalsVisibleTo).

## Использование

Из корня репозитория:

```powershell
# Список сценариев
dotnet run --project RenderHarness -c Release -- --list

# Только нужные сценарии: позиционные аргументы — префиксы имён сценариев
# (settings-tab5, update, music-paused, verify-preset …)
dotnet run --project RenderHarness -c Release -- settings-tab5 update-normal

# Через --only (можно несколько раз, значения через запятую)
dotnet run --project RenderHarness -c Release -- --only=settings-tab2,settings-edge-tab6 --only=help-versions

# Без аргументов — все сценарии по очереди
dotnet run --project RenderHarness -c Release

# Куда складывать PNG (по умолчанию RenderHarness/renders; старые файлы не удаляются)
dotnet run --project RenderHarness -c Release -- music --out C:\Temp\renders
```

Код выхода: 0 — все выбранные сценарии успешны; 1 — есть упавшие; 2 — неверные аргументы/пустой выбор.
Лог — `harness-log.txt` в выходной папке (перезаписывается каждый запуск).

Windows при рендере кратковременно вспыхивают на экране (Show → RenderTargetBitmap → Hide) — это ожидаемо.
