using AiteProfiles.Domain.Chrome;
using System.Collections.Generic;

namespace AiteProfiles.Domain.Profiles;

public sealed record ProfileCacheDocument
{
    public Dictionary<string, CacheProfileEntry> Profiles { get; init; } = [];
}
