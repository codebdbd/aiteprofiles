using System.Collections.Generic;
using System.Threading;

namespace AiteProfiles.Domain.Chrome.Contracts;

public interface IProfileScanner
{
    IReadOnlyList<ProfileScanRow> ScanProfiles(
        IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
        bool includeStats = true,
        CancellationToken cancellationToken = default);
}
