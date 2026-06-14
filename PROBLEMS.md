# Проблемы и план исправления

## Критические

### 1. NullReferenceException в HTTP API при `RemoteEndPoint == null`
**Файл:** `src/Api/LocalHttpServer.cs:174`
**Проблема:** `request.RemoteEndPoint?.Address.ToString()` — если `RemoteEndPoint` равен `null`, переменная `remoteIp` будет `null`, и проверка `is not ("127.0.0.1" or "::1")` пропустит запрос (вернёт Forbidden вместо краша, но логика неверна).
**Исправление:** Явно обработать `null` — вернуть 403 Forbidden сразу, либо проверять `RemoteEndPoint` до обращения к `Address`.

### 2. Unsafe-код в CredentialTokenService без строгой валидации
**Файл:** `src/Runtime/CredentialTokenService.cs:29-31`
**Проблема:** `*(NativeCredential*)credentialPtr` — прямое разыменование указателя. Если структура `NativeCredential` не совпадает по layout с нативной, произойдёт чтение мусора.
**Исправление:** Заменить unsafe на `Marshal.PtrToStructure<NativeCredential>(credentialPtr)`. Убрать `AllowUnsafeBlocks` из csproj, если unsafe больше нигде не используется.

### 3. Утечка Named Pipe при нештатном завершении
**Файл:** `src/Runtime/SingleInstanceService.cs:108-169`
**Проблема:** Если процесс завершается без вызова `Dispose()`, `NamedPipeServerStream` не освобождается, мьютекс остаётся захваченным. Mutex с именем `Global\` переживает процесс.
**Исправление:** Добавить `AppDomain.ProcessExit`-обработчик для гарантированного вызова `Dispose()`. Рассмотреть `Mutex.TryOpenExisting` + таймаут перед `ReleaseMutex`.

---

## Серьёзные

### 4. Race condition в debounce поиска
**Файл:** `src/ViewModels/MainViewModel.cs:1304-1326`
**Проблема:** `_searchDebounceCts` создаётся/отменяется из разных потоков (UI + Task.Run). Нет блокировки — `Dispose()` может вызваться параллельно с `new CancellationTokenSource()`.
**Исправление:** Обернуть создание/отмену CTS в `lock` или использовать `Interlocked.Exchange`. Либо перенести всю логику debounce на UI-поток через `DispatcherQueue`.

### 5. Fire-and-forget без проверки результата
**Файл:** `src/MainWindow.xaml.cs:54-55`
**Проблема:** `_ = _mainWindow.DispatcherQueue.TryEnqueue(...)` — результат игнорируется. Если `TryEnqueue` вернёт `false` (диспетчер завершён), `StartRuntimeServices` не выполнится.
**Исправление:** Проверять результат `TryEnqueue`, логировать предупреждение при `false`.

### 6. Path traversal через OpenFolder
**Файл:** `src/Domain/Chrome/ChromeLauncher.cs:63-73`
**Проблема:** Проверка `..` и `~` выполняется после `Path.GetFullPath`, но симлинки (junction points) в Windows могут обходить проверку. `UseShellExecute = true` в `ProcessRunner.StartShell` делает путь доступным для shell-расширений.
**Исправление:** Валидировать путь до вызова `GetFullPath`. Использовать `File.Exists` + проверку через `new FileInfo(path).LinkTarget` для обнаружения симлинков.

### 7. Token comparison — тайминг-атака
**Файл:** `src/Api/LocalHttpServer.cs:359-361`
**Проблема:** `string.Equals(header, GetToken(), StringComparison.Ordinal)` уязвим к тайминг-атаке — время сравнения зависит от количества совпавших символов.
**Исправление:** Использовать `CryptographicOperations.FixedTimeEquals` или сравнивать HMAC-хэш токена.

---

## Умеренные

### 8. PostThreadMessage может потерять сообщение
**Файл:** `src/Runtime/GlobalHotkeyService.cs:121-123`
**Проблема:** `PostThreadMessage(threadId, WmQuit, ...)` возвращает `false`, если поток уже завершился. Это не обрабатывается.
**Исправление:** Проверять возвращаемое значение и логировать. Рассмотреть `CancellationToken` + `UnregisterHotKey` вместо `PostThreadMessage`.

### 9. App.xaml.cs дублирует обработчик UnhandledException
**Файл:** `src/App.xaml.cs:33` и `src/App.xaml.cs:100`
**Проблема:** `UnhandledException` подписывается дважды — в конструкторе и в `StartRuntimeServices`. При втором вызове `ShutdownServices` выполнится дважды (хотя `_shutdownDone` защищает, но `Exit()` вызовется дважды).
**Исправление:** Убрать дублирующую подписку в `StartRuntimeServices:100`.

### 10. Fire-and-forget при запуске API-сервера и Hotkey
**Файл:** `src/App.xaml.cs:98-99`
**Проблема:** `_ = Task.Run(StartApiServerSafe)` — ошибка логируется, но приложение продолжает работу без API. Пользователь не уведомлён, если `NativeMessageBox.ShowWarning` в `StartApiServer` не отработал.
**Исправление:** Запускать API-сервер до показа окна, блокируя старт, либо показывать статус в UI.

### 11. Миграция legacy-данных — потеря данных при ошибке
**Файл:** `src/Core/configuration/AppConfig.cs:174-219`
**Проблема:** `Directory.Move` может частично переместить файлы, после чего `Directory.Delete(legacyPath, recursive: true)` удалит остатки. При IOException fallback к копированию, но оригинальные файлы уже могут быть удалены.
**Исправление:** Сначала копировать, затем удалять. Или использовать транзакционную схему: move → verify → delete source.

### 12. Анимация через Task.Delay вместо композиции
**Файл:** `src/MainWindow.xaml.cs:519-566`
**Проблема:** Ручная анимация через `Task.Delay(16)` + `AppWindow.Move` — не плавная, блокирует поток на каждом кадре, не учитывает VSync.
**Исправление:** Использовать WinUI `Composition API` (`Visual`, `ImplicitAnimationSet`) или `DispatcherQueueTimer` с анимацией через `CompositionTarget.Rendering`.

---

## Мелкие

### 13. Тесты не интегрированы в CI
**Файл:** `tests/`
**Проблема:** `AiteProfiles.Tests` содержит всего 2 файла (`HookRegressionTests.cs`, `ParityFixRegressionTests.cs`). `AiteProfiles.ParitySmoke` — консольное приложение, не xUnit-проект. Нет `dotnet test` в скриптах.
**Исправление:** Добавить `dotnet test` в `build.bat`/`release.bat`. Перевести ParitySmoke на xUnit или запускать как dotnet tool.

### 14. Config settings не типобезопасны
**Файл:** `src/Core/configuration/AppConfig.cs:98-133`
**Проблема:** `LoadSettings` десериализует JSON без валидацииeyond диапазона порта. `ValidateSettings` проверяет только порт и хоткей — остальные поля (origins, etc.) не валидируются.
**Исправление:** Добавить валидацию всех полей, использовать `JsonSerializerOptions` с `PropertyNameCaseInsensitive` для устойчивости к изменениям регистра.

### 15. Файловый логер без ротации
**Файл:** `src/Core/Diagnostics/FileLoggerProvider` (предполагаемый)
**Проблема:** `StartupDiagnostics.RotateLogs()` вызывается в `ServiceRegistry`, но логгер может писать параллельно без блокировки.
**Исправление:** Убедиться, что `FileLoggerProvider` использует `lock` или `FileStream` с `FileShare.Read`. Рассмотреть `Serilog` или `NLog` с встроенной ротацией.

### 16. Settings не перечитываются при изменении файла
**Файл:** `src/Core/configuration/AppConfig.cs:37-56`
**Проблема:** `_settings` — `volatile` singleton, читается один раз. Если `settings.json` изменён вручную, изменения не подхватятся до перезапуска.
**Исправление:** Добавить `FileSystemWatcher` на `settings.json` или опцию `ReloadSettings()`.

---

## Приоритет исправления

| # | Приоритет | Сложность | Время |
|---|-----------|-----------|-------|
| 1 | Критическая | Низкая | 15 мин |
| 2 | Критическая | Средняя | 1 ч |
| 3 | Критическая | Средняя | 30 мин |
| 4 | Серьёзная | Низкая | 30 мин |
| 5 | Серьёзная | Низкая | 10 мин |
| 6 | Серьёзная | Средняя | 1 ч |
| 7 | Серьёзная | Низкая | 15 мин |
| 8 | Умеренная | Низкая | 15 мин |
| 9 | Умеренная | Низкая | 5 мин |
| 10 | Умеренная | Средняя | 1 ч |
| 11 | Умеренная | Средняя | 1 ч |
| 12 | Умеренная | Высокая | 2-3 ч |
| 13 | Мелкая | Низкая | 30 мин |
| 14 | Мелкая | Низкая | 30 мин |
| 15 | Мелкая | Низкая | 30 мин |
| 16 | Мелкая | Низкая | 30 мин |
