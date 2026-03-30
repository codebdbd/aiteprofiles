# MAIN Port Report

## Scope
Ported Python startup orchestration from `main.py` into WinUI 3 startup pipeline using:
- `src/App.xaml`
- `src/App.xaml.cs`
- `src/MainWindow.xaml`
- `src/MainWindow.xaml.cs`
- `src/Core/ServiceRegistry.cs`

No Python source files were modified.

## Python Behavior Baseline (`main.py`)
Startup flow in Python:
1. Configure logging and global exception hook.
2. Create app object and configure app identity/style/quit policy.
3. Enforce single-instance mutex.
4. If second instance: send show signal and exit.
5. Validate Chrome availability.
6. Create store, API service, main window.
7. Start runtime services:
   - named-pipe show-signal listener
   - token load/create
   - local HTTP API server
   - global show hotkey
8. Setup tray icon/actions.
9. On quit: shutdown window state, save geometry, stop HTTP, stop pipe thread.

## Implemented C# Startup Model

### `src/Core/ServiceRegistry.cs`
Added/confirmed DI registrations used by startup orchestration:
- `ChromeService` + adapter bindings (`IBrowserLaunchActions`, `IApiBrowserActions`)
- `ProfilesApiService`
- `CredentialTokenService`
- `SingleInstanceService`
- `GlobalHotkeyService`
- `TrayIconService`
- `MainWindow`

### `src/App.xaml.cs`
Implemented startup orchestration equivalent:
- Build DI container and logger at app construction.
- On launch:
  1. Acquire single-instance mutex (`SingleInstanceService.AcquireMutex`).
  2. If not acquired: send show signal (`SendShowSignal`) and exit.
  3. Validate Chrome executable via `ChromeService.ChromeExe`.
  4. Resolve/show `MainWindow`.
  5. Start runtime services:
     - show-signal pipe server
     - token initialization via `CredentialTokenService.LoadOrCreateApiToken`
     - local API startup (`LocalHttpServer.Start`)
     - global hotkey listener
- Unhandled exception handler logs critical, performs shutdown cleanup, exits.
- Added `RequestShutdown()` for explicit full cleanup path.
- Added idempotent `ShutdownServices()` to stop/dispose:
  - API server
  - hotkey service
  - pipe server and stop signal
  - single-instance resources
  - window geometry save

### `src/MainWindow.xaml.cs`
Integrated window/tray/show behavior used by startup services:
- Tray setup with `tray.ico`, open/show, hide, quit actions.
- `ToggleFromSignal()` with debounce for pipe/hotkey show-signal parity.
- Persist/restore window geometry through local settings.
- Quit action calls `App.RequestShutdown()` for full ordered teardown.
- Close-to-tray behavior retained via `AppWindow.Closing` cancel/hide path.

## Parity Matrix
- Startup order: `Implemented` (single-instance -> Chrome check -> window -> runtime services).
- Single-instance behavior: `Implemented`.
- Show-signal behavior: `Implemented` (named pipe + UI toggle).
- Tray setup: `Implemented` (create/show/hide/quit callbacks).
- Token initialization: `Implemented`.
- API startup: `Implemented`.
- Hotkey registration: `Implemented`.
- Shutdown cleanup: `Implemented` with idempotent teardown.
- Window state handling: `Implemented` (show/hide/toggle + geometry save/restore).

## Validation
Build command:
`dotnet build csharp\AiteProfiles.sln -c Debug`

Result:
- Success
- Warnings: 0
- Errors: 0

## Notes
- Python-specific visual styling (`Fusion`, QSS, font) remains outside this report scope and is handled in dedicated config/style integration steps.
- Python message-box startup warnings are currently represented via logging in startup paths; user-facing notification parity can be extended later if required by final parity audit.
