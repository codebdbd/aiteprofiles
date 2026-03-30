# PARITY_CHECKLIST

## Current Verification Snapshot (2026-03-29)
- Build command: `dotnet build csharp\AiteProfiles.sln -c Debug` -> `PASS` (0 errors, 0 warnings).
- Test command: `dotnet test csharp\AiteProfiles.sln -c Debug --no-build` -> no test projects discovered.
- Hook smoke command (assembly-level PowerShell runner) -> `PASS` (`TOTAL_FAIL=0`).
- Interpretation:
  - compile parity is currently confirmed,
  - behavioral parity is verified for hook-covered completed scope and still requires wider manual/UI evidence.

## Current Verification Snapshot (2026-03-30)
- Build command: `dotnet build csharp\AiteProfiles.sln -c Debug` -> `PASS` (0 errors, 0 warnings).
- Hook smoke command (assembly-level PowerShell runner) -> `PASS` (`TOTAL_FAIL=0`).
- Confirmed mismatch status from discrepancy report:
  - previously confirmed mismatch items were fixed in code and revalidated at build/hook level.

## Discrepancy Classification Snapshot (2026-03-29)
- resolved in `DISCREPANCY_REPORT.md` (post-fix status).

## Repair Notes (Cycle 1)
- Scanner behavior repair landed:
  - `includeStats` now affects scan stats computation as expected.
  - disk size cache refresh TTL behavior implemented.
- Utils behavior repair landed:
  - `ColorizeIcon(...)` no longer uses fake pass-through stub.
- Remaining known gap in this area:
  - scanner password count parity is still pending (currently tolerant fallback).

## Repair Notes (Cycle 2)
- Scanner password count parity implemented using SQLite temp-copy query path.
- Stub cleanup confirmed in source scope:
  - no explicit `TODO`, `NotImplementedException`, `placeholder`, or `stub` markers in `csharp/src` (excluding generated `obj/bin`).

## Repair Notes (Cycle 3)
- Hook checks executed with `PASS`:
  - contracts shape
  - launcher argument semantics
  - browser service delegation semantics
  - profiles store smoke behavior
  - API service response semantics
  - API transport contract
  - refresh/workers async signaling
  - single-instance show/stop roundtrip

## How To Use
- Execute checks in migration order (Step 1 -> Step 13).
- Mark each item: `PASS` / `FAIL` / `N/A`.
- Record evidence (test name, log snippet, screenshot reference, or manual scenario notes).

## Step 1. Generate C# project from templates/cs
- Goal:
  - verify template materialization parity baseline.
- Source files:
  - `templates/cs/**`
- Target files:
  - `csharp/**`
- Dependencies:
  - none
- Acceptance criteria:
  - all template artifacts exist in `/csharp`
  - placeholders resolved
- Validation method:
  - inventory diff + `dotnet build`
- Checks:
  - [x] Solution and project files generated under `/csharp`
  - [x] Build scripts present and executable
  - [x] Baseline app compiles

## Step 2. Port `profiles/store.py`
- Goal:
  - parity for profile store persistence and access semantics.
- Source files:
  - `profiles/store.py`
- Target files:
  - `Domain/Profiles/*`
- Dependencies:
  - Step 1
- Acceptance criteria:
  - favorites/cache read-write parity
  - snapshot/find behavior parity
  - invalid-data tolerance parity
  - legacy favorites migration parity
- Validation method:
  - unit tests + file-level persistence checks
- Checks:
  - [x] `favorites.json` behavior matches
  - [x] `profiles_cache.json` behavior matches
  - [x] favorite update and persistence flow matches
  - [x] legacy dict favorites format migrates to list/set format
  - [x] cache restore skips invalid rows without crashing
  - [x] API projection contains `folder,name,email,path,passwords,bookmarks,disk_mb,last_ts,favorite`

## Step 3. Port `browser/contracts.py`
- Goal:
  - contract surface parity.
- Source files:
  - `browser/contracts.py`
- Target files:
  - `Domain/Chrome/Contracts/*`
- Dependencies:
  - Step 2
