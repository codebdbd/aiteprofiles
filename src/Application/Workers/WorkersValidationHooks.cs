using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace AiteProfiles.Application.Workers;

public static class WorkersValidationHooks
{
    public static async Task ValidateWorkersAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-workers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var successStore = new ProfilesStore(new SuccessScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            var refreshDone = 0;
            var refreshFail = 0;
            var favoriteDone = 0;
            var favoriteFail = 0;

            var refreshWorker = new RefreshWorker(successStore, NullLogger.Instance, includeStats: true);
            refreshWorker.Done += () => refreshDone++;
            refreshWorker.Fail += _ => refreshFail++;
            await refreshWorker.RunOnBackgroundAsync().ConfigureAwait(false);

            var favoriteWorker = new AsyncFavoriteWorker(successStore, NullLogger.Instance);
            favoriteWorker.Done += () => favoriteDone++;
            favoriteWorker.Fail += _ => favoriteFail++;
            await favoriteWorker.RunOnBackgroundAsync().ConfigureAwait(false);

            if (refreshDone != 1 || refreshFail != 0)
            {
                throw new InvalidOperationException("RefreshWorker success-path signaling mismatch.");
            }

            if (favoriteDone != 1 || favoriteFail != 0)
            {
                throw new InvalidOperationException("AsyncFavoriteWorker success-path signaling mismatch.");
            }

            var failStore = new ProfilesStore(new ThrowingScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            var failSignal = string.Empty;
            var failingRefreshWorker = new RefreshWorker(failStore, NullLogger.Instance, includeStats: true);
            failingRefreshWorker.Fail += msg => failSignal = msg;
            await failingRefreshWorker.RunOnBackgroundAsync().ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(failSignal) || !failSignal.Contains("InvalidOperationException", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("RefreshWorker fail-path did not propagate expected error.");
            }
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

    private sealed class SuccessScanner : IProfileScanner
    {
        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = includeStats;
            _ = cancellationToken;
            return
            [
                new ProfileScanRow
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

    private sealed class ThrowingScanner : IProfileScanner
    {
        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _ = cache;
            _ = includeStats;
            _ = cancellationToken;
            throw new InvalidOperationException("Simulated scanner failure");
        }
    }
}
