# CONFIG_PORT_REPORT

## Scope
- Ported source: `config.py`
- Related lookup semantics source: `utils.py::resource_path(...)`

## Added C# Target
- `csharp/src/Core/Configuration/AppConfig.cs`

## Preserved Config Defaults
- `APP_VERSION` -> `AppConfig.AppVersion = "1.0.0"`
- `APP_NAME` -> `AppConfig.AppName = "Aite Chrome"`
- `APP_ORGANIZATION` -> `AppConfig.AppOrganization = "Codebdbd"`
- `ICON_SIZE` -> `AppConfig.IconSize = 48`
- `HTTP_PORT` -> `AppConfig.HttpPort = 28282`
- `HTTP_ALLOWED_ORIGINS` -> `AppConfig.HttpAllowedOrigins`
- `PIPE_NAME` -> `AppConfig.PipeName = "\\\\.\\pipe\\AiteChrome"`
- `MUTEX_NAME` -> `AppConfig.MutexName = "Global\\AiteChrome_SingleInstance"`
- `TOKEN_CRED_NAME` -> `AppConfig.TokenCredName = "AiteChrome.AiteChrome.ApiToken"`
- `APP_ABOUT_URL` -> `AppConfig.AppAboutUrl`

## Preserved Path Semantics
- `APP_DATA_DIR` behavior preserved:
  - source: `APPDATA` env variable
  - fallback: `"~"` when env missing
  - final path: `<base>\\AiteChrome\\Aite Chrome`
- Derived files preserved:
  - `LogFile = AppDataDir\\app.log`
  - `TokenFile = AppDataDir\\api_token.txt`

## Preserved Lookup Behavior
- Implemented `AppConfig.ResolveResourcePath(relativePath)` as C# analogue of `resource_path(...)`:
  - probes executable directory first (packaged/runtime case),
  - then parent directory,
  - then current working directory and its parent (source/dev lookup compatibility),
  - falls back to `<exeDir>/<relativePath>` if nothing exists.
- `IMG_DIR` equivalent:
  - `AppConfig.ImgDir = AppConfig.ResolveResourcePath("img")`

## Integration Changes
- `ProfilesStore` default root path now uses `AppConfig.AppDataDir`.
- `LocalHttpServer` now uses:
  - `AppConfig.HttpAllowedOrigins`
  - `AppConfig.HttpPort` default for startup.
- `MainWindow` now uses config values for title/tooltip:
  - `${AppConfig.AppName} ${AppConfig.AppVersion}`.

## Notes
- This step ports configuration only; no Python files were modified.
