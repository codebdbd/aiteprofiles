# LAUNCH_PORT_REPORT

## Scope
- Source ported: `browser/launch.py`
- Target files:
  - `csharp/src/Domain/Chrome/ChromeLauncher.cs`
  - `csharp/src/Domain/Chrome/ChromeLauncherValidationHooks.cs`

## 1) Preserved Operations
The C# launcher preserves all required operations from Python:
- Open profile
- Open in incognito
- Open profile picker
- Open Gmail compose
- Open Gmail
- Open Google Drive
- Open Gemini
- Open Google account settings
- Open folder

## 2) Command-Line Argument Semantics
Argument order and profile-targeting semantics are preserved exactly:
- Open profile:
  - `--profile-directory={folder}`, `--start-maximized`
- Incognito:
  - `--incognito`, `--profile-directory={folder}`, `--start-maximized`
- Profile picker:
  - `--profile-picker`, `--start-maximized`
- URL-in-profile actions:
  - `--profile-directory={folder}`, `--start-maximized`, `{url}`

## 3) Error Semantics Preserved
- When `chromeExe` is missing/null/empty:
  - throws `FileNotFoundException` with message equivalent to Python intent (`chrome.exe not found.`).
- For folder open:
  - invalid or missing directory raises `FileNotFoundException`.
  - shell launch failures are surfaced as `IOException` with contextual message.

## 4) Validation Hooks Added
- `ChromeLauncherValidationHooks.ValidateCommandLineArgumentSemantics()`
- Uses a capturing fake process runner to verify exact file name and argument sequence for each launch operation.

## 5) Notes
- This step ports launch behavior only.
- No business/domain feature migration outside launch actions was introduced.
