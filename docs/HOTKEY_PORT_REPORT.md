# HOTKEY_PORT_REPORT

## Scope
- Ported source: `runtime/hotkey_service.py`
- Target file:
  - `csharp/src/Runtime/GlobalHotkeyService.cs`

## Preserved Behavior

### 1) Registration behavior
- Python registers global hotkey `Alt+4` on a dedicated listener thread.
- C# mirrors this with a dedicated background thread and Win32 `RegisterHotKey(NULL, id=1, MOD_ALT, VK_4)`.
- Registration failure is non-fatal and logged as warning with Win32 error code.

### 2) Callback / show behavior
- Python listens for `WM_HOTKEY` and invokes show callback (`_show_from_pipe`) via queued invoke.
- C# listens for `WM_HOTKEY` in the thread message loop and executes injected callback `Action onShowRequested`.
- Runtime layer remains UI-agnostic: callback is provided by caller, no direct UI dependency.

### 3) Cleanup behavior
- Python posts `WM_QUIT` to listener thread on app shutdown and unregisters hotkey.
- C# `Stop()` sets stop flag, posts `WM_QUIT` to listener thread, waits briefly for join, and clears state.
- `Dispose()` calls `Stop()` for deterministic cleanup.
- Hotkey is unregistered in `finally` block after listener loop exits.

## Runtime API (C#)
- `StartShowHotkeyListener(Action onShowRequested)`
- `Stop()`
- `Dispose()`

## Notes
- Hotkey id is fixed to `1`, matching Python semantics.
- Modifiers and key are preserved exactly (`Alt + 4`).
- No UI logic was introduced into runtime layer.