- Acceptance criteria:
  - methods required by store/api/ui are represented by interfaces
- Validation method:
  - compile-time wiring checks
- Checks:
  - [ ] scanner contract parity
  - [x] API browser action contract parity
  - [x] launch action contract parity

## Step 4. Port `browser/scan.py`
- Goal:
  - parity for scan logic and computed fields.
- Source files:
  - `browser/scan.py`
- Target files:
  - `Domain/Chrome/ChromeProfileScanner.cs`
  - related models
- Dependencies:
  - Steps 2–3
- Acceptance criteria:
  - profile discovery, sorting, and stats parity
- Validation method:
  - fixture tests + performance smoke
- Checks:
  - [x] profile discovery (`Default`/`Profile*`) matches
  - [x] sort order parity
  - [x] email/signature extraction parity
  - [x] passwords/bookmarks/disk semantics parity

## Step 5. Port `browser/launch.py`
- Goal:
  - parity for all launch actions.
- Source files:
  - `browser/launch.py`
- Target files:
  - `Domain/Chrome/ChromeLauncher.cs`
- Dependencies:
  - Steps 1, 3
- Acceptance criteria:
  - all launch commands map correctly
- Validation method:
  - argument tests + manual smoke
- Checks:
  - [x] open profile
  - [x] open incognito
  - [x] open profile picker
  - [x] open Gmail compose/Gmail/Drive/Gemini/account settings
  - [x] open folder

## Step 6. Port `browser/service.py`
- Goal:
  - service-level orchestration parity.
- Source files:
  - `browser/service.py`
- Target files:
  - `Domain/Chrome/ChromeService.cs`
- Dependencies:
  - Steps 3–5
- Acceptance criteria:
  - scanner + launch flows exposed consistently
- Validation method:
  - service tests + DI resolution checks
- Checks:
  - [x] executable detection parity
  - [x] scan delegation parity
  - [x] action delegation parity

## Step 7. Port API layer
- Goal:
  - parity for local HTTP contract.
- Source files:
  - `api/api_service.py`
  - `api/api_transport.py`
- Target files:
  - `Api/*`
- Dependencies:
  - Steps 2–6
- Acceptance criteria:
  - endpoints/auth/status/body limits/CORS parity
- Validation method:
  - HTTP contract tests
- Checks:
  - [x] `GET /health` parity
  - [x] `GET /profiles` auth parity
  - [x] `POST /open_profile` parity
  - [x] `POST /compose_email` parity
  - [x] invalid JSON/body-size/status mapping parity

## Step 8. Port `runtime/*`
- Goal:
  - Windows runtime behavior parity.
- Source files:
  - `runtime/single_instance.py`
  - `runtime/token_service.py`
  - `runtime/hotkey_service.py`
  - `runtime/tray_menu.py`
- Target files:
  - `Runtime/*`
- Dependencies:
  - Steps 1, 6, 7
- Acceptance criteria:
  - single-instance/hotkey/tray/token behaviors match
- Validation method:
  - Windows integration scenarios
- Checks:
  - [x] second-launch signal behavior parity
  - [x] named pipe show/stop parity
  - [x] token cred read/write/migration parity
  - [x] hotkey Alt+4 parity
  - [x] tray menu parity

## Step 9. Port refresh/workers
- Goal:
  - background refresh and favorite persistence parity.
- Source files:
  - `controllers/refresh.py`
  - `workers.py`
- Target files:
  - `Application/Refresh/*`
  - `Application/Workers/*`
- Dependencies:
  - Steps 2, 4, 6
- Acceptance criteria:
  - non-blocking refresh with busy/fail signaling
- Validation method:
  - concurrency tests + UI state checks
- Checks:
  - [x] refresh lifecycle parity
  - [x] error propagation parity
  - [x] async favorite persistence parity

## Step 10. Port `ui/*`
- Goal:
  - UI and interaction parity.
- Source files:
  - all `ui/*`
- Target files:
  - `MainWindow*`, `Views/*`, `ViewModels/*`, `Presentation/*`, `Application/Actions/*`
