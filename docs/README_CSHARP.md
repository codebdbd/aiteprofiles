# README_CSHARP

## Purpose
C# migration target for the original Python desktop app with maximum behavior parity.

## Target Stack
- C#
- .NET 8
- WinUI 3
- Windows App SDK
- XAML
- MVVM
- Dependency Injection

## Solution Structure
- `csharp/AiteProfiles.sln` - solution root.
- `csharp/src` - WinUI 3 desktop app (`AiteProfiles.csproj`).
- `csharp/src/Core` - configuration, DI registry, shared infrastructure.
- `csharp/src/Domain` - browser/profile domain logic.
- `csharp/src/Application` - refresh/worker orchestration.
- `csharp/src/Api` - local HTTP API (`/health`, `/profiles`, `/open_profile`, `/compose_email`).
- `csharp/src/Runtime` - single-instance, token, hotkey, tray integrations.
- `csharp/src/ViewModels` - MVVM view-model layer.
- `csharp/src/Views` - pages/components (WinUI XAML).
- `csharp/src/Resources` - styles/resources.
- `csharp/tests/AiteProfiles.Tests` - regression/parity tests.
- `csharp/docs`, `csharp/scripts` - supporting docs and helper scripts.

## Build Requirements
- Windows 10/11.
- .NET SDK 8.x.
- Visual Studio 2022 (recommended) with WinUI/.NET desktop tooling.
- Windows App SDK compatible local environment.

## Build Instructions
Run from repository root:

```powershell
dotnet build csharp\AiteProfiles.sln -c Debug
```

Run tests:

```powershell
dotnet test csharp\AiteProfiles.sln -c Debug -v minimal
```

## Run Instructions
Start app:

```powershell
dotnet run --project csharp\src\AiteProfiles.csproj
```

## Config Notes
- Central config is in `csharp/src/Core/Configuration/AppConfig.cs`.
- Default app-data root: `%APPDATA%\AiteChrome\Aite Chrome`.
- Default local API port: `28282`.
- Single-instance mutex: `Global\AiteChrome_SingleInstance`.
- Show-signal pipe: `\\.\pipe\AiteChrome`.
- Token credential target: `AiteChrome.AiteChrome.ApiToken`.
- Resource lookup supports both packaged/runtime and dev paths (`ResolveResourcePath`).

## API Notes
- Bind address: `127.0.0.1` only.
- Endpoints:
- `GET /health`
- `GET /profiles` (requires `X-Token`)
- `POST /open_profile` (requires `X-Token`)
- `POST /compose_email` (requires `X-Token`)
- Auth header: `X-Token`.
- JSON body size limit: `64 KB`.
- Status mapping:
- `ok -> 200`
- `invalid -> 400`
- `not_found -> 404`
- `error -> 500`
- Unauthorized token returns `401`.

## Windows Integration Notes
- Single-instance enforcement via named mutex + named pipe show-signal.
- Global hotkey `Alt+4` via Win32 `RegisterHotKey`.
- Tray integration via native Win32 notification icon/menu APIs.
- Token persistence via Windows Credential Manager with legacy-file migration fallback.
- Startup/shutdown flow includes ordered init/teardown for API, runtime services, and window state.

## Known Differences From Python
- Architecture is adapted to WinUI 3 + MVVM + DI (layering differs from Python module layout).
- UI implementation is XAML/WinUI instead of Python UI toolkit, while preserving control meaning and interactions.
- Validation strategy includes C# parity hooks and regression tests in addition to manual checklist scenarios.

## Remaining Limitations
- Full parity for tray/hotkey/window interactions still requires manual validation in an interactive Windows desktop session.
- Test project currently references built app assembly output (`src/bin/.../AiteProfiles.dll`) for stable solution-level CI/build behavior in this environment.
- Packaging/distribution pipeline (MSIX/release installer) is outside this README scope and needs separate release hardening.
