using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections;
using Windows.Foundation;
using Microsoft.UI.Xaml.Controls.Primitives;
using AiteProfiles.Core.Localization;

namespace AiteProfiles.Views.Components;

public sealed partial class QuickLinkBar : UserControl
{
    public QuickLinkBar()
    {
        this.InitializeComponent();
        ApplyLocalization();
    }

    public object? SuggestionsSource
    {
        get => TerminalInputBox.ItemsSource;
        set => TerminalInputBox.ItemsSource = value as IEnumerable;
    }

    public string InputText
    {
        get => TerminalInputBox.Text;
        set => TerminalInputBox.Text = value ?? string.Empty;
    }

    public bool IsInputEnabled
    {
        get => TerminalInputBox.IsEnabled;
        set => TerminalInputBox.IsEnabled = value;
    }

    public bool IsInputFocused => TerminalInputBox.FocusState != FocusState.Unfocused;

    public bool IsRememberChecked
    {
        get => TerminalRememberToggleButton.IsChecked ?? false;
        set => TerminalRememberToggleButton.IsChecked = value;
    }

    public bool IsRememberEnabled
    {
        get => TerminalRememberToggleButton.IsEnabled;
        set => TerminalRememberToggleButton.IsEnabled = value;
    }

    public bool IsRotationChecked
    {
        get => RotationToggleButton.IsChecked ?? false;
        set => RotationToggleButton.IsChecked = value;
    }

    public bool IsRotationEnabled
    {
        get => RotationToggleButton.IsEnabled;
        set => RotationToggleButton.IsEnabled = value;
    }

    public event KeyEventHandler? InputKeyDown;
    public event TypedEventHandler<AutoSuggestBox, AutoSuggestBoxQuerySubmittedEventArgs>? QuerySubmitted;
    public event TypedEventHandler<AutoSuggestBox, AutoSuggestBoxSuggestionChosenEventArgs>? SuggestionChosen;
    public event TypedEventHandler<AutoSuggestBox, AutoSuggestBoxTextChangedEventArgs>? InputTextChanged;
    public event RoutedEventHandler? RememberChanged;
    public event RoutedEventHandler? RotationChanged;
    public event RoutedEventHandler? AddClicked;
    public event RoutedEventHandler? EditClicked;
    public event RoutedEventHandler? ImportClicked;
    public event RoutedEventHandler? ExportClicked;
    public event RoutedEventHandler? SettingsClicked;
    public event RoutedEventHandler? RefreshClicked;
    public event RoutedEventHandler? StartClicked;

    private void HandleInputKeyDown(object sender, KeyRoutedEventArgs e) => InputKeyDown?.Invoke(sender, e);
    private void HandleQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => QuerySubmitted?.Invoke(sender, args);
    private void HandleSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args) => SuggestionChosen?.Invoke(sender, args);
    private void HandleTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => InputTextChanged?.Invoke(sender, args);
    private void HandleRememberChanged(object sender, RoutedEventArgs e) => RememberChanged?.Invoke(sender, e);
    private void HandleRotationChanged(object sender, RoutedEventArgs e) => RotationChanged?.Invoke(sender, e);
    private void HandleAddClicked(object sender, RoutedEventArgs e) => AddClicked?.Invoke(sender, e);
    private void HandleEditClicked(object sender, RoutedEventArgs e) => EditClicked?.Invoke(sender, e);
    private void HandleImportClicked(object sender, RoutedEventArgs e) => ImportClicked?.Invoke(sender, e);
    private void HandleExportClicked(object sender, RoutedEventArgs e) => ExportClicked?.Invoke(sender, e);
    private void HandleSettingsClicked(object sender, RoutedEventArgs e) => SettingsClicked?.Invoke(sender, e);
    private void HandleRefreshClicked(object sender, RoutedEventArgs e) => RefreshClicked?.Invoke(sender, e);
    private void HandleStartClick(object sender, RoutedEventArgs e) => StartClicked?.Invoke(sender, e);

    public void SetStartButtonText(string text, string? tooltip = null)
    {
        StartButton.Content = text;
        if (tooltip != null)
        {
            ToolTipService.SetToolTip(StartButton, new ToolTip { Content = tooltip });
        }
    }

    public void SetInputStateVisual(bool isLocked, bool isRotation)
    {
        // We can find the internal border of the AutoSuggestBox if we need more complex styling
        // For now, let's update the backdrop or side indicator if needed
    }

    public bool FocusInput() => TerminalInputBox.Focus(FocusState.Programmatic);

    public void SetRememberVisual(string glyph, Brush background, string tooltip)
    {
        TerminalRememberIcon.Glyph = glyph;
        TerminalRememberToggleButton.Background = background;
        ToolTipService.SetToolTip(TerminalRememberToggleButton, new ToolTip { Content = tooltip });
    }

    public void SetRotationVisual(Brush background, string tooltip)
    {
        RotationToggleButton.Background = background;
        ToolTipService.SetToolTip(RotationToggleButton, new ToolTip { Content = tooltip });
    }

    private void ApplyLocalization()
    {
        TerminalInputBox.PlaceholderText = AppText.Get("QuickLink.Placeholder");
        ToolTipService.SetToolTip(LockedStatusIcon, AppText.Get("QuickLink.Status.Locked"));
        ToolTipService.SetToolTip(RotationStatusIcon, AppText.Get("QuickLink.Status.Rotation"));
        ToolTipService.SetToolTip(TerminalRememberToggleButton, AppText.Get("QuickLink.Tooltip.Lock"));
        ToolTipService.SetToolTip(RotationToggleButton, AppText.Get("QuickLink.Tooltip.Rotation"));
        ToolTipService.SetToolTip(ManageLinksButton, AppText.Get("QuickLink.Tooltip.Manage"));
        AddLinkMenuItem.Text = AppText.Get("QuickLink.Menu.Add");
        EditSelectedMenuItem.Text = AppText.Get("QuickLink.Menu.Edit");
        ImportMenuItem.Text = AppText.Get("QuickLink.Menu.Import");
        ExportMenuItem.Text = AppText.Get("QuickLink.Menu.Export");
        SettingsMenuItem.Text = AppText.Get("QuickLink.Menu.Settings");
        SetStartButtonText(AppText.Get("QuickLink.Start"), AppText.Get("QuickLink.StartTooltip"));
    }
}
