using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace AiteProfiles.Application.Refresh;

public static class RefreshControllerValidationHooks
{
    public static async Task ValidateRefreshSignalsAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"aiteprofiles-refresh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var store = new ProfilesStore(new FakeScanner(), NullLogger<ProfilesStore>.Instance, tempDir);
            using var controller = new RefreshController(store, NullLogger<RefreshController>.Instance);

            var busyTrue = 0;
            var busyFalse = 0;
            var refreshed = 0;
            var failed = 0;

            controller.BusyChanged += busy =>
            {
                if (busy) busyTrue++;
                else busyFalse++;
            };
            controller.Refreshed += _ => refreshed++;
            controller.Failed += _ => failed++;

            var started = controller.Start(initial: false);
            if (!started)
            {
                throw new InvalidOperationException("Refresh start should succeed.");
            }

            var secondStart = controller.Start(initial: false);
            if (secondStart)
            {
                throw new InvalidOperationException("Concurrent refresh start should be rejected.");
            }

            await Task.Delay(200).ConfigureAwait(false);

            if (refreshed <= 0)
            {
                throw new InvalidOperationException("Refreshed signal was not observed.");
            }

            if (failed != 0)
            {
                throw new InvalidOperationException("Failed signal should not fire in happy-path validation.");
            }

            if (busyTrue <= 0 || busyFalse <= 0)
            {
                throw new InvalidOperationException("BusyChanged true/false signaling was not observed.");
            }

            await controller.ShutdownAsync().ConfigureAwait(false);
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
}
