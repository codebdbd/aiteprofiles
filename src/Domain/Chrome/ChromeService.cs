using AiteProfiles.Domain.Chrome.Contracts;
using System;
using System.Collections.Generic;
using System.IO;

namespace AiteProfiles.Domain.Chrome;

public sealed class ChromeService : IBrowserLaunchActions
{
    private readonly IProfileScanner _scanner;
    private readonly ChromeLauncher _launcher;

    public ChromeService(IProfileScanner scanner, ChromeLauncher launcher, string? chromeExeOverride = null)
    {
        _scanner = scanner;
        _launcher = launcher;
        ChromeExe = chromeExeOverride ?? FindChromeExe();
    }

    public string? ChromeExe { get; }

    public IReadOnlyList<ProfileScanRow> ScanProfiles(
        IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
        bool includeStats = true,
        System.Threading.CancellationToken cancellationToken = default)
    {
        return _scanner.ScanProfiles(cache, includeStats, cancellationToken);
    }

    public void OpenProfileInChrome(string folder)
    {
        _launcher.OpenProfileInChrome(ChromeExe, folder);
    }

    public void OpenUrlsInProfile(string folder, IReadOnlyList<string> urls)
    {
        _launcher.OpenUrlsInProfile(ChromeExe, folder, urls);
    }

    public void OpenProfileInIncognito(string folder)
    {
        _launcher.OpenProfileInIncognito(ChromeExe, folder);
    }

    public void OpenProfilePicker()
    {
        _launcher.OpenProfilePicker(ChromeExe);
    }

    public void OpenGmailCompose(string folder)
    {
        _launcher.OpenGmailCompose(ChromeExe, folder);
    }

    public void OpenGmail(string folder)
    {
        _launcher.OpenGmail(ChromeExe, folder);
    }

    public void OpenGoogleDrive(string folder)
    {
        _launcher.OpenGoogleDrive(ChromeExe, folder);
    }

    public void OpenGemini(string folder)
    {
        _launcher.OpenGemini(ChromeExe, folder);
    }

    public void OpenGoogleAccountSettings(string folder)
    {
        _launcher.OpenGoogleAccountSettings(ChromeExe, folder);
    }

    public void OpenFolder(string path)
    {
        _launcher.OpenFolder(path);
    }

    private static string? FindChromeExe()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetEnvironmentVariable("PROGRAMFILES") ?? string.Empty, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetEnvironmentVariable("PROGRAMFILES(X86)") ?? string.Empty, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? string.Empty, "Google", "Chrome", "Application", "chrome.exe"),
        };

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
