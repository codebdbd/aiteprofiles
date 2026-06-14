using AiteProfiles.Core.IO;
using AiteProfiles.Core.Configuration;
using AiteProfiles.Domain.Chrome;
using AiteProfiles.Domain.Chrome.Contracts;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;

namespace AiteProfiles.Domain.Profiles;

public sealed class ProfilesStore
{
    private static readonly Regex ProfileNumberRegex = new(
        @"Profile\s+(\d+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly IProfileScanner _chrome;
    private readonly ILogger<ProfilesStore> _logger;
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);
    private readonly string _favoritesFilePath;
    private readonly string _farmFilePath;
    private readonly string _tagsFilePath;
    private readonly string _cacheFilePath;

    private List<Profile> _profiles = [];
    private HashSet<string> _favorites = [];
    private HashSet<string> _farm = [];
    private Dictionary<string, string> _tags = new(StringComparer.Ordinal);

    public ProfilesStore(IProfileScanner chrome, ILogger<ProfilesStore> logger, string? dataDir = null)
    {
        _chrome = chrome;
        _logger = logger;

        var root = dataDir ?? AppConfig.AppDataDir;

        Directory.CreateDirectory(root);
        _favoritesFilePath = Path.Combine(root, "favorites.json");
        _farmFilePath = Path.Combine(root, "farm.json");
        _tagsFilePath = Path.Combine(root, "tags.json");
        _cacheFilePath = Path.Combine(root, "profiles_cache.json");

        LoadFavorites();
        LoadFarm();
        LoadTags();
        RestoreProfilesFromCache();
    }

