# TRAY_PORT_REPORT

## Scope
- Ported source: `runtime/tray_menu.py`
- Target file:
  - `csharp/src/Runtime/TrayIconService.cs`

## Preserved Behavior

### 1) Tray creation semantics
- Python creates tray object with icon path, tooltip, menu actions and guarded callbacks.
- C# `CreateAndShow(...)` initializes tray runtime state with:
  - icon path
  - tooltip
  - open/show callback
  - hide callback
  - quit callback
  - about callback (with URL fallback)
- Missing icon path is tolerated with warning (non-fatal), preserving robust startup behavior.

### 2) Open/show action
- Python: tray click and menu Open call guarded toggle callback.
- C#: `InvokeOpenOrShowAction()` calls guarded open/show callback.

### 3) Hide action
- C#: `InvokeHideAction()` and `Hide()` preserve hide semantics at runtime service level.

### 4) Quit action
- C#: `InvokeQuitAction()` preserves quit callback behavior.

### 5) Lifecycle behavior
- `CreateAndShow(...)` -> creates tray runtime state and sets visible.
- `Show()` / `Hide()` manage visibility state.
- `Dispose()` is idempotent and clears callbacks/resources/state.

## Guarded callback behavior
- Python `_guarded_callback` catches exceptions and logs.
- C# uses guarded wrappers for all tray actions with error logging, preserving callback fault isolation.

## Notes
- Runtime layer remains UI-agnostic and does not mix UI logic.
- This implementation preserves the tray action contract and lifecycle semantics expected by upper layers.
