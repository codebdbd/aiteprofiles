using AiteProfiles.Core.Configuration;
using AiteProfiles.Core.Design;
using AiteProfiles.Core.Localization;
using AiteProfiles.Models;
using AiteProfiles.ViewModels;
using AiteProfiles.Views.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;
using WinRT.Interop;

namespace AiteProfiles.Views.Pages;

public sealed partial class MainPage : Page
{
    public MainViewModel ViewModel { get; }
    public TerminalViewModel? TerminalViewModel { get; private set; }
    public FrameworkElement DragRegionHostElement => DragRegionHost;
    private Task? _terminalLoadTask;

    public MainPage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<MainViewModel>();
        this.DataContext = ViewModel;
        ViewModel.FilteredProfiles.CollectionChanged += HandleFilteredProfilesCollectionChanged;

        ViewModel.DialogRequested += ShowDialog;
        ViewModel.HideWindowRequested += HandleHideWindowRequested;
        ViewModel.InitialLoadCompleted += HandleInitialLoadCompleted;
        ViewModel.FocusTableRequested += FocusProfilesTable;
        ViewModel.QuickLinkPostLaunchInputRequested += HandleQuickLinkPostLaunchInputRequested;

        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;

        QuickLinkBar.InputKeyDown += TerminalInputKeyDown;
        QuickLinkBar.QuerySubmitted += TerminalQuerySubmitted;
        QuickLinkBar.SuggestionChosen += TerminalSuggestionChosen;
        QuickLinkBar.InputTextChanged += TerminalTextChanged;
        QuickLinkBar.RememberChanged += TerminalRememberChanged;
        QuickLinkBar.RotationChanged += RotationToggleChanged;
        QuickLinkBar.AddClicked += TerminalAddClicked;
        QuickLinkBar.EditClicked += TerminalEditClicked;
        QuickLinkBar.ImportClicked += TerminalImportClicked;
        QuickLinkBar.ExportClicked += TerminalExportClicked;
        QuickLinkBar.SettingsClicked += OpenSettingsClicked;
        QuickLinkBar.RefreshClicked += TerminalRefreshClicked;

        TabsBar.AllTabClick += AllTabClicked;
        TabsBar.FavoritesTabClick += FavoritesTabClicked;
        TabsBar.FarmTabClick += FarmTabClicked;
        TabsBar.ScanClick += ScanClicked;

        ProfilesGrid.SelectionChanged += ProfilesSelectionChanged;
        ProfilesGrid.ProfileHeaderClicked += ProfileHeaderClicked;
        ProfilesGrid.TimeHeaderClicked += TimeHeaderClicked;
        ProfilesGrid.GridRightTapped += ProfilesListRightTapped;
        ProfilesGrid.GridDoubleTapped += ProfilesDoubleTapped;
        ProfilesGrid.GridKeyDown += ProfilesListKeyDown;
        ProfilesGrid.SelectAllClicked += SelectAllProfilesCheckBoxClicked;
        ProfilesGrid.ProfileCheckBoxClicked += ProfileCheckBoxClicked;
        ProfilesGrid.FavoriteCategoryClicked += FavoriteCategoryClicked;
        ProfilesGrid.FarmCategoryClicked += FarmCategoryClicked;
        ProfilesGrid.TagsClicked += TagsClicked;
        ProfilesGrid.ContextMenuOpening += ContextFlyoutOpening;
        ProfilesGrid.ContextMenuClosed += ContextFlyoutClosed;
        ProfilesGrid.MenuOpenClicked += MenuOpenClicked;
        ProfilesGrid.MenuOpenSelectedClicked += MenuOpenSelectedClicked;
        ProfilesGrid.MenuIncognitoClicked += MenuIncognitoClicked;
        ProfilesGrid.MenuEditTagsClicked += MenuEditTagsClicked;
        ProfilesGrid.MenuManageCategoriesClicked += MenuManageCategoriesClicked;
        ProfilesGrid.MenuGeminiClicked += MenuGeminiClicked;
        ProfilesGrid.MenuGmailClicked += MenuGmailClicked;
        ProfilesGrid.MenuDriveClicked += MenuDriveClicked;
        ProfilesGrid.MenuAccountClicked += MenuAccountClicked;
        ProfilesGrid.MenuComposeClicked += MenuComposeClicked;
        ProfilesGrid.MenuCopyEmailClicked += MenuCopyEmailClicked;
        ProfilesGrid.MenuOpenFolderClicked += MenuOpenFolderClicked;
        ProfilesGrid.MenuCreateProfileClicked += MenuCreateProfileClicked;

