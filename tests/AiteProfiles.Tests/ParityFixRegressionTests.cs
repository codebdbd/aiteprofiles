using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class ParityFixRegressionTests
{
    [Fact]
    public void ProfilesStore_CacheRestore_ToleratesInvalidFieldTypes_PerRow()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-store-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var cachePath = Path.Combine(tempDir, "profiles_cache.json");
            var payload = new
            {
                profiles = new Dictionary<string, object?>
                {
                    ["Default::C:\\Chrome\\User Data\\Default"] = new Dictionary<string, object?>
                    {
                        ["folder"] = "Default",
                        ["name"] = "Default Profile",
                        ["email"] = "default@example.com",
                        ["last_ts"] = "bad-ts",
                        ["path"] = "C:\\Chrome\\User Data\\Default",
                        ["passwords"] = "bad-passwords",
                        ["bookmarks"] = 12,
                        ["disk_mb"] = "bad-disk",
                        ["disk_mb_ts"] = 1711111111.0,
                    },
                    ["Broken::"] = "invalid-row",
                },
            };
            File.WriteAllText(cachePath, JsonSerializer.Serialize(payload));

            var store = new ProfilesStore(new EmptyScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            var snapshot = store.SnapshotProfiles();

            Assert.Single(snapshot);
            Assert.Equal("Default", snapshot[0].Folder);
            Assert.Equal("default@example.com", snapshot[0].Email);
            Assert.Equal(-1, snapshot[0].Passwords);
            Assert.Equal(12, snapshot[0].Bookmarks);
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // best effort
            }
        }
    }

    [Fact]
    public void ChromeProfileScanner_EmailParsing_UsesStrictMatch()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"aiteprofiles-scan-test-{Guid.NewGuid():N}");
        var localAppData = Path.Combine(tempRoot, "LocalAppData");
        var chromeUserData = Path.Combine(localAppData, "Google", "Chrome", "User Data");
        var defaultDir = Path.Combine(chromeUserData, "Default");
        Directory.CreateDirectory(defaultDir);

        var originalLocalAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        try
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", localAppData);

            var localState = new
            {
                profile = new
                {
                    info_cache = new Dictionary<string, object?>
                    {
                        ["Default"] = new Dictionary<string, object?>
                        {
                            ["name"] = "Default",
                        },
                    },
                },
            };
            File.WriteAllText(Path.Combine(chromeUserData, "Local State"), JsonSerializer.Serialize(localState));

            var preferences = new
            {
                account_info = new[]
                {
                    new Dictionary<string, object?>
                    {
                        ["email"] = "user@example.com extra",
                    },
                },
            };
            File.WriteAllText(Path.Combine(defaultDir, "Preferences"), JsonSerializer.Serialize(preferences));

            var scanner = new ChromeProfileScanner();
            var rows = scanner.ScanProfiles(includeStats: false);
            var row = Assert.Single(rows);
            Assert.Equal("Default", row.Folder);
            Assert.Equal(string.Empty, row.Email);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCALAPPDATA", originalLocalAppData);
            try
            {
                Directory.Delete(tempRoot, recursive: true);
            }
            catch
            {
                // best effort
            }
        }
    }

    private sealed class EmptyScanner : AiteProfiles.Domain.Chrome.Contracts.IProfileScanner
    {
        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true)
        {
            _ = cache;
            _ = includeStats;
            return [];
        }
    }
}
