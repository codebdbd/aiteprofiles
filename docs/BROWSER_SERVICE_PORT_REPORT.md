# BROWSER_SERVICE_PORT_REPORT

## Scope
- Source ported: `browser/service.py`
- Target files:
  - `csharp/src/Domain/Chrome/ChromeService.cs`
  - `csharp/src/Domain/Chrome/ChromeServiceValidationHooks.cs`

## Python Public Behavior (baseline)
- `chrome_exe` resolved at construction via Chrome executable discovery.
- `scan_profiles(cache=None, include_stats=True)` delegates to scanner implementation.
- Launch methods delegate to launch module and use resolved `chrome_exe`:
  - open profile
  - open incognito
  - open profile picker
  - open Gmail compose/Gmail/Drive/Gemini/account settings
  - open folder

## C# Port Behavior
- `ChromeService` preserves service-only responsibilities (no UI logic).
- Constructor behavior preserved:
  - resolves and stores `ChromeExe` once at initialization (or uses explicit override for tests).
- Delegation preserved:
  - scanner calls route through `IProfileScanner`
  - launch calls route through `ChromeLauncher` using stored `ChromeExe`
- Scan defaults preserved:
  - optional cache (`null`)
  - `includeStats = true`

## Integration Surface
- Implements `IBrowserLaunchActions` to keep integration-facing action contract.
- Exposes `ScanProfiles(...)` and `ChromeExe` for upper layers.

## Validation Hook
- `ChromeServiceValidationHooks.ValidateDelegationBehavior()` checks:
  - `ScanProfiles` delegation and includeStats propagation
  - command argument sequences for key delegated launch operations

## Constraints
- No UI logic introduced in this layer.
- Port is limited to service orchestration behavior.
