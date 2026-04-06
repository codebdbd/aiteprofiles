using AiteProfiles.Core.Configuration;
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
    private bool _updatingSelectAllProfilesCheckBox;

    public MainPage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<MainViewModel>();
        this.DataContext = ViewModel;

        ViewModel.DialogRequested += ShowDialog;
        ViewModel.HideWindowRequested += HandleHideWindowRequested;
        ViewModel.InitialLoadCompleted += HandleInitialLoadCompleted;
        ViewModel.FocusTableRequested += FocusProfilesTable;
        ViewModel.QuickLinkPostLaunchInputRequested += HandleQuickLinkPostLaunchInputRequested;

        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;

        UpdateTerminalRememberButtonVisual(false);
        UpdateTerminalRememberAvailability();
        SyncRotationAvailability(false);
        UpdateCategoryTabs(ProfileCategoryTab.All);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.RequestInitialRefresh();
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
            CloseButtonText = "OK",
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
        if (ProfilesListView.Items.Count > 0 && ProfilesListView.SelectedItems.Count == 0)
        {
            ProfilesListView.SelectedIndex = 0;
        }

        _ = ProfilesListView.Focus(FocusState.Programmatic);
    }

    private void ProfilesSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListView listView)
        {
            return;
        }

        foreach (var item in e.RemovedItems.OfType<ProfileListItemViewModel>())
        {
            item.IsSelected = false;
        }

        foreach (var item in e.AddedItems.OfType<ProfileListItemViewModel>())
        {
            item.IsSelected = true;
        }

        var selected = new List<ProfileListItemViewModel>();
        foreach (var item in listView.SelectedItems.OfType<ProfileListItemViewModel>())
        {
            selected.Add(item);
        }

        ViewModel.UpdateSelection(selected);
        UpdateSelectAllProfilesCheckBoxState();
    }

    private void ProfileCheckBoxClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is not FrameworkElement { Tag: ProfileListItemViewModel item })
        {
            return;
        }

        var isSelected = ProfilesListView.SelectedItems.Contains(item);
        if (!isSelected)
        {
            ProfilesListView.SelectedItems.Add(item);
            return;
        }

        ProfilesListView.SelectedItems.Remove(item);
    }

    private void SelectAllProfilesClicked(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (_updatingSelectAllProfilesCheckBox)
        {
            return;
        }

        var totalCount = ProfilesListView.Items.Count;
        var selectedCount = ProfilesListView.SelectedItems.Count;
        var targetChecked = !(totalCount > 0 && selectedCount == totalCount);
        ProfilesListView.SelectedItems.Clear();
        if (targetChecked)
        {
            foreach (var item in ProfilesListView.Items.OfType<ProfileListItemViewModel>())
            {
                ProfilesListView.SelectedItems.Add(item);
            }
        }

        UpdateSelectAllProfilesCheckBoxState();
    }

    private void ProfilesListRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not ListView listView)
        {
            return;
        }

        var source = e.OriginalSource as DependencyObject;
        var item = FindAncestor<ListViewItem>(source);
        if (item is null)
        {
            return;
        }

        if (listView.ItemFromContainer(item) is not ProfileListItemViewModel profileItem)
        {
            return;
        }

        if (!item.IsSelected)
        {
            listView.SelectedItems.Clear();
            listView.SelectedItem = profileItem;
            ViewModel.UpdateSelection([profileItem]);
        }
    }

    private void ProfilesDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (ProfilesListView.SelectedItems.Count > 1)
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
                if (ProfilesListView.SelectedItem is ProfileListItemViewModel currentFarm)
                {
                    e.Handled = true;
                    ViewModel.ToggleFarmForItem(currentFarm);
                }

                return;
            }

            if (e.Key == VirtualKey.T)
            {
                if (ProfilesListView.SelectedItem is ProfileListItemViewModel currentTags)
                {
                    e.Handled = true;
                    _ = OpenTagsDialogForItemAsync(currentTags);
                }

                return;
            }
        }

        if (e.Key == Windows.System.VirtualKey.Space)
        {
            if (ProfilesListView.SelectedItem is ProfileListItemViewModel current)
            {
                e.Handled = true;

                if (ProfilesListView.SelectedItems.Contains(current))
                {
                    ProfilesListView.SelectedItems.Remove(current);
                }
                else
                {
                    ProfilesListView.SelectedItems.Add(current);
                }
            }

            return;
        }

        if (IsControlPressed() && e.Key == Windows.System.VirtualKey.A)
        {
            e.Handled = true;
            ProfilesListView.SelectedItems.Clear();
            foreach (var item in ProfilesListView.Items.OfType<ProfileListItemViewModel>())
            {
                ProfilesListView.SelectedItems.Add(item);
            }

            return;
        }

        if (e.Key == Windows.System.VirtualKey.Escape && ProfilesListView.SelectedItems.Count > 0)
        {
            e.Handled = true;
            ProfilesListView.SelectedItems.Clear();
            UpdateSelectAllProfilesCheckBoxState();
            return;
        }

        if (e.Key != Windows.System.VirtualKey.Enter)
        {
            return;
        }

        e.Handled = true;
        if (ProfilesListView.SelectedItems.Count > 1)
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

    private void ContextFlyoutOpening(object sender, object e)
    {
        _ = sender;
        _ = e;

        var selectedCount = ProfilesListView.SelectedItems.Count;
        var hasSelection = selectedCount > 0;
        var isMulti = selectedCount > 1;
        var isSingle = selectedCount == 1;

        MenuOpen.Visibility = isSingle ? Visibility.Visible : Visibility.Collapsed;
        MenuOpenSelected.Visibility = isMulti ? Visibility.Visible : Visibility.Collapsed;

        var profileActionsVisible = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        MenuIncognito.Visibility = profileActionsVisible;
        MenuGemini.Visibility = profileActionsVisible;
        MenuGmail.Visibility = profileActionsVisible;
        MenuDrive.Visibility = profileActionsVisible;
        MenuAccount.Visibility = profileActionsVisible;
        MenuCompose.Visibility = profileActionsVisible;
        MenuCopyEmail.Visibility = profileActionsVisible;
        MenuOpenFolder.Visibility = profileActionsVisible;
        MenuManageCategories.Visibility = profileActionsVisible;

        SeparatorAfterOpen.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        SeparatorAfterGoogle.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        SeparatorBeforeCreateProfile.Visibility = Visibility.Visible;

        MenuIncognito.IsEnabled = hasSelection;
        MenuGemini.IsEnabled = hasSelection;
        MenuGmail.IsEnabled = hasSelection;
        MenuDrive.IsEnabled = hasSelection;
        MenuAccount.IsEnabled = hasSelection;
        MenuCompose.IsEnabled = hasSelection;
        MenuCopyEmail.IsEnabled = hasSelection;
        MenuOpenFolder.IsEnabled = hasSelection;
        MenuManageCategories.IsEnabled = hasSelection;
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
            PlaceholderText = "tag1, tag2, tag3",
            AcceptsReturn = false,
        };

        var dialog = new ContentDialog
        {
            Title = "Tags",
            Content = inputBox,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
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

        var lockRequested = TerminalRememberToggleButton.IsChecked ?? false;
        var accepted = await TerminalViewModel.SetLockStateAsync(lockRequested, TerminalInputBox.Text);
        if (!accepted)
        {
            TerminalRememberToggleButton.IsChecked = false;
            UpdateTerminalRememberButtonVisual(false);
            TerminalInputBox.IsEnabled = true;
            TerminalInputBox.Text = string.Empty;
            TerminalViewModel.UpdateSuggestions(string.Empty);
            UpdateTerminalRememberAvailability();
            await ShowDialogAsync("Quick Link", "Enter or select a valid quick link before locking.");
            return;
        }

        UpdateTerminalRememberButtonVisual(lockRequested);
        TerminalInputBox.IsEnabled = !lockRequested;
        UpdateTerminalRememberAvailability();
        SyncRotationAvailability(lockRequested);
    }

    private void RotationToggleChanged(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (!(TerminalRememberToggleButton.IsChecked ?? false))
        {
            RotationToggleButton.IsChecked = false;
            RotationToggleButton.IsEnabled = false;
            ViewModel.RotationEnabled = false;
            UpdateRotationButtonVisual(false);
            return;
        }

        var enabled = RotationToggleButton.IsChecked ?? false;
        ViewModel.RotationEnabled = enabled;
        UpdateRotationButtonVisual(enabled);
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
            await ShowDialogAsync("Import", ex.Message);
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
            picker.FileTypeChoices.Add("Text", [".txt"]);
            picker.FileTypeChoices.Add("JSON", [".json"]);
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
            await ShowDialogAsync("Export", ex.Message);
        }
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

        if (!TerminalViewModel.TryResolveCurrentSnippetForEdit(TerminalInputBox.Text, out var snippet))
        {
            await ShowDialogAsync("Quick Link", "Select or enter a quick link to edit.");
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
        UpdateSelectAllProfilesCheckBoxState();
    }

    private void FavoritesTabClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetActiveCategory(ProfileCategoryTab.Favorites);
        UpdateCategoryTabs(ProfileCategoryTab.Favorites);
        UpdateSelectAllProfilesCheckBoxState();
    }

    private void FarmTabClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetActiveCategory(ProfileCategoryTab.Farm);
        UpdateCategoryTabs(ProfileCategoryTab.Farm);
        UpdateSelectAllProfilesCheckBoxState();
    }

    private async void MenuManageCategoriesClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        var selectionState = ViewModel.GetSelectedCategoryState();

        var favoritesCheckBox = new CheckBox
        {
            Content = "Favorites",
            IsChecked = selectionState.Favorites,
            Margin = new Thickness(0, 0, 0, 8),
        };

        var farmCheckBox = new CheckBox
        {
            Content = "Farm",
            IsChecked = selectionState.Farm,
        };

        var content = new StackPanel();
        content.Children.Add(favoritesCheckBox);
        content.Children.Add(farmCheckBox);

        var dialog = new ContentDialog
        {
            Title = "Add to category",
            Content = content,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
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
    private void MenuCreateProfileClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenProfilePickerCommand, sender, e);

    private void StartLaunchClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.StartLaunchCommand, sender, e);

    private void RefreshAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        args.Handled = true;
        ExecuteCommand(ViewModel.RefreshCommand);
    }

    private void SearchAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        _ = sender;
        args.Handled = true;
        _ = SearchBox.Focus(FocusState.Programmatic);
        SearchBox.SelectAll();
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
        if (TerminalInputBox.FocusState == FocusState.Unfocused)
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
            CloseButtonText = "OK",
            XamlRoot = this.XamlRoot,
        };

        _ = await dialog.ShowAsync();
        RestoreFocus(previouslyFocused);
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
        TerminalInputBox.Text = primaryUrl;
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
            TerminalInputBox.ItemsSource = TerminalViewModel.Suggestions;
            TerminalRememberToggleButton.IsChecked = TerminalViewModel.Remember;
            UpdateTerminalRememberButtonVisual(TerminalViewModel.Remember);
            UpdateTerminalRememberAvailability();
            SyncRotationAvailability(TerminalViewModel.Remember);
            TerminalInputBox.IsEnabled = !TerminalViewModel.Remember;
            TerminalViewModel.DialogRequested += ShowDialog;
            return true;
        }
        catch (Exception ex)
        {
            _ = ShowDialogAsync("Smart Terminal", ex.Message);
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
                TerminalViewModel.UpdateSuggestions(TerminalInputBox.Text);
            }
        }
        catch (Exception ex)
        {
            _terminalLoadTask = null;
            await ShowDialogAsync("Smart Terminal", ex.Message);
        }
    }

    private void UpdateTerminalRememberButtonVisual(bool locked)
    {
        TerminalRememberIcon.Glyph = locked ? "\uE72E" : "\uE785";
        TerminalRememberToggleButton.Background = ResolveBrush(
            locked ? "SelectionBrush" : "PanelBackdropBaseBrush",
            locked ? "#26FFFFFF" : "#191919");
        ToolTipService.SetToolTip(
            TerminalRememberToggleButton,
            new ToolTip { Content = locked ? "Unlock quick link" : "Lock quick link" });
    }

    private void UpdateTerminalRememberAvailability()
    {
        var hasQuickLinkText = !string.IsNullOrWhiteSpace(TerminalInputBox.Text);
        var isLocked = TerminalRememberToggleButton.IsChecked ?? false;
        TerminalRememberToggleButton.IsEnabled = hasQuickLinkText || isLocked;
    }

    private void UpdateRotationButtonVisual(bool enabled)
    {
        RotationToggleButton.Background = ResolveBrush(
            enabled ? "SelectionBrush" : "PanelBackdropBaseBrush",
            enabled ? "#26FFFFFF" : "#191919");
        ToolTipService.SetToolTip(
            RotationToggleButton,
            new ToolTip
            {
                Content = RotationToggleButton.IsEnabled
                    ? (enabled ? "Disable rotation" : "Enable rotation")
                    : "Enable Lock to use rotation",
            });
    }

    private void SyncRotationAvailability(bool lockEnabled)
    {
        RotationToggleButton.IsEnabled = lockEnabled;
        if (!lockEnabled)
        {
            if (RotationToggleButton.IsChecked ?? false)
            {
                RotationToggleButton.IsChecked = false;
            }

            ViewModel.RotationEnabled = false;
            UpdateRotationButtonVisual(false);
            return;
        }

        RotationToggleButton.IsChecked = ViewModel.RotationEnabled;
        UpdateRotationButtonVisual(ViewModel.RotationEnabled);
    }

    private SolidColorBrush ResolveBrush(string resourceKey, string fallbackHex)
    {
        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue(resourceKey, out var resource) &&
            resource is SolidColorBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(ParseColor(fallbackHex));
    }

    private static Windows.UI.Color ParseColor(string hex)
    {
        if (hex.Length == 7)
        {
            return new Windows.UI.Color
            {
                A = 0xFF,
                R = Convert.ToByte(hex[1..3], 16),
                G = Convert.ToByte(hex[3..5], 16),
                B = Convert.ToByte(hex[5..7], 16),
            };
        }

        return new Windows.UI.Color
        {
            A = Convert.ToByte(hex[1..3], 16),
            R = Convert.ToByte(hex[3..5], 16),
            G = Convert.ToByte(hex[5..7], 16),
            B = Convert.ToByte(hex[7..9], 16),
        };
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
            await ShowDialogAsync("Import", ex.Message);
        }
    }

    private void HandleQuickLinkPostLaunchInputRequested(string text)
    {
        if (TerminalViewModel is null)
        {
            return;
        }

        TerminalInputBox.Text = text ?? string.Empty;
        TerminalViewModel.ApplyPostLaunchInput(text ?? string.Empty);
        UpdateTerminalRememberAvailability();
    }

    private void UpdateSelectAllProfilesCheckBoxState()
    {
        if (SelectAllProfilesButton is null)
        {
            return;
        }

        var totalCount = ProfilesListView.Items.Count;
        var selectedCount = ProfilesListView.SelectedItems.Count;

        _updatingSelectAllProfilesCheckBox = true;
        SelectAllProfilesButton.IsEnabled = totalCount > 0;
        if (selectedCount == 0)
        {
            SelectAllProfilesBox.Background = ResolveBrush("PanelBackdropBaseBrush", "#00000000");
            SelectAllProfilesBox.BorderBrush = ResolveBrush("BorderStrongBrush", "#A0A0A0");
            SelectAllProfilesGlyph.Opacity = 0.0;
        }
        else if (totalCount > 0 && selectedCount == totalCount)
        {
            SelectAllProfilesBox.Background = new SolidColorBrush(ParseColor("#4CC2FF"));
            SelectAllProfilesBox.BorderBrush = new SolidColorBrush(ParseColor("#4CC2FF"));
            SelectAllProfilesGlyph.Glyph = "\uE73E";
            SelectAllProfilesGlyph.Opacity = 1.0;
        }
        else
        {
            SelectAllProfilesBox.Background = new SolidColorBrush(ParseColor("#4CC2FF"));
            SelectAllProfilesBox.BorderBrush = new SolidColorBrush(ParseColor("#4CC2FF"));
            SelectAllProfilesGlyph.Glyph = "\uE73D";
            SelectAllProfilesGlyph.Opacity = 1.0;
        }
        _updatingSelectAllProfilesCheckBox = false;
    }

    private void UpdateCategoryTabs(ProfileCategoryTab activeTab)
    {
        SetCategoryTabVisual(AllTabText, AllTabUnderline, activeTab == ProfileCategoryTab.All);
        SetCategoryTabVisual(FavoritesTabText, FavoritesTabUnderline, activeTab == ProfileCategoryTab.Favorites);
        SetCategoryTabVisual(FarmTabText, FarmTabUnderline, activeTab == ProfileCategoryTab.Farm);
    }

    private static void SetCategoryTabVisual(TextBlock textBlock, Border underline, bool isActive)
    {
        textBlock.FontWeight = isActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        textBlock.Opacity = isActive ? 1.0 : 0.7;
        underline.Opacity = isActive ? 1.0 : 0.0;
    }
}
