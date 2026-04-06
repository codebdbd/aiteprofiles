using System;
using System.IO;
using AiteProfiles.Core.Resources;

namespace AiteProfiles.Core.Configuration;

public static class AppConfig
{
    public const string AppVersion = "1.0.0";
    public const string AppName = "Aite Chrome";
    public const string AppOrganization = "Codebdbd";
    public const int IconSize = 48;

    public static readonly string AppDataDir = BuildAppDataDir();

    public const int HttpPort = 28282;

    public static IReadOnlyCollection<string> HttpAllowedOrigins => new[]
    {
        "http://127.0.0.1",
        $"http://127.0.0.1:{HttpPort}",
        "http://localhost",
        $"http://localhost:{HttpPort}",
    };

    public const string PipeName = @"\\.\pipe\AiteChrome";
    public const string MutexName = @"Global\AiteChrome_SingleInstance";
    public const string GlobalShowHotkey = "Ctrl+Shift+4";
    public const string GlobalShowHotkeyDisplay = "Ctrl+Shift+4";

    public static readonly string LogFile = Path.Combine(AppDataDir, "app.log");
    public static readonly string TokenFile = Path.Combine(AppDataDir, "api_token.txt");
    public const string TokenCredName = "AiteChrome.AiteChrome.ApiToken";

    public static readonly string ImgDir = ResolveResourcePath("img");
    public const string AppAboutUrl = "https://codebdbd.github.io/";

    public static string ResolveResourcePath(string relativePath)
    {
        return ResourcePathResolver.Resolve(relativePath);
    }

    private static string BuildAppDataDir()
    {
        var appData = Environment.GetEnvironmentVariable("APPDATA");
        if (string.IsNullOrWhiteSpace(appData))
        {
            appData = "~";
        }

        return Path.Combine(appData, "AiteChrome", "Aite Chrome");
    }
}
