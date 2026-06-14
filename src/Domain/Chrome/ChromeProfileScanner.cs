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
    private const double DiskSizeCacheTtlSeconds = 86400.0; // 24 hours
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
        bool includeStats = true,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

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
            cancellationToken.ThrowIfCancellationRequested();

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
                .Select(candidate =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return BuildRow(candidate.Folder, candidate.FullPath, names, cache, includeStats);
                })
                .ToList();
        }
        else
        {
            var bag = new ConcurrentBag<ProfileScanRow>();
            var options = new ParallelOptions
            {
                CancellationToken = cancellationToken,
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

        cancellationToken.ThrowIfCancellationRequested();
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

            var name = meta["gaia_name"]?.ToString();
            if (string.IsNullOrWhiteSpace(name))
            {
                name = meta["gaia_given_name"]?.ToString();
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                name = meta["name"]?.ToString();
            }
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
            var name = ReadProfileDisplayName(fullPath);
            if (string.IsNullOrWhiteSpace(name))
            {
                name = fallbackName;
            }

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
                
                // Recompute disk size ONLY if:
                // 1. We don't have it in cache (diskMb < 0)
                // 2. OR it's been more than 24 hours (cacheExpired)
                var shouldRecomputeDisk = diskMb < 0.0 || cacheExpired;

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
            ReadProfileEmailCandidates(path, candidates);
        }

        return candidates.FirstOrDefault() ?? string.Empty;
    }

    private static string ReadProfileDisplayName(string profilePath)
    {
        var candidates = new List<string>();

        foreach (var filename in new[] { "Preferences", "Secure Preferences" })
        {
            var path = Path.Combine(profilePath, filename);
            ReadProfileDisplayNameCandidates(path, candidates);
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

    private static void TryAddDisplayName(List<string> target, string? name)
    {
        var normalized = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return;
        }

        if (EmailRegex.IsMatch(normalized))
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
            var data = ReadSharedFileBytes(path);
            var utf8Reader = new Utf8JsonReader(data);
            var total = 0;

            while (utf8Reader.Read())
            {
                if (utf8Reader.TokenType == JsonTokenType.PropertyName &&
                    utf8Reader.ValueTextEquals("type"))
                {
                    if (utf8Reader.Read() && utf8Reader.TokenType == JsonTokenType.String &&
                        utf8Reader.ValueTextEquals("url"))
                    {
                        total++;
                    }
                }
            }
            
            return total;
        }
        catch
        {
            return null;
        }
    }

    private static JsonObject? SafeLoadJson(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonNode.Parse(ReadSharedFileBytes(path)) as JsonObject;
        }
        catch
        {
            return null;
        }
    }

    private static void ReadProfileEmailCandidates(string path, List<string> candidates)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var data = ReadSharedFileBytes(path);
            var reader = new Utf8JsonReader(data);

            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                if (reader.ValueTextEquals("account_info"))
                {
                    if (!reader.Read())
                    {
                        return;
                    }

                    ReadAccountInfoEmails(ref reader, candidates);
                    continue;
                }

                if (reader.ValueTextEquals("profile"))
                {
                    if (!reader.Read())
                    {
                        return;
                    }

                    ReadProfileSectionEmails(ref reader, candidates);
                    continue;
                }

                if (reader.ValueTextEquals("signin"))
                {
                    if (!reader.Read())
                    {
                        return;
                    }

                    ReadSigninSectionEmails(ref reader, candidates);
                    continue;
                }

                if (!reader.Read())
                {
                    return;
                }

                reader.Skip();
            }
        }
        catch
        {
            // best effort parity with other profile metadata reads
        }
    }

    private static void ReadProfileDisplayNameCandidates(string path, List<string> candidates)
    {
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            var data = ReadSharedFileBytes(path);
            var reader = new Utf8JsonReader(data);

            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                if (reader.ValueTextEquals("account_info"))
                {
                    if (!reader.Read())
                    {
                        return;
                    }

                    ReadAccountInfoDisplayNames(ref reader, candidates);
                    continue;
                }

                if (reader.ValueTextEquals("profile"))
                {
                    if (!reader.Read())
                    {
                        return;
                    }

                    ReadProfileSectionDisplayNames(ref reader, candidates);
                    continue;
                }

                if (!reader.Read())
                {
                    return;
                }

                reader.Skip();
            }
        }
        catch
        {
        }
    }

    private static void ReadAccountInfoEmails(ref Utf8JsonReader reader, List<string> candidates)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            reader.Skip();
            return;
        }

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                reader.Skip();
                continue;
            }

            string? email = null;
            string? userName = null;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                var isEmail = reader.ValueTextEquals("email");
                var isUserName = reader.ValueTextEquals("user_name");

                if (!reader.Read())
                {
                    return;
                }

                if (isEmail && reader.TokenType == JsonTokenType.String)
                {
                    email = reader.GetString();
                }
                else if (isUserName && reader.TokenType == JsonTokenType.String)
                {
                    userName = reader.GetString();
                }
                else
                {
                    reader.Skip();
                }
            }

            TryAddEmail(candidates, email);
            TryAddEmail(candidates, userName);
        }
    }

    private static void ReadAccountInfoDisplayNames(ref Utf8JsonReader reader, List<string> candidates)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            reader.Skip();
            return;
        }

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                reader.Skip();
                continue;
            }

            string? fullName = null;
            string? givenName = null;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                var isFullName = reader.ValueTextEquals("full_name");
                var isGivenName = reader.ValueTextEquals("given_name");
                var isName = reader.ValueTextEquals("name");

                if (!reader.Read())
                {
                    return;
                }

                if ((isFullName || isName) && reader.TokenType == JsonTokenType.String)
                {
                    fullName = reader.GetString();
                }
                else if (isGivenName && reader.TokenType == JsonTokenType.String)
                {
                    givenName = reader.GetString();
                }
                else
                {
                    reader.Skip();
                }
            }

            TryAddDisplayName(candidates, fullName);
            TryAddDisplayName(candidates, givenName);
        }
    }

    private static void ReadProfileSectionEmails(ref Utf8JsonReader reader, List<string> candidates)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();
            return;
        }

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            var isGaiaInfo = reader.ValueTextEquals("gaia_info");
            if (!reader.Read())
            {
                return;
            }

            if (!isGaiaInfo)
            {
                reader.Skip();
                continue;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                reader.Skip();
                continue;
            }

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                var isEmail = reader.ValueTextEquals("email");
                if (!reader.Read())
                {
                    return;
                }

                if (isEmail && reader.TokenType == JsonTokenType.String)
                {
                    TryAddEmail(candidates, reader.GetString());
                }
                else
                {
                    reader.Skip();
                }
            }
        }
    }

    private static void ReadProfileSectionDisplayNames(ref Utf8JsonReader reader, List<string> candidates)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();
            return;
        }

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            var isGaiaInfo = reader.ValueTextEquals("gaia_info");
            if (!reader.Read())
            {
                return;
            }

            if (!isGaiaInfo)
            {
                reader.Skip();
                continue;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                reader.Skip();
                continue;
            }

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject)
                {
                    break;
                }

                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                var isName = reader.ValueTextEquals("name");
                var isFullName = reader.ValueTextEquals("full_name");
                var isGivenName = reader.ValueTextEquals("given_name");

                if (!reader.Read())
                {
                    return;
                }

                if ((isName || isFullName || isGivenName) && reader.TokenType == JsonTokenType.String)
                {
                    TryAddDisplayName(candidates, reader.GetString());
                }
                else
                {
                    reader.Skip();
                }
            }
        }
    }

    private static void ReadSigninSectionEmails(ref Utf8JsonReader reader, List<string> candidates)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();
            return;
        }

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                continue;
            }

            var isAllowedUsername = reader.ValueTextEquals("allowed_username");
            if (!reader.Read())
            {
                return;
            }

            if (isAllowedUsername && reader.TokenType == JsonTokenType.String)
            {
                TryAddEmail(candidates, reader.GetString());
            }
            else
            {
                reader.Skip();
            }
        }
    }

    private static byte[] ReadSharedFileBytes(string path)
    {
        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 4096,
            FileOptions.SequentialScan);

        if (stream.Length <= 0)
        {
            return [];
        }

        using var buffer = stream.Length <= int.MaxValue
            ? new MemoryStream((int)stream.Length)
            : new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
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
