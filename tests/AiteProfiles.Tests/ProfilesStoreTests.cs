using AiteProfiles.Core;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class ProfilesStoreTests : IDisposable
{
    private readonly string _testDir;
    private readonly ProfilesStore _store;

    public ProfilesStoreTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"aite_store_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
        var logger = NullLogger<ProfilesStore>.Instance;
        var scanner = new TestProfileScanner();
        _store = new ProfilesStore(scanner, logger, _testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public void SnapshotProfiles_ReturnsEmptyOnFreshStore()
    {
        var profiles = _store.SnapshotProfiles();
        Assert.NotNull(profiles);
    }

    [Fact]
    public void ProfilesForApi_ReturnsEmptyOnFreshStore()
    {
        var profiles = _store.ProfilesForApi();
        Assert.NotNull(profiles);
    }

    [Fact]
    public void IsFavorite_DefaultFalse()
    {
        var result = _store.IsFavorite("Profile 1", "/path/1");
        Assert.False(result);
    }

    [Fact]
    public void IsFarm_DefaultFalse()
    {
        var result = _store.IsFarm("Profile 1", "/path/1");
        Assert.False(result);
    }

    [Fact]
    public void GetTags_DefaultEmpty()
    {
        var result = _store.GetTags("Profile 1", "/path/1");
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void MarkFavorite_ToggleOn_Off()
    {
        _store.MarkFavorite("Profile 1", "/path/1", true, persist: false);
        Assert.True(_store.IsFavorite("Profile 1", "/path/1"));

        _store.MarkFavorite("Profile 1", "/path/1", false, persist: false);
        Assert.False(_store.IsFavorite("Profile 1", "/path/1"));
    }

    [Fact]
    public void MarkFarm_ToggleOn_Off()
    {
        _store.MarkFarm("Profile 1", "/path/1", true, persist: false);
        Assert.True(_store.IsFarm("Profile 1", "/path/1"));

        _store.MarkFarm("Profile 1", "/path/1", false, persist: false);
        Assert.False(_store.IsFarm("Profile 1", "/path/1"));
    }

    [Fact]
    public void SetTags_UpdateAndClear()
    {
        _store.SetTags("Profile 1", "/path/1", "tag1, tag2", persist: false);
        var tags = _store.GetTags("Profile 1", "/path/1");
        Assert.Contains("tag1", tags);
        Assert.Contains("tag2", tags);

        _store.SetTags("Profile 1", "/path/1", "", persist: false);
        var cleared = _store.GetTags("Profile 1", "/path/1");
        Assert.Equal(string.Empty, cleared);
    }

    [Fact]
    public void FindProfile_ReturnsNullWhenEmpty()
    {
        var result = _store.FindProfile("Profile 1");
        Assert.Null(result);
    }

    [Fact]
    public void GetValidationSnapshot_ReturnsCounts()
    {
        var snapshot = _store.GetValidationSnapshot();
        Assert.Equal(0, snapshot.ProfilesCount);
        Assert.Equal(0, snapshot.FavoritesCount);
        Assert.Equal(0, snapshot.FarmCount);
    }

    private sealed class TestProfileScanner : IProfileScanner
    {
        public IReadOnlyList<ProfileScanRow> ScanProfiles(
            IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
            bool includeStats = true,
            CancellationToken cancellationToken = default)
        {
            return [];
        }
    }
}