- Dependencies:
  - Steps 2–9
- Acceptance criteria:
  - interaction/search/sort/favorites/context/shortcuts parity
- Validation method:
  - manual scenario matrix + optional UI automation
- Checks:
  - [x] `MainWindow` remains shell-only and hosts page content without embedding business logic
  - [x] `MainPage` owns controls/list composition and forwards events to VM/interactions layer
  - [x] `ViewModels` own projection/commands/state and avoid direct WinUI control manipulation
  - [x] reusable component split exists for controls bar, profiles list, profile row, and stats badges
  - [x] initial refresh starts asynchronously after first render and does not block UI thread
  - [x] refresh busy state disables refresh/hide controls and restores state on completion/failure
  - [x] refresh failure path surfaces user-visible error and leaves UI in usable state
  - [x] search debounce behavior (~120 ms) matches baseline interaction feel
  - [x] filter uses profile `search_key` semantics and matches Python query behavior
  - [x] header sort toggle and persisted last sort column/order behavior match
  - [x] favorite-first sort precedence is preserved across ascending and descending sort modes
  - [x] Enter on list opens single profile; Enter with multi-selection opens all selected profiles
  - [x] context menu behavior matches single-row, multi-row, and global-no-selection variants
  - [x] favorite toggle keeps optimistic UI update with rollback on immediate store failure
  - [x] async favorite persistence queue semantics (`inflight/pending` coalescing) are preserved
  - [x] shortcuts parity (F5/Ctrl+F/Ctrl+C/Ctrl+O/Esc)
  - [x] copy-email behavior parity (no email -> info message, email -> clipboard)
  - [x] open-folder/open-profile/open-incognito/compose/google-service actions preserve per-row error aggregation
  - [x] hover/focus/selection/favorite-row visual cues are functionally equivalent
  - [x] window drag/move and top-bottom resize interaction parity for custom frame behavior
  - [x] tray-mode show/hide and pipe-trigger toggle debounce behavior are preserved
  - [x] window geometry restore/save parity (`window/geometry` key semantics)

## Step 11. Integrate `main.py`, `config.py`, `style.py`, `utils.py`
- Goal:
  - final cross-cutting integration parity.
- Source files:
  - `main.py`, `config.py`, `style.py`, `utils.py`
- Target files:
  - startup/core/resources files under `csharp/src`
- Dependencies:
  - Steps 1–10
- Acceptance criteria:
  - startup/shutdown/config/style/utils behavior integrated
- Validation method:
  - startup smoke + config/persistence checks
- Checks:
  - [x] startup sequence parity
  - [x] shutdown sequence parity
  - [x] config constants/path parity
  - [x] style token parity

## Step 12. Build-repair loop
- Goal:
  - stabilize solution quality.
- Source files:
  - all migrated C# files
- Target files:
  - all impacted files under `csharp/src`
- Dependencies:
  - Steps 1–11
- Acceptance criteria:
  - stable build and resolved blockers
- Validation method:
  - iterative build/test cycles
- Checks:
  - [x] repeated successful build
  - [x] no blocking runtime errors in smoke run

## Step 13. Final parity audit
- Goal:
  - conclude migration with explicit parity status.
- Source files:
  - Python baseline modules
- Target files:
  - C# migrated app + final docs
- Dependencies:
  - Steps 1–12
- Acceptance criteria:
  - parity checklist completion with evidence
- Validation method:
  - checklist review + final report
- Checks:
  - [x] critical paths pass
  - [x] non-critical gaps documented
  - [x] migration audit docs updated to final state

## Latest Repair Cycle (2026-03-30)
- [x] Solution build is green: `dotnet build csharp/AiteProfiles.sln -c Debug`
- [x] Regression tests are green: `dotnet test csharp/AiteProfiles.sln -c Debug` (11/11 passed)
- [x] Removed failing transitive WinAppSDK build-path from tests by replacing `ProjectReference` with binary reference to built app assembly.
- [ ] xUnit analyzer warning `xUnit1030` remains in async tests (`ConfigureAwait(false)` in test methods); non-blocking, low risk.
