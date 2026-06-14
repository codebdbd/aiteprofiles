using AiteProfiles.Models;
using AiteProfiles.Core.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace AiteProfiles.Views.Components;

public sealed partial class SnippetEditorDialog : ContentDialog
{
    private readonly IReadOnlyList<string> _knownTags;
    private readonly IReadOnlyList<string> _knownUrls;
    private readonly Func<string, (bool Ok, string Normalized)> _urlNormalizer;

    public SnippetEditorDialog(
        IReadOnlyList<string> knownTags,
        IReadOnlyList<string> knownUrls,
        Func<string, (bool Ok, string Normalized)> urlNormalizer,
        Snippet? initialSnippet = null)
    {
        _knownTags = knownTags ?? [];
        _knownUrls = knownUrls ?? [];
        _urlNormalizer = urlNormalizer ?? throw new ArgumentNullException(nameof(urlNormalizer));

        this.InitializeComponent();
        ApplyLocalization();

        Tags = [];
        Urls = [];
        TagsListView.ItemsSource = Tags;
        UrlsListView.ItemsSource = Urls;
        this.PrimaryButtonClick += HandlePrimaryButtonClick;

        if (initialSnippet is not null)
        {
            NameTextBox.Text = initialSnippet.Name ?? string.Empty;
            foreach (var tag in initialSnippet.Tags.Where(static value => !string.IsNullOrWhiteSpace(value)))
            {
                AddTag(tag);
            }

            foreach (var url in initialSnippet.Urls.Where(static value => !string.IsNullOrWhiteSpace(value)))
            {
                AddUrl(url);
            }
        }
    }

    public ObservableCollection<string> Tags { get; }
    public ObservableCollection<string> Urls { get; }
    public Snippet? ResultSnippet { get; private set; }

    private void TagInputTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var query = (sender.Text ?? string.Empty).Trim();
        sender.ItemsSource = _knownTags
            .Where(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(tag => !Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
            .Take(20)
            .ToList();
    }

    private void UrlInputTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var query = (sender.Text ?? string.Empty).Trim();
        sender.ItemsSource = _knownUrls
            .Where(url => url.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(url => !Urls.Contains(url, StringComparer.OrdinalIgnoreCase))
            .Take(20)
            .ToList();
    }

    private void TagInputQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var value = args.ChosenSuggestion as string ?? args.QueryText;
        AddTagsFromInput(value);
        sender.Text = string.Empty;
    }

    private void UrlInputQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var value = args.ChosenSuggestion as string ?? args.QueryText;
        TryAddUrlsFromInput(value);
        sender.Text = string.Empty;
    }

    private void AddTagClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        AddTagsFromInput(TagInputBox.Text);
        TagInputBox.Text = string.Empty;
    }

    private void AddUrlClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        TryAddUrlsFromInput(UrlInputBox.Text);
        UrlInputBox.Text = string.Empty;
    }

    private void RemoveTagClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not Button { Tag: string tag })
        {
            return;
        }

        var existing = Tags.FirstOrDefault(value => string.Equals(value, tag, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            Tags.Remove(existing);
        }
    }

    private void RemoveUrlClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not Button { Tag: string url })
        {
            return;
        }

        var existing = Urls.FirstOrDefault(value => string.Equals(value, url, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            Urls.Remove(existing);
        }
    }

    private void AddTagsFromInput(string? rawTags)
    {
        foreach (var tag in SplitUserInput(rawTags))
        {
            AddTag(tag);
        }
    }

    private void AddTag(string? rawTag)
    {
        var tag = (rawTag ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        var normalized = tag.ToLowerInvariant();
        if (Tags.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Tags.Add(normalized);
    }

    private void AddUrl(string url)
    {
        if (Urls.Contains(url, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Urls.Add(url);
    }

    private void TryAddUrlsFromInput(string? rawUrls)
    {
        foreach (var url in SplitUserInput(rawUrls))
        {
            TryAddUrl(url);
        }
    }

    private void TryAddUrl(string? rawUrl)
    {
        var candidate = (rawUrl ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return;
        }

        var normalized = _urlNormalizer(candidate);
        if (!normalized.Ok)
        {
            return;
        }

        AddUrl(normalized.Normalized);
    }

    private static IEnumerable<string> SplitUserInput(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return [];
        }

        var chunks = rawInput
            .Split(['|', ',', ';', '\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        return chunks.Length == 0 ? [rawInput.Trim()] : chunks;
    }

    private void HandlePrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        _ = sender;
        var name = (NameTextBox.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name) || Urls.Count == 0)
        {
            args.Cancel = true;
            return;
        }

        ResultSnippet = new Snippet
        {
            Name = name,
            Tags = [.. Tags],
            Urls = [.. Urls],
        };
    }

    private void ApplyLocalization()
    {
        Title = AppText.Get("SnippetEditor.Title");
        PrimaryButtonText = AppText.Get("Common.Save");
        CloseButtonText = AppText.Get("Common.Cancel");
        LinkNameHeaderText.Text = AppText.Get("SnippetEditor.LinkName");
        NameTextBox.PlaceholderText = AppText.Get("SnippetEditor.LinkNamePlaceholder");
        CategoriesHeaderText.Text = AppText.Get("SnippetEditor.Categories");
        TagInputBox.PlaceholderText = AppText.Get("SnippetEditor.TagsPlaceholder");
        AddTagButton.Content = AppText.Get("SnippetEditor.Add");
        CurrentTagsHeaderText.Text = AppText.Get("SnippetEditor.CurrentTags");
        UrlsHeaderText.Text = AppText.Get("SnippetEditor.Urls");
        UrlInputBox.PlaceholderText = "https://...";
        AddUrlButton.Content = AppText.Get("SnippetEditor.Add");
        LaunchUrlsHeaderText.Text = AppText.Get("SnippetEditor.UrlsHeader");
    }
}
