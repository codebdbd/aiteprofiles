using AiteProfiles.Core.Configuration;
using AiteProfiles.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AiteProfiles.Services;

public sealed class QuickLinkSelectionService
{
    private readonly object _sync = new();
    private readonly string _lastLaunchPath = Path.Combine(AppConfig.AppDataDir, "terminal_last_launch.json");
    private Snippet? _activeSnippet;
    private Snippet? _lastLaunchedSnippet;
    private string _preparedText = string.Empty;
    private bool _rememberEnabled;

    public Snippet? GetActiveSnippet()
    {
        lock (_sync)
        {
            return _activeSnippet is null ? null : Clone(_activeSnippet);
        }
    }

    public void SetActiveSnippet(Snippet snippet)
    {
        ArgumentNullException.ThrowIfNull(snippet);
        lock (_sync)
        {
            _activeSnippet = Clone(snippet);
        }
    }

    public void UpdatePreparedText(string preparedText)
    {
        lock (_sync)
        {
            _preparedText = (preparedText ?? string.Empty).Trim();
        }
    }

    public string GetPreparedText()
    {
        lock (_sync)
        {
            return _preparedText;
        }
    }

    public void SetRememberEnabled(bool rememberEnabled)
    {
        lock (_sync)
        {
            _rememberEnabled = rememberEnabled;
        }
    }

    public bool GetRememberEnabled()
    {
        lock (_sync)
        {
            return _rememberEnabled;
        }
    }

    public string MarkLaunched(Snippet snippet)
    {
        ArgumentNullException.ThrowIfNull(snippet);
        lock (_sync)
        {
            _lastLaunchedSnippet = Clone(snippet);
            var launchText = BuildLaunchText(snippet);
            TryPersistLastLaunchedSnippet(new LastLaunchRecord
            {
                Text = launchText,
                Urls = [.. snippet.Urls],
            });

            if (_rememberEnabled)
            {
                if (string.IsNullOrWhiteSpace(_preparedText))
                {
                    _preparedText = launchText;
                }

                return _preparedText;
            }

            _preparedText = string.Empty;
            _activeSnippet = null;
            return string.Empty;
        }
    }

    public Snippet? GetLastLaunchedSnippet()
    {
        lock (_sync)
        {
            if (_lastLaunchedSnippet is not null)
            {
                return Clone(_lastLaunchedSnippet);
            }

            _lastLaunchedSnippet = TryReadLastLaunchedSnippet();
            return _lastLaunchedSnippet is null ? null : Clone(_lastLaunchedSnippet);
        }
    }

    public string GetLastLaunchedPrimaryUrl()
    {
        var snippet = GetLastLaunchedSnippet();
        if (snippet is null || snippet.Urls.Count == 0)
        {
            return string.Empty;
        }

        return snippet.Urls[0];
    }

    public string GetLastLaunchedText()
    {
        lock (_sync)
        {
            if (_lastLaunchedSnippet is not null)
            {
                return BuildLaunchText(_lastLaunchedSnippet);
            }

            var record = TryReadLastLaunchRecord();
            if (!string.IsNullOrWhiteSpace(record?.Text))
            {
                return record.Text;
            }

            return string.Empty;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _activeSnippet = null;
        }
    }

    private static Snippet Clone(Snippet snippet)
    {
        return new Snippet
        {
            Name = snippet.Name,
            Tags = [.. snippet.Tags],
            Urls = [.. snippet.Urls],
        };
    }

    private static string BuildLaunchText(Snippet snippet)
    {
        if (snippet.Urls.Count == 0)
        {
            return string.Empty;
        }

        return string.Join('|', snippet.Urls);
    }

    private void TryPersistLastLaunchedSnippet(LastLaunchRecord record)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_lastLaunchPath)!);
            var json = JsonSerializer.Serialize(record);
            File.WriteAllText(_lastLaunchPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Persist failed: {ex.GetType().Name}");
        }
    }

    private Snippet? TryReadLastLaunchedSnippet()
    {
        try
        {
            var record = TryReadLastLaunchRecord();
            if (record is null)
            {
                return null;
            }

            if (record.Urls.Count == 0)
            {
                return null;
            }

            return new Snippet
            {
                Name = "remember",
                Tags = ["remember"],
                Urls = [.. record.Urls],
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Read snippet failed: {ex.GetType().Name}");
            return null;
        }
    }

    private LastLaunchRecord? TryReadLastLaunchRecord()
    {
        try
        {
            if (!File.Exists(_lastLaunchPath))
            {
                return null;
            }

            var json = File.ReadAllText(_lastLaunchPath);
            var parsed = JsonSerializer.Deserialize<LastLaunchRecord>(json);
            if (parsed is null)
            {
                return TryReadLegacySnippetRecord(json);
            }

            if (parsed.Urls.Count == 0 && !string.IsNullOrWhiteSpace(parsed.Text))
            {
                parsed.Urls = [parsed.Text];
            }

            return parsed;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Read record failed: {ex.GetType().Name}");
            return null;
        }
    }

    private static LastLaunchRecord? TryReadLegacySnippetRecord(string json)
    {
        try
        {
            var legacy = JsonSerializer.Deserialize<Snippet>(json);
            if (legacy is null || legacy.Urls.Count == 0)
            {
                return null;
            }

            return new LastLaunchRecord
            {
                Text = string.Join('|', legacy.Urls),
                Urls = [.. legacy.Urls],
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Read legacy failed: {ex.GetType().Name}");
            return null;
        }
    }

    private sealed class LastLaunchRecord
    {
        public string Text { get; set; } = string.Empty;
        public List<string> Urls { get; set; } = [];
    }
}
