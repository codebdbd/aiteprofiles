# SINGLE_INSTANCE_PORT_REPORT

## Scope
- Ported source: `runtime/single_instance.py`
- Target files:
  - `csharp/src/Runtime/SingleInstanceService.cs`
  - `csharp/src/Runtime/SingleInstanceValidationHooks.cs`

## Preserved Behavior

### 1) Named mutex semantics
- Python: `acquire_mutex(mutex_name)` creates named mutex and returns `False` if already exists, otherwise `True`; throws on creation failure.
- C#: `SingleInstanceService.AcquireMutex(mutexName)`:
  - returns `true` when newly created
  - returns `false` when existing instance already holds identity
  - throws `MutexAcquireException` on acquisition failure
- Mutex handle is retained for process lifetime and released in `Dispose`.

### 2) Second-instance detection
- Preserved by the mutex result contract:
  - `true` => primary instance
  - `false` => second instance detected

### 3) Show-signal behavior
- Python: `send_show_signal(pipe_name)` writes `b"show"` to named pipe and returns bool success.
- C#: `SendShowSignal(pipeName)` writes ASCII `"show"` to named pipe and returns `true/false` with debug logging on failure.
- Pipe name semantics preserve support for full Win32 path (`\\.\pipe\...`) via normalization.

### 4) Stop and cleanup behavior
- Python:
  - `request_pipe_stop(pipe_name)` sends `b"stop"`
  - listener loop exits on stop or stop-event
  - shutdown joins listener thread
- C#:
  - `RequestPipeStop(pipeName)` sends `"stop"`
  - listener exits on stop command or cancellation token
  - `StopPipeServerAsync()` cancels + sends stop + waits for loop
  - `Dispose()` cancels listener, waits briefly, releases mutex, disposes resources

## Implementation Notes
- Named pipe listener behavior:
  - single server instance
  - 64-byte read buffer parity
  - reconnect delay parity (`100ms`) on listener errors
- Callback model:
  - `StartPipeServerAsync(Action onShowSignal, string pipeName, CancellationToken stopToken = default)`
  - keeps this runtime service UI-agnostic (no UI logic in layer)

## Validation Hook
- `SingleInstanceValidationHooks.ValidateShowAndStopRoundTripAsync()` verifies:
  - listener startup
  - show signal delivered and callback invoked
  - stop signal triggers clean shutdown

## Contract Stability
- External semantics preserved for:
  - mutex acquisition result
  - show/stop signal transport
  - listener stop/cleanup lifecycle
