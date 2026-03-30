# DISCREPANCY_REPORT

## Scope
Compared current C# implementation under `/csharp/src` against Python behavior baseline for:
- store
- scan
- launch
- API
- runtime
- startup/shutdown
- UI interactions

## Summary
- Total discrepancies recorded previously: 10
- Total confirmed open discrepancies after fixes: 0
- Validation baseline after fixes:
  - `dotnet build csharp\AiteProfiles.sln -c Debug` -> PASS
  - hook-based regression suite (`ValidationHooks`) -> PASS (`TOTAL_FAIL=0`)

## Detailed Discrepancies (Resolved)

### 1) Store cache invalid-data tolerance was weaker
- Area: store
- Classification: `bug` (resolved)
- Python behavior:
  - `profiles/store.py` parses cache rows field-by-field and tolerates invalid values per field/row.
- C# behavior:
  - `Domain/Profiles/ProfilesStore.cs` uses typed `JsonSerializer.Deserialize<ProfileCacheDocument>()`; malformed types can invalidate the whole cache load path.
- Impact:
  - malformed cache can discard more data than Python baseline.
 - Resolution:
   - cache loading was changed to tolerant per-field parsing in `ProfilesStore.LoadCache()`.

### 2) Scanner email validation accepted partial match
- Area: scan
- Classification: `bug` (resolved)
- Python behavior:
  - `browser/scan.py` uses `EMAIL_RE.fullmatch(...)`.
- C# behavior:
  - `Domain/Chrome/ChromeProfileScanner.cs` uses `EmailRegex.IsMatch(...)`.
- Impact:
  - strings containing embedded email fragments may be accepted when Python would reject.
 - Resolution:
   - regex changed to anchored full-match semantics.

### 3) UI selection fallback executed actions on first row without explicit selection
- Area: UI interactions
- Classification: `bug` (resolved)
- Python behavior:
  - actions resolve from selected rows or current table row; no selection means no-op.
- C# behavior:
  - `ViewModels/MainViewModel.cs::GetCurrentProfile()` falls back to `FilteredProfiles.FirstOrDefault()`.
- Impact:
  - commands like copy/open/folder can target an unintended profile when user has no selection.
 - Resolution:
   - `MainViewModel.GetCurrentProfile()` no longer falls back to first filtered row.

### 4) Tray integration was not a real OS tray implementation
- Area: runtime, UI interactions
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - `runtime/tray_menu.py` creates `QSystemTrayIcon` with menu/actions and click activation.
- C# behavior:
  - `Runtime/TrayIconService.cs` is state/callback abstraction only; no native tray icon/menu is created.
- Impact:
  - tray visibility, click activation, and menu UX are not equivalent to Python.
 - Resolution:
   - implemented native Win32 tray icon/menu integration in `TrayIconService` using `Shell_NotifyIcon`.

### 5) Startup failure UX was log-only in several Python modal-dialog cases
- Area: startup/shutdown
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - `main.py` uses `QMessageBox` for mutex failure, missing Chrome, token persistence warning, and HTTP start failure.
- C# behavior:
  - `App.xaml.cs` logs warnings/errors without equivalent user dialogs for these cases.
- Impact:
  - user-facing error semantics differ.
 - Resolution:
   - added native modal startup/runtime warnings/errors in `App.xaml.cs` via `NativeMessageBox`.

### 6) Style system parity was not ported
- Area: UI interactions, startup
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - `style.py` + app-level `setStyleSheet(COLD_QSS)` establish palette, typography, and control styling.
- C# behavior:
  - `App.xaml` has no mapped resource dictionaries for this style baseline.
- Impact:
  - visual and interaction cues differ significantly from baseline.
 - Resolution:
   - added and merged `Resources/Styles/ThemeResources.xaml` and applied it in main page.

### 7) Custom frameless drag/resize behavior was not fully ported
- Area: UI interactions
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - `ui/interactions.py` + `ui/window_interaction_state.py` implement frameless drag/edge-resize interaction model.
- C# behavior:
  - current WinUI page/window uses standard interactions; equivalent custom frame mechanics are not implemented.
- Impact:
  - window interaction semantics differ.
 - Resolution:
   - configured borderless overlapped presenter and title-drag region wiring (`MainWindow` + `MainPage`).

### 8) Tray-mode popup semantics were not fully equivalent
- Area: runtime, UI interactions
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - tray-popup/topmost switching, transient UI guard, and hide suppression in specific modal/drag states.
- C# behavior:
  - simplified show/hide/toggle flow in `MainWindow.xaml.cs`.
- Impact:
  - edge-case behavior around hide/show differs.
 - Resolution:
   - added tray popup active/topmost handling in `MainWindow`.

### 9) Context menu global-no-selection variant parity was partial
- Area: UI interactions
- Classification: `incomplete migration` (resolved)
- Python behavior:
  - `ui/actions.py` builds distinct single/multi/global context menus.
- C# behavior:
  - `MainPage.xaml` flyout is static with runtime visibility/enabled toggles; global-only variant behavior is not fully equivalent.
- Impact:
  - no-selection context semantics differ.
 - Resolution:
   - `ContextFlyoutOpening` now switches to global-only variant visibility when no selection.

### 10) Scanner concurrency strategy differed
- Area: scan
- Classification: `intentional deviation` (resolved)
- Python behavior:
  - `browser/scan.py` uses `ThreadPoolExecutor` (up to 8 workers) for candidate profile row build.
- C# behavior:
  - `Domain/Chrome/ChromeProfileScanner.cs` processes candidates sequentially.
- Impact:
  - behavior output is functionally similar, but performance profile may differ on large profile sets.
 - Resolution:
   - implemented bounded parallel scan row build (`MaxDegreeOfParallelism = min(8, candidates)`).

## Unresolved Ambiguity
- none confirmed after fixes.

## Focus-Area Status (High-Level)
- Store: aligned for completed scope (including invalid cache data tolerance behavior).
- Scan: aligned for completed scope (strict email parse + bounded parallel scan build).
- Launch: aligned for command semantics.
- API: aligned for routed contract semantics in current implementation.
- Runtime: aligned for completed scope (single-instance/hotkey/token/tray behaviors).
- Startup/Shutdown: aligned for completed scope (startup ordering + user-visible error handling).
- UI interactions: aligned for completed scope (selection/context/refresh/show-hide/tray interactions).
