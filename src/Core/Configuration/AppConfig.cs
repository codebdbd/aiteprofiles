using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using AiteProfiles.Core.IO;
using AiteProfiles.Core.Resources;

namespace AiteProfiles.Core.Configuration;

public static class AppConfig
{
    public sealed class AppConfigurationData
    {
        public int HttpPort { get; set; } = 28282;
        public string GlobalShowHotkey { get; set; } = "Ctrl+Shift+4";
        public string GlobalShowHotkeyDisplay { get; set; } = "Ctrl+Shift+4";
        public string UiLanguage { get; set; } = UiLanguageSystem;
        public string[] HttpAllowedOrigins { get; set; } =
        [
            "http://127.0.0.1",
            "http://localhost"
        ];
    }

    private static readonly object _settingsLock = new();
    public const string AppVersion = "0.0.1";
    public const string AppName = "AiteProfiles";
    public const string AppOrganization = "Codebdbdb";
    public const int IconSize = 48;

    public static readonly string AppDataDir = BuildAppDataDir();
    public static readonly string SettingsFile = Path.Combine(AppDataDir, "settings.json");

    private static volatile AppConfigurationData? _settings;
    private static volatile IReadOnlyCollection<string>? _allowedOriginsCache;
    private static FileSystemWatcher? _settingsWatcher;
    private static Timer? _settingsReloadTimer;
    public const string UiLanguageSystem = "system";
    public const string UiLanguageRussian = "ru-RU";
    public const string UiLanguageUkrainian = "uk-UA";

    public static AppConfigurationData CurrentSettings
    {
        get
        {
            var s = _settings;
            if (s is null)
            {
                lock (_settingsLock)
                {
                    s = _settings;
                    if (s is null)
                    {
                        LoadSettings();
                        s = _settings;
                    }
                }
            }
            return s!;
        }
    }

    public static int HttpPort => CurrentSettings.HttpPort;
    public static string UiLanguage => CurrentSettings.UiLanguage;

    public static IReadOnlyCollection<string> HttpAllowedOrigins
    {
        get
        {
            var currentCache = _allowedOriginsCache;
            if (currentCache is null)
            {
                var origins = new HashSet<string>(CurrentSettings.HttpAllowedOrigins, StringComparer.OrdinalIgnoreCase)
                {
                    "http://127.0.0.1",
                    $"http://127.0.0.1:{HttpPort}",
                    "http://localhost",
                    $"http://localhost:{HttpPort}"
                };
                currentCache = [.. origins];
                _allowedOriginsCache = currentCache;
            }
            return currentCache;
        }
    }

    public const string PipeName = @"\\.\pipe\AiteProfiles";
    public const string MutexName = @"Global\AiteProfiles_SingleInstance";
    public static string GlobalShowHotkey => CurrentSettings.GlobalShowHotkey;
    public static string GlobalShowHotkeyDisplay => CurrentSettings.GlobalShowHotkeyDisplay;

    public static readonly string LogFile = Path.Combine(AppDataDir, "app.log");
    public static readonly string TokenFile = Path.Combine(AppDataDir, "api_token.txt");
    public const string TokenCredName = "Codebdbdb.AiteProfiles.ApiToken";

    public static readonly string ImgDir = ResolveResourcePath("img");
    public const string AppAboutUrl = "https://codebdbd.github.io/";

    public static string ResolveResourcePath(string relativePath)
    {
        return ResourcePathResolver.Resolve(relativePath);
    }

    public static void LoadSettings()
    {
        lock (_settingsLock)
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    _settings = JsonSerializer.Deserialize<AppConfigurationData>(json);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load settings: {ex.Message}");
            }

