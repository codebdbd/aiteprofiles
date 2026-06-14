using AiteProfiles.Models;
using AiteProfiles.Core.Localization;
using AiteProfiles.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace AiteProfiles.ViewModels;

public sealed partial class TerminalViewModel : ObservableObject
{
    private readonly SnippetService _snippetService;
    private readonly QuickLinkSelectionService _quickLinkSelectionService;
    private readonly ILogger<TerminalViewModel> _logger;
    private readonly object _loadSync = new();
    private readonly List<Snippet> _snippets = [];
    private bool _loaded;
    private Task? _loadTask;

    public TerminalViewModel(
        SnippetService snippetService,
        QuickLinkSelectionService quickLinkSelectionService,
        ILogger<TerminalViewModel> logger)
    {
        _snippetService = snippetService;
        _quickLinkSelectionService = quickLinkSelectionService;
        _logger = logger;
        Suggestions = [];
    }

    public ObservableCollection<TerminalSuggestionItem> Suggestions { get; }
    public event Action<string, string>? DialogRequested;

    [ObservableProperty]
    private string terminalText = string.Empty;

    [ObservableProperty]
    private bool remember;

    [ObservableProperty]
    private TerminalSuggestionItem? selectedSuggestion;

    public async Task EnsureLoadedAsync()
    {
        Task loadTask;
        lock (_loadSync)
        {
            if (_loaded)
            {
                return;
            }

            _loadTask ??= LoadInitialAsync();
            loadTask = _loadTask;
        }

        await loadTask;
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        _snippets.Clear();
        var loaded = await _snippetService.LoadAsync();
        _snippets.AddRange(loaded);
        RebuildSuggestions(TerminalText);
    }

    public void UpdateSuggestions(string query)
    {
        TerminalText = query ?? string.Empty;
        _quickLinkSelectionService.UpdatePreparedText(TerminalText);
        RebuildSuggestions(TerminalText);
    }

    public void ChooseSuggestion(object? selected)
    {
        SelectedSuggestion = selected as TerminalSuggestionItem;
        if (SelectedSuggestion is not null)
        {
            TerminalText = SelectedSuggestion.PrimaryUrl;
            _quickLinkSelectionService.UpdatePreparedText(TerminalText);
        }
    }

    public string GetRememberedUrlOrEmpty()
    {
        return _quickLinkSelectionService.GetLastLaunchedText();
    }

    public async Task SubmitAsync(string? query, object? chosenSuggestion)
    {
        var candidate = (query ?? string.Empty).Trim();
        _quickLinkSelectionService.UpdatePreparedText(candidate);
        var chosen = chosenSuggestion as TerminalSuggestionItem ?? SelectedSuggestion;
        if (!TryResolveSnippet(candidate, chosen?.Snippet, out var snippet, out var shouldSaveToDatabase))
        {
            return;
        }

        try
        {
            if (shouldSaveToDatabase)
            {
                await AddOrUpdateSnippetAsync(snippet);
            }

            _quickLinkSelectionService.SetActiveSnippet(snippet);
            var canonicalText = snippet.Urls.FirstOrDefault() ?? candidate;
            TerminalText = canonicalText;
            _quickLinkSelectionService.UpdatePreparedText(canonicalText);
            RebuildSuggestions(TerminalText);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Smart Terminal launch failed.");
            DialogRequested?.Invoke(AppText.Get("SmartTerminal.Title"), ex.Message);
        }
    }

    public async Task ImportTextAsync(string content)
    {
        var imported = _snippetService.ParseImportLines(content);
        if (imported.Count == 0)
        {
            return;
        }

        var merged = SnippetService.NormalizeSnippets(_snippets.Concat(imported)).ToList();
        _snippets.Clear();
        _snippets.AddRange(merged);
        await _snippetService.SaveAsync(_snippets);
        RebuildSuggestions(TerminalText);
    }

