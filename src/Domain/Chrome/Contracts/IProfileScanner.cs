using System.Collections.Generic;

namespace AiteProfiles.Domain.Chrome.Contracts;

public interface IProfileScanner
{
    IReadOnlyList<ProfileScanRow> ScanProfiles(
        IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
        bool includeStats = true);
}
