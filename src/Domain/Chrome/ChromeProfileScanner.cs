using AiteProfiles.Domain.Chrome.Contracts;
using Microsoft.Data.Sqlite;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AiteProfiles.Domain.Chrome;

public sealed class ChromeProfileScanner : IProfileScanner
{
    private const double DiskSizeCacheTtlSeconds = 3600.0;
    private static readonly Regex EmailRegex = new(
        @"^[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ProfileNumberRegex = new(
        @"Profile\s+(\d+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] SignatureFiles =
    [
        "Preferences",
        "Secure Preferences",
        "Bookmarks",
        "AccountBookmarks",
        "Login Data",
        "Login Data For Account",
        "Google Profile Picture.png",
    ];

    private static readonly string[] LoginDbFiles =
    [
        "Login Data",
        "Login Data For Account",
    ];

    private static readonly string[] LastLaunchFiles =
    [
        "Current Session",
        "Current Tabs",
        "Last Session",
        "Last Tabs",
        "History",
    ];

    private static readonly string[] BookmarkFiles =
    [
        "Bookmarks",
        "AccountBookmarks",
    ];

    private static readonly HashSet<string> ExcludedProfileFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "System Profile",
        "Guest Profile",
    };

    public IReadOnlyList<ProfileScanRow> ScanProfiles(
        IReadOnlyDictionary<string, CacheProfileEntry>? cache = null,
        bool includeStats = true)
    {
        var chromeUserData = GetChromeUserDataPath();
        if (!Directory.Exists(chromeUserData))
        {
            return [];
        }

        var names = GetProfileNames(chromeUserData);
        var knownProfileFolders = new HashSet<string>(names.Keys, StringComparer.OrdinalIgnoreCase);
        var candidates = new List<(string Folder, string FullPath)>();

        foreach (var dir in Directory.EnumerateDirectories(chromeUserData))
        {
            var folder = Path.GetFileName(dir) ?? string.Empty;
            if (!IsProfileDirectory(folder, dir, knownProfileFolders))
            {
                continue;
            }

            candidates.Add((folder, dir));
        }

        List<ProfileScanRow> rows;
        if (candidates.Count <= 1)
        {
            rows = candidates
                .Select(candidate => BuildRow(candidate.Folder, candidate.FullPath, names, cache, includeStats))
                .ToList();
        }
        else
        {
            var bag = new ConcurrentBag<ProfileScanRow>();
            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = includeStats
                    ? Math.Max(4, Environment.ProcessorCount)
                    : Math.Max(8, Environment.ProcessorCount),
            };

            Parallel.ForEach(candidates, options, candidate =>
            {
                bag.Add(BuildRow(candidate.Folder, candidate.FullPath, names, cache, includeStats));
            });
            rows = bag.ToList();
        }

