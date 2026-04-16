using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;

namespace AiteProfiles.Api;

public static class ApiServiceValidationHooks
{
    public static void ValidateResponseSemantics()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-api-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var store = new ProfilesStore(new FakeScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            store.Refresh(includeStats: true);

            var browser = new FakeBrowserActions();
            var service = new ProfilesApiService(store, browser);

            var invalid = service.OpenProfileByData(new object());
            ExpectStatus(invalid, "invalid");

            var notFound = service.OpenProfileByData(new Dictionary<string, object?> { ["folder"] = "Missing" });
            ExpectStatus(notFound, "not_found");

            var ok = service.OpenProfileByData(new Dictionary<string, object?> { ["folder"] = "Default" });
            ExpectStatus(ok, "ok");

            var compose = service.ComposeEmailByData(new Dictionary<string, object?> { ["folder"] = "Default" });
            ExpectStatus(compose, "ok");
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // best effort cleanup
            }
        }
    }

    private static void ExpectStatus(IReadOnlyDictionary<string, object?> payload, string expected)
    {
        var status = payload.TryGetValue("status", out var rawStatus) ? rawStatus?.ToString() : null;
        if (!string.Equals(status, expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Expected status '{expected}', got '{status}'.");
        }
    }

    private sealed class FakeScanner : IProfileScanner
    {
        public IReadOnlyList<Domain.Chrome.ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, Domain.Chrome.CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = includeStats;
            _ = cancellationToken;
            return
            [
                new Domain.Chrome.ProfileScanRow
                {
                    Folder = "Default",
                    Name = "Default",
                    Email = "default@example.com",
                    LastTs = 1700000000,
                    Path = @"C:\Chrome\User Data\Default",
                }
            ];
        }
    }

    private sealed class FakeBrowserActions : IApiBrowserActions
    {
        public void OpenProfileInChrome(string folder) => _ = folder;
        public void OpenProfileInIncognito(string folder) => _ = folder;
        public void OpenGmailCompose(string folder) => _ = folder;
    }
}