    public async Task<bool> SetLockStateAsync(bool lockEnabled, string currentInput)
    {
        Remember = lockEnabled;
        _quickLinkSelectionService.SetRememberEnabled(lockEnabled);
        if (!lockEnabled)
        {
            _quickLinkSelectionService.Clear();
            _quickLinkSelectionService.UpdatePreparedText(string.Empty);
            return true;
        }

        var candidate = (currentInput ?? string.Empty).Trim();
        if (!TryResolveSnippet(candidate, null, out var snippet, out var shouldSaveToDatabase))
        {
            return false;
        }

        if (shouldSaveToDatabase)
        {
            await AddOrUpdateSnippetAsync(snippet);
        }

        TerminalText = candidate;
        _quickLinkSelectionService.SetActiveSnippet(snippet);
        _quickLinkSelectionService.UpdatePreparedText(TerminalText);
        RebuildSuggestions(TerminalText);
        return true;
    }

    public void ApplyPostLaunchInput(string newText)
    {
        TerminalText = newText ?? string.Empty;
        _quickLinkSelectionService.UpdatePreparedText(TerminalText);
        RebuildSuggestions(TerminalText);
    }

    public string BuildExportText() => _snippetService.BuildTextExport(_snippets);

    public string BuildExportJson() => _snippetService.BuildJsonExport(_snippets);

