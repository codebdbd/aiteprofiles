# MANUAL_UI_CHECKLIST

## Execution Status (2026-03-30)
- Environment note: current automation session is non-interactive for WinUI desktop UX checks.
- Completed automatically:
- [x] Build succeeds: `dotnet build csharp\AiteProfiles.sln -c Debug`
- Pending manual execution:
- [ ] All interactive UI/tray/hotkey checks below on a real Windows desktop session.

## Pre-check
- [x] Build succeeds: `dotnet build csharp\AiteProfiles.sln -c Debug`
- [ ] App launches and main window appears.

## Profiles List
- [ ] Profiles are displayed in the main list after initial refresh.
- [ ] Each row shows name/timestamp, folder/email, and favorite marker.
- [ ] Stats line appears for rows that have stats data.

## Search and Filter
- [ ] Typing in search filters rows by folder/name/email semantics (`SearchKey` path).
- [ ] Filtering is debounced (no immediate re-filter on every keystroke burst).
- [ ] Clearing search restores full visible list.

## Sorting
- [ ] Clicking `Name` sorts by name/folder key.
- [ ] Clicking `Name` again flips asc/desc.
- [ ] Clicking `Email` sorts by email/last-ts key.
- [ ] Favorites are prioritized consistently for both sort directions.

## Selection and Open Semantics
- [ ] Single selection + Enter opens one profile.
- [ ] Multi-selection + Enter opens selected profiles.
- [ ] Context menu on selected row shows row actions.
- [ ] Context menu with no selection still shows `Create Profile`.

## Context Menu Actions
- [ ] `Open` works for selected profile.
- [ ] `Open Selected` works for multi-selection.
- [ ] `Open Incognito` works.
- [ ] `Gemini` / `Gmail` / `Google Drive` / `Account Settings` work.
- [ ] `Compose Email` works.
- [ ] `Copy Email` copies selected email or shows informational message when empty.
- [ ] `Profile Folder` opens selected folder.

## Favorites
- [ ] Favorite button toggles row favorite state.
- [ ] Context `Add to Favorites` / `Remove from Favorites` updates selection.
- [ ] Favorite state persists after restart (favorites file/store persistence).
- [ ] Rapid favorite toggles do not block UI (background persist queue behavior).

## Refresh
- [ ] `Refresh` button triggers background refresh.
- [ ] UI shows busy state during refresh.
- [ ] Commands are disabled while busy.
- [ ] Refresh success updates list.
- [ ] Refresh failure shows `Refresh Failed` dialog.

## Keyboard Shortcuts
- [ ] `F5` triggers refresh.
- [ ] `Ctrl+F` focuses search box and selects text.
- [ ] `Ctrl+C` triggers copy email action.
- [ ] `Ctrl+O` triggers open folder action.
- [ ] `Esc` clears search if non-empty, otherwise focuses list.

## Window and Tray Behavior
- [ ] `Hide` button hides window.
- [ ] Window can be shown again via tray open/show action.
- [ ] Closing window hides to tray (close-to-tray behavior), not hard exit.
- [ ] Tray `Quit` performs actual app shutdown.
- [ ] Show/hide toggle behavior remains stable across repeated operations.

## Regression Safety
- [ ] No UI action blocks the UI thread for long operations.
- [ ] No unhandled exception dialogs appear during normal interaction flows.
