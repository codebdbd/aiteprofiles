# PYTHON_TO_CS_TEMPLATE_MAP

## Mapping Rules
1. Target root is strictly `csharp/src` (derived from `templates/cs/src`).
2. `Template Placeholder = Yes` means templates/cs already provides matching file or folder seed.
3. `New File = Yes` means migration must add a new C# file beyond template seed.
4. Layer values used: `Startup`, `Core`, `Domain`, `Runtime`, `API`, `Application`, `Presentation`.

## File-Level Mapping

| Python source | Target C# file/folder | Target layer | Template placeholder | New file |
|---|---|---|---|---|
| `main.py` | `App.xaml.cs`, `Core/Bootstrap/StartupOrchestrator.cs`, `Core/Bootstrap/ShutdownCoordinator.cs` | Startup | Partial (`App.xaml.cs` exists) | Yes |
| `config.py` | `Core/Configuration/AppConfig.cs` | Core | No | Yes |
| `style.py` | `Resources/Styles/Colors.xaml`, `Resources/Styles/Typography.xaml`, `Resources/Styles/Theme.xaml` | Presentation | No | Yes |
| `utils.py` | `Core/IO/AtomicFileWriter.cs`, `Core/Win32/WindowActivationService.cs`, `Core/Imaging/IconTools.cs`, `Core/Resources/ResourcePathResolver.cs` | Core | No | Yes |
| `profiles/store.py` | `Domain/Profiles/ProfilesStore.cs`, `Domain/Profiles/Profile.cs`, `Domain/Profiles/ProfileCacheDocument.cs`, `Domain/Profiles/ProfilesStoreValidationHooks.cs` | Domain | No | Yes |
| `browser/contracts.py` | `Domain/Chrome/Contracts/IProfileScanner.cs`, `Domain/Chrome/Contracts/IApiBrowserActions.cs`, `Domain/Chrome/Contracts/IBrowserLaunchActions.cs` | Domain | No | Yes |
| `browser/scan.py` | `Domain/Chrome/ChromeProfileScanner.cs`, `Domain/Chrome/ProfileScanRow.cs`, `Domain/Chrome/ProfileScanCacheEntry.cs` | Domain | No | Yes |
| `browser/launch.py` | `Domain/Chrome/ChromeLauncher.cs` | Domain | No | Yes |
| `browser/service.py` | `Domain/Chrome/ChromeService.cs` | Domain | No | Yes |
| `api/api_service.py` | `Api/ProfilesApiService.cs`, `Api/Contracts/ApiResult.cs` | API | No | Yes |
| `api/api_transport.py` | `Api/LocalHttpServer.cs`, `Api/Contracts/HttpRoutes.cs` | API | No | Yes |
| `runtime/single_instance.py` | `Runtime/SingleInstanceService.cs`, `Runtime/NamedPipeSignalServer.cs` | Runtime | No | Yes |
| `runtime/token_service.py` | `Runtime/CredentialTokenService.cs` | Runtime | No | Yes |
| `runtime/hotkey_service.py` | `Runtime/GlobalHotkeyService.cs` | Runtime | No | Yes |
| `runtime/tray_menu.py` | `Runtime/TrayIconService.cs` | Runtime | No | Yes |
| `controllers/refresh.py` | `Application/Refresh/RefreshController.cs` | Application | No | Yes |
| `workers.py` | `Application/Refresh/RefreshWorker.cs`, `Application/Favorites/FavoritePersistWorker.cs` | Application | No | Yes |

## UI Mapping (`ui/*`)

| Python source | Target C# file/folder | Target layer | Template placeholder | New file |
|---|---|---|---|---|
| `ui/window.py` | `MainWindow.xaml`, `MainWindow.xaml.cs`, `Views/Pages/MainPage.xaml`, `Views/Pages/MainPage.xaml.cs` | Presentation | Partial (`MainWindow.*`, `MainPage.*` exist) | Yes |
| `ui/layout.py` | `Views/Pages/MainPage.xaml`, `Views/Components/TopControlsBar.xaml`, `Views/Components/TopControlsBar.xaml.cs` | Presentation | Partial (`MainPage.xaml` exists, `Views/Components` exists) | Yes |
| `ui/profile_table.py` | `ViewModels/ProfilesTableViewModel.cs`, `ViewModels/ProfileItemViewModel.cs`, `Presentation/Sorting/ProfileSortComparer.cs` | Presentation | Partial (`ViewModels` exists) | Yes |
| `ui/widgets.py` | `Views/Components/ProfilesListView.xaml`, `Views/Components/ProfilesListView.xaml.cs`, `Views/Components/ProfileRowControl.xaml`, `Views/Components/ProfileRowControl.xaml.cs`, `Views/Components/ProfileStatsStrip.xaml`, `Views/Components/ProfileStatsStrip.xaml.cs` | Presentation | Partial (`Views/Components` exists) | Yes |
| `ui/actions.py` | `Application/Actions/ProfileActionService.cs`, `Application/Actions/ProfileContextMenuBuilder.cs` | Application | No | Yes |
| `ui/formatting.py` | `Presentation/Formatting/ProfileDisplayFormatter.cs` | Presentation | No | Yes |
| `ui/interaction_context.py` | `Presentation/Contracts/IProfilesInteractionContext.cs` | Presentation | No | Yes |
| `ui/interactions.py` | `Presentation/Interactions/MainPageInteractionController.cs` | Presentation | No | Yes |
| `ui/profile_icons.py` | `Presentation/Icons/ProfileIconProvider.cs` | Presentation | No | Yes |
| `ui/refresh_view.py` | `Presentation/Refresh/RefreshUiStateCoordinator.cs`, `ViewModels/MainPageViewModel.cs` | Presentation | Partial (`ViewModels` exists) | Yes |
| `ui/selection.py` | `Presentation/Selection/ProfileSelectionService.cs` | Presentation | No | Yes |
| `ui/view_models.py` | `ViewModels/ProfileItemViewModel.cs` | Presentation | Partial (`ViewModels` exists) | Yes |
| `ui/action_context.py` | `Application/Actions/IProfileActionContext.cs` | Application | No | Yes |
| `ui/window_interaction_state.py` | `Presentation/Windowing/WindowDragResizeController.cs` | Presentation | No | Yes |
| `ui/window_state.py` | `Presentation/Windowing/WindowPlacementService.cs` | Presentation | No | Yes |
| `ui/__init__.py` | no direct file (namespace consolidation in `Presentation` layer) | Presentation | N/A | No |

