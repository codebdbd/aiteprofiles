# MIGRATION_AUDIT

## Scope
- Source: Python 3 desktop app with PyQt6.
- Platform assumptions: Windows-first, Windows-only runtime integrations.
- Audited modules:
  - `main.py`
  - `config.py`
  - `style.py`
  - `utils.py`
  - `browser/*`
  - `profiles/*`
  - `api/*`
  - `runtime/*`
  - `ui/*`
  - `controllers/*`
  - `workers.py`

## Entry Point
- Entrypoint: `main.py::main()`.
- Startup sequence:
  1. `_setup_logging()` initializes file + stdout logging (file fallback if unavailable).
  2. Registers `sys.excepthook` via `qt_excepthook` (logs + critical message box + app quit).
  3. Configures `QApplication` (organization/app/version, Fusion style, fonts, QSS, `setQuitOnLastWindowClosed(False)`).
  4. Enforces single instance:
     - tries `runtime.single_instance.acquire_mutex(MUTEX_NAME)`
     - if another instance exists: sends named pipe show signal and exits.
  5. Resolves Chrome availability (`ChromeService.chrome_exe`); exits with blocking error if missing.
  6. Constructs core runtime objects:
     - `ChromeService`
     - `ProfilesStore`
     - `ProfilesApiService`
     - `ChromeProfilesUI`
  7. Starts background services:
     - named pipe server thread
     - API token load/create (Credential Manager)
     - local HTTP server
     - global hotkey listener
  8. Installs tray integration when system tray is available.
  9. Registers coordinated shutdown handler (`window.shutdown`, geometry save, server stop, pipe stop/join).

## Module Responsibilities

### `config.py`
- Single source of configuration constants.
- Defines app identity/version, data paths, HTTP settings, mutex/pipe names, token identifiers, image path root.

### `style.py`
- Centralized visual theme and typography descriptors (`FontConfig`).
- Produces `QFont` objects and generated QSS (`COLD_QSS`).
- Controls row heights, icon colors, table/menu/control styles.

### `utils.py`
- Win32 foreground activation helpers (`bring_to_front`, `is_window_active`).
- Resource path resolution (frozen/non-frozen scenarios).
- Atomic file write helpers (`atomic_write_text`, `atomic_write_json`).
- Icon colorization + diagnostics logging.

### `browser/*`
- `browser/contracts.py`: protocol contracts for scanner and browser action capabilities.
- `browser/scan.py`:
  - profile discovery under Chrome user data
  - profile metadata extraction (name/email/signature/last launch)
  - stats extraction (passwords/bookmarks/disk)
  - parallel scanning and cache-aware refresh behavior
- `browser/launch.py`: subprocess-based Chrome/profile URL actions + folder opening.
- `browser/service.py`: orchestration wrapper exposing scanner and launch operations.

### `profiles/*`
- `profiles/store.py`:
  - immutable `Profile` model
  - in-memory store + thread-safe access (`RLock`)
  - favorites persistence + cache persistence
  - lookup and API projection methods

### `api/*`
- `api/api_service.py`: API-level operations over `ProfilesStore` and browser actions.
- `api/api_transport.py`: embedded `HTTPServer` transport with routing/auth/CORS/validation.

### `runtime/*`
- `runtime/single_instance.py`: mutex ownership + named-pipe show/stop signaling/listener thread.
- `runtime/token_service.py`: Credential Manager token read/write with legacy file migration.
- `runtime/tray_menu.py`: tray icon + context menu + guarded callbacks.
- `runtime/hotkey_service.py`: global Alt+4 hotkey listener thread.

### `ui/*`
- `ui/window.py`: main widget composition root, lifecycle, event routing, refresh orchestration, favorites async persistence.
- `ui/layout.py`: explicit widget layout and table configuration.
- `ui/profile_table.py`: source/filter models, sorting/favorite ordering, display roles.
- `ui/widgets.py`: custom delegate painting and table key behavior.
- `ui/actions.py`: context menu actions, multi/single selection behavior, browser operations.
- `ui/interactions.py`, `ui/window_interaction_state.py`: keyboard/mouse interactions, frameless move/resize logic.
- `ui/window_state.py`: tray mode and geometry persistence/positioning.
- `ui/refresh_view.py`, `ui/selection.py`, `ui/view_models.py`, `ui/profile_icons.py`, `ui/formatting.py`, protocol helpers.

