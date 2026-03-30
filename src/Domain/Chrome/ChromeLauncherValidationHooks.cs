using System;
using System.Collections.Generic;

namespace AiteProfiles.Domain.Chrome;

public static class ChromeLauncherValidationHooks
{
    public static void ValidateCommandLineArgumentSemantics()
    {
        var fakeRunner = new CapturingProcessRunner();
        var launcher = new ChromeLauncher(fakeRunner);
        const string chromeExe = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
        const string folder = "Profile 5";

        launcher.OpenProfileInChrome(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized"]);

        launcher.OpenProfileInIncognito(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--incognito", "--profile-directory=Profile 5", "--start-maximized"]);

        launcher.OpenProfilePicker(chromeExe);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-picker", "--start-maximized"]);

        launcher.OpenGmailCompose(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized", "https://mail.google.com/mail/u/0/?view=cm&fs=1"]);

        launcher.OpenGmail(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized", "https://mail.google.com/mail/u/0/"]);

        launcher.OpenGoogleDrive(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized", "https://drive.google.com/"]);

        launcher.OpenGemini(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized", "https://gemini.google.com/app"]);

        launcher.OpenGoogleAccountSettings(chromeExe, folder);
        fakeRunner.AssertLastProcess(chromeExe, ["--profile-directory=Profile 5", "--start-maximized", "https://myaccount.google.com/"]);
    }

    private sealed class CapturingProcessRunner : IProcessRunner
    {
        private string? _lastFileName;
        private List<string> _lastArgs = [];

        public void StartProcess(string fileName, IReadOnlyList<string> arguments)
        {
            _lastFileName = fileName;
            _lastArgs = [.. arguments];
        }

        public void StartShell(string targetPath)
        {
            _lastFileName = targetPath;
            _lastArgs = [];
        }

        public void AssertLastProcess(string expectedFileName, IReadOnlyList<string> expectedArgs)
        {
            if (!string.Equals(_lastFileName, expectedFileName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Expected file '{expectedFileName}', got '{_lastFileName}'.");
            }

            if (_lastArgs.Count != expectedArgs.Count)
            {
                throw new InvalidOperationException($"Expected {expectedArgs.Count} args, got {_lastArgs.Count}.");
            }

            for (var i = 0; i < expectedArgs.Count; i++)
            {
                if (!string.Equals(_lastArgs[i], expectedArgs[i], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Arg[{i}] mismatch. Expected '{expectedArgs[i]}', got '{_lastArgs[i]}'.");
                }
            }
        }
    }
}