    public IReadOnlyList<string> GetKnownTags()
    {
        return _snippets
            .SelectMany(static snippet => snippet.Tags)
            .Where(static tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static tag => tag, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<string> GetKnownUrls()
    {
        return _snippets
            .SelectMany(static snippet => snippet.Urls)
            .Where(static url => !string.IsNullOrWhiteSpace(url))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static url => url, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool TryNormalizeUrl(string rawInput, out string normalizedUrl)
    {
        return _snippetService.TryNormalizeUrl(rawInput, out normalizedUrl);
    }

    public bool TryResolveCurrentSnippetForEdit(string currentInput, out Snippet snippet)
    {
        snippet = new Snippet();
        var chosen = SelectedSuggestion?.Snippet;
        if (TryResolveSnippet((currentInput ?? string.Empty).Trim(), chosen, out var resolved, out _))
        {
            snippet = CloneSnippet(resolved);
            return true;
        }

        var active = _quickLinkSelectionService.GetActiveSnippet();
        if (active is not null && active.Urls.Count > 0)
        {
            snippet = CloneSnippet(active);
            return true;
        }

        return false;
    }

    public async Task SaveSnippetFromEditorAsync(Snippet editedSnippet, Snippet? originalSnippet = null)
    {
        var candidates = new List<Snippet>(_snippets.Count + 1);
        foreach (var existing in _snippets)
        {
            if (originalSnippet is not null && SnippetEquals(existing, originalSnippet))
            {
                continue;
            }

            candidates.Add(existing);
        }

        candidates.Add(editedSnippet);
        var merged = SnippetService.NormalizeSnippets(candidates).ToList();
        _snippets.Clear();
        _snippets.AddRange(merged);
        await _snippetService.SaveAsync(_snippets);
        RebuildSuggestions(TerminalText);
    }

    private async Task LoadInitialAsync()
    {
        try
        {
            await RefreshAsync();
            lock (_loadSync)
            {
                _loaded = true;
            }
        }
        catch
        {
            lock (_loadSync)
            {
                _loadTask = null;
            }

            throw;
        }
    }

    private Snippet? SearchTopMatch(string query)
    {
        var normalized = (query ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }

        return RankSnippets(normalized)
            .Select(static x => x.Snippet)
            .FirstOrDefault();
    }

    private void RebuildSuggestions(string query)
    {
        Suggestions.Clear();
        var ranked = RankSnippets((query ?? string.Empty).Trim().ToLowerInvariant());
        foreach (var item in ranked.Take(50))
        {
            Suggestions.Add(new TerminalSuggestionItem(item.Snippet));
        }
    }

    private IEnumerable<(Snippet Snippet, int Rank)> RankSnippets(string query)
    {
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
        {
            return _snippets
                .OrderBy(static x => x.Name, StringComparer.OrdinalIgnoreCase)
                .Where(x => emitted.Add(BuildSnippetKey(x)))
                .Select(static x => (x, 0));
        }

        var ranked = new List<(Snippet Snippet, int Rank)>();
        foreach (var snippet in _snippets)
        {
            var tagsHit = snippet.Tags.Any(tag => tag.Contains(query, StringComparison.Ordinal));
            var nameHit = snippet.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
            var urlHit = snippet.Urls.Any(url => url.Contains(query, StringComparison.OrdinalIgnoreCase));

            if (tagsHit)
            {
                ranked.Add((snippet, 0));
                continue;
            }

            if (nameHit)
            {
                ranked.Add((snippet, 1));
                continue;
            }

            if (urlHit)
            {
                ranked.Add((snippet, 2));
            }
        }

        return ranked
            .OrderBy(static x => x.Rank)
            .ThenBy(static x => x.Snippet.Name, StringComparer.OrdinalIgnoreCase)
            .Where(x => emitted.Add(BuildSnippetKey(x.Snippet)));
    }

    private async Task AddOrUpdateSnippetAsync(Snippet snippet)
    {
        var merged = SnippetService.NormalizeSnippets(_snippets.Append(snippet)).ToList();
        _snippets.Clear();
        _snippets.AddRange(merged);
        await _snippetService.SaveAsync(_snippets);
    }

    private bool TryBuildDirectUrlOrGroupSnippet(string input, out Snippet snippet)
    {
        snippet = new Snippet();
        if (!_snippetService.TryParseDirectUrls(input, out var urls))
        {
            return false;
        }

        snippet = new Snippet
        {
            Name = urls.Count == 1 ? AppText.Get("Snippet.Direct") : AppText.Get("Snippet.Group"),
            Tags = [],
            Urls = urls,
        };
        return true;
    }

    private bool TryResolveSnippet(
        string candidate,
        Snippet? chosenSnippet,
        out Snippet snippet,
        out bool shouldSaveToDatabase)
    {
        snippet = new Snippet();
        shouldSaveToDatabase = false;

        if (chosenSnippet is not null)
        {
            snippet = chosenSnippet;
            return true;
        }

        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        if (_snippetService.TryParseCommand(candidate, out snippet))
        {
            shouldSaveToDatabase = true;
            return true;
        }

        if (TryBuildDirectUrlOrGroupSnippet(candidate, out snippet))
        {
            return true;
        }

        var fallback = SearchTopMatch(candidate);
        if (fallback is null)
        {
            return false;
        }

        snippet = fallback;
        return true;
    }

    private static string BuildSnippetKey(Snippet snippet)
    {
        return $"{snippet.Name}|{string.Join('|', snippet.Urls)}";
    }

    private static Snippet CloneSnippet(Snippet source)
    {
        return new Snippet
        {
            Name = source.Name,
            Tags = [.. source.Tags],
            Urls = [.. source.Urls],
        };
    }

    private static bool SnippetEquals(Snippet left, Snippet right)
    {
        if (!string.Equals(left.Name, right.Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (left.Tags.Count != right.Tags.Count || left.Urls.Count != right.Urls.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Tags.Count; i++)
        {
            if (!string.Equals(left.Tags[i], right.Tags[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        for (var i = 0; i < left.Urls.Count; i++)
        {
            if (!string.Equals(left.Urls[i], right.Urls[i], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}

public sealed class TerminalSuggestionItem
{
    public TerminalSuggestionItem(Snippet snippet)
    {
        Snippet = snippet;
    }

    public Snippet Snippet { get; }
    public string Name => Snippet.Name;
    public string PrimaryUrl => Snippet.Urls.FirstOrDefault() ?? string.Empty;
    public string TagsDisplay => string.Join(", ", Snippet.Tags);

    public override string ToString()
    {
        return PrimaryUrl;
    }
}