        UpdateTerminalRememberButtonVisual(false);
        UpdateTerminalRememberAvailability();
        SyncRotationAvailability(false);
        UpdateCategoryTabs(ProfileCategoryTab.All);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        HandleInitialLoadCompleted();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.DialogRequested -= ShowDialog;
        ViewModel.HideWindowRequested -= HandleHideWindowRequested;
        ViewModel.InitialLoadCompleted -= HandleInitialLoadCompleted;
        ViewModel.FocusTableRequested -= FocusProfilesTable;
        ViewModel.QuickLinkPostLaunchInputRequested -= HandleQuickLinkPostLaunchInputRequested;
        ViewModel.FilteredProfiles.CollectionChanged -= HandleFilteredProfilesCollectionChanged;
        QuickLinkBar.InputKeyDown -= TerminalInputKeyDown;
        QuickLinkBar.QuerySubmitted -= TerminalQuerySubmitted;
        QuickLinkBar.SuggestionChosen -= TerminalSuggestionChosen;
        QuickLinkBar.InputTextChanged -= TerminalTextChanged;
        QuickLinkBar.RememberChanged -= TerminalRememberChanged;
        QuickLinkBar.RotationChanged -= RotationToggleChanged;
        QuickLinkBar.AddClicked -= TerminalAddClicked;
        QuickLinkBar.EditClicked -= TerminalEditClicked;
        QuickLinkBar.ImportClicked -= TerminalImportClicked;
        QuickLinkBar.ExportClicked -= TerminalExportClicked;
        QuickLinkBar.SettingsClicked -= OpenSettingsClicked;
        QuickLinkBar.RefreshClicked -= TerminalRefreshClicked;
        TabsBar.AllTabClick -= AllTabClicked;
        TabsBar.FavoritesTabClick -= FavoritesTabClicked;
        TabsBar.FarmTabClick -= FarmTabClicked;
        TabsBar.ScanClick -= ScanClicked;
        ProfilesGrid.SelectionChanged -= ProfilesSelectionChanged;
        ProfilesGrid.ProfileHeaderClicked -= ProfileHeaderClicked;
        ProfilesGrid.TimeHeaderClicked -= TimeHeaderClicked;
        ProfilesGrid.GridRightTapped -= ProfilesListRightTapped;
        ProfilesGrid.GridDoubleTapped -= ProfilesDoubleTapped;
        ProfilesGrid.GridKeyDown -= ProfilesListKeyDown;
        ProfilesGrid.SelectAllClicked -= SelectAllProfilesCheckBoxClicked;
        ProfilesGrid.ProfileCheckBoxClicked -= ProfileCheckBoxClicked;
        ProfilesGrid.FavoriteCategoryClicked -= FavoriteCategoryClicked;
        ProfilesGrid.FarmCategoryClicked -= FarmCategoryClicked;
        ProfilesGrid.TagsClicked -= TagsClicked;
        ProfilesGrid.ContextMenuOpening -= ContextFlyoutOpening;
        ProfilesGrid.ContextMenuClosed -= ContextFlyoutClosed;
        ProfilesGrid.MenuOpenClicked -= MenuOpenClicked;
        ProfilesGrid.MenuOpenSelectedClicked -= MenuOpenSelectedClicked;
        ProfilesGrid.MenuIncognitoClicked -= MenuIncognitoClicked;
        ProfilesGrid.MenuEditTagsClicked -= MenuEditTagsClicked;
        ProfilesGrid.MenuManageCategoriesClicked -= MenuManageCategoriesClicked;
        ProfilesGrid.MenuGeminiClicked -= MenuGeminiClicked;
        ProfilesGrid.MenuGmailClicked -= MenuGmailClicked;
        ProfilesGrid.MenuDriveClicked -= MenuDriveClicked;
        ProfilesGrid.MenuAccountClicked -= MenuAccountClicked;
        ProfilesGrid.MenuComposeClicked -= MenuComposeClicked;
        ProfilesGrid.MenuCopyEmailClicked -= MenuCopyEmailClicked;
        ProfilesGrid.MenuOpenFolderClicked -= MenuOpenFolderClicked;
        ProfilesGrid.MenuCreateProfileClicked -= MenuCreateProfileClicked;
        if (TerminalViewModel is not null)
        {
            TerminalViewModel.DialogRequested -= ShowDialog;
        }
    }

    private async void ShowDialog(string title, string message)
    {
        var previouslyFocused = FocusManager.GetFocusedElement(XamlRoot) as UIElement;
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = AppText.Get("Common.Ok"),
            XamlRoot = this.XamlRoot,
        };

        _ = await dialog.ShowAsync();
        RestoreFocus(previouslyFocused);
    }

    private void HandleHideWindowRequested()
    {
        if (App.Services.GetService<MainWindow>() is MainWindow window)
        {
            window.HideWindow();
        }
    }

    private void HandleInitialLoadCompleted()
    {
        FocusProfilesTable();
        UpdateSelectAllProfilesCheckBoxState();
    }

    private void FocusProfilesTable()
    {
        _ = ProfilesGrid.FocusGrid();
    }

    private void ProfilesSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SyncFlagsFromGridSelection();
        var selection = GetSelectedProfileItems();
        ViewModel.UpdateSelection(selection);
        UpdateSelectAllProfilesCheckBoxState();
        UpdateLaunchButtonState();
        ProfilesGrid.ApplyContextMenuState(selection.Count);
    }

    private void ProfileCheckBoxClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb || cb.Tag is not ProfileListItemViewModel item)
        {
            return;
        }

        item.IsSelected = cb.IsChecked ?? false;
        SyncGridSelectionFromFlags();
        SyncProfileSelectionState();
    }

    private void SelectAllProfilesCheckBoxClicked(object sender, RoutedEventArgs e)
    {
        var items = GetProfileItems();
        var totalCount = items.Count;
        var selectedCount = GetSelectedProfileItems().Count;
        var targetChecked = totalCount == 0 || selectedCount != totalCount;
        foreach (var item in items)
        {
            item.IsSelected = targetChecked;
        }

        SyncGridSelectionFromFlags();
        SyncProfileSelectionState();
    }

    private void HandleFilteredProfilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        SyncGridSelectionFromFlags();
        SyncProfileSelectionState();
    }

    private void ProfilesListRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        _ = sender;
        if (!ProfilesGrid.TryGetRowItemFromSource(e.OriginalSource as DependencyObject, out var profileItem) ||
            profileItem is null)
        {
            return;
        }

        ProfilesGrid.SetContextItem(profileItem);
        ViewModel.ContextProfile = profileItem;
        ProfilesGrid.ApplyContextMenuState(GetSelectedProfileItems().Count);
    }

    private void ProfilesDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        _ = sender;
        if (IsInteractiveProfileCellElement(e.OriginalSource as DependencyObject))
        {
            e.Handled = true;
            return;
        }

        if (GetSelectedProfileItems().Count > 1)
        {
            if (ViewModel.OpenSelectedProfilesCommand.CanExecute(null))
            {
                ViewModel.OpenSelectedProfilesCommand.Execute(null);
            }

            return;
        }

        if (ViewModel.OpenSelectedProfileCommand.CanExecute(null))
        {
            ViewModel.OpenSelectedProfileCommand.Execute(null);
        }
    }

    private void ProfilesListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _ = sender;
        if (IsInteractiveProfileCellElement(e.OriginalSource as DependencyObject))
        {
            if (e.Key is Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)
            {
                e.Handled = true;
            }

            return;
        }

        if (!IsControlPressed())
        {
            if (e.Key == VirtualKey.F)
            {
                e.Handled = true;
                ExecuteCommand(ViewModel.ToggleFavoriteForSelectionCommand, sender, e);
                return;
            }

            if (e.Key == VirtualKey.G)
            {
                if (ProfilesGrid.SelectedItem is ProfileListItemViewModel currentFarm)
                {
                    e.Handled = true;
                    ViewModel.ToggleFarmForItem(currentFarm);
                }

                return;
            }

            if (e.Key == VirtualKey.T)
            {
                if (ProfilesGrid.SelectedItem is ProfileListItemViewModel currentTags)
                {
                    e.Handled = true;
                    _ = OpenTagsDialogForItemAsync(currentTags);
                }

                return;
            }
        }

        if (e.Key == Windows.System.VirtualKey.Space)
        {
            if (ProfilesGrid.SelectedItem is ProfileListItemViewModel current)
            {
                e.Handled = true;
                current.IsSelected = !current.IsSelected;
                SyncProfileSelectionState();
            }

            return;
        }

        if (IsControlPressed() && e.Key == Windows.System.VirtualKey.A)
        {
            e.Handled = true;
            foreach (var item in GetProfileItems())
            {
                item.IsSelected = true;
            }
            SyncProfileSelectionState();

            return;
        }

        if (e.Key == Windows.System.VirtualKey.Escape && GetSelectedProfileItems().Count > 0)
        {
            e.Handled = true;
            ClearProfileSelections();
            SyncProfileSelectionState();
            return;
        }

        if (e.Key != Windows.System.VirtualKey.Enter)
        {
            return;
        }

        e.Handled = true;
        if (GetSelectedProfileItems().Count > 1)
        {
            if (ViewModel.OpenSelectedProfilesCommand.CanExecute(null))
            {
                ViewModel.OpenSelectedProfilesCommand.Execute(null);
            }

            return;
        }

        if (ViewModel.OpenSelectedProfileCommand.CanExecute(null))
        {
            ViewModel.OpenSelectedProfileCommand.Execute(null);
        }
    }

    private void ProfileHeaderClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(4);
    }

    private void TimeHeaderClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(2);
    }

    private void ContextFlyoutOpening(MenuFlyout sender, object e)
    {
        _ = sender;
        _ = e;
        ViewModel.ContextProfile = ProfilesGrid.ContextItem;
        ProfilesGrid.ApplyContextMenuState(GetSelectedProfileItems().Count);
    }

    private void ContextFlyoutClosed(MenuFlyout sender, object e)
    {
        _ = sender;
        _ = e;
        ViewModel.ContextProfile = null;
        ProfilesGrid.SetContextItem(null);
    }

    private void FavoriteClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is Button { Tag: ProfileListItemViewModel item } &&
            ViewModel.ToggleFavoriteForItemCommand.CanExecute(item))
        {
            ViewModel.ToggleFavoriteForItemCommand.Execute(item);
        }
    }

    private async void BottomAboutClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        _ = await Launcher.LaunchUriAsync(new Uri(AppConfig.AppAboutUrl));
    }

    private void BottomCloseClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (App.Services.GetService<MainWindow>() is MainWindow window)
        {
            window.QuitApplication();
        }
    }

    private void FavoriteCategoryClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is FrameworkElement { Tag: ProfileListItemViewModel item } &&
            ViewModel.ToggleFavoriteForItemCommand.CanExecute(item))
        {
            ViewModel.ToggleFavoriteForItemCommand.Execute(item);
        }
    }

    private void FarmCategoryClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is FrameworkElement { Tag: ProfileListItemViewModel item })
        {
            ViewModel.ToggleFarmForItem(item);
        }
    }

    private async void TagsClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (sender is not FrameworkElement { Tag: ProfileListItemViewModel item })
        {
            return;
        }

        await OpenTagsDialogForItemAsync(item);
    }

    private async Task OpenTagsDialogForItemAsync(ProfileListItemViewModel item)
    {
        var previouslyFocused = FocusManager.GetFocusedElement(XamlRoot) as UIElement;
        var inputBox = new TextBox
        {
            Text = item.TagsText,
            PlaceholderText = AppText.Get("Dialog.TagsPlaceholder"),
            AcceptsReturn = false,
        };

        var dialog = new ContentDialog
        {
            Title = AppText.Get("Main.Tags"),
            Content = inputBox,
            PrimaryButtonText = AppText.Get("Common.Save"),
            CloseButtonText = AppText.Get("Common.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = this.XamlRoot,
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            RestoreFocus(previouslyFocused);
            return;
        }

        ViewModel.SetTagsForItem(item, inputBox.Text);
        RestoreFocus(previouslyFocused);
    }

    private void TerminalTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        if (!EnsureTerminalInitialized())
        {
            return;
        }

        TerminalViewModel!.UpdateSuggestions(sender.Text);
        UpdateTerminalRememberAvailability();
        _ = EnsureTerminalLoadedAsync(updateSuggestionsAfterLoad: true);
    }

    private async void TerminalSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        if (args.SelectedItem is TerminalSuggestionItem selected)
        {
            sender.Text = selected.PrimaryUrl;
        }

        TerminalViewModel.ChooseSuggestion(args.SelectedItem);
        UpdateTerminalRememberAvailability();
    }

    private async void TerminalQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        _ = sender;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        await TerminalViewModel.SubmitAsync(args.QueryText, args.ChosenSuggestion);
        UpdateTerminalRememberAvailability();
    }

    private void TerminalInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _ = sender;
        if (!IsControlPressed() || e.Key != VirtualKey.V || !IsShiftPressed())
        {
            return;
        }

        e.Handled = true;
        _ = ImportFromClipboardAsync();
    }

    private async void TerminalRememberChanged(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        var lockRequested = QuickLinkBar.IsRememberChecked;
        var accepted = await TerminalViewModel.SetLockStateAsync(lockRequested, QuickLinkBar.InputText);
        if (!accepted)
        {
            QuickLinkBar.IsRememberChecked = false;
            UpdateTerminalRememberButtonVisual(false);
            QuickLinkBar.IsInputEnabled = true;
            QuickLinkBar.InputText = string.Empty;
            TerminalViewModel.UpdateSuggestions(string.Empty);
            UpdateTerminalRememberAvailability();
            await ShowDialogAsync(AppText.Get("QuickLink.Title"), AppText.Get("QuickLink.InvalidBeforeLock"));
            return;
        }

        UpdateTerminalRememberButtonVisual(lockRequested);
        QuickLinkBar.IsInputEnabled = !lockRequested;
        UpdateTerminalRememberAvailability();
        SyncRotationAvailability(lockRequested);
    }

    private void RotationToggleChanged(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (!QuickLinkBar.IsRememberChecked)
        {
            QuickLinkBar.IsRotationChecked = false;
            QuickLinkBar.IsRotationEnabled = false;
            ViewModel.RotationEnabled = false;
            UpdateRotationButtonVisual(false);
            UpdateLaunchButtonState();
            return;
        }

        var enabled = QuickLinkBar.IsRotationChecked;
        ViewModel.RotationEnabled = enabled;
        UpdateRotationButtonVisual(enabled);
        UpdateLaunchButtonState();
    }

    private async void TerminalImportClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".txt");
            picker.FileTypeFilter.Add(".json");
            InitializeWithWindow.Initialize(picker, GetMainWindowHwnd());
            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                return;
            }

            var text = await File.ReadAllTextAsync(file.Path, Encoding.UTF8);
            await TerminalViewModel.ImportTextAsync(text);
        }
        catch (Exception ex)
        {
            await ShowDialogAsync(AppText.Get("Import.Title"), ex.Message);
        }
    }

    private async void TerminalExportClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = "snippets_export",
                DefaultFileExtension = ".txt",
            };
            picker.FileTypeChoices.Add(AppText.Get("Common.Text"), [".txt"]);
            picker.FileTypeChoices.Add(AppText.Get("Common.Json"), [".json"]);
            InitializeWithWindow.Initialize(picker, GetMainWindowHwnd());
            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return;
            }

            var extension = Path.GetExtension(file.Path);
            var content = string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase)
                ? TerminalViewModel.BuildExportJson()
                : TerminalViewModel.BuildExportText();
            await File.WriteAllTextAsync(file.Path, content, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            await ShowDialogAsync(AppText.Get("Export.Title"), ex.Message);
        }
    }

    private async void OpenSettingsClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await ShowSettingsDialogAsync();
    }

    private async void TerminalRefreshClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        await TerminalViewModel.RefreshAsync();
    }

    private async void TerminalAddClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        await OpenSnippetEditorAsync(initialSnippet: null, originalSnippet: null);
    }

    private async void TerminalEditClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        if (!TerminalViewModel.TryResolveCurrentSnippetForEdit(QuickLinkBar.InputText, out var snippet))
        {
            await ShowDialogAsync(AppText.Get("QuickLink.Title"), AppText.Get("QuickLink.EditRequired"));
            return;
        }

        await OpenSnippetEditorAsync(initialSnippet: snippet, originalSnippet: snippet);
    }

    private void MenuOpenClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenSelectedProfileCommand, sender, e);
    private void MenuOpenSelectedClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenSelectedProfilesCommand, sender, e);
    private void MenuIncognitoClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenSelectedProfileIncognitoCommand, sender, e);
    private void MenuGeminiClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenGeminiCommand, sender, e);
    private void MenuGmailClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenGmailCommand, sender, e);
    private void MenuDriveClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenGoogleDriveCommand, sender, e);
    private void MenuAccountClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenGoogleAccountSettingsCommand, sender, e);
    private void MenuComposeClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.ComposeEmailCommand, sender, e);
    private void MenuCopyEmailClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.CopyEmailCommand, sender, e);
    private void MenuOpenFolderClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenSelectedFolderCommand, sender, e);
    private void AllTabClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetActiveCategory(ProfileCategoryTab.All);
        UpdateCategoryTabs(ProfileCategoryTab.All);
        SyncProfileSelectionState();
    }

    private void FavoritesTabClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetActiveCategory(ProfileCategoryTab.Favorites);
        UpdateCategoryTabs(ProfileCategoryTab.Favorites);
        SyncProfileSelectionState();
    }

    private void FarmTabClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetActiveCategory(ProfileCategoryTab.Farm);
        UpdateCategoryTabs(ProfileCategoryTab.Farm);
        SyncProfileSelectionState();
    }

    private async void MenuManageCategoriesClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        var selectionState = ViewModel.GetSelectedCategoryState();

        var favoritesCheckBox = new CheckBox
        {
            Content = AppText.Get("Main.Favorites"),
            IsChecked = selectionState.Favorites,
            Margin = DesignMetrics.CategoryDialogPrimaryOptionMargin,
        };

        var farmCheckBox = new CheckBox
        {
            Content = AppText.Get("Main.Farm"),
            IsChecked = selectionState.Farm,
        };

        var content = new StackPanel();
        content.Children.Add(favoritesCheckBox);
        content.Children.Add(farmCheckBox);

        var dialog = new ContentDialog
        {
            Title = AppText.Get("Dialog.AddToCategory"),
            Content = content,
            PrimaryButtonText = AppText.Get("Common.Save"),
            CloseButtonText = AppText.Get("Common.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = this.XamlRoot,
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        ViewModel.ApplyCategoriesToSelection(
            favoritesCheckBox.IsChecked ?? false,
            farmCheckBox.IsChecked ?? false);
        UpdateSelectAllProfilesCheckBoxState();
    }

    private async void MenuEditTagsClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;

        var item = ProfilesGrid.ContextItem
            ?? ProfilesGrid.SelectedItem as ProfileListItemViewModel;
        if (item is null)
        {
            return;
        }

        await OpenTagsDialogForItemAsync(item);
    }
    private void MenuCreateProfileClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenProfilePickerCommand, sender, e);

    private void StartLaunchClicked(object sender, RoutedEventArgs e)
    {
        ViewModel.ContextProfile = null;
        ProfilesGrid.SetContextItem(null);
        SyncProfileSelectionState();
        ExecuteCommand(ViewModel.StartLaunchCommand, sender, e);
    }

    private void RefreshAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        args.Handled = true;
        ExecuteCommand(ViewModel.RefreshCommand);
    }

    private void ScanClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.RefreshCommand, sender, e);

    private void SearchAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        args.Handled = true;
        _ = TabsBar.FocusSearch();
    }

    private void EscapeAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        if (IsTextInputFocused())
        {
            return;
        }

        args.Handled = true;
        ExecuteCommand(ViewModel.EscapeActionCommand);
    }

    private void OpenFolderAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        if (IsTextInputFocused())
        {
            return;
        }

        args.Handled = true;
        ExecuteCommand(ViewModel.OpenSelectedFolderCommand);
    }

    private void CopyEmailAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        if (IsTextInputFocused())
        {
            return;
        }

        args.Handled = true;
        ExecuteCommand(ViewModel.CopyEmailCommand);
    }

    private void ImportSnippetsAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        if (!QuickLinkBar.IsInputFocused)
        {
            return;
        }

        args.Handled = true;
        _ = ImportFromClipboardAsync();
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command, object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command)
    {
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private static void ExecuteCommand(System.Windows.Input.ICommand command, object sender, KeyRoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private static bool IsControlPressed()
    {
        var state = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
        return (state & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
    }

    private static bool IsShiftPressed()
    {
        var state = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift);
        return (state & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;
    }

    private bool IsTextInputFocused()
    {
        var focused = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        return FindAncestor<TextBox>(focused) is not null ||
               FindAncestor<AutoSuggestBox>(focused) is not null;
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        var current = source;
        while (current is not null)
        {
            if (current is T target)
            {
                return target;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static bool IsInteractiveProfileCellElement(DependencyObject? source)
    {
        return FindAncestor<CheckBox>(source) is not null ||
               FindAncestor<Button>(source) is not null ||
               FindAncestor<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>(source) is not null;
    }

    private static void RestoreFocus(UIElement? target)
    {
        if (target is null)
        {
            return;
        }

        _ = target.Focus(FocusState.Programmatic);
    }

    private nint GetMainWindowHwnd()
    {
        if (App.Services.GetService<MainWindow>() is not MainWindow window)
        {
            return 0;
        }

        return WindowNative.GetWindowHandle(window);
    }

    private async Task ShowDialogAsync(string title, string message)
    {
        var previouslyFocused = FocusManager.GetFocusedElement(XamlRoot) as UIElement;
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = AppText.Get("Common.Ok"),
            XamlRoot = this.XamlRoot,
        };

        _ = await dialog.ShowAsync();
        RestoreFocus(previouslyFocused);
    }

    private async Task ShowSettingsDialogAsync()
    {
        var previouslyFocused = FocusManager.GetFocusedElement(XamlRoot) as UIElement;
        var options = BuildLanguageOptions();
        var comboBox = new ComboBox
        {
            ItemsSource = options,
            DisplayMemberPath = nameof(LanguageOption.Label),
            SelectedValuePath = nameof(LanguageOption.Value),
            SelectedValue = AppConfig.UiLanguage,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 220,
        };

        var content = new StackPanel
        {
            Spacing = 12,
        };
        content.Children.Add(new TextBlock
        {
            Text = AppText.Get("Settings.Language"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        content.Children.Add(comboBox);
        content.Children.Add(new TextBlock
        {
            Text = AppText.Get("Settings.RestartNote"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
        });

        var dialog = new ContentDialog
        {
            Title = AppText.Get("Settings.Title"),
            Content = content,
            PrimaryButtonText = AppText.Get("Common.Save"),
            CloseButtonText = AppText.Get("Common.Cancel"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = this.XamlRoot,
        };

        var result = await dialog.ShowAsync();
        RestoreFocus(previouslyFocused);
        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        var selectedLanguage = comboBox.SelectedValue as string ?? AppConfig.UiLanguageSystem;
        var normalizedLanguage = AppConfig.NormalizeUiLanguage(selectedLanguage);
        var previousLanguage = AppConfig.UiLanguage;
        AppConfig.SetUiLanguage(normalizedLanguage);

        if (!string.Equals(previousLanguage, normalizedLanguage, StringComparison.Ordinal))
        {
            await ShowDialogAsync(
                AppText.Get("Settings.Title"),
                AppText.Get("Settings.SavedRestart"));
        }
    }

    private async Task OpenSnippetEditorAsync(Snippet? initialSnippet, Snippet? originalSnippet)
    {
        if (TerminalViewModel is null)
        {
            return;
        }

        var dialog = new SnippetEditorDialog(
            knownTags: TerminalViewModel.GetKnownTags(),
            knownUrls: TerminalViewModel.GetKnownUrls(),
            urlNormalizer: input =>
            {
                var ok = TerminalViewModel.TryNormalizeUrl(input, out var normalized);
                return (ok, normalized);
            },
            initialSnippet: initialSnippet)
        {
            XamlRoot = this.XamlRoot,
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary || dialog.ResultSnippet is null)
        {
            return;
        }

        await TerminalViewModel.SaveSnippetFromEditorAsync(dialog.ResultSnippet, originalSnippet);
        var primaryUrl = dialog.ResultSnippet.Urls.FirstOrDefault() ?? dialog.ResultSnippet.Name;
        QuickLinkBar.InputText = primaryUrl;
        TerminalViewModel.UpdateSuggestions(primaryUrl);
        UpdateTerminalRememberAvailability();
    }

    private bool EnsureTerminalInitialized()
    {
        if (TerminalViewModel is not null)
        {
            return true;
        }

        try
        {
            TerminalViewModel = App.Services.GetRequiredService<TerminalViewModel>();
            QuickLinkBar.SuggestionsSource = TerminalViewModel.Suggestions;
            QuickLinkBar.IsRememberChecked = TerminalViewModel.Remember;
            UpdateTerminalRememberButtonVisual(TerminalViewModel.Remember);
            UpdateTerminalRememberAvailability();
            SyncRotationAvailability(TerminalViewModel.Remember);
            QuickLinkBar.IsInputEnabled = !TerminalViewModel.Remember;
            TerminalViewModel.DialogRequested += ShowDialog;
            return true;
        }
        catch (Exception ex)
        {
            _ = ShowDialogAsync(AppText.Get("SmartTerminal.Title"), ex.Message);
            return false;
        }
    }

    private async Task EnsureTerminalLoadedAsync(bool updateSuggestionsAfterLoad = false)
    {
        if (!EnsureTerminalInitialized())
        {
            return;
        }

        if (TerminalViewModel is null)
        {
            return;
        }

        try
        {
            _terminalLoadTask ??= TerminalViewModel.EnsureLoadedAsync();
            await _terminalLoadTask;
            if (updateSuggestionsAfterLoad)
            {
                TerminalViewModel.UpdateSuggestions(QuickLinkBar.InputText);
            }
        }
        catch (Exception ex)
        {
            _terminalLoadTask = null;
            await ShowDialogAsync(AppText.Get("SmartTerminal.Title"), ex.Message);
        }
    }

    private void UpdateTerminalRememberButtonVisual(bool locked)
    {
        QuickLinkBar.SetRememberVisual(
            locked ? "\uE72E" : "\uE785",
            DesignBrushResolver.ResolveBrush(
                locked ? DesignBrushTokens.SelectionBrushKey : DesignBrushTokens.PanelBackdropBaseBrushKey,
                locked ? DesignBrushTokens.ToggleActiveFallbackHex : DesignBrushTokens.ToggleInactiveFallbackHex),
            locked ? AppText.Get("QuickLink.Unlock") : AppText.Get("QuickLink.Lock"));
    }

    private void UpdateTerminalRememberAvailability()
    {
        var hasQuickLinkText = !string.IsNullOrWhiteSpace(QuickLinkBar.InputText);
        var isLocked = QuickLinkBar.IsRememberChecked;
        QuickLinkBar.IsRememberEnabled = hasQuickLinkText || isLocked;
    }

    private void UpdateRotationButtonVisual(bool enabled)
    {
        QuickLinkBar.SetRotationVisual(
            DesignBrushResolver.ResolveBrush(
                enabled ? DesignBrushTokens.SelectionBrushKey : DesignBrushTokens.PanelBackdropBaseBrushKey,
                enabled ? DesignBrushTokens.ToggleActiveFallbackHex : DesignBrushTokens.ToggleInactiveFallbackHex),
            QuickLinkBar.IsRotationEnabled
                ? (enabled ? AppText.Get("QuickLink.Rotation.Disable") : AppText.Get("QuickLink.Rotation.Enable"))
                : AppText.Get("QuickLink.Rotation.LockRequired"));
    }

    private void SyncRotationAvailability(bool lockEnabled)
    {
        QuickLinkBar.IsRotationEnabled = lockEnabled;
        if (!lockEnabled)
        {
            if (QuickLinkBar.IsRotationChecked)
            {
                QuickLinkBar.IsRotationChecked = false;
            }

            ViewModel.RotationEnabled = false;
            UpdateRotationButtonVisual(false);
            return;
        }

        QuickLinkBar.IsRotationChecked = ViewModel.RotationEnabled;
        UpdateRotationButtonVisual(ViewModel.RotationEnabled);
        UpdateLaunchButtonState();
    }

    private async Task ImportFromClipboardAsync()
    {
        await EnsureTerminalLoadedAsync();
        if (TerminalViewModel is null)
        {
            return;
        }

        try
        {
            var data = Clipboard.GetContent();
            if (!data.Contains(StandardDataFormats.Text))
            {
                return;
            }

            var text = await data.GetTextAsync();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            await TerminalViewModel.ImportTextAsync(text);
        }
        catch (Exception ex)
        {
            await ShowDialogAsync(AppText.Get("Import.Title"), ex.Message);
        }
    }

    private void HandleQuickLinkPostLaunchInputRequested(string text)
    {
        if (TerminalViewModel is null)
        {
            return;
        }

        QuickLinkBar.InputText = text ?? string.Empty;
        TerminalViewModel.ApplyPostLaunchInput(text ?? string.Empty);
        UpdateTerminalRememberAvailability();
    }

    private void SyncProfileSelectionState()
    {
        ViewModel.UpdateSelection(GetSelectedProfileItems());
        UpdateSelectAllProfilesCheckBoxState();
        ProfilesGrid.RefreshRowVisuals();
        UpdateLaunchButtonState();
    }

    private void UpdateLaunchButtonState()
    {
        var selectedCount = GetSelectedProfileItems().Count;
        var isRotation = QuickLinkBar.IsRotationChecked;
        
        string text;
        string tooltip;

        if (isRotation)
        {
            text = AppText.Get("QuickLink.StartNextSlot");
            tooltip = AppText.Get("QuickLink.StartNextSlotTooltip");
        }
        else if (selectedCount > 1)
        {
            text = AppText.Format("QuickLink.StartTextMulti", selectedCount);
            tooltip = AppText.Format("QuickLink.StartTooltipMulti", selectedCount);
        }
        else
        {
            text = AppText.Get("QuickLink.Start");
            tooltip = AppText.Get("QuickLink.StartTooltip");
        }

        QuickLinkBar.SetStartButtonText(text, tooltip);
    }

    private void ClearProfileSelections()
    {
        ProfilesGrid.ClearSelectedItems();
        foreach (var item in GetProfileItems())
        {
            item.IsSelected = false;
        }
    }

    private void UpdateSelectAllProfilesCheckBoxState()
    {
        var totalCount = GetProfileItems().Count;
        var selectedCount = GetSelectedProfileItems().Count;
        ProfilesGrid.UpdateSelectAllState(totalCount, selectedCount);
    }

    private void UpdateCategoryTabs(ProfileCategoryTab activeTab)
    {
        TabsBar.ApplyActiveTab(activeTab);
    }

    private static List<LanguageOption> BuildLanguageOptions()
    {
        return
        [
            new LanguageOption(AppConfig.UiLanguageSystem, AppText.Get("Settings.Language.System")),
            new LanguageOption(AppConfig.UiLanguageRussian, AppText.Get("Settings.Language.Russian")),
            new LanguageOption(AppConfig.UiLanguageUkrainian, AppText.Get("Settings.Language.Ukrainian")),
        ];
    }

    private IReadOnlyList<ProfileListItemViewModel> GetProfileItems()
    {
        return ViewModel.FilteredProfiles;
    }

    private List<ProfileListItemViewModel> GetSelectedProfileItems()
    {
        var items = GetProfileItems();
        var selected = ProfilesGrid.GetGridSelectedItems().ToHashSet();
        
        foreach (var item in items)
        {
            if (item.IsSelected)
            {
                selected.Add(item);
            }
        }
        
        return selected.ToList();
    }

    private void SyncFlagsFromGridSelection()
    {
        var selected = ProfilesGrid.GetGridSelectedItems().ToHashSet();
        foreach (var item in GetProfileItems())
        {
            item.IsSelected = selected.Contains(item);
        }
    }

    private void SyncGridSelectionFromFlags()
    {
        var selected = GetProfileItems()
            .Where(static item => item.IsSelected)
            .ToList();
        ProfilesGrid.SetSelectedItems(selected);
    }

    private sealed record LanguageOption(string Value, string Label);
}
