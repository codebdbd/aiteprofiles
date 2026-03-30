# REFRESH_CONTROLLER_PORT_REPORT

## Scope
- Ported source: `controllers/refresh.py`
- Target files:
  - `csharp/src/Application/Refresh/RefreshController.cs`
  - `csharp/src/Application/Refresh/RefreshControllerValidationHooks.cs`

## 1) Python Behavior Summary (baseline)
- `start(initial=False)`:
  - returns `False` when refresh is already running
  - sets busy state `True`
  - starts background worker/thread
  - uses `include_stats = not initial`
- Signals:
  - `busy_changed(True)` on start
  - `refreshed(initial)` on success
  - `failed(message)` on error
  - `busy_changed(False)` on cleanup
- `shutdown(wait_ms=3000)`:
  - waits for running worker thread (bounded wait)
  - always cleans up controller state

## 2) C# Ported Behavior
- `RefreshController.Start(bool initial = false)`:
  - rejects concurrent starts (`false` if already refreshing)
  - emits `BusyChanged(true)`
  - runs refresh work on background task (`Task.Run`), non-blocking for UI thread
  - passes `includeStats: !initial` to `ProfilesStore.Refresh(...)`
- Signals/events preserved:
  - `BusyChanged(bool)`
  - `Refreshed(bool initial)`
  - `Failed(string message)`
- Cleanup preserved:
  - resets internal running state in `finally`
  - emits `BusyChanged(false)` after completion/failure

## 3) Store/Scan Interaction
- Controller orchestrates refresh only and delegates data refresh to `ProfilesStore`.
- `ProfilesStore` then interacts with scanner implementation, preserving separation of concerns.

## 4) Async + UI Non-Blocking Guarantee
- Refresh operation executes on background task.
- No synchronous blocking on start path.
- Shutdown uses bounded await semantics (`ShutdownAsync(waitMs)`) with best-effort cleanup.

## 5) Validation Hook
- `RefreshControllerValidationHooks.ValidateRefreshSignalsAsync()` validates:
  - start succeeds once and rejects concurrent start
  - `Refreshed` signal is emitted on success
  - `BusyChanged(true/false)` transitions occur
  - no `Failed` signal in happy path

## 6) Notes
- Runtime and orchestration logic stay outside UI layer.
- This step ports refresh orchestration behavior only.
