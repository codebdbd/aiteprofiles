# CONTRACTS_PORT_REPORT

## Scope
- Ported source: `browser/contracts.py`
- Target files:
  - `csharp/src/Domain/Chrome/Contracts/IProfileScanner.cs`
  - `csharp/src/Domain/Chrome/Contracts/IApiBrowserActions.cs`
  - `csharp/src/Domain/Chrome/Contracts/IBrowserLaunchActions.cs`
- Validation helper added:
  - `csharp/src/Domain/Chrome/Contracts/ContractsValidationHooks.cs`

## Python Contract Behavior

### `ProfileScanner`
- Method: `scan_profiles(cache: dict[str, dict] | None = None, *, include_stats: bool = True) -> list[ProfileRow]`
- Semantics:
  - cache is optional (`None` allowed)
  - include_stats defaults to `True`
  - returns list of profile scan rows

### `ApiBrowserActions`
- Methods:
  - `open_profile_in_chrome(folder: str) -> None`
  - `open_profile_in_incognito(folder: str) -> None`
  - `open_gmail_compose(folder: str) -> None`

### `BrowserLaunchActions`
- Inherits `ApiBrowserActions`
- Additional methods:
  - `open_profile_picker() -> None`
  - `open_gmail(folder: str) -> None`
  - `open_google_drive(folder: str) -> None`
  - `open_gemini(folder: str) -> None`
  - `open_google_account_settings(folder: str) -> None`
  - `open_folder(path: str) -> None`

## C# Port Decisions
- `IProfileScanner.ScanProfiles` preserves optional cache and default includeStats:
  - `IReadOnlyDictionary<string, CacheProfileEntry>? cache = null`
  - `bool includeStats = true`
- Integration-facing operation names preserved semantically with C# naming conventions:
  - `OpenProfileInChrome`, `OpenProfileInIncognito`, `OpenGmailCompose`
  - `OpenProfilePicker`, `OpenGmail`, `OpenGoogleDrive`, `OpenGemini`, `OpenGoogleAccountSettings`, `OpenFolder`
- Inheritance preserved:
  - `IBrowserLaunchActions : IApiBrowserActions`

## Nullability / Defaults / Semantics
- Nullability:
  - optional `cache` is nullable in C# interface
  - required strings are non-nullable parameters
- Defaults:
  - `includeStats = true` preserved
  - `cache = null` preserved
- Field semantics:
  - scanner cache input remains key-value cache input (typed dictionary)
  - scanner output remains profile row collection

## Validation Hook
- `ContractsValidationHooks.ValidateContractsShape()` validates:
  - default values on `IProfileScanner.ScanProfiles`
  - exact method set of `IApiBrowserActions`
  - exact declared method set and inheritance for `IBrowserLaunchActions`

## Build Status
- Contracts port compiles successfully in solution build.