    public IReadOnlyList<Profile> SnapshotProfiles()
    {
        _lock.EnterReadLock();
        try
        {
            return _profiles.Select(profile => profile with { }).ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public IReadOnlyList<Dictionary<string, object?>> ProfilesForApi()
    {
        _lock.EnterReadLock();
        try
        {
            return _profiles.Select(profile => new Dictionary<string, object?>
            {
                ["folder"] = profile.Folder,
                ["name"] = profile.Name,
                ["email"] = profile.Email,
                ["path"] = profile.Path,
                ["passwords"] = profile.Passwords,
                ["bookmarks"] = profile.Bookmarks,
                ["disk_mb"] = profile.DiskMb,
                ["last_ts"] = profile.LastTs,
                ["favorite"] = profile.IsFavorite,
                ["farm"] = profile.IsFarm,
                ["tags"] = profile.TagsText,
            }).ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public Profile? FindProfile(string folder = "", string name = "", string email = "")
    {
        var folderKey = folder.Trim();
        var nameKey = name.Trim().ToLowerInvariant();
        var emailKey = email.Trim().ToLowerInvariant();

        _lock.EnterReadLock();
        try
        {
            if (!string.IsNullOrWhiteSpace(folderKey))
            {
                foreach (var profile in _profiles)
                {
                    if (string.Equals(profile.Folder, folderKey, StringComparison.Ordinal))
                    {
                        return profile with { };
                    }
                }

                return null;
            }

            if (!string.IsNullOrWhiteSpace(nameKey))
            {
                foreach (var profile in _profiles)
                {
                    var candidate = (profile.Name ?? string.Empty).Trim().ToLowerInvariant();
                    if (string.Equals(candidate, nameKey, StringComparison.Ordinal))
                    {
                        return profile with { };
                    }
                }

                return null;
            }

            if (!string.IsNullOrWhiteSpace(emailKey))
            {
                foreach (var profile in _profiles)
                {
                    var candidate = (profile.Email ?? string.Empty).Trim().ToLowerInvariant();
                    if (string.Equals(candidate, emailKey, StringComparison.Ordinal))
                    {
                        return profile with { };
                    }
                }

                return null;
            }

            return null;
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public void Refresh(bool includeStats = true, CancellationToken cancellationToken = default)
    {
        var cache = LoadCache();
        var profilesCache = cache.Profiles;
        var rows = _chrome.ScanProfiles(profilesCache, includeStats, cancellationToken);
        ReplaceProfiles(rows);
        SaveCache(rows);
    }

    public void MarkFavorite(string folder, string path, bool value, bool persist = true)
    {
        var key = FavoriteKey(folder, path);
        var changed = false;
        HashSet<string>? favoritesSnapshot = null;
        List<Profile>? profilesSnapshot = null;

        _lock.EnterWriteLock();
        try
        {
            var nextFavorites = new HashSet<string>(_favorites, StringComparer.Ordinal);
            if (value && !nextFavorites.Contains(key))
            {
                nextFavorites.Add(key);
                changed = true;
            }
            else if (!value && nextFavorites.Contains(key))
            {
                nextFavorites.Remove(key);
                changed = true;
            }

            if (changed)
            {
                favoritesSnapshot = nextFavorites;
                profilesSnapshot = _profiles.Select(profile =>
                    string.Equals(profile.Folder, folder, StringComparison.Ordinal) &&
                    string.Equals(profile.Path, path, StringComparison.Ordinal)
                        ? profile with { IsFavorite = value }
                        : profile).ToList();

                if (!persist)
                {
                    _favorites = favoritesSnapshot;
                    _profiles = profilesSnapshot;
                }
            }
        }
        finally
        {
            _lock.ExitWriteLock();
        }

        if (!changed || favoritesSnapshot is null || profilesSnapshot is null || !persist)
        {
            return;
        }

        SaveFavorites(favoritesSnapshot);

        _lock.EnterWriteLock();
        try
        {
            _favorites = favoritesSnapshot;
            _profiles = profilesSnapshot;
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public void MarkFarm(string folder, string path, bool value, bool persist = true)
    {
        var key = FavoriteKey(folder, path);
        var changed = false;
        HashSet<string>? farmSnapshot = null;
        List<Profile>? profilesSnapshot = null;

        _lock.EnterWriteLock();
        try
        {
            var nextFarm = new HashSet<string>(_farm, StringComparer.Ordinal);
            if (value && !nextFarm.Contains(key))
            {
                nextFarm.Add(key);
                changed = true;
            }
            else if (!value && nextFarm.Contains(key))
            {
                nextFarm.Remove(key);
                changed = true;
            }

            if (changed)
            {
                farmSnapshot = nextFarm;
                profilesSnapshot = _profiles.Select(profile =>
                    string.Equals(profile.Folder, folder, StringComparison.Ordinal) &&
                    string.Equals(profile.Path, path, StringComparison.Ordinal)
                        ? profile with { IsFarm = value }
                        : profile).ToList();

                if (!persist)
                {
                    _farm = farmSnapshot;
                    _profiles = profilesSnapshot;
                }
            }
        }
        finally
        {
            _lock.ExitWriteLock();
        }

        if (!changed || farmSnapshot is null || profilesSnapshot is null || !persist)
        {
            return;
        }

        SaveFarm(farmSnapshot);

        _lock.EnterWriteLock();
        try
        {
            _farm = farmSnapshot;
            _profiles = profilesSnapshot;
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public void PersistFarm()
    {
        HashSet<string> farm;
        _lock.EnterReadLock();
        try
        {
            farm = [.. _farm];
        }
        finally
        {
            _lock.ExitReadLock();
        }

        SaveFarm(farm);
    }

    public void SetTags(string folder, string path, string tagsText, bool persist = true)
    {
        var key = FavoriteKey(folder, path);
        var normalized = NormalizeTags(tagsText);
        var changed = false;
        Dictionary<string, string>? tagsSnapshot = null;
        List<Profile>? profilesSnapshot = null;

        _lock.EnterWriteLock();
        try
        {
            var current = _tags.TryGetValue(key, out var existing) ? existing : string.Empty;
            if (string.Equals(current, normalized, StringComparison.Ordinal))
            {
                return;
            }

            var nextTags = new Dictionary<string, string>(_tags, StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                nextTags.Remove(key);
            }
            else
            {
                nextTags[key] = normalized;
            }

            tagsSnapshot = nextTags;
            profilesSnapshot = _profiles.Select(profile =>
                string.Equals(profile.Folder, folder, StringComparison.Ordinal) &&
                string.Equals(profile.Path, path, StringComparison.Ordinal)
                    ? profile with { TagsText = normalized }
                    : profile).ToList();

            changed = true;

            if (!persist)
            {
                _tags = tagsSnapshot;
                _profiles = profilesSnapshot;
            }
        }
        finally
        {
            _lock.ExitWriteLock();
        }

        if (!changed || tagsSnapshot is null || profilesSnapshot is null || !persist)
        {
            return;
        }

        SaveTags(tagsSnapshot);

        _lock.EnterWriteLock();
        try
        {
            _tags = tagsSnapshot;
            _profiles = profilesSnapshot;
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public void PersistTags()
    {
        Dictionary<string, string> tags;
        _lock.EnterReadLock();
        try
        {
            tags = new Dictionary<string, string>(_tags, StringComparer.Ordinal);
        }
        finally
        {
            _lock.ExitReadLock();
        }

        SaveTags(tags);
    }

    public void PersistFavorites()
    {
        HashSet<string> favorites;
        _lock.EnterReadLock();
        try
        {
            favorites = [.. _favorites];
        }
        finally
        {
            _lock.ExitReadLock();
        }

        SaveFavorites(favorites);
    }

    public bool IsFavorite(string folder, string path)
    {
        _lock.EnterReadLock();
        try
        {
            return _favorites.Contains(FavoriteKey(folder, path));
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public bool IsFarm(string folder, string path)
    {
        _lock.EnterReadLock();
        try
        {
            return _farm.Contains(FavoriteKey(folder, path));
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public string GetTags(string folder, string path)
    {
        _lock.EnterReadLock();
        try
        {
            return _tags.TryGetValue(FavoriteKey(folder, path), out var tags) ? tags : string.Empty;
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public ProfilesStoreValidationSnapshot GetValidationSnapshot()
    {
        _lock.EnterReadLock();
        try
        {
            return new ProfilesStoreValidationSnapshot(
                _profiles.Count,
                _favorites.Count,
                _farm.Count,
                _favoritesFilePath,
                _farmFilePath,
                _tagsFilePath,
                _cacheFilePath);
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    private static string FavoriteKey(string folder, string path) => $"{folder}::{path}";

    private static string BuildSearchKey(string folder, string name, string email, string path) =>
        $"{folder} {name} {email} {path}".ToLowerInvariant().Trim();

    private void LoadFavorites()
    {
        try
        {
            if (!File.Exists(_favoritesFilePath))
            {
                _favorites = [];
                return;
            }

            var root = JsonNode.Parse(File.ReadAllText(_favoritesFilePath));
            if (root is JsonArray list)
            {
                var parsed = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in list)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    parsed.Add(item.ToString());
                }

                _favorites = parsed;
                return;
            }

            if (root is JsonObject legacy)
            {
                _logger.LogInformation("Migrating favorites from dict to set format");
                var migrated = new HashSet<string>(StringComparer.Ordinal);
                foreach (var pair in legacy)
                {
                    var folder = pair.Key;
                    var path = pair.Value?.ToString();
                    if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(path))
                    {
                        continue;
                    }

                    migrated.Add(FavoriteKey(folder, path));
                }

                _favorites = migrated;
                SaveFavorites(migrated);
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load favorites");
        }

        _favorites = [];
    }

    private void LoadFarm()
    {
        try
        {
            if (!File.Exists(_farmFilePath))
            {
                _farm = [];
                return;
            }

            var root = JsonNode.Parse(File.ReadAllText(_farmFilePath));
            if (root is JsonArray list)
            {
                var parsed = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in list)
                {
                    if (item is null)
                    {
                        continue;
                    }

                    parsed.Add(item.ToString());
                }

                _farm = parsed;
                return;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load farm categories");
        }

        _farm = [];
    }

    private void LoadTags()
    {
        try
        {
            if (!File.Exists(_tagsFilePath))
            {
                _tags = new Dictionary<string, string>(StringComparer.Ordinal);
                return;
            }

            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_tagsFilePath));
            _tags = parsed?
                .Where(static pair => !string.IsNullOrWhiteSpace(pair.Key))
                .ToDictionary(static pair => pair.Key, static pair => NormalizeTags(pair.Value), StringComparer.Ordinal)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load tags");
            _tags = new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private void SaveFavorites(HashSet<string>? favorites = null)
    {
        List<string> sorted;
        if (favorites is null)
        {
            _lock.EnterReadLock();
            try
            {
                sorted = _favorites.OrderBy(value => value, StringComparer.Ordinal).ToList();
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }
        else
        {
            sorted = favorites.OrderBy(value => value, StringComparer.Ordinal).ToList();
        }

        AtomicJsonWriter.Write(_favoritesFilePath, sorted);
    }

    private void SaveFarm(HashSet<string>? farm = null)
    {
        List<string> sorted;
        if (farm is null)
        {
            _lock.EnterReadLock();
            try
            {
                sorted = _farm.OrderBy(value => value, StringComparer.Ordinal).ToList();
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }
        else
        {
            sorted = farm.OrderBy(value => value, StringComparer.Ordinal).ToList();
        }

        AtomicJsonWriter.Write(_farmFilePath, sorted);
    }

    private void SaveTags(Dictionary<string, string>? tags = null)
    {
        Dictionary<string, string> normalized;
        if (tags is null)
        {
            _lock.EnterReadLock();
            try
            {
                normalized = new Dictionary<string, string>(_tags, StringComparer.Ordinal);
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }
        else
        {
            normalized = new Dictionary<string, string>(tags, StringComparer.Ordinal);
        }

        AtomicJsonWriter.Write(_tagsFilePath, normalized.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal));
    }

    private ProfileCacheDocument LoadCache()
    {
        try
        {
            if (!File.Exists(_cacheFilePath))
            {
                return new ProfileCacheDocument();
            }

            var root = JsonNode.Parse(File.ReadAllText(_cacheFilePath));
            if (root is not JsonObject cacheObject)
            {
                return new ProfileCacheDocument();
            }

            var profilesNode = cacheObject["profiles"] ?? cacheObject["Profiles"];
            if (profilesNode is not JsonObject profilesObject)
            {
                return new ProfileCacheDocument();
            }

            var profiles = new Dictionary<string, CacheProfileEntry>(StringComparer.Ordinal);
            foreach (var item in profilesObject)
            {
                var key = item.Key;
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                if (item.Value is not JsonObject profileNode)
                {
                    continue;
                }

                var folder = GetText(profileNode, "folder", "Folder").Trim();
                var path = GetText(profileNode, "path", "Path").Trim();
                if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                profiles[key] = new CacheProfileEntry
                {
                    Folder = folder,
                    Name = GetText(profileNode, "name", "Name"),
                    Email = GetText(profileNode, "email", "Email"),
                    LastTs = GetInt64(profileNode, ("last_ts", "LastTs"), 0),
                    Path = path,
                    Sig = GetText(profileNode, "sig", "Sig"),
                    Passwords = GetInt32(profileNode, ("passwords", "Passwords"), -1),
                    Bookmarks = GetInt32(profileNode, ("bookmarks", "Bookmarks"), -1),
                    DiskMb = GetDouble(profileNode, ("disk_mb", "DiskMb"), -1.0),
                    DiskMbTs = GetDouble(profileNode, ("disk_mb_ts", "DiskMbTs"), 0.0),
                };
            }

            return new ProfileCacheDocument
            {
                Profiles = profiles,
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load cache");
            return new ProfileCacheDocument();
        }
    }

    private void RestoreProfilesFromCache()
    {
        var cache = LoadCache();
        if (cache.Profiles.Count == 0)
        {
            return;
        }

        var startupProfileNames = LoadChromeStartupProfileNames();
        var rows = new List<ProfileScanRow>();
        foreach (var entry in cache.Profiles.Values)
        {
            var folder = (entry.Folder ?? string.Empty).Trim();
            var path = (entry.Path ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            rows.Add(new ProfileScanRow
            {
                Folder = folder,
                Name = startupProfileNames.TryGetValue(folder, out var startupName) && !string.IsNullOrWhiteSpace(startupName)
                    ? startupName
                    : entry.Name ?? string.Empty,
                Email = entry.Email ?? string.Empty,
                LastTs = entry.LastTs,
                Path = path,
                Sig = entry.Sig ?? string.Empty,
                Passwords = entry.Passwords,
                Bookmarks = entry.Bookmarks,
                DiskMb = entry.DiskMb,
                DiskMbTs = entry.DiskMbTs,
            });
        }

        if (rows.Count > 0)
        {
            rows.Sort(static (left, right) => CompareProfileSortKey(left.Folder, right.Folder));
            ReplaceProfiles(rows);
        }
    }

    private static Dictionary<string, string> LoadChromeStartupProfileNames()
    {
        try
        {
            var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? string.Empty;
            var localStatePath = Path.Combine(localAppData, "Google", "Chrome", "User Data", "Local State");
            if (!File.Exists(localStatePath))
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }

            var root = JsonNode.Parse(File.ReadAllText(localStatePath)) as JsonObject;
            var infoCache = root?["profile"]?["info_cache"] as JsonObject;
            if (infoCache is null)
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }

            var output = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in infoCache)
            {
                if (item.Value is not JsonObject meta)
                {
                    continue;
                }

                var name = ToText(meta["gaia_name"]);
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = ToText(meta["gaia_given_name"]);
                }
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = ToText(meta["name"]);
                }
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = ToText(meta["user_name"]);
                }

                if (!string.IsNullOrWhiteSpace(name))
                {
                    output[item.Key] = name;
                }
            }

            return output;
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private static string ToText(JsonNode? node)
    {
        return node?.ToString() ?? string.Empty;
    }

    private static string GetText(JsonObject source, string key1, string key2)
    {
        return ToText(source[key1] ?? source[key2]);
    }

    private static int GetInt32(JsonObject source, (string, string) keys, int fallback)
    {
        return ToInt32(source[keys.Item1] ?? source[keys.Item2], fallback);
    }

    private static long GetInt64(JsonObject source, (string, string) keys, long fallback)
    {
        return ToInt64(source[keys.Item1] ?? source[keys.Item2], fallback);
    }

    private static double GetDouble(JsonObject source, (string, string) keys, double fallback)
    {
        return ToDouble(source[keys.Item1] ?? source[keys.Item2], fallback);
    }

    private static int ToInt32(JsonNode? node, int fallback)
    {
        if (node is null)
        {
            return fallback;
        }

        var text = node.ToString();
        return int.TryParse(text, out var value) ? value : fallback;
    }

    private static long ToInt64(JsonNode? node, long fallback)
    {
        if (node is null)
        {
            return fallback;
        }

        var text = node.ToString();
        return long.TryParse(text, out var value) ? value : fallback;
    }

    private static double ToDouble(JsonNode? node, double fallback)
    {
        if (node is null)
        {
            return fallback;
        }

        var text = node.ToString();
        if (double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var invariantValue))
        {
            return invariantValue;
        }

        return double.TryParse(text, out var currentCultureValue) ? currentCultureValue : fallback;
    }

    private void ReplaceProfiles(IReadOnlyList<ProfileScanRow> rows)
    {
        _lock.EnterWriteLock();
        try
        {
            var favorites = new HashSet<string>(_favorites, StringComparer.Ordinal);
            var farm = new HashSet<string>(_farm, StringComparer.Ordinal);
            var tags = new Dictionary<string, string>(_tags, StringComparer.Ordinal);
            _profiles = rows.Select(row => new Profile
            {
                Folder = row.Folder,
                Name = row.Name,
                Email = row.Email,
                LastTs = row.LastTs,
                Path = row.Path,
                IsFavorite = favorites.Contains(FavoriteKey(row.Folder, row.Path)),
                IsFarm = farm.Contains(FavoriteKey(row.Folder, row.Path)),
                TagsText = tags.TryGetValue(FavoriteKey(row.Folder, row.Path), out var value) ? value : string.Empty,
                Passwords = row.Passwords,
                Bookmarks = row.Bookmarks,
                DiskMb = row.DiskMb,
                SearchKey = BuildSearchKey(row.Folder, row.Name, row.Email, row.Path),
            }).ToList();
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    private void SaveCache(IReadOnlyList<ProfileScanRow> rows)
    {
        var profiles = new Dictionary<string, CacheProfileEntry>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            profiles[FavoriteKey(row.Folder, row.Path)] = new CacheProfileEntry
            {
                Folder = row.Folder,
                Name = row.Name,
                Email = row.Email,
                LastTs = row.LastTs,
                Path = row.Path,
                Sig = row.Sig,
                Passwords = row.Passwords,
                Bookmarks = row.Bookmarks,
                DiskMb = row.DiskMb,
                DiskMbTs = row.DiskMbTs,
            };
        }

        try
        {
            AtomicJsonWriter.Write(_cacheFilePath, new ProfileCacheDocument
            {
                Profiles = profiles,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save cache");
        }
    }

    private static int CompareProfileSortKey(string leftFolder, string rightFolder)
    {
        var left = ProfileSortKey(leftFolder);
        var right = ProfileSortKey(rightFolder);

        var groupCompare = left.Group.CompareTo(right.Group);
        return groupCompare != 0 ? groupCompare : left.Index.CompareTo(right.Index);
    }

    private static (int Group, int Index) ProfileSortKey(string folder)
    {
        if (string.Equals(folder, "Default", StringComparison.Ordinal))
        {
            return (0, 0);
        }

        var match = ProfileNumberRegex.Match(folder);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var number))
        {
            return (1, number);
        }

        return (1, 9999);
    }

    private static string NormalizeTags(string tagsText)
    {
        if (string.IsNullOrWhiteSpace(tagsText))
        {
            return string.Empty;
        }

        var tags = tagsText
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return string.Join(", ", tags);
    }
}

public sealed record ProfilesStoreValidationSnapshot(
    int ProfilesCount,
    int FavoritesCount,
    int FarmCount,
    string FavoritesFilePath,
    string FarmFilePath,
    string TagsFilePath,
    string CacheFilePath);
