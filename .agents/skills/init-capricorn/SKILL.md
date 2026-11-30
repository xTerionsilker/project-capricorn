---
name: init-capricorn
description: >-
  Initializes agent context for Project Capricorn by reading
  Docs/PROJECT_STRUCTURE.md and all documentation files inside Docs/.
  Use at the start of a session or when the user asks to initialize
  or load project documentation.
---

# Инициализация контекста Project Capricorn

## 1. Поиск файлов в `Docs/`

Получи список всех файлов в каталоге `Docs/`:
```powershell
Get-ChildItem -Path "Docs" -File -Recurse | Select-Object FullName
```

## 2. Чтение документации

1. Обязательно прочитай `Docs/PROJECT_STRUCTURE.md` целиком.
2. Прочитай **все остальные файлы**, найденные в `Docs/` (включая вложенные подкаталоги, если они появятся).
3. Соблюдай ограничение из `AGENTS.md`: не более **200 строк** за один вызов `read_file` — крупные файлы читай частями через `StartLine` и `EndLine`.

## 3. Подтверждение готовности

После прочтения всех файлов кратко сообщи пользователю:
- какие файлы из `Docs/` были прочитаны;
- ключевые сведения о стеке, архитектуре и структуре проекта;
- готовность к выполнению следующей задачи.
