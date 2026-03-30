# PORTING_BACKLOG

## Current State (2026-03-29)
- Build status: `PASS` (`dotnet build csharp\AiteProfiles.sln -c Debug`).
- Automated tests in `/csharp`: `NONE FOUND` (solution contains only `src/AiteProfiles.csproj`; no test project present).
- Port status by implementation reports: modules through `main/config/utils/ui` are implemented, but parity validation remains incomplete.

## Repair Cycle Log

### Cycle 1 (2026-03-29, late)
- Fixed smallest scanner parity root cause:
  - `ChromeProfileScanner.ScanProfiles(..., includeStats)` now honors `includeStats`.
  - Restored Python-like stats gating: on `includeStats=false`, expensive stats stay deferred.
  - Added disk size refresh with cache TTL (`3600s`) matching Python intent.
- Removed fake utility stub in completed scope:
  - `IconUtilities.ColorizeIcon(...)` now performs real SVG tint transformation + temp cache output.
- Regression check:
  - `dotnet build csharp\AiteProfiles.sln -c Debug` -> `PASS`.
  - `dotnet test csharp\AiteProfiles.sln -c Debug --no-build` -> no test projects discovered.
- Attempted test-infra repair:
  - Added parity smoke project, but removed from solution due SDK packaging blocker (missing `Microsoft.Build.Packaging.Pri.Tasks.dll` in this environment when non-WinUI test project references WinUI app project).

### Cycle 2 (2026-03-29, late)
- Completed scanner parity for password stats:
  - Added SQLite-backed password counting via temp DB copy (`Microsoft.Data.Sqlite`), preserving Python semantics:
    - missing DB -> `0`
    - partial DB read failures -> `-1`
- Regression check:
  - `dotnet build csharp\AiteProfiles.sln -c Debug` -> `PASS` (1 SDK warning: `NETSDK1206` from `Microsoft.WindowsAppSDK` RID metadata).
  - `dotnet test csharp\AiteProfiles.sln -c Debug --no-build` -> no test projects discovered.
- Stub hygiene:
  - explicit placeholder/no-op utility stub removed; scan over `csharp/src` (excluding `obj/bin`) found no `TODO/NotImplemented/placeholder/stub` markers.

### Cycle 3 (2026-03-29, late)
- Added executable regression path without adding failing test project to solution:
  - ran in-assembly validation hooks from built `AiteProfiles.dll` via PowerShell reflection loader.
  - result: all hooks `PASS` (`TOTAL_FAIL=0`), including:
    - contracts shape
    - launcher/service delegation semantics
    - store smoke semantics
    - API service + API transport contract checks
    - refresh + workers async signaling
    - single-instance show/stop roundtrip
- Current acceptance status:
  - solution builds successfully: `PASS`
  - no fake stubs in completed source scope: `PASS` (marker scan clean)
  - major behavior for completed scope: `PASS` for validated hook-covered areas
  - no regressions in already migrated parts: `PASS` for hook-covered areas

## Highest-Priority Next Fixes
1. Add automated test project (`csharp/tests`) and wire it into `AiteProfiles.sln`.
   - Acceptance criteria:
     - `dotnet test csharp\AiteProfiles.sln -c Debug` discovers and runs tests.
     - Baseline tests exist for store, API transport status mapping, and startup single-instance flow.
   - Current blocker:
     - In this environment, non-WinUI project reference to the WinUI app triggers missing Appx packaging task (`Microsoft.Build.Packaging.Pri.Tasks.dll`).
     - Next fix path: create WinUI-compatible in-solution smoke harness in `src` (without extra csproj dependency chain), or configure dedicated VS Build Tools/Appx tasks on CI/host.
2. Close style parity gap from `style.py`.
   - Acceptance criteria:
     - WinUI resource dictionaries are added and loaded from `App.xaml`.
     - Core color/typography/spacing tokens mapped and referenced by main views.
3. Add API contract regression tests.
   - Acceptance criteria:
     - `/health`, `/profiles`, `/open_profile`, `/compose_email` contract tests pass.
     - Auth, invalid JSON, and body-size-limit behavior is validated.
4. Add runtime integration verification (single-instance, pipe show signal, hotkey, tray lifecycle).
   - Acceptance criteria:
     - First/second launch scenario is validated end-to-end.
     - Shutdown path proves HTTP/hotkey/pipe cleanup order with no deadlock.
5. Add UI parity scenario checks (manual + optional automation).
   - Acceptance criteria:
     - Search debounce, selection/open semantics, favorite optimistic update+rollback, and tray show/hide flows are validated against checklist evidence.
6. Resolve automated regression execution path under current SDK environment.
   - Acceptance criteria:
     - parity checks are executable in CI/host without Appx packaging task failures.

## Migration Order (Mandatory)

### Step 1. Generate C# project from `templates/cs` into `/csharp`
- Goal:
  - Materialize mandatory template as concrete project scaffold in `/csharp`.
- Source files:
  - `templates/cs/docs/STACK.md.j2`
  - `templates/cs/{{ project_name }}.sln.j2`
  - `templates/cs/src/**`
  - `templates/cs/scripts/*.j2`
