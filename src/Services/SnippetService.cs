using AiteProfiles.Models;
using AiteProfiles.Core.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Windows.Storage;

namespace AiteProfiles.Services;

public sealed class SnippetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly ILogger<SnippetService> _logger;
    private readonly string _snippetsPath;

    public SnippetService(ILogger<SnippetService> logger)
    {
        _logger = logger;
        _snippetsPath = ResolveSnippetsPath();
    }

    public async Task<IReadOnlyList<Snippet>> LoadAsync()
    {
        try
        {
            if (!File.Exists(_snippetsPath))
            {
                return [];
            }

            var json = await File.ReadAllTextAsync(_snippetsPath, Encoding.UTF8).ConfigureAwait(false);
            var data = JsonSerializer.Deserialize<List<Snippet>>(json, JsonOptions) ?? [];
            return NormalizeSnippets(data);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load snippets file.");
            return [];
        }
    }

    public async Task SaveAsync(IReadOnlyList<Snippet> snippets)
    {
        var normalized = NormalizeSnippets(snippets);
        Directory.CreateDirectory(Path.GetDirectoryName(_snippetsPath)!);
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        await File.WriteAllTextAsync(_snippetsPath, json, Encoding.UTF8).ConfigureAwait(false);
    }

    public bool TryParseCommand(string input, out Snippet snippet)
    {
        snippet = new Snippet();
        var raw = NormalizePart(input);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var parts = raw.Split(':', 3, StringSplitOptions.None);
        if (parts.Length == 3)
        {
            var tags = ParseTags(parts[0]);
            var name = NormalizePart(parts[1]);
            var urls = ParseUrls(parts[2]);
            if (tags.Count == 0 || string.IsNullOrWhiteSpace(name) || urls.Count == 0)
            {
                return false;
            }

            snippet = new Snippet
            {
                Name = name,
                Tags = tags,
                Urls = urls,
            };
            return true;
        }

        return false;
    }

    public bool TryParseDirectUrls(string input, out List<string> urls)
    {
        urls = ParseUrls(input);
        return urls.Count > 0;
    }

    public bool TryNormalizeUrl(string rawInput, out string normalizedUrl)
    {
        return TryNormalizeAndValidateUrl(rawInput, out normalizedUrl);
    }

    public IReadOnlyList<Snippet> ParseImportLines(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return [];
        }

        var parsed = new List<Snippet>();
        var lines = content.Split(["\r\n", "\n"], StringSplitOptions.None);
        foreach (var line in lines)
        {
            try
            {
                if (TryParseCommand(line, out var snippet))
                {
                    parsed.Add(snippet);
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Skipping malformed snippet line.");
            }
        }

        return NormalizeSnippets(parsed);
    }

    public string BuildTextExport(IReadOnlyList<Snippet> snippets)
    {
        var normalized = NormalizeSnippets(snippets);
        var sb = new StringBuilder();
        foreach (var snippet in normalized)
        {
            var tag = snippet.Tags.Count > 0 ? snippet.Tags[0] : "misc";
            sb.Append(tag);
            sb.Append(':');
            sb.Append(snippet.Name);
            sb.Append(':');
            sb.Append(string.Join('|', snippet.Urls));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    public string BuildJsonExport(IReadOnlyList<Snippet> snippets)
    {
        var normalized = NormalizeSnippets(snippets);
        return JsonSerializer.Serialize(normalized, JsonOptions);
    }

    public static IReadOnlyList<Snippet> NormalizeSnippets(IEnumerable<Snippet> snippets)
    {
        var map = new Dictionary<string, Snippet>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in snippets)
        {
            var name = NormalizePart(item.Name);
            var tags = ParseTags(string.Join(',', item.Tags ?? []));
            var urls = ParseUrls(string.Join('|', item.Urls ?? []));
            if (string.IsNullOrWhiteSpace(name) || urls.Count == 0)
            {
                continue;
            }

            if (tags.Count == 0)
            {
                tags = ["misc"];
            }

            var normalized = new Snippet
            {
                Name = name,
                Tags = tags,
                Urls = urls,
            };

            var key = $"{normalized.Name}|{string.Join('|', normalized.Urls)}";
            map[key] = normalized;
        }

        return map.Values
            .OrderBy(static x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> ParseTags(string value)
    {
        return (value ?? string.Empty)
            .Split([',', ';', '|', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizePart)
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Select(static x => x.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static List<string> ParseUrls(string value)
    {
        var list = new List<string>();
        foreach (var part in (value ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = NormalizePart(part);
            if (TryNormalizeAndValidateUrl(candidate, out var normalizedUrl))
            {
                list.Add(normalizedUrl);
            }
        }

        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool TryNormalizeAndValidateUrl(string rawInput, out string normalizedUrl)
    {
        normalizedUrl = string.Empty;
        var candidate = NormalizePart(rawInput);
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        if (!candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            candidate = $"https://{candidate}";
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var host = uri.Host ?? string.Empty;
        if (!IsLaunchableHost(host))
        {
            return false;
        }

        normalizedUrl = uri.ToString();
        return true;
    }

    private static bool IsLaunchableHost(string host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (IPAddress.TryParse(host, out _))
        {
            return true;
        }

        return host.Contains('.', StringComparison.Ordinal);
    }

    private static string NormalizePart(string value)
    {
        return (value ?? string.Empty).Trim(' ', '\t', '\r', '\n');
    }

    private static string ResolveSnippetsPath()
    {
        try
        {
            var localFolder = ApplicationData.Current.LocalFolder.Path;
            if (!string.IsNullOrWhiteSpace(localFolder))
            {
                return Path.Combine(localFolder, "snippets.json");
            }
        }
        catch
        {
            // Fallback for environments where WinRT ApplicationData is unavailable.
        }

        return Path.Combine(AppConfig.AppDataDir, "snippets.json");
    }
}