            _settings ??= new AppConfigurationData();
            ValidateSettings(_settings);
            _allowedOriginsCache = null;
            StartSettingsWatcher();
        }
    }

    private static void StartSettingsWatcher()
    {
        if (_settingsWatcher is not null) return;

        try
        {
            var dir = Path.GetDirectoryName(SettingsFile);
            if (string.IsNullOrWhiteSpace(dir)) return;

            Directory.CreateDirectory(dir);
            _settingsWatcher = new FileSystemWatcher(dir, Path.GetFileName(SettingsFile))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            _settingsWatcher.Changed += OnSettingsFileChanged;
        }
        catch
        {
            // Best effort
        }
    }

    private static void OnSettingsFileChanged(object sender, FileSystemEventArgs e)
    {
        _settingsReloadTimer?.Dispose();
        _settingsReloadTimer = new Timer(_ => ReloadSettings(), null, 200, Timeout.Infinite);
    }

    public static void ReloadSettings()
    {
        lock (_settingsLock)
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    _settings = JsonSerializer.Deserialize<AppConfigurationData>(json);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to reload settings: {ex.Message}");
            }

            _settings ??= new AppConfigurationData();
            ValidateSettings(_settings);
            _allowedOriginsCache = null;
        }
    }

    private static void ValidateSettings(AppConfigurationData settings)
    {
        if (settings.HttpPort <= 0 || settings.HttpPort > 65535)
        {
            settings.HttpPort = 28282;
        }

        if (string.IsNullOrWhiteSpace(settings.GlobalShowHotkey))
        {
            settings.GlobalShowHotkey = "Ctrl+Shift+4";
            settings.GlobalShowHotkeyDisplay = "Ctrl+Shift+4";
        }

        settings.UiLanguage = NormalizeUiLanguage(settings.UiLanguage);

        if (settings.HttpAllowedOrigins is null || settings.HttpAllowedOrigins.Length == 0)
        {
            settings.HttpAllowedOrigins =
            [
                "http://127.0.0.1",
                "http://localhost"
            ];
        }
    }

    private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public static void SaveSettings()
    {
        try
        {
            var json = JsonSerializer.Serialize(CurrentSettings, _jsonOptions);
            AtomicFileWriter.WriteText(SettingsFile, json);
            _allowedOriginsCache = null;
        }
        catch
        {
            // Best effort
        }
    }

    public static void SetUiLanguage(string uiLanguage)
    {
        CurrentSettings.UiLanguage = NormalizeUiLanguage(uiLanguage);
        SaveSettings();
    }

    public static void ApplyUiLanguage()
    {
        var requested = NormalizeUiLanguage(CurrentSettings.UiLanguage);
        var culture = string.Equals(requested, UiLanguageSystem, StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.InstalledUICulture
            : CultureInfo.GetCultureInfo(requested);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static string NormalizeUiLanguage(string? uiLanguage)
    {
        if (string.IsNullOrWhiteSpace(uiLanguage))
        {
            return UiLanguageSystem;
        }

        return uiLanguage.Trim() switch
        {
            UiLanguageRussian => UiLanguageRussian,
            UiLanguageUkrainian => UiLanguageUkrainian,
            _ => UiLanguageSystem,
        };
    }

    private static string BuildAppDataDir()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Roaming");
        }

        var currentPath = Path.Combine(appData, AppOrganization, AppName);
        try
        {
            Directory.CreateDirectory(currentPath);
        }
        catch
        {
            // If we can't create it now, it might fail later, but we tried.
        }

        var legacyPath = Path.Combine(appData, "AiteChrome", "Aite Chrome");
        MigrateLegacyAppData(legacyPath, currentPath);
        return currentPath;
    }

    private static void MigrateLegacyAppData(string legacyPath, string currentPath)
    {
        if (string.Equals(legacyPath, currentPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            if (!Directory.Exists(legacyPath))
            {
                return;
            }

            // If currentPath exists and has files, migration already done.
            if (Directory.Exists(currentPath) && Directory.EnumerateFileSystemEntries(currentPath).Any())
            {
                return;
            }

            Directory.CreateDirectory(currentPath);

            try
            {
                // Try move first (fastest)
                Directory.Move(legacyPath, currentPath);
            }
            catch (IOException)
            {
                // Move might fail if across volumes; fallback to copy-then-delete.
                var copiedFiles = new List<string>();
                try
                {
                    foreach (var sourcePath in Directory.EnumerateFiles(legacyPath, "*", SearchOption.AllDirectories))
                    {
                        var relativePath = Path.GetRelativePath(legacyPath, sourcePath);
                        var destinationPath = Path.Combine(currentPath, relativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                        File.Copy(sourcePath, destinationPath, overwrite: true);
                        copiedFiles.Add(destinationPath);
                    }

                    // Only delete legacy after successful copy
                    Directory.Delete(legacyPath, recursive: true);
                }
                catch
                {
                    // If copy fails, leave legacy data intact for next startup attempt.
                }
            }
        }
        catch
        {
            // Best effort migration only; startup should continue even if old data cannot be moved.
        }
    }
}