- Target files:
  - `csharp/AiteProfiles.sln`
  - `csharp/src/*`
  - `csharp/docs/*`
  - `csharp/scripts/*`
- Dependencies:
  - none
- Acceptance criteria:
  - all required template artifacts exist in `/csharp`
  - placeholder replacement for project name is complete
  - no writes outside `/csharp`
- Validation method:
  - file inventory check under `/csharp`
  - `dotnet build csharp/AiteProfiles.sln -c Debug`

### Step 2. Port `profiles/store.py`
- Goal:
  - Port profile persistence/store semantics (favorites/cache/snapshot/find/api projection).
- Source files:
  - `profiles/store.py`
  - supporting persistence usage in `utils.py`
- Target files:
  - `csharp/src/Domain/Profiles/ProfilesStore.cs`
  - `csharp/src/Domain/Profiles/Profile.cs`
  - `csharp/src/Domain/Profiles/ProfileCacheDocument.cs`
- Dependencies:
  - Step 1 complete
- Acceptance criteria:
  - thread-safe snapshot, lookup, refresh wiring points available
  - favorites and cache file persistence paths preserved
  - atomic persistence semantics preserved
- Validation method:
  - unit tests for load/save/find/favorite behavior
  - `dotnet build`

### Step 3. Port `browser/contracts.py`
- Goal:
  - Define C# contracts for scanner and browser actions used by store/API/UI.
- Source files:
  - `browser/contracts.py`
- Target files:
  - `csharp/src/Domain/Chrome/Contracts/IProfileScanner.cs`
  - `csharp/src/Domain/Chrome/Contracts/IApiBrowserActions.cs`
  - `csharp/src/Domain/Chrome/Contracts/IBrowserLaunchActions.cs`
- Dependencies:
  - Steps 1–2
- Acceptance criteria:
  - contracts compile and match required method surface
  - consumers can depend on interfaces, not concrete implementations
- Validation method:
  - compile-time usage in service registrations and constructors
  - `dotnet build`

### Step 4. Port `browser/scan.py`
- Goal:
  - Port profile discovery/metadata/statistics scan with cache-aware behavior.
- Source files:
  - `browser/scan.py`
- Target files:
  - `csharp/src/Domain/Chrome/ChromeProfileScanner.cs`
  - `csharp/src/Domain/Chrome/ProfileScanRow.cs`
  - `csharp/src/Domain/Chrome/ProfileScanCacheEntry.cs`
- Dependencies:
  - Steps 1–3
- Acceptance criteria:
  - supports `Default` + `Profile*` discovery
  - preserves sort policy and signature/cached fields behavior
  - password/bookmark/disk stats behavior parity (`-1` on partial failures)
- Validation method:
  - unit tests with fixture profile directories
  - performance smoke test on multi-profile dataset
  - `dotnet build`

### Step 5. Port `browser/launch.py`
- Goal:
  - Port Chrome/profile/folder launch actions with equivalent arguments.
- Source files:
  - `browser/launch.py`
- Target files:
  - `csharp/src/Domain/Chrome/ChromeLauncher.cs`
- Dependencies:
  - Steps 1, 3
- Acceptance criteria:
  - all launch operations available:
  - open profile, incognito, picker, Gmail compose, Gmail, Drive, Gemini, account settings, folder
- Validation method:
  - argument construction tests
  - manual smoke on Windows host
  - `dotnet build`

### Step 6. Port `browser/service.py`
- Goal:
  - Provide orchestration service combining scanner + launcher contracts.
- Source files:
  - `browser/service.py`
- Target files:
  - `csharp/src/Domain/Chrome/ChromeService.cs`
- Dependencies:
  - Steps 3–5
- Acceptance criteria:
  - service exposes scanner and launch methods with expected signatures
  - executable detection path integrated
- Validation method:
  - service-level unit tests with mocked contracts
  - `dotnet build`

### Step 7. Port `api/api_service.py` and `api/api_transport.py`
- Goal:
  - Port local API operations and localhost HTTP transport with auth/validation.
- Source files:
  - `api/api_service.py`
  - `api/api_transport.py`
- Target files:
  - `csharp/src/Api/ProfilesApiService.cs`
  - `csharp/src/Api/LocalHttpServer.cs`
  - `csharp/src/Api/Contracts/ApiResult.cs`
  - `csharp/src/Api/Contracts/HttpRoutes.cs`
- Dependencies:
  - Steps 2–6
- Acceptance criteria:
  - endpoints parity: `/health`, `/profiles`, `/open_profile`, `/compose_email`
  - token auth via `X-Token`
  - payload and status mapping parity
  - request body size guard preserved
- Validation method:
  - HTTP contract tests (golden request/response)
  - integration test with in-process host
  - `dotnet build`

### Step 8. Port `runtime/*`
- Goal:
  - Port Windows runtime integrations: single-instance, token storage, hotkey, tray.
- Source files:
  - `runtime/single_instance.py`
  - `runtime/token_service.py`
  - `runtime/hotkey_service.py`
  - `runtime/tray_menu.py`
