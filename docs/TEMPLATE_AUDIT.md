# TEMPLATE_AUDIT

## Mandatory Template Scope Audited
- `templates/cs/docs/STACK.md.j2`
- `templates/cs/{{ project_name }}.sln.j2`
- `templates/cs/src/{{ project_name }}.csproj.j2`
- `templates/cs/src/App.xaml.j2`
- `templates/cs/src/App.xaml.cs.j2`
- `templates/cs/src/MainWindow.xaml.j2`
- `templates/cs/src/MainWindow.xaml.cs.j2`
- `templates/cs/src/Core/ServiceRegistry.cs.j2`
- `templates/cs/src/Models/AppInfo.cs.j2`
- `templates/cs/src/Services/*.j2`
- `templates/cs/src/ViewModels/*.j2`
- `templates/cs/src/Views/**/*.j2`
- `templates/cs/scripts/*.j2`

## Exact Stack (as defined by template)
- C#
- .NET 8 (`net8.0-windows10.0.19041.0`)
- WinUI 3 (`UseWinUI=true`)
- Windows App SDK (`Microsoft.WindowsAppSDK` package)
- XAML
- MVVM (`CommunityToolkit.Mvvm`)
- Dependency Injection (`Microsoft.Extensions.DependencyInjection`)
- Logging: `Microsoft.Extensions.Logging.Debug`

## App Startup Model
- App class initializes DI container in constructor:
  - `Services = Core.ServiceRegistry.BuildServices();`
- Launch flow in `App.OnLaunched`:
  - resolves `MainWindow` from DI
  - calls `window.Activate()`
- Startup is minimal and synchronous.
- No hosted background services or startup orchestrator included in template.

## DI Model
- Single composition root: `Core/ServiceRegistry.cs`.
- Registers:
  - logging provider (Debug)
  - one example service (`IMessageService -> MessageService`)
  - `MainViewModel`
  - `MainWindow`
- DI lifetime style in template: singleton-only baseline.
- No configuration object, no feature modules, no runtime service registrations yet.

## MVVM Structure
- `ViewModelBase` inherits `ObservableObject`.
- `MainViewModel` depends on service interface and exposes readonly properties.
- XAML page binds to `WelcomeText` from `MainViewModel`.
- Template demonstrates MVVM directionally but is only sample-depth.

## Expected Solution Layout
- Root:
  - `{{ project_name }}.sln`
  - `docs/`
  - `scripts/`
  - `src/`
- `src/`:
  - `App.xaml`, `App.xaml.cs`
  - `MainWindow.xaml`, `MainWindow.xaml.cs`
  - `Core/ServiceRegistry.cs`
  - `Models/AppInfo.cs`
  - `Services/*.cs`
  - `ViewModels/*.cs`
  - `Views/Components/*.xaml`
  - `Views/Pages/*.xaml`

## Where Services Should Go
- Existing target folder: `src/Services`.
- Migration rule for this codebase:
  - browser launch/scanning abstractions and API application logic should be introduced as service/domain services under `src/Services` and supporting domain folders while preserving template structure.
  - runtime integration adapters (single-instance/tray/hotkey/token) should be registered through `ServiceRegistry` and implemented in dedicated service classes.

## Where Models Should Go
- Existing target folder: `src/Models`.
- Migration rule for this codebase:
  - profile DTOs, persisted cache models, API contract payloads/results should be placed in `src/Models` (or domain model folders referenced by `src/Models`), preserving clear separation from Views/ViewModels.

## Where UI Should Go
- Existing target folders:
  - `src/MainWindow.xaml(.cs)` for host window
  - `src/Views/Pages` for page-level UI
  - `src/Views/Components` for reusable XAML components
  - `src/ViewModels` for presentation logic
- Migration rule for this codebase:
  - table/list profile UI and command bindings belong to `Views + ViewModels`.
  - no WPF switch; keep WinUI 3 XAML only.

## What Must Be Extended For This Migration
1. Startup orchestration extension:
- add startup/shutdown coordinator for parity with Python `main.py` boot flow.

2. DI extension:
- register configuration, persistence services, scanner/launcher services, runtime integration services, API host services.

3. Domain extension:
- add profile scanning, cache/favorites persistence, profile actions, and API-facing models.

4. Runtime extension:
- implement Windows-specific services for mutex/pipe, hotkey, tray, Credential Manager token storage.

5. API extension:
- add local HTTP transport and API operation layer matching source routes and status semantics.

6. UI extension:
- replace demo `WelcomeText` page with profile-focused UI behaviors (search/filter/sort/favorites/actions), preserving behavior parity.

7. Scripts/tooling extension:
- keep template scripts as base; add migration-specific validation/build commands if needed without changing target stack.

## Template Readiness Verdict
- Template is correct and mandatory as baseline target structure.
- It is intentionally minimal; substantial feature modules must be added to reach parity with the audited Python project.
- This is a scaffold, not a near-parity implementation.
