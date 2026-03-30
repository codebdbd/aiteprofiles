# UTILS_PORT_REPORT

## Scope
- Ported source: `utils.py`
- Requirement: preserve behavior for utilities that are still used by migrated C# application flow.

## Added C# Utility Files
- `csharp/src/Core/IO/AtomicFileWriter.cs`
- `csharp/src/Core/Resources/ResourcePathResolver.cs`
- `csharp/src/Core/Win32/WindowActivationService.cs`
- `csharp/src/Core/Imaging/IconUtilities.cs`

## Updated Existing Files
- `csharp/src/Core/IO/AtomicJsonWriter.cs`
- `csharp/src/Core/Configuration/AppConfig.cs`
- `csharp/src/MainWindow.xaml.cs`

## Python -> C# Utility Mapping

1. `resource_path(rel)`  
- Python behavior:
  - packaged runtime: resolve relative to executable
  - source runtime: probe module dir, then parent
  - fallback to `<base>/<rel>`
- C# port:
  - `ResourcePathResolver.Resolve(string)`
  - `AppConfig.ResolveResourcePath(string)` delegates to it
  - probes executable dir, parent, current directory, current parent, then fallback.

2. `atomic_write_text(path, data, encoding='utf-8')`  
- Python behavior:
  - write to temp file in target directory
  - flush + fsync
  - atomic replace
  - best-effort temp cleanup on error
- C# port:
  - `AtomicFileWriter.WriteText(...)`
  - writes temp file in target directory
  - `Flush(flushToDisk: true)` for durable write intent
  - `File.Move(..., overwrite: true)` for replacement
  - best-effort temp cleanup on failure.

3. `atomic_write_json(path, payload)`  
- Python behavior:
  - JSON dump with `ensure_ascii=False`
  - delegates to atomic text writer
- C# port:
  - `AtomicJsonWriter.Write<T>(...)` now delegates to `AtomicFileWriter.WriteText(...)`
  - JSON serializer uses `UnsafeRelaxedJsonEscaping` to preserve non-ASCII characters (equivalent to `ensure_ascii=False` behavior).

4. `bring_to_front(widget)`  
- Python behavior:
  - `ShowWindow(..., SW_SHOW)` + `SetForegroundWindow(...)`
- C# port:
  - `WindowActivationService.BringToFront(Window)`
  - integrated in `MainWindow.ShowWindow()`.

5. `is_window_active(widget)`  
- Python behavior:
  - compares widget HWND with `GetForegroundWindow()`
- C# port:
  - `WindowActivationService.IsWindowActive(Window)` same HWND comparison semantics.

6. `log_icon_diagnostics(...)`  
- Python behavior:
  - existence/null diagnostics for icon file and pixmap at requested size
- C# port:
  - `IconUtilities.LogIconDiagnostics(...)` logs file existence/size and requested dimensions (best practical WinUI equivalent).

7. `colorize_icon(path, color)`  
- Python behavior:
  - returns tinted icon object
- C# port:
  - `IconUtilities.ColorizeIcon(path, colorHex)` placeholder-compatible pass-through path helper.
  - Current migrated UI does not require runtime SVG tinting yet; function exists for parity surface and future call sites.

## Still-Used Utility Behaviors Integrated
- Resource path lookup is actively used through `AppConfig.ImgDir` and `AppConfig.ResolveResourcePath(...)`.
- Atomic JSON persistence is actively used by `ProfilesStore` and now uses the ported atomic writer semantics.
- Window bring-to-front behavior is actively used in `MainWindow.ShowWindow()`.

## Build Verification
- Command: `dotnet build csharp\AiteProfiles.sln -c Debug`
- Result: success, `0` errors, `0` warnings.
