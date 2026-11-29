---
name: trello-release-sync
description: >-
  Syncs the Project Capricorn Trello board for a new release: fetches cards from
  the "Готово (Done)" list, creates a new "Релиз v<x.x.x-xxx>" list, moves the
  cards there, and formats their names, descriptions, and labels to match the
  previous release list. Use when updating Trello after or during a release.
---

# Trello Release Sync (Project Capricorn)

> **Обязательно:** перед первым вызовом любого `trelloRead*` / `trelloWrite*` загрузи навык `trello-use` и используй только ARI-идентификаторы, полученные из read-инструментов (никогда не конструируй ARI вручную и не передавай URL в write-инструменты).

## 1. Получение данных доски и эталона прошлого релиза

1. Вызови `trelloReadBoard`:
   - `action: "get"`
   - `boardId: "https://trello.com/b/9HtHksWT/project-capricorn"`
   Сохрани ARI доски (`id`). Если `listsHasMore: true`, дочитай все списки через `trelloReadList` (`action: "list_by_board"`, с пагинацией по `cursor`).
2. Найди в списке колонок:
   - Список **`Готово (Done)`** (запомни его `id` и `position`).
   - Самый свежий список прошлого релиза вида **`Релиз v...`** (например, `Релиз v0.7.0-alpha`, запомни его `id` и `position`).
3. Получи все метки доски через `trelloReadBoard` (`action: "list_labels"`, `boardId`, с пагинацией при `hasMore: true`).
4. Прочитай карточки из **`Готово (Done)`** через `trelloReadCard` (`action: "list_by_list"`, `listId`, с пагинацией по `pageInfo.hasNextPage`).
   - Если список `Готово (Done)` пуст — сообщи пользователю и останови выполнение.
5. Прочитай карточки из прошлого релизного списка (`Релиз v...`) через `trelloReadCard` (`action: "list_by_list"`) как живой эталон актуального форматирования.

## 2. Создание новой категории (списка) релиза

1. Определи целевую версию `x.x.x-xxx` (например, `0.8.0-alpha`).
2. Вычисли позицию `pos` нового списка так, чтобы он находился **сразу после `Готово (Done)` и перед прошлым релизом** (например, среднее арифметическое между `position` списка `Готово (Done)` и `position` самого свежего списка `Релиз v...`).
3. Создай список через `trelloWriteList`:
   - `action: "create"`
   - `boardId`: ARI доски
   - `name`: `"Релиз v<x.x.x-xxx>"`
   - `pos`: вычисленная позиция

## 3. Перенос и форматирование карточек

Для каждой карточки из `Готово (Done)` (в логическом порядке `pos: 1, 2, 3, ...`):

1. **Перенос в новый список:**
   - `trelloWriteCard` (`action: "move"`, `cardId`, `listId` нового списка, `pos`).
2. **Форматирование названия и описания** (`trelloWriteCard`, `action: "update"`):
   - **Название (`name`)**: `[v<major.minor>] <Краткое понятное название>`
     Пример: `[v0.7] Музыкальный островок вверху экрана`
   - **Описание (`desc`)**: 1–2 лаконичных предложения на русском языке, кратко описывающих суть реализации (ключевые классы/окна/сервисы/настройки), с указанием версии в конце в скобках: `(v<x.x.x-xxx>).`
     Пример: `Реализован фиксированный HUD-островок MusicIslandWindow по центру вверху выбранного монитора... (v0.7.0-alpha).`
3. **Метки (`labels`)**:
   - Проверь текущие метки карточки. Если меток нет или они неточны, назначь 1–2 подходящие метки доски через `trelloWriteCard` (`action: "attach_label"`, `cardId`, `labelId`):
     - `UI / Эффекты` — окна, HUD, островки, стили, анимации
     - `Система / Трей` — системные сервисы, трей, автозагрузка, питание, устройства
     - `Голос / Аудио` — STT, TTS, микрофон, звуковые эффекты
     - `Интеграции` — Discord, Spotify, GitHub OTA, внешние API
     - `Сборка / Релиз` — сборка, тесты, документация, релизные процессы
     - `Баг` — исправления дефектов
   - Лишние/нерелевантные метки при необходимости сними через `detach_label`.
4. **Статус выполнения:**
   - Если `complete !== true`, вызови `trelloWriteCard` (`action: "mark_done"`, `cardId`).

## 4. Проверка результата

Вызови `trelloReadCard` (`action: "list_by_list"`) для нового списка `Релиз v<x.x.x-xxx>` и убедись, что:
- все карточки перенесены из `Готово (Done)`;
- названия имеют префикс `[v<major.minor>]`;
- описания соответствуют формату с `(v<x.x.x-xxx>).` в конце;
- у каждой карточки проставлены актуальные метки и `complete: true`.
