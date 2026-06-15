using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace AiteProfiles.Domain.Chrome;

public sealed class ChromeLauncher
{
    private const string ChromeNotFoundMessage = "chrome.exe not found.";

    private readonly IProcessRunner _processRunner;

    public ChromeLauncher(IProcessRunner? processRunner = null)
    {
        _processRunner = processRunner ?? new ProcessRunner();
    }

    public void OpenProfileInChrome(string? chromeExe, string folder)
    {
        EnsureChromeExecutable(chromeExe);
        StartChrome(chromeExe!, $"--profile-directory={folder}", "--start-maximized");
    }

    public void OpenProfileInIncognito(string? chromeExe, string folder)
    {
        EnsureChromeExecutable(chromeExe);
        StartChrome(chromeExe!, "--incognito", $"--profile-directory={folder}", "--start-maximized");
    }

    public void OpenProfilePicker(string? chromeExe)
    {
        EnsureChromeExecutable(chromeExe);
        StartChrome(chromeExe!, "--profile-picker", "--start-maximized");
    }

    public void OpenGmailCompose(string? chromeExe, string folder)
    {
        OpenUrlInProfile(chromeExe, folder, "https://mail.google.com/mail/u/0/?view=cm&fs=1");
    }

    public void OpenGmail(string? chromeExe, string folder)
    {
        OpenUrlInProfile(chromeExe, folder, "https://mail.google.com/mail/u/0/");
    }

    public void OpenGoogleDrive(string? chromeExe, string folder)
    {
        OpenUrlInProfile(chromeExe, folder, "https://drive.google.com/");
    }

    public void OpenGemini(string? chromeExe, string folder)
    {
        OpenUrlInProfile(chromeExe, folder, "https://gemini.google.com/app");
    }

    public void OpenGoogleAccountSettings(string? chromeExe, string folder)
    {
        OpenUrlInProfile(chromeExe, folder, "https://myaccount.google.com/");
    }

    public void OpenFolder(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            throw new FileNotFoundException($"Directory not found: '{path}'.");
        }

        var attrs = File.GetAttributes(path);
        if ((attrs & FileAttributes.ReparsePoint) != 0)
        {
            throw new ArgumentException($"Symlinks and junction points are not allowed: {path}");
        }

        var fullPath = Path.GetFullPath(path);
        if (fullPath.Contains("..") || fullPath.Contains("~"))
        {
            throw new ArgumentException($"Invalid path: {path}");
        }

        try
        {
            _processRunner.StartShell(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new IOException($"Cannot open folder '{path}': {ex.Message}", ex);
        }
    }

    public void OpenUrlInProfile(string? chromeExe, string folder, string url)
    {
        EnsureChromeExecutable(chromeExe);
        if (IsValidUrl(url))
        {
            StartChrome(chromeExe!, $"--profile-directory={folder}", "--start-maximized", url);
        }
        else
        {
            StartChrome(chromeExe!, $"--profile-directory={folder}", "--start-maximized");
        }
    }

    public void OpenUrlsInProfile(string? chromeExe, string folder, IReadOnlyList<string> urls)
    {
        EnsureChromeExecutable(chromeExe);
        if (urls.Count == 0)
        {
            return;
        }

        var args = new List<string>
        {
            $"--profile-directory={folder}",
            "--start-maximized",
        };

        foreach (var url in urls)
        {
            if (IsValidUrl(url))
            {
                args.Add(url);
            }
        }

        if (args.Count <= 2)
        {
            return;
        }

        StartChrome(chromeExe!, [.. args]);
    }

    private static bool IsValidUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (url.StartsWith("-")) return false;
        try
        {
            var uri = new Uri(url);
            return uri.Scheme is "http" or "https";
        }
        catch
        {
            return false;
        }
    }

    private void StartChrome(string chromeExe, params string[] arguments)
    {
        _processRunner.StartProcess(chromeExe, arguments);
    }

    private static void EnsureChromeExecutable(string? chromeExe)
    {
        if (string.IsNullOrWhiteSpace(chromeExe))
        {
            throw new FileNotFoundException(ChromeNotFoundMessage);
        }
    }

    internal static bool IsValidUrlPublic(string url) => IsValidUrl(url);
    internal static void EnsureChromeExecutablePublic(string? chromeExe) => EnsureChromeExecutable(chromeExe);
}

public interface IProcessRunner
{
    void StartProcess(string fileName, IReadOnlyList<string> arguments);
    void StartShell(string targetPath);
}

public sealed class ProcessRunner : IProcessRunner
{
    public void StartProcess(string fileName, IReadOnlyList<string> arguments)
    {
        var processStartInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            processStartInfo.ArgumentList.Add(argument);
        }

        try
        {
            _ = Process.Start(processStartInfo);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or SystemException)
        {
            throw new InvalidOperationException($"Failed to start process '{fileName}'.", ex);
        }
    }

    public void StartShell(string targetPath)
    {
        var processStartInfo = new ProcessStartInfo
        {
            FileName = targetPath,
            UseShellExecute = true,
        };

        try
        {
            _ = Process.Start(processStartInfo);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or SystemException)
        {
            throw new InvalidOperationException($"Failed to open '{targetPath}'.", ex);
        }
    }
}
