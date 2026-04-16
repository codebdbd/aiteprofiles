using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;

namespace AiteProfiles.Domain.Profiles;

public static class ProfilesStoreValidationHooks
{
    public static ProfilesStoreValidationSnapshot RunInMemorySmokeValidation()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-store-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var scanner = new FakeScanner();
            var store = new ProfilesStore(scanner, NullLogger<ProfilesStore>.Instance, tempDir);

            store.Refresh(includeStats: true);
            store.MarkFavorite("Default", @"C:\Chrome\User Data\Default", true);
            store.PersistFavorites();
            var _ = store.SnapshotProfiles();
            var __ = store.ProfilesForApi();
            var ___ = store.FindProfile(folder: "Default");

            return store.GetValidationSnapshot();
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

    private sealed class FakeScanner : IProfileScanner
    {
        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = cancellationToken;
            return
            [
                new ProfileScanRow
                {
                    Folder = "Default",
                    Name = "Default Profile",
                    Email = "default@example.com",
                    LastTs = 1700000000,
                    Path = @"C:\Chrome\User Data\Default",
                    Sig = "sig",
                    Passwords = includeStats ? 3 : -1,
                    Bookmarks = includeStats ? 7 : -1,
                    DiskMb = includeStats ? 55.1 : -1.0,
                    DiskMbTs = 1700000000.0,
                }
            ];
        }
    }
}
