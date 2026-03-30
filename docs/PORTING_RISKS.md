# PORTING_RISKS

## Risk Scale
- Impact: Low / Medium / High
- Likelihood: Low / Medium / High
- Priority: derived from combined impact + likelihood

## Current Review Snapshot (2026-03-29)
- Build: clean (`0` errors, `0` warnings).
- Automated tests: not available in `/csharp` (no test project in solution).
- Practical effect:
  - compile-time confidence is good,
  - behavior-parity confidence is still limited for runtime, API contract edges, and UI interaction details.

## Repair Update (2026-03-29, cycle 1)
- Reduced scanner drift in completed scope:
  - `includeStats` gating restored in `ChromeProfileScanner`.
  - disk-size TTL refresh behavior implemented.
- Removed one fake stub from completed scope:
  - `IconUtilities.ColorizeIcon(...)` now performs real work.
- New environment blocker discovered:
  - non-WinUI test project referencing WinUI app project fails in this host with missing Appx packaging task (`Microsoft.Build.Packaging.Pri.Tasks.dll`).

## Repair Update (2026-03-29, cycle 2)
- Scanner/password stats parity improved:
  - migrated SQLite login count behavior using temp-copy DB read path and tolerant failure mapping.
- Residual confidence risk remains:
  - no in-solution executable regression harness yet due host SDK packaging constraint for referenced WinUI projects.

## Repair Update (2026-03-29, cycle 3)
- Regression confidence improved:
  - executed all existing `*ValidationHooks` directly from built assembly with dependency preloading.
  - result: all checks passed (`TOTAL_FAIL=0`).
- Risk impact adjustment:
  - "No automated regression tests" remains high for CI portability, but local behavioral confidence is now materially higher for completed hook-covered scope.

## Highest-Priority Active Risks (Now)
1. No automated regression tests for migrated C# behavior.
   - Impact: High
   - Likelihood: High
   - Priority: Critical
   - Why now:
     - migration touched store, scan, launch, API, runtime, and UI, but no executable parity harness exists.
   - Immediate mitigation:
     - add `csharp/tests` with unit + contract tests and include in solution.
     - if host lacks Appx packaging tasks, use in-app smoke harness or provision required VS Build Tools components.
2. `style.py` parity not yet integrated as WinUI resources.
   - Impact: Medium
   - Likelihood: High
   - Priority: High
   - Why now:
     - `App.xaml` resources are currently empty; visual/interaction style drift is likely.
   - Immediate mitigation:
     - add resource dictionaries and map core style tokens used by main UI.
3. Runtime lifecycle parity still mostly unverified (single-instance/hotkey/tray/pipe shutdown sequence).
   - Impact: High
   - Likelihood: Medium
   - Priority: High
   - Immediate mitigation:
     - run structured Windows manual/integration scenarios and capture evidence in parity checklist.

## Top Risks

### 1) Runtime Single-Instance + Pipe Semantics Drift
- Impact: High
- Likelihood: High
- Priority: Critical
- Source areas: `main.py`, `runtime/single_instance.py`.
- Risk:
  - second-launch behavior (show/toggle existing UI) can diverge
  - shutdown race conditions in pipe stop/join flow
- Mitigation:
  - implement dedicated runtime service with explicit lifecycle states
  - add integration tests for first launch / second launch / shutdown
  - preserve show/stop command protocol exactly

### 2) Global Hotkey Behavior Mismatch
- Impact: High
- Likelihood: Medium
- Priority: High
- Source areas: `runtime/hotkey_service.py`.
- Risk:
  - registration failures or message-loop differences in WinUI app model
- Mitigation:
  - isolate Win32 hotkey API in one service
  - log registration error codes and keep non-fatal fallback path
  - verify Alt+4 behavior under focus/minimized/tray states

### 3) Tray Integration Parity Loss
- Impact: High
- Likelihood: Medium
- Priority: High
- Source areas: `runtime/tray_menu.py`, `ui/window.py`, `ui/window_state.py`.
- Risk:
  - tray menu actions and click activation may behave differently
  - close-to-tray behavior may regress