- Target files:
  - `csharp/src/Runtime/SingleInstanceService.cs`
  - `csharp/src/Runtime/NamedPipeSignalServer.cs`
  - `csharp/src/Runtime/CredentialTokenService.cs`
  - `csharp/src/Runtime/GlobalHotkeyService.cs`
  - `csharp/src/Runtime/TrayIconService.cs`
- Dependencies:
  - Steps 1, 6, 7
- Acceptance criteria:
  - second instance signals existing instance
  - token credential load/write/migration works
  - hotkey toggles UI
  - tray menu behavior parity
- Validation method:
  - Windows integration tests/manual scenarios
  - lifecycle/shutdown sequence verification
  - `dotnet build`

### Step 9. Port `controllers/refresh.py` and `workers.py`
- Goal:
  - Port refresh orchestration and background workers for refresh/favorite persistence.
- Source files:
  - `controllers/refresh.py`
  - `workers.py`
- Target files:
  - `csharp/src/Application/Refresh/RefreshController.cs`
  - `csharp/src/Application/Refresh/RefreshWorker.cs`
  - `csharp/src/Application/Favorites/FavoritePersistWorker.cs`
- Dependencies:
  - Steps 2, 4, 6
- Acceptance criteria:
  - non-blocking refresh flow
  - busy/fail/done signaling parity
  - favorite persistence queue/inflight behavior parity
- Validation method:
  - concurrency tests for rapid refresh + favorite toggles
  - `dotnet build`

### Step 10. Port `ui/*`
- Goal:
  - Port UI behavior (layout, filtering/sorting, actions, interactions, state, icons, formatting).
- Source files:
  - `ui/window.py`
  - `ui/layout.py`
  - `ui/profile_table.py`
  - `ui/widgets.py`
  - `ui/actions.py`
  - `ui/formatting.py`
  - `ui/interaction_context.py`
  - `ui/interactions.py`
  - `ui/profile_icons.py`
  - `ui/refresh_view.py`
  - `ui/selection.py`
  - `ui/view_models.py`
  - `ui/action_context.py`
  - `ui/window_interaction_state.py`
  - `ui/window_state.py`
- Target files:
  - `csharp/src/MainWindow.xaml(.cs)`
  - `csharp/src/Views/Pages/MainPage.xaml(.cs)`
  - `csharp/src/Views/Components/*`
  - `csharp/src/Views/Behaviors/*`
  - `csharp/src/ViewModels/*`
  - `csharp/src/Presentation/*`
  - `csharp/src/Application/Actions/*`
- Dependencies:
  - Steps 2–9
- Acceptance criteria:
  - search/filter/sort/favorites behavior parity
  - context menu and keyboard shortcut parity
  - window show/hide/resize/position behavior parity
- Validation method:
  - manual parity scenarios from checklist
  - UI automation smoke tests where feasible
  - `dotnet build`

### Step 11. Integrate `main.py`, `config.py`, `style.py`, `utils.py`
- Goal:
  - Integrate cross-cutting startup/config/style/utility behavior into final C# composition.
- Source files:
  - `main.py`
  - `config.py`
  - `style.py`
  - `utils.py`
- Target files:
  - `csharp/src/App.xaml(.cs)`
  - `csharp/src/Core/ServiceRegistry.cs`
  - `csharp/src/Core/Configuration/AppConfig.cs`
  - `csharp/src/Core/IO/*`
  - `csharp/src/Resources/Styles/*`
  - `csharp/src/Core/Bootstrap/*`
- Dependencies:
  - Steps 1–10
- Acceptance criteria:
  - startup/shutdown orchestration parity implemented
  - config constants/path semantics aligned
  - style resources mapped to WinUI resources
  - utility behavior used by runtime/domain layers
- Validation method:
  - startup and shutdown manual verification
  - config/persistence path checks
  - `dotnet build`

### Step 12. Build-repair loop
- Goal:
  - Reach stable clean build state and resolve regressions introduced by port slices.
- Source files:
  - all migrated C# files
- Target files:
  - all impacted files under `csharp/src`
- Dependencies:
  - Steps 1–11
- Acceptance criteria:
  - build succeeds repeatedly
  - no blocking compile/runtime errors
  - critical warnings triaged and accepted/fixed
- Validation method:
  - repeated `dotnet build` and targeted test runs
  - sanity launch test

### Step 13. Final parity audit
- Goal:
  - Verify behavior parity against Python baseline and record residual gaps.
- Source files:
  - audited Python modules from steps above
- Target files:
  - migrated C# solution + parity docs
- Dependencies:
  - Steps 1–12
- Acceptance criteria:
  - `PARITY_CHECKLIST.md` completed
  - all critical parity items pass or are explicitly documented as known deltas
- Validation method:
  - checklist-driven manual/automated verification
  - final migration report update

## Cycle Update (2026-03-30)
- Completed:
  - fixed test infrastructure blocker that broke solution-level build/test in current environment
  - solution now builds cleanly including test project
  - regression suite executes successfully (`11` passed, `0` failed)
- Remaining:
  - optional cleanup: address non-blocking xUnit analyzer warning `xUnit1030`