## UI Placement Plan (WinUI 3)

### What belongs in `MainWindow`
- Keep as thin shell host for `MainPage` only.
- Window lifecycle wiring only: first activation, close/hide-to-tray policy, app-level show/hide entrypoints used by tray/hotkey/single-instance runtime services.
- Window placement restore/save orchestration through `WindowPlacementService` (`window/geometry` parity target).
- Non-visual window interaction policy (top-level drag/resize hooks), but not list/filter/action business logic.

### What belongs in `MainPage`
- Main screen composition: top controls (search, refresh, hide), profiles list/table area, row selection UX.
- Bindings to `MainPageViewModel` for:
  - search query
  - visible profile items
  - sort column/order
  - refresh busy state
  - selected profile context
- UI event forwarding to interaction/controller layer for keyboard, pointer, and header sort interactions.

### What belongs in `ViewModels`
- `MainPageViewModel`: refresh command, search debounce state, busy state, selected rows context, last-launch candidate state.
- `ProfilesTableViewModel`: filtered/sorted item projection; favorite-first sort semantics.
- `ProfileItemViewModel`: display-ready row fields (`folder`, `name`, `email`, `last_ts`, `path`, stats, favorite).
- Command-facing methods only call application services (`ProfileActionService`, `RefreshController`, store access services); no direct WinUI controls.

### What belongs in reusable components
- `TopControlsBar`: reusable search + refresh + hide controls.
- `ProfilesListView`: selection + row activation surface (single open vs multi-open on Enter).
- `ProfileRowControl`: icon/name/time/email rendering.
- `ProfileStatsStrip`: password/bookmark/storage badges.
- Optional reusable context-menu builder abstraction for single/multi/global row menus.

### Additional XAML pages/components required
- No additional top-level page is required for parity baseline beyond `MainPage`.
- Required new reusable components under `Views/Components`:
  - `TopControlsBar`
  - `ProfilesListView`
  - `ProfileRowControl`
  - `ProfileStatsStrip`
- Optional split page if complexity grows:
  - `Views/Pages/ProfilesPage.xaml` as renamed/replacement for template `MainPage` while keeping `MainWindow` host contract unchanged.

### Python interactions that must be preserved
- Initial async refresh on first paint (`_initial_refresh`) and busy signaling.
- Search debounce (~120 ms) before applying filter.
- Filter uses precomputed `search_key` semantics from store.
- Header-driven sort toggle with remembered column/order; icon column excluded from sort.
- Favorite-first ordering for both ascending and descending sort directions.
- Enter key: open current profile; if multiple selected, open selected profiles.
- Context menu variants:
  - single selection
  - multi selection
  - global (no row)
- Favorite toggle semantics:
  - optimistic UI update
  - rollback on immediate store failure
  - background favorite persistence queue with coalescing (`inflight/pending`)
- Shortcut parity: `F5`, `Ctrl+F`, `Ctrl+C`, `Ctrl+O`, `Esc`.
- Refresh UX parity:
  - disable refresh/exit while busy
  - wait cursor while busy
  - critical error dialog on failure
- Hover/focus/selection row visual behavior and favorite indicator stripe.
- Window behaviors:
  - hide to tray policy
  - show/hide toggle from single-instance signal
  - drag/move custom frame
  - top/bottom edge vertical resize
  - taskbar-aware positioning helpers.

## Template Reuse vs Extension Summary

| Template artifact | Reuse mode in migration |
|---|---|
| `src/App.xaml(.cs)` | Reuse and extend startup orchestration |
| `src/MainWindow.xaml(.cs)` | Reuse shell and replace content/bindings |
| `src/Core/ServiceRegistry.cs` | Reuse as DI root and expand registrations |
| `src/ViewModels/ViewModelBase.cs` | Reuse as base VM |
| `src/ViewModels/MainViewModel.cs` | Extend or replace with profile-centric VM set |
| `src/Models/AppInfo.cs` | Reuse and extend metadata model set |
| `src/Services/*` | Replace demo service with real application services |
| `src/Views/Pages/MainPage.xaml` | Rework to migrated UI |
| `src/Views/Components/*` | Reuse folder and add migration components |

## Notes
- Python package markers (`__init__.py`) are not ported as files; they map to C# namespaces/folder organization.
- The map preserves behavior parity intent and keeps all generated artifacts within `/csharp/src`.

