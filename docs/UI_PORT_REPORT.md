# UI_PORT_REPORT

## Scope
- Ported source: `ui/*`
- Mandatory target structure used:
  - `csharp/src/MainWindow.xaml`
  - `csharp/src/MainWindow.xaml.cs`
  - `csharp/src/ViewModels/*`
  - `csharp/src/Views/Pages/*`
  - `csharp/src/Views/Components/*`

## Implemented C# UI Artifacts
- `csharp/src/Views/Pages/MainPage.xaml`
- `csharp/src/Views/Pages/MainPage.xaml.cs`
- `csharp/src/ViewModels/MainViewModel.cs`
- `csharp/src/ViewModels/ProfileListItemViewModel.cs`
- `csharp/src/MainWindow.xaml.cs`
- `csharp/src/Core/ServiceRegistry.cs` (UI DI wiring)
- `csharp/src/Domain/Chrome/ChromeProfileScanner.cs` (required for UI refresh/store scan path)

## Preserved Behavior Mapping

### 1) Profile List Behavior
- List rendering includes:
  - icon placeholder
  - name + last launch timestamp
  - folder/email line
  - stats line
  - favorite indicator
- Data model for rows is projected through `ProfileListItemViewModel`.
- Refresh reloads from store snapshot and re-applies filter/sort.

### 2) Selection Behavior
- Extended multi-selection (`ListView.SelectionMode=Extended`).
- Selected rows are propagated into `MainViewModel.UpdateSelection(...)`.
- Enter behavior parity:
  - single selection -> open single profile
  - multiple selection -> open selected profiles

### 3) Search/Filter Behavior
- Search text is bound to VM.
- Debounce implemented in VM (`120 ms`) before applying filter.
- Filter matches Python semantics by checking normalized query against `SearchKey`.

### 4) Sort/Favorite Behavior
- Header buttons map to Name/Email sort columns.
- Repeated click toggles ascending/descending order.
- Favorites-first ordering preserved for both sort directions.
- Favorite toggle keeps optimistic update + rollback on immediate store failure.
- Background favorite persistence queue (`inflight/pending`) is preserved via `AsyncFavoriteWorker`.

### 5) Refresh Behavior
- Uses `RefreshController` background orchestration.
- Busy state toggles VM `IsBusy`, status text, and command availability.
- Success triggers reload/filter/sort.
- Error propagates to UI dialog (`Refresh Failed`).

### 6) Window Show/Hide Behavior
- `MainWindow` exposes:
  - `ShowWindow()`
  - `HideWindow()`
  - `ToggleWindow()`
- VM requests hide via `HideWindowRequested` event.
- Close-to-tray style behavior preserved by canceling `AppWindow.Closing` and hiding window instead of immediate shutdown (unless explicit quit).

### 7) Tray-Related Interactions
- `MainWindow` wires `TrayIconService` callbacks:
  - open/show toggle
  - hide
  - quit
- Tray lifecycle state follows window activation/visibility transitions.

### 8) Action and Text Semantics
- Context menu actions preserved:
  - Open/Open Selected/Open Incognito
  - Gemini/Gmail/Google Drive/Account Settings
  - Compose Email/Copy Email/Profile Folder
  - Add/Remove Favorites
  - Create Profile
- User-facing text/meaning preserved where possible.

## Notes
- Port keeps MVVM with thin page code-behind for input plumbing and context menu dispatch.
- Build status after migration: `dotnet build csharp\\AiteProfiles.sln -c Debug` -> success (`0` errors, `0` warnings).
