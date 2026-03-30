# RELEASE_NOTES

## Version
- Candidate: `AiteProfiles` C# migration build (2026-03-30)
- Target runtime: `.NET 8`, `WinUI 3`, `Windows App SDK`

## Build And Test Status
- Debug build: `dotnet build csharp\AiteProfiles.sln -c Debug` -> success
- Release build: `dotnet build csharp\AiteProfiles.sln -c Release` -> success
- Tests: `dotnet test csharp\AiteProfiles.sln -c Debug -v minimal` -> `11/11` passed

## Delivered Scope
- Ported and integrated:
- profiles store, browser contracts/scan/launch/service
- API service and local transport
- runtime single-instance/token/hotkey/tray
- refresh/workers orchestration
- WinUI UI migration (MainWindow/MainPage/ViewModels/components)
- startup/config/style/utils integration

## API Compatibility Summary
- Local bind: `127.0.0.1`
- Endpoints: `/health`, `/profiles`, `/open_profile`, `/compose_email`
- Auth: `X-Token`
- Body limit: `64 KB`
- Status mapping preserved (`ok/invalid/not_found/error` -> `200/400/404/500`)

## Windows Integration Summary
- Named mutex + named pipe single-instance and show-signal behavior
- Global hotkey `Alt+4`
- Native tray icon/menu integration
- Credential Manager token persistence with legacy-file migration

## Known Caveats
- Manual WinUI interaction parity (tray/hotkey/window UX) still requires final human validation in interactive desktop session.
- Test project uses binary reference to built app assembly (`src/bin/.../AiteProfiles.dll`) to avoid environment-specific WinAppSDK transitive build break.
- Packaging/release distribution (MSIX or installer pipeline) is not finalized in this cycle.

## Repository Hygiene Note
- Outside `/csharp`, working tree currently contains unrelated Python-tree changes (`D/??`) that were intentionally not modified in this cycle.
- Recommended before release branch cut: isolate or clean unrelated non-`/csharp` changes.
