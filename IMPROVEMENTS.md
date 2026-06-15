# План улучшений AiteProfiles

> Составлен 2026-06-15 на основе ревью кода. Учтены только актуальные проблемы.
> **Обновлён:** Все улучшения реализованы. Дополнительно: расширено тестирование, добавлен CI.

---

## Статус PROBLEMS.md

Несколько проблем из PROBLEMS.md **уже исправлены** в текущем коде:

| # | Проблема | Статус |
|---|----------|--------|
| 1 | NullRef в HTTP API при RemoteEndPoint == null | Частично решено — null возвращает 403, но стоит сделать explicit |
| 2 | Unsafe-код в CredentialTokenService | Исправлено — используется `Marshal.PtrToStructure` |
| 3 | Утечка Named Pipe | Исправлено — добавлен `AppDomain.ProcessExit` handler |
| 5 | Fire-and-forget DispatcherQueue | Исправлено — добавлена проверка `TryEnqueue` + fallback |
| 7 | Token timing attack | Исправлено — используется `CryptographicOperations.FixedTimeEquals` |
| 9 | Дублирующая подписка UnhandledException | Исправлено — подписка только в конструкторе |

---

## Критические

| # | Проблема | Файл | Решение | ~Время | Статус |
|---|----------|------|---------|--------|--------|
| 1 | **Race condition debounce** поиска — `_searchDebounceCts` создаётся/отменяется из разных потоков без синхронизации | `MainViewModel.cs:1343-1365` | `Interlocked.Exchange` для `_searchDebounceCts` | 30 мин | ✅ Готово |
| 2 | **Path traversal** через симлинки — `Path.GetFullPath` не обнаруживает junction points | `ChromeLauncher.cs:63-73` | Проверка `File.GetAttributes` + `ReparsePoint` до `GetFullPath` | 1 ч | ✅ Готово |

---

## Серьёзные

| # | Проблема | Файл | Решение | ~Время | Статус |
|---|----------|------|---------|--------|--------|
| 3 | **ThenBy вместо ThenByDescending** в descending-ветке сортировки профилей | `MainViewModel.cs:856` | Исправлено на `ThenByDescending` | 5 мин | ✅ Готово |
| 4 | **Token кэш без invalidation** — `_cachedToken` загружается один раз, смена токена не подхватывается | `LocalHttpServer.cs:28-37` | TTL 5 мин | 30 мин | ✅ Готово |
| 5 | **PostThreadMessage** без проверки результата | `GlobalHotkeyService.cs` | Уже исправлено в коде | 0 мин | ✅ Уже было |
| 6 | **Fire-and-forget** запуск API-сервера и Hotkey | `App.xaml.cs:108-109` | Task.WhenAll + fault continuation | 1 ч | ✅ Готово |
| 7 | **Миграция legacy-данных** — `Directory.Move` может частично переместить файлы | `AppConfig.cs` | Copy → verify → delete source | 1 ч | ✅ Готово |

---

## Умеренные (качество кода, техдолг)

| # | Проблема | Файл | Решение | ~Время | Статус |
|---|----------|------|---------|--------|--------|
| 8 | **`BuildKey` дублируется** | `MainViewModel.cs:1220`, `ProfilesStore.cs:459` | Вынесено в `ProfileKey.Build` | 15 мин | ✅ Готово |
| 9 | **Дублирование JSON-парсинга** | `ChromeProfileScanner.cs` | Общий `ReadPreferencesSections` с delegate | 2 ч | ✅ Готово |
| 10 | **`SupportsRecursion`** в `ReaderWriterLockSlim` | `ProfilesStore.cs:26` | Убрано | 1 ч | ✅ Готово |
| 11 | **Анимация через `Task.Delay`** | `MainWindow.xaml.cs:511-558` | `CompositionTarget.Rendering` для плавного обновления | 2-3 ч | ✅ Готово |

---

## Мелкие (чистота, поддержка)

| # | Проблема | Файл | Решение | ~Время | Статус |
|---|----------|------|---------|--------|--------|
| 12 | **Мёртвый код** `CleanupTempFile` | `ChromeProfileScanner.cs:381-400` | Удалён | 5 мин | ✅ Готово |
| 13 | **Unused parameter** `timeout` в `Stop` | `LocalHttpServer.cs:72-74` | Убран параметр | 5 мин | ✅ Готово |
| 14 | **Нет `IDisposable`** у `LocalHttpServer` | `LocalHttpServer.cs` | Реализован `IDisposable` | 15 мин | ✅ Готово |
| 15 | **Пустые catch-блоки** | `ChromeProfileScanner.cs:606,689,810` | Добавлен `Debug.WriteLine` | 15 мин | ✅ Готово |
| 16 | **Settings не перечитываются** | `AppConfig.cs` | Добавлен `FileSystemWatcher` + `ReloadSettings()` | 30 мин | ✅ Готово |
| 17 | **Config не типобезопасен** | `AppConfig.cs` | Добавлена валидация всех полей | 30 мин | ✅ Готово |
| 18 | **Тесты не в CI** | `tests/` | Добавлен `dotnet test` в `build.bat` | 30 мин | ✅ Готово |

---

## Итого

| Категория | Решено | Всего |
|-----------|--------|-------|
| Критические | 2 | 2 |
| Серьёзные | 5 | 5 |
| Умеренные | 4 | 4 |
| Мелкие | 7 | 7 |
| **Всего** | **18** | **18** |

## Дополнительно (post-review, финальный аудит)

- ✅ **TOCTOU race condition** — все мутации в `ProfilesStore` атомарны (один lock)
- ✅ **Thread.Sleep** — заменён на `Timer` debounce в `FileSystemWatcher`
- ✅ **Non-atomic writes** — `RotationStateService` и `QuickLinkSelectionService` используют `AtomicJsonWriter`
- ✅ **Dead code** — удалены `SortByName` и `RequestInitialRefresh`
- ✅ **Non-static Regex** — `IconUtilities` теперь использует скомпилированные статические Regex
- ✅ **HTTP security headers** — добавлены `X-Content-Type-Options` и `X-Frame-Options`
- ✅ **O(n²) filter diff** — оптимизирован до O(n) через dictionary lookup
