# WORKERS_PORT_REPORT

## Scope
- Ported source: `workers.py`
- Target files:
  - `csharp/src/Application/Workers/RefreshWorker.cs`
  - `csharp/src/Application/Workers/AsyncFavoriteWorker.cs`
  - `csharp/src/Application/Workers/WorkersValidationHooks.cs`
- Integration update:
  - `csharp/src/Application/Refresh/RefreshController.cs`

## 1) Preserved Worker Boundaries
- `RefreshWorker` is an isolated background worker that only orchestrates `ProfilesStore.Refresh(...)`.
- `AsyncFavoriteWorker` is an isolated background worker that only orchestrates `ProfilesStore.PersistFavorites()`.
- UI logic is not mixed into worker classes.

## 2) Async Behavior
- Both workers expose `RunOnBackgroundAsync()` and execute work via background task.
- `RefreshController` now composes `RefreshWorker` instead of inlining refresh logic.

## 3) Result and Error Propagation
- Workers expose explicit completion/failure events:
  - `Done`
  - `Fail(string)`
- Error messages propagate as stable text in `TypeName: message` form, with fallback:
  - `Unknown refresh error`
  - `Unknown favorite persist error`

## 4) UI Safety Assumptions
- `RefreshController` captures `SynchronizationContext` at construction.
- Public signals (`BusyChanged`, `Refreshed`, `Failed`) are emitted via that context when available, preserving UI-thread-safe delivery assumptions.

## 5) Validation Hook
- `WorkersValidationHooks.ValidateWorkersAsync()` verifies:
  - `RefreshWorker` success signal path
  - `AsyncFavoriteWorker` success signal path
  - `RefreshWorker` error propagation path