- Mitigation:
  - provide dedicated tray adapter with guarded callbacks
  - parity tests for open/hide/quit/about actions

### 4) Scanner Performance/Accuracy Regression
- Impact: High
- Likelihood: High
- Priority: Critical
- Source areas: `browser/scan.py`.
- Risk:
  - expensive disk/SQLite/bookmarks traversal may become slower
  - signature/cache invalidation semantics may drift
- Mitigation:
  - preserve cache key/schema and TTL semantics
  - cap parallelism similarly to Python behavior
  - benchmark against real Chrome profile datasets

### 5) Persistence Consistency Regression
- Impact: High
- Likelihood: Medium
- Priority: High
- Source areas: `profiles/store.py`, `utils.py`, `runtime/token_service.py`.
- Risk:
  - partial writes or stale cache/favorites
  - token storage/migration incompatibility
- Mitigation:
  - keep atomic write strategy
  - add tests for corrupted/legacy persistence files
  - verify Credential Manager encoding/persistence scope

### 6) UI Interaction Parity Gap
- Impact: High
- Likelihood: High
- Priority: Critical
- Source areas: `ui/*`, `controllers/*`, `workers.py`, `style.py`.
- Risk:
  - favorite-first sorting, context menus, keyboard shortcuts, hover/focus visuals differ
  - frameless drag/resize behavior diverges
- Mitigation:
  - first port interaction state machine, then visuals
  - add scenario-based manual parity scripts
  - verify single/multi-selection command behavior

### 7) Local API Contract Drift
- Impact: High
- Likelihood: Medium
- Priority: High
- Source areas: `api/api_service.py`, `api/api_transport.py`.
- Risk:
  - n8n/automation clients depend on exact route, payload, header, and status semantics
- Mitigation:
  - golden contract tests for all routes
  - preserve `X-Token`, CORS allowlist, 64 KB limit, status mapping

### 8) Concurrency And Shutdown Ordering Issues
- Impact: High
- Likelihood: Medium
- Priority: High
- Source areas: `controllers/refresh.py`, `workers.py`, `ui/window.py`, `main.py`.
- Risk:
  - inflight background work during app shutdown
  - deadlocks or lost updates in favorites persistence
- Mitigation:
  - explicit cancellation/shutdown tokens
  - deterministic stop sequence and timeout handling

## Medium Risks

### 9) Logging/Diagnostics Behavior Differences
- Impact: Medium
- Likelihood: Medium
- Priority: Medium
- Source areas: `main.py`, `utils.py`, `browser/scan.py`.
- Mitigation:
  - keep logging categories and fallback behavior
  - ensure critical exceptions remain user-visible

### 10) Chrome Launch Argument Handling Differences
- Impact: Medium
- Likelihood: Medium
- Priority: Medium
- Source areas: `browser/launch.py`.
- Mitigation:
  - argument-level tests for all launch actions
  - verify path quoting and special characters

### 11) Geometry/Positioning Subtleties
- Impact: Medium
- Likelihood: Medium
- Priority: Medium
- Source areas: `ui/window_state.py`, `ui/window_interaction_state.py`.
- Mitigation:
  - test multi-monitor and taskbar-edge scenarios

## Low Risks

### 12) Styling Minor Deviations
- Impact: Low
- Likelihood: High
- Priority: Low
- Source areas: `style.py`, `ui/widgets.py`.
- Mitigation:
  - port color/typography tokens centrally

## Risk Control Gates
1. Gate A: baseline app builds and starts.
2. Gate B: scanner/store persistence tests pass.
3. Gate C: API contract tests pass.
4. Gate D: runtime integration tests pass on Windows.
5. Gate E: manual UI parity checklist complete.

## Latest Risk Update (2026-03-30)
- Closed risk:
  - `Build/Test infrastructure instability` in solution-level validation.
  - Evidence: `dotnet build csharp/AiteProfiles.sln -c Debug` and `dotnet test csharp/AiteProfiles.sln -c Debug` pass in this environment.
- Residual low risk:
  - xUnit analyzer warning `xUnit1030` in async tests (does not affect runtime behavior parity).
