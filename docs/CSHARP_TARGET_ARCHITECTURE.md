# CSHARP_TARGET_ARCHITECTURE

## Architecture Goal
- Port the Python desktop application to C# with maximum behavior parity.
- Keep mandatory stack and template structure from `templates/cs`.
- Preserve separation of concerns: startup/runtime/core/domain/api/application/presentation.

## Target Stack
- C#
- .NET 8
- WinUI 3
- Windows App SDK
- XAML
- MVVM (CommunityToolkit.Mvvm)
- Dependency Injection (Microsoft.Extensions.DependencyInjection)

## Canonical Solution Layout (`csharp/src`)
- `App.xaml`, `App.xaml.cs`
- `MainWindow.xaml`, `MainWindow.xaml.cs`
- `Core/`
- `Domain/`
- `Runtime/`
- `Api/`
- `Application/`
- `ViewModels/`
- `Models/`
- `Views/`
- `Resources/`

## Layer Responsibilities

| Layer | Responsibility | Key mapped sources |
|---|---|---|
| `Startup` | app boot/shutdown sequencing, service startup order | `main.py` |
| `Core` | configuration, IO atomics, formatting, shared Win32 helpers | `config.py`, `utils.py`, `ui/formatting.py` |
| `Domain` | Chrome profile scanning, launching, profile entities/store | `browser/*`, `profiles/store.py` |
| `Runtime` | single-instance, pipe signaling, hotkey, tray, token cred | `runtime/*` |
| `API` | localhost HTTP transport and API operations | `api/*` |
| `Application` | orchestration services and workers (refresh/actions/icons) | `controllers/refresh.py`, `workers.py`, `ui/actions.py`, `ui/profile_icons.py` |
| `Presentation` | WinUI views, interaction state, selection/sort/filter, VMs | `ui/*`, `style.py` |

## Startup Model (Target)
1. `App` initializes DI via `Core/ServiceRegistry`.
2. `OnLaunched` calls startup orchestrator.
3. Startup orchestrator performs ordered steps:
- single-instance lock check
- secondary-instance show signal handling
- token load/migration
- HTTP server start
- runtime hooks (hotkey/tray)
- main window activation
4. Shutdown coordinator performs ordered stop:
- persist geometry/state
- stop HTTP server
- stop pipe listener
- unregister hotkey/tray handlers

## DI Model (Target)
- Single composition root: `Core/ServiceRegistry.cs`.
- Default lifetimes:
- Singleton for config/store/scanner/runtime/api host/window/main VMs.
- Transient for short-lived command helpers where needed.
- All runtime and API services are resolved through DI, no global mutable service locators beyond `App.Services` bootstrap handoff.

## MVVM Model (Target)
- `ViewModels/ViewModelBase.cs`: shared observable base.
- ViewModels contain state + commands only.
- Services contain side effects (filesystem/process/http/win32).
- Views bind to VMs and avoid domain logic.

## File Placement Rules (from mapping)
- Services: runtime/application/domain behavior services under `Runtime`, `Application`, `Domain` and `Api` folders; DI wiring in `Core/ServiceRegistry.cs`.
- Models: business/persistence/API payload models under `Models` and `Domain/*`.
- UI: XAML in `Views/Pages` and `Views/Components`; presentation logic in `ViewModels` and `Presentation/*`; resource tokens in `Resources/Styles/*`.

## Template Placeholder Reuse Plan
- Reuse and extend:
- `App.xaml(.cs)`
- `MainWindow.xaml(.cs)`
- `Core/ServiceRegistry.cs`
- `ViewModels/ViewModelBase.cs`
- `Views/Pages/MainPage.xaml`
- Replace demo placeholders with migration behavior:
- `Services/IMessageService.cs`, `Services/MessageService.cs`
- `ViewModels/MainViewModel.cs`
- demo welcome bindings/content

## Migration Extension Requirements
1. Add startup/shutdown orchestrators for Python parity.
2. Add domain scan/store/launch modules.
3. Add runtime Windows integrations (mutex/pipe/hotkey/tray/credential manager).
4. Add local HTTP API layer with contract parity.
5. Add presentation modules for search/filter/sort/favorites/context actions.
6. Add style resources equivalent to Python theme definitions.

## Build and Validation Strategy
1. Port in slices by layer (core -> domain -> api/runtime -> presentation).
2. Build after each major slice.
3. Block next slice until build is green.
4. Validate parity against `PARITY_CHECKLIST.md` at the end.
