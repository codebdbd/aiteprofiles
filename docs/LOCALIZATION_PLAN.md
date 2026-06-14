# Localization Plan: Russian and Ukrainian

## Current state

The project does not have a localization mechanism yet. UI and system-facing strings are currently hardcoded in several layers:

- `src/Views/Components/ProfilesTabsBar.xaml`
- `src/Views/Components/QuickLinkBar.xaml`
- `src/Views/Components/ProfilesGrid.xaml`
- `src/Views/Components/SnippetEditorDialog.xaml`
- `src/Views/Pages/MainPage.xaml.cs`
- `src/ViewModels/MainViewModel.cs`
- `src/ViewModels/ProfileListItemViewModel.cs`
- `src/App.xaml.cs`
- `src/Runtime/TrayIconService.cs`

This means localization must cover not only XAML, but also dialogs, dynamic button labels, runtime warnings, tray menu items, and culture-based formatting.

## Goal

Add support for:

- Russian: `ru-RU`
- Ukrainian: `uk-UA`

Recommended configuration:

- Keep English resource files as the fallback base.
- Let the user choose `system`, `ru-RU`, or `uk-UA`.
- Apply language changes after app restart in the first iteration.

## Implementation plan

### 1. Add localization infrastructure

Introduce WinUI resource-based localization with `.resw` files:

- `Strings/en-US/Resources.resw`
- `Strings/ru-RU/Resources.resw`
- `Strings/uk-UA/Resources.resw`

Even though the target languages are Russian and Ukrainian, English should remain the neutral fallback because the current app text is already English.

### 2. Add UI language setting to application config

Extend `AppConfig.AppConfigurationData` in `src/Core/Configuration/AppConfig.cs` with a field such as:

- `UiLanguage`

Supported values:

- `system`
- `ru-RU`
- `uk-UA`

Store this in the existing `settings.json` file rather than introducing a separate settings store.

### 3. Add a `LocalizationService`

Create a service wrapper over resource loading, for example:

- `GetString(string key)`
- `GetString(string key, params object[] args)`

Register it in DI and apply the selected UI culture during startup in `src/App.xaml.cs`.

This service should become the single entry point for localized runtime strings outside pure XAML markup.

### 4. Use restart-based language switching in the first iteration

Do not attempt live language switching at first.

Use this behavior instead:

- user changes the language
- setting is saved
- app applies the new language after restart

This is simpler and much safer for WinUI, especially because the app has text in:

- XAML
- code-behind dialogs
- ViewModels
- tray menu construction

### 5. Move static XAML strings into resources

Convert hardcoded XAML text into resource-backed values using `x:Uid` or a centralized binding approach.

Priority targets:

- `src/Views/Components/ProfilesTabsBar.xaml`
- `src/Views/Components/QuickLinkBar.xaml`
- `src/Views/Components/ProfilesGrid.xaml`
- `src/Views/Components/SnippetEditorDialog.xaml`

Strings to move include:

- tab labels
- search placeholders
- button text
- menu item labels
- tooltips
- dialog static labels

### 6. Localize dynamic strings in `MainPage.xaml.cs`

`src/Views/Pages/MainPage.xaml.cs` contains many runtime-generated UI strings that must be moved behind `LocalizationService`.

Examples:

- `OK`
- `Save`
- `Cancel`
- `Tags`
- `Add to category`
- `Quick Link`
- `Import`
- `Export`
- `Smart Terminal`
- launch button text and tooltip variants
- category checkbox labels such as `Favorites` and `Farm`

### 7. Localize `MainViewModel`

`src/ViewModels/MainViewModel.cs` currently owns visible UI text and dialog messages.

Move these to localized resources:

- `Title`
- `SearchPlaceholder`
- `FavoriteMenuText`
- dialog titles
- operation error titles
- user-facing messages such as missing email, refresh errors, launch failures

Without this step, the app will remain partially localized only at the XAML layer.

### 8. Localize startup, warnings, and tray UI

Move system-facing strings out of:

- `src/App.xaml.cs`
- `src/Runtime/TrayIconService.cs`

This includes:

- startup failure messages
- missing Chrome warning
- hotkey registration warning
- HTTP integration warnings
- tray menu items: `Open`, `Hide`, `About`, `Close`
- tray tooltip text

These strings matter because users see them outside the main window.

### 9. Make formatting culture-aware

`src/ViewModels/ProfileListItemViewModel.cs` currently formats date/time and stats with fixed patterns and English labels.

Review and update:

- timestamp formatting via `CultureInfo`
- stats labels such as `Passwords`, `Bookmarks`, `Disk`
- inline activity text such as `passwords`, `bookmarks`
- size formatting rules for `MB` / `GB`

Decision needed:

- keep `MB` / `GB` as international abbreviations, or
- localize them explicitly

### 10. Keep API responses stable unless there is a separate API decision

`src/Api/LocalHttpServer.cs` and `src/Api/ProfilesApiService.cs` return English API messages such as:

- `Unauthorized`
- `Not found`
- `Internal error`

Recommendation:

- localize UI-facing messages
- keep API contract messages unchanged in the first phase

This avoids breaking `n8n` or any existing automation that may rely on current response values.

### 11. Add language selection UI

After the infrastructure is in place, add a language selector in a suitable location such as settings or tray-accessible app options.

Suggested options:

- `System`
- `Русский`
- `Українська`

Also show a short note that changes take effect after restart.

### 12. Add tests and a verification checklist

Add at least:

- a unit test for reading and saving `UiLanguage` in settings
- a fallback test for missing resource keys
- a smoke check for startup under `ru-RU`
- a smoke check for startup under `uk-UA`

Manual verification checklist should cover:

- main window
- tabs
- grid headers
- context menu
- quick links toolbar
- dialogs
- tray menu
- startup and warning dialogs
- date/time formatting

## Recommended implementation order

1. Add `.resw` resources and `LocalizationService`.
2. Add `UiLanguage` to config and startup culture selection.
3. Localize XAML components.
4. Localize `MainPage.xaml.cs`.
5. Localize `MainViewModel`.
6. Localize startup/tray/runtime messages.
7. Make formatting culture-aware.
8. Add language selection UI.
9. Add tests and smoke verification.

## Scope to avoid in the first iteration

Do not include these in phase one:

- live language switching without restart
- localized API response contract changes
- translation of user-generated content such as tags or quick link content
- translation of external data such as profile names or emails

## Expected outcome

After implementation, the application should:

- launch in system, Russian, or Ukrainian UI language
- keep one source of truth for localized strings
- preserve API compatibility
- avoid mixed-language UI across XAML, dialogs, ViewModels, and tray/runtime surfaces
