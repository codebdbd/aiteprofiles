using AiteProfiles.Core.Configuration;
using AiteProfiles.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.System;
using Windows.UI.Core;

namespace AiteProfiles.Views.Pages;

public sealed partial class MainPage : Page
{
    public MainViewModel ViewModel { get; }
    public FrameworkElement DragRegionHostElement => DragRegionHost;

    public MainPage()
    {
        this.InitializeComponent();
        ViewModel = App.Services.GetRequiredService<MainViewModel>();
        this.DataContext = ViewModel;

        ViewModel.DialogRequested += ShowDialog;
        ViewModel.HideWindowRequested += HandleHideWindowRequested;
        ViewModel.InitialLoadCompleted += HandleInitialLoadCompleted;
        ViewModel.FocusTableRequested += FocusProfilesTable;

        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;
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
    }

    private async void ShowDialog(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = this.XamlRoot,
        };

        _ = await dialog.ShowAsync();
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
        _ = e;
        if (sender is not ListView listView)
        {
            return;
        }

        var selected = new List<ProfileListItemViewModel>();
        foreach (var item in listView.SelectedItems.OfType<ProfileListItemViewModel>())
        {
            selected.Add(item);
        }

        ViewModel.UpdateSelection(selected);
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

    private void SortByNameClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(1);
    }

    private void SortByEmailClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(4);
    }

    private void SortByTimeClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(2);
    }

    private void SortByProfileClicked(object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        ViewModel.SetSortColumn(3);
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
        MenuFavorite.Visibility = profileActionsVisible;
        MenuFavorite.Text = ViewModel.FavoriteMenuText;

        SeparatorAfterOpen.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        SeparatorAfterGoogle.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        SeparatorBeforeFavorite.Visibility = hasSelection ? Visibility.Visible : Visibility.Collapsed;
        SeparatorBeforeCreateProfile.Visibility = Visibility.Visible;

        MenuIncognito.IsEnabled = hasSelection;
        MenuGemini.IsEnabled = hasSelection;
        MenuGmail.IsEnabled = hasSelection;
        MenuDrive.IsEnabled = hasSelection;
        MenuAccount.IsEnabled = hasSelection;
        MenuCompose.IsEnabled = hasSelection;
        MenuCopyEmail.IsEnabled = hasSelection;
        MenuOpenFolder.IsEnabled = hasSelection;
        MenuFavorite.IsEnabled = hasSelection;
    }

    private void PageKeyDown(object sender, KeyRoutedEventArgs e)
    {
        _ = sender;
        if (e.Key == VirtualKey.F5)
        {
            e.Handled = true;
            ExecuteCommand(ViewModel.RefreshCommand, sender, e);
            return;
        }

        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            ExecuteCommand(ViewModel.EscapeActionCommand, sender, e);
            return;
        }

        if (!IsControlPressed())
        {
            return;
        }

        if (e.Key == VirtualKey.F)
        {
            e.Handled = true;
            _ = SearchBox.Focus(FocusState.Programmatic);
            SearchBox.SelectAll();
            return;
        }

        if (e.Key == VirtualKey.C)
        {
            e.Handled = true;
            ExecuteCommand(ViewModel.CopyEmailCommand, sender, e);
            return;
        }

        if (e.Key == VirtualKey.O)
        {
            e.Handled = true;
            ExecuteCommand(ViewModel.OpenSelectedFolderCommand, sender, e);
        }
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
    private void MenuFavoriteClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.ToggleFavoriteForSelectionCommand, sender, e);
    private void MenuCreateProfileClicked(object sender, RoutedEventArgs e) => ExecuteCommand(ViewModel.OpenProfilePickerCommand, sender, e);

    private static void ExecuteCommand(System.Windows.Input.ICommand command, object sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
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
}