        rows.Sort(static (left, right) => CompareFolderSortKey(left.Folder, right.Folder));
        return rows;
    }

    private static bool IsProfileDirectory(string folder, string fullPath, IReadOnlySet<string> knownProfileFolders)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return false;
        }

        if (ExcludedProfileFolders.Contains(folder))
        {
            return false;
        }

        if (string.Equals(folder, "Default", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (knownProfileFolders.Contains(folder))
        {
            return true;
        }

        if (ProfileNumberRegex.IsMatch(folder))
        {
            return true;
        }

        return SignatureFiles.Any(file => File.Exists(Path.Combine(fullPath, file)));
    }

    private static string GetChromeUserDataPath()
    {
        var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? string.Empty;
        return Path.Combine(localAppData, "Google", "Chrome", "User Data");
    }

    private static Dictionary<string, string> GetProfileNames(string chromeUserData)
    {
        var localStatePath = Path.Combine(chromeUserData, "Local State");
        var root = SafeLoadJson(localStatePath);
        if (root is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var output = new Dictionary<string, string>(StringComparer.Ordinal);
        var infoCache = root["profile"]?["info_cache"] as JsonObject;
        if (infoCache is null)
        {
            return output;
        }

        foreach (var item in infoCache)
        {
            if (item.Value is not JsonObject meta)
            {
                continue;
            }

            var name = meta["name"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
            {
                name = meta["user_name"]?.ToString();
            }

            output[item.Key] = name ?? string.Empty;
        }

        return output;
    }

    private static ProfileScanRow BuildRow(
        string folder,
        string fullPath,
        IReadOnlyDictionary<string, string> names,
        IReadOnlyDictionary<string, CacheProfileEntry>? cache,
        bool includeStats)
    {
        var key = $"{folder}::{fullPath}";
        CacheProfileEntry? cached = null;
        _ = cache?.TryGetValue(key, out cached);
        var fallbackName = names.TryGetValue(folder, out var fallbackProfileName) ? fallbackProfileName : string.Empty;
        if (string.IsNullOrWhiteSpace(fallbackName) && cached is not null)
        {
            fallbackName = cached.Name ?? string.Empty;
        }

        try
        {
            var signature = BuildSignature(fullPath);
            var cacheHit = cached is not null &&
                string.Equals(cached.Sig ?? string.Empty, signature, StringComparison.Ordinal);
            var name = fallbackName;

            string email;
            int passwords;
            int bookmarks;

            if (cacheHit && cached is not null)
            {
                email = cached.Email ?? string.Empty;
                passwords = cached.Passwords;
                bookmarks = cached.Bookmarks;
            }
            else
            {
                email = ReadProfileEmail(fullPath);
                passwords = cached?.Passwords ?? -1;
                bookmarks = cached?.Bookmarks ?? -1;
            }

            var shouldRecomputeCounts = includeStats && (!cacheHit || passwords < 0 || bookmarks < 0);
            if (shouldRecomputeCounts)
            {
                passwords = GetPasswordsCount(fullPath);
                bookmarks = GetBookmarksCount(fullPath);
            }

            var diskMb = cached?.DiskMb ?? -1.0;
            var diskMbTs = cached?.DiskMbTs ?? 0.0;
            if (includeStats)
            {
                var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
                var cacheExpired = (now - diskMbTs) >= DiskSizeCacheTtlSeconds;
                
                // Recompute disk size only if:
                // 1. We don't have it in cache (diskMb < 0)
                // 2. OR the profile files changed (cacheHit is false) AND it's been more than 5 minutes since last check
                // 3. OR the cache TTL (1 hour) has expired
                var shouldRecomputeDisk = diskMb < 0.0 || 
                                          (!cacheHit && (now - diskMbTs) > 300.0) || 
                                          cacheExpired;

                if (shouldRecomputeDisk)
                {
                    diskMb = GetDiskSizeMb(fullPath);
                    diskMbTs = now;
                }
            }

            var lastTs = GetLastLaunchTs(fullPath);

            return new ProfileScanRow
            {
                Folder = folder,
                Name = name,
                Email = email,
                LastTs = lastTs,
                Path = fullPath,
                Sig = signature,
                Passwords = passwords,
                Bookmarks = bookmarks,
                DiskMb = diskMb,
                DiskMbTs = diskMbTs,
            };
        }
        catch
        {
            return new ProfileScanRow
            {
                Folder = folder,
                Name = fallbackName,
                Email = cached?.Email ?? string.Empty,
                LastTs = cached?.LastTs ?? 0,
                Path = fullPath,
                Sig = cached?.Sig ?? string.Empty,
                Passwords = cached?.Passwords ?? -1,
                Bookmarks = cached?.Bookmarks ?? -1,
                DiskMb = cached?.DiskMb ?? -1.0,
                DiskMbTs = cached?.DiskMbTs ?? 0.0,
            };
        }
    }

    private static int GetPasswordsCount(string profilePath)
    {
        var total = 0;
        var hasAnySuccess = false;
        var hasAnyFile = false;

        foreach (var dbName in LoginDbFiles)
        {
            var path = Path.Combine(profilePath, dbName);
            if (!File.Exists(path))
            {
                continue;
            }

            hasAnyFile = true;
            var count = ReadLoginDb(path);
            if (count is not null)
            {
                total += count.Value;
                hasAnySuccess = true;
            }
        }

        if (!hasAnyFile)
        {
            return 0;
        }

        return hasAnySuccess ? total : -1;
    }

    private static int? ReadLoginDb(string dbPath)
    {
        if (!File.Exists(dbPath)) return 0;

        var tempPath = Path.Combine(Path.GetTempPath(), $"aite_p_{Guid.NewGuid():N}.db");
        try
        {
            // Simple copy is best for speed and usually handles shared locks fine
            File.Copy(dbPath, tempPath, overwrite: true);

            using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempPath};Mode=ReadOnly;Pooling=False");
            connection.Open();

            using var command = connection.CreateCommand();
            // Check if table exists
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='logins'";
            if (Convert.ToInt32(command.ExecuteScalar()) == 0) return 0;

            try
            {
                command.CommandText = "SELECT COUNT(*) FROM logins WHERE blacklisted_by_user = 0";
                return Convert.ToInt32(command.ExecuteScalar());
            }
            catch
            {
                command.CommandText = "SELECT COUNT(*) FROM logins";
                return Convert.ToInt32(command.ExecuteScalar());
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ReadLoginDb ERROR: {ex.Message}");
            return null;
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private static void CleanupTempFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        for (int i = 0; i < 3; i++)
        {
            try
            {
                File.Delete(path);
                break;
            }
            catch
            {
                System.Threading.Thread.Sleep(100);
            }
        }
    }

    private static double GetDiskSizeMb(string profilePath)
    {
        long totalBytes = 0;
        var stack = new Stack<string>();
        stack.Push(profilePath);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            try
            {
                foreach (var file in Directory.EnumerateFiles(current))
                {
                    try
                    {
                        totalBytes += new FileInfo(file).Length;
                    }
                    catch
                    {
                        // best-effort parity for locked/inaccessible files
                    }
                }

                foreach (var dir in Directory.EnumerateDirectories(current))
                {
                    stack.Push(dir);
                }
            }
            catch
            {
                // best-effort parity for inaccessible branches
            }
        }

        return Math.Round(totalBytes / (1024.0 * 1024.0), 1);
    }

    private static long GetLastLaunchTs(string profilePath)
    {
        long latest = 0;
        foreach (var filename in LastLaunchFiles)
        {
            var path = Path.Combine(profilePath, filename);
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var ts = new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds();
                if (ts > latest)
                {
                    latest = ts;
                }
            }
            catch
            {
                // keep best-effort behavior
            }
        }

        return latest;
    }

    private static string BuildSignature(string profilePath)
    {
        var parts = new List<string>(SignatureFiles.Length);
        foreach (var file in SignatureFiles)
        {
            var path = Path.Combine(profilePath, file);
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    parts.Add("0:0");
                }
                else
                {
                    parts.Add($"{new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeSeconds()}:{info.Length}");
                }
            }
            catch
            {
                parts.Add("0:0");
            }
        }

        return string.Join('|', parts);
    }

    private static string ReadProfileEmail(string profilePath)
    {
        var candidates = new List<string>();

        foreach (var filename in new[] { "Preferences", "Secure Preferences" })
        {
            var path = Path.Combine(profilePath, filename);
            var root = SafeLoadJson(path);
            if (root is null)
            {
                continue;
            }

            var accountInfo = root["account_info"] as JsonArray;
            if (accountInfo is not null)
            {
                foreach (var node in accountInfo)
                {
                    if (node is not JsonObject account)
                    {
                        continue;
                    }

                    var value = account["email"]?.ToString();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        value = account["user_name"]?.ToString();
                    }

                    TryAddEmail(candidates, value);
                }
            }

            var gaia = root["profile"]?["gaia_info"] as JsonObject;
            if (gaia is not null)
            {
                TryAddEmail(candidates, gaia["email"]?.ToString());
            }

            var signin = root["signin"] as JsonObject;
            if (signin is not null)
            {
                TryAddEmail(candidates, signin["allowed_username"]?.ToString());
            }
        }

        return candidates.FirstOrDefault() ?? string.Empty;
    }

    private static void TryAddEmail(List<string> target, string? email)
    {
        var normalized = (email ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        if (!EmailRegex.IsMatch(normalized))
        {
            return;
        }

        if (!target.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            target.Add(normalized);
        }
    }

    private static int GetBookmarksCount(string profilePath)
    {
        var total = 0;
        var failed = false;
        foreach (var filename in BookmarkFiles)
        {
            var path = Path.Combine(profilePath, filename);
            var count = ReadBookmarks(path);
            if (count is null)
            {
                failed = true;
                continue;
            }

            total += count.Value;
        }

        return failed ? -1 : total;
    }

    private static int? ReadBookmarks(string path)
    {
        if (!File.Exists(path))
        {
            return 0;
        }

        try
        {
            var root = SafeLoadJson(path);
            var roots = root?["roots"] as JsonObject;
            if (roots is null)
            {
                return 0;
            }

            var total = 0;
            foreach (var branch in roots)
            {
                if (branch.Value is not JsonObject node)
                {
                    continue;
                }

                total += CountBookmarkUrls(node);
            }

            return total;
        }
        catch
        {
            return null;
        }
    }

    private static int CountBookmarkUrls(JsonObject root)
    {
        var total = 0;
        var stack = new Stack<JsonObject>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            var type = node["type"]?.ToString() ?? string.Empty;
            if (string.Equals(type, "url", StringComparison.Ordinal))
            {
                total++;
                continue;
            }

            if (node["children"] is not JsonArray children)
            {
                continue;
            }

            foreach (var child in children)
            {
                if (child is JsonObject childNode)
                {
                    stack.Push(childNode);
                }
            }
        }

        return total;
    }

    private static JsonObject? SafeLoadJson(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch
        {
            return null;
        }
    }

    private static int CompareFolderSortKey(string leftFolder, string rightFolder)
    {
        var left = FolderSortKey(leftFolder);
        var right = FolderSortKey(rightFolder);
        var group = left.Group.CompareTo(right.Group);
        return group != 0 ? group : left.Index.CompareTo(right.Index);
    }

    private static (int Group, int Index) FolderSortKey(string folder)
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
}
