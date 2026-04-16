using AiteProfiles.Domain.Chrome.Contracts;
using System;
using System.Collections.Generic;

namespace AiteProfiles.Domain.Chrome;

public static class ChromeServiceValidationHooks
{
    public static void ValidateDelegationBehavior()
    {
        var scanner = new FakeScanner();
        var processRunner = new CapturingProcessRunner();
        var launcher = new ChromeLauncher(processRunner);
        var service = new ChromeService(scanner, launcher, @"C:\Chrome\chrome.exe");

        var rows = service.ScanProfiles(null, includeStats: false);
        if (rows.Count != 1 || scanner.LastIncludeStats != false)
        {
            throw new InvalidOperationException("ScanProfiles delegation behavior mismatch.");
        }

        service.OpenProfileInChrome("Default");
        processRunner.AssertLastArguments(["--profile-directory=Default", "--start-maximized"]);

        service.OpenProfileInIncognito("Default");
        processRunner.AssertLastArguments(["--incognito", "--profile-directory=Default", "--start-maximized"]);

        service.OpenProfilePicker();
        processRunner.AssertLastArguments(["--profile-picker", "--start-maximized"]);
    }

    private sealed class FakeScanner : IProfileScanner
    {
        public bool LastIncludeStats { get; private set; } = true;

        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = cancellationToken;
            LastIncludeStats = includeStats;
            return
            [
                new ProfileScanRow
                {
                    Folder = "Default",
                    Name = "Default",
                    Email = "default@example.com",
                    LastTs = 1,
                    Path = @"C:\Chrome\User Data\Default",
                }
            ];
        }
    }

    private sealed class CapturingProcessRunner : IProcessRunner
    {
        private IReadOnlyList<string> _lastArguments = [];

        public void StartProcess(string fileName, IReadOnlyList<string> arguments)
        {
            _ = fileName;
            _lastArguments = [.. arguments];
        }

        public void StartShell(string targetPath)
        {
            _ = targetPath;
            _lastArguments = [];
        }

        public void AssertLastArguments(IReadOnlyList<string> expected)
        {
            if (_lastArguments.Count != expected.Count)
            {
                throw new InvalidOperationException($"Expected {expected.Count} args, got {_lastArguments.Count}.");
            }

            for (var i = 0; i < expected.Count; i++)
            {
                if (!string.Equals(_lastArguments[i], expected[i], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Arg[{i}] mismatch. Expected '{expected[i]}', got '{_lastArguments[i]}'.");
                }
            }
        }
    }
}