### `controllers/*` and `workers.py`
- `controllers/refresh.py`: QThread-based refresh orchestration and busy/failure signaling.
- `controllers/icon_warmup.py`: incremental icon preloading batches.
- `workers.py`: background refresh worker and async favorite persistence worker.

## Persistence
- Base directory: `%APPDATA%\AiteChrome\Aite Chrome`.
- Files:
  - `favorites.json`
  - `profiles_cache.json`
  - `app.log`
  - legacy token file `api_token.txt` (migration source)
- Persistence patterns:
  - atomic writes for JSON/text
  - cache restore on startup (`ProfilesStore._restore_profiles_from_cache`)
  - deferred background persistence for favorites

## Local API Behavior
- Transport: `HTTPServer` bound to `127.0.0.1` with configured port (default 28282).
- Auth: `X-Token` required for protected routes.
- CORS: explicit allowlist for localhost/127.0.0.1 origins.
- Endpoints:
  - `GET /health` -> `{status: ok}`
  - `GET /profiles` -> profiles list
  - `POST /open_profile` -> open by folder/name/email (+ optional incognito)
  - `POST /compose_email` -> open Gmail compose in target profile
- Validation/error behavior:
  - max request body size 64 KB
  - JSON decode and payload-type validation
  - status mapping by result status (`ok`, `not_found`, `invalid`, `error`)

## Runtime Behavior
- Single-instance:
  - named mutex acquisition at startup
  - second instance sends pipe show signal then exits
- Named pipe listener:
  - handles `show` and `stop` commands
  - marshals UI toggle via Qt queued invoke
- Tray mode:
  - conditional enable if tray available
  - hide/show and context actions (open/about/close)
- Hotkey:
  - global `Alt+4` registers Win32 hotkey and toggles panel visibility
- Token:
  - primary storage in Windows Credential Manager
  - fallback warning path when credential persistence unavailable

## UI Behavior
- Frameless floating panel with custom move/resize hit-testing.
- Table-oriented profile UX:
  - icon + name + email columns
  - custom row painting (states, typography, stats line, favorite marker)
  - favorite-first sorting semantics
  - search filter over precomputed `search_key`
- Interaction model:
  - shortcuts: `F5`, `Ctrl+F`, `Ctrl+C`, `Ctrl+O`, `Esc`
  - context menus differ by single/multi/empty selection context
  - Enter behavior opens one or many profiles depending on selection count
- Initial load behavior:
  - first refresh lightweight (without heavy stats)
  - later refresh includes full stats

## Threading And Async
- Named-pipe server: dedicated Python thread.
- Global hotkey listener: dedicated Python thread.
- HTTP server: dedicated thread + blocking `serve_forever` loop.
- Refresh pipeline:
  - worker moved to QThread for non-blocking UI refresh.
- Favorites persistence:
  - `QRunnable` on QThreadPool with inflight/pending coordination.
- Scan parallelism:
  - `ThreadPoolExecutor` in `browser.scan.scan_profiles`.
- Synchronization:
  - `ProfilesStore` uses re-entrant lock for shared state.

## Windows-Specific Integrations
- Win32 APIs via `ctypes`:
  - foreground activation
  - mutex creation
  - global hotkey registration/message loop
- pywin32 dependencies:
  - named pipes (`win32pipe`, `win32file`)
  - Credential Manager (`win32cred`)
- Windows-only process/folder launch behaviors (`os.startfile`, Chrome path conventions).

## Highest-Risk Migration Areas
1. Custom delegate-based table rendering + nuanced interaction semantics.
2. Runtime parity for single-instance, named-pipe signaling, and global hotkey.
3. Credential Manager token storage compatibility and migration behavior.
4. Scanner performance parity with cache/TTL/concurrency behavior.
5. Exact local API contract and error/status code mapping relied on by automation clients.
6. Frameless window positioning/resize behavior matching in WinUI.
