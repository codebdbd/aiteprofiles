using AiteProfiles.ViewModels;
using AiteProfiles.Core.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Windows.Foundation;

namespace AiteProfiles.Views.Components;

public sealed partial class ProfilesGrid : UserControl
{
    private CheckBox? _selectAllCheckBox;
    private bool _updatingSelectAllState;
    private bool _updatingSelectionProgrammatically;
    private List<ProfileListItemViewModel> _cachedSelectedItems = [];

    public ProfilesGrid()
    {
        this.InitializeComponent();
        ApplyLocalization();
    }

    private void HandleProfilesListViewLoaded(object sender, RoutedEventArgs e)
    {
        // Сбрасываем выбор при загрузке ListView
        ProfilesListView.SelectedIndex = -1;
    }

    public event SelectionChangedEventHandler? SelectionChanged;
    public event RightTappedEventHandler? GridRightTapped;
    public event DoubleTappedEventHandler? GridDoubleTapped;
    public event KeyEventHandler? GridKeyDown;
    public event RoutedEventHandler? SelectAllClicked;
    public event RoutedEventHandler? ProfileCheckBoxClicked;
    public event RoutedEventHandler? FavoriteCategoryClicked;
    public event RoutedEventHandler? FarmCategoryClicked;
    public event RoutedEventHandler? TagsClicked;
    public event TypedEventHandler<MenuFlyout, object>? ContextMenuOpening;
    public event TypedEventHandler<MenuFlyout, object>? ContextMenuClosed;
    public event RoutedEventHandler? MenuOpenClicked;
    public event RoutedEventHandler? MenuOpenSelectedClicked;
    public event RoutedEventHandler? MenuIncognitoClicked;
    public event RoutedEventHandler? MenuEditTagsClicked;
    public event RoutedEventHandler? MenuManageCategoriesClicked;
    public event RoutedEventHandler? MenuGeminiClicked;
    public event RoutedEventHandler? MenuGmailClicked;
    public event RoutedEventHandler? MenuDriveClicked;
    public event RoutedEventHandler? MenuAccountClicked;
    public event RoutedEventHandler? MenuComposeClicked;
    public event RoutedEventHandler? MenuCopyEmailClicked;
    public event RoutedEventHandler? MenuOpenFolderClicked;
    public event RoutedEventHandler? MenuCreateProfileClicked;
    public event RoutedEventHandler? ProfileHeaderClicked;
    public event RoutedEventHandler? TimeHeaderClicked;

    public object? SelectedItem
    {
        get => ProfilesListView.SelectedItem;
        set => ProfilesListView.SelectedItem = value;
    }

    public int SelectedIndex
    {
        get => ProfilesListView.SelectedIndex;
        set => ProfilesListView.SelectedIndex = value;
    }

    public IList SelectedItems => (IList)ProfilesListView.SelectedItems;

    public ProfileListItemViewModel? ContextItem { get; private set; }

    public bool FocusGrid() => ProfilesListView.Focus(FocusState.Programmatic);

    public void ClearSelectedItems()
    {
        _updatingSelectionProgrammatically = true;
        ProfilesListView.SelectedItems.Clear();
        ProfilesListView.SelectedItem = null;
        _updatingSelectionProgrammatically = false;
        _cachedSelectedItems = [];
    }

    public List<ProfileListItemViewModel> GetBoundItems()
    {
        return ProfilesListView.ItemsSource is IEnumerable<ProfileListItemViewModel> items
            ? items.ToList()
            : [];
    }

    public List<ProfileListItemViewModel> GetGridSelectedItems() => _cachedSelectedItems;

    public void SetContextItem(ProfileListItemViewModel? item)
    {
        ContextItem = item;
    }

    public bool TryGetRowItemFromSource(DependencyObject? source, out ProfileListItemViewModel? item)
    {
        var current = source;
        while (current is not null)
        {
            if (current is ListViewItem container && container.Content is ProfileListItemViewModel rowItem)
            {
                item = rowItem;
                return true;
            }
            
            // Also check if current is the ListViewItem itself via other means
            if (current is ListView listView)
            {
                // If we reach the ListView itself, try to find the item from its SelectedItem, but better to use PlacementTarget
                item = listView.SelectedItem as ProfileListItemViewModel;
                return item != null;
            }

            current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current);
        }

        item = null;
        return false;
    }

    public void UpdateSelectAllState(int totalCount, int selectedCount)
    {
        if (_selectAllCheckBox is null)
        {
            return;
        }

        _updatingSelectAllState = true;
        _selectAllCheckBox.IsEnabled = totalCount > 0;
        if (selectedCount == 0)
        {
            _selectAllCheckBox.IsChecked = false;
        }
        else if (totalCount > 0 && selectedCount == totalCount)
        {
            _selectAllCheckBox.IsChecked = true;
        }
        else
        {
            _selectAllCheckBox.IsChecked = null;
        }

        _updatingSelectAllState = false;
    }

    public void ApplyContextMenuState(int selectedCount)
    {
        var hasSelection = selectedCount > 0;
        var hasContextItem = ContextItem is not null;
        var isMulti = selectedCount > 1;
        var isSingle = selectedCount == 1;
        var isContextOnly = !hasSelection && hasContextItem;
        
        // Показываем действия, если есть выбранные элементы ИЛИ контекстный элемент
        var profileActionsVisible = (hasSelection || hasContextItem) ? Visibility.Visible : Visibility.Collapsed;

        // "Open" показываем, если выбран 1 элемент ИЛИ только контекстный элемент
        MenuOpen.Visibility = (isSingle || isContextOnly) ? Visibility.Visible : Visibility.Collapsed;
        MenuOpenSelected.Visibility = isMulti ? Visibility.Visible : Visibility.Collapsed;

        MenuIncognito.Visibility = profileActionsVisible;
        MenuEditTags.Visibility = (isSingle || isContextOnly) ? Visibility.Visible : Visibility.Collapsed;
        MenuGemini.Visibility = profileActionsVisible;
        MenuGmail.Visibility = profileActionsVisible;
        MenuDrive.Visibility = profileActionsVisible;
        MenuAccount.Visibility = profileActionsVisible;
        MenuCompose.Visibility = profileActionsVisible;
        MenuCopyEmail.Visibility = profileActionsVisible;
        MenuOpenFolder.Visibility = profileActionsVisible;
        MenuManageCategories.Visibility = profileActionsVisible;

        SeparatorAfterOpen.Visibility = (hasSelection || hasContextItem) ? Visibility.Visible : Visibility.Collapsed;
        SeparatorAfterGoogle.Visibility = (hasSelection || hasContextItem) ? Visibility.Visible : Visibility.Collapsed;
        SeparatorBeforeCreateProfile.Visibility = Visibility.Visible;

        MenuIncognito.IsEnabled = hasSelection || hasContextItem;
        MenuEditTags.IsEnabled = isSingle || isContextOnly;
        MenuGemini.IsEnabled = hasSelection || hasContextItem;
        MenuGmail.IsEnabled = hasSelection || hasContextItem;
        MenuDrive.IsEnabled = hasSelection || hasContextItem;
        MenuAccount.IsEnabled = hasSelection || hasContextItem;
        MenuCompose.IsEnabled = hasSelection || hasContextItem;
        MenuCopyEmail.IsEnabled = hasSelection || hasContextItem;
        MenuOpenFolder.IsEnabled = hasSelection || hasContextItem;
        MenuManageCategories.IsEnabled = hasSelection || hasContextItem;
    }

    public void SelectOnly(ProfileListItemViewModel item)
    {
        _updatingSelectionProgrammatically = true;
        ProfilesListView.SelectedItems.Clear();
        ProfilesListView.SelectedItems.Add(item);
        ProfilesListView.SelectedItem = item;
        _updatingSelectionProgrammatically = false;
        UpdateCachedSelectedItems();
    }

    public void SetSelectedItems(IReadOnlyCollection<ProfileListItemViewModel> items)
    {
        _updatingSelectionProgrammatically = true;
        ProfilesListView.SelectedItems.Clear();

        foreach (var item in items)
        {
            ProfilesListView.SelectedItems.Add(item);
        }

        ProfilesListView.SelectedItem = items.Count == 1 ? items.First() : null;
        _updatingSelectionProgrammatically = false;
        UpdateCachedSelectedItems();
    }

    public void RefreshRowVisuals()
    {
    }

    private void UpdateCachedSelectedItems()
    {
        _cachedSelectedItems = ProfilesListView.SelectedItems
            .OfType<ProfileListItemViewModel>()
            .ToList();
    }

    private void HandleSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateCachedSelectedItems();
        if (!_updatingSelectionProgrammatically)
        {
            SelectionChanged?.Invoke(sender, e);
        }
    }

    private void HandleRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (TryGetRowItemFromSource(e.OriginalSource as DependencyObject, out var item))
        {
            ContextItem = item;
        }
        else
        {
            ContextItem = null;
        }

        GridRightTapped?.Invoke(sender, e);
    }

    private void HandleDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => GridDoubleTapped?.Invoke(sender, e);
    private void HandleKeyDown(object sender, KeyRoutedEventArgs e) => GridKeyDown?.Invoke(sender, e);

    private void HandleSelectAllLoaded(object sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is CheckBox checkBox)
        {
            _selectAllCheckBox = checkBox;
        }
    }

    private void HandleSelectAllClicked(object sender, RoutedEventArgs e)
    {
        if (_updatingSelectAllState)
        {
            return;
        }

        SelectAllClicked?.Invoke(sender, e);
    }

    private void HandleProfileHeaderClicked(object sender, RoutedEventArgs e) => ProfileHeaderClicked?.Invoke(sender, e);
    private void HandleTimeHeaderClicked(object sender, RoutedEventArgs e) => TimeHeaderClicked?.Invoke(sender, e);
    private void HandleProfileCheckBoxClicked(object sender, RoutedEventArgs e) => ProfileCheckBoxClicked?.Invoke(sender, e);
    private void HandleFavoriteCategoryClicked(object sender, RoutedEventArgs e) => FavoriteCategoryClicked?.Invoke(sender, e);
    private void HandleFarmCategoryClicked(object sender, RoutedEventArgs e) => FarmCategoryClicked?.Invoke(sender, e);
    private void HandleTagsClicked(object sender, RoutedEventArgs e) => TagsClicked?.Invoke(sender, e);
    private void HandleContextFlyoutOpening(object sender, object e)
    {
        ContextMenuOpening?.Invoke((MenuFlyout)sender, e);
    }

    private void HandleContextFlyoutClosed(object sender, object e)
    {
        ContextMenuClosed?.Invoke((MenuFlyout)sender, e);
    }

    private void HandleMenuOpenClicked(object sender, RoutedEventArgs e) => MenuOpenClicked?.Invoke(sender, e);
    private void HandleMenuOpenSelectedClicked(object sender, RoutedEventArgs e) => MenuOpenSelectedClicked?.Invoke(sender, e);
    private void HandleMenuIncognitoClicked(object sender, RoutedEventArgs e) => MenuIncognitoClicked?.Invoke(sender, e);
    private void HandleMenuEditTagsClicked(object sender, RoutedEventArgs e) => MenuEditTagsClicked?.Invoke(sender, e);
    private void HandleMenuManageCategoriesClicked(object sender, RoutedEventArgs e) => MenuManageCategoriesClicked?.Invoke(sender, e);
    private void HandleMenuGeminiClicked(object sender, RoutedEventArgs e) => MenuGeminiClicked?.Invoke(sender, e);
    private void HandleMenuGmailClicked(object sender, RoutedEventArgs e) => MenuGmailClicked?.Invoke(sender, e);
    private void HandleMenuDriveClicked(object sender, RoutedEventArgs e) => MenuDriveClicked?.Invoke(sender, e);
    private void HandleMenuAccountClicked(object sender, RoutedEventArgs e) => MenuAccountClicked?.Invoke(sender, e);
    private void HandleMenuComposeClicked(object sender, RoutedEventArgs e) => MenuComposeClicked?.Invoke(sender, e);
    private void HandleMenuCopyEmailClicked(object sender, RoutedEventArgs e) => MenuCopyEmailClicked?.Invoke(sender, e);
    private void HandleMenuOpenFolderClicked(object sender, RoutedEventArgs e) => MenuOpenFolderClicked?.Invoke(sender, e);
    private void HandleMenuCreateProfileClicked(object sender, RoutedEventArgs e) => MenuCreateProfileClicked?.Invoke(sender, e);

    private void ApplyLocalization()
    {
        ProfileHeaderButton.Content = AppText.Get("Grid.Profile");
        TimeHeaderButton.Content = AppText.Get("Grid.Time");
        TagsInfoHeaderText.Text = AppText.Get("Grid.TagsInfo");
        MenuOpen.Text = AppText.Get("Grid.Menu.Open");
        MenuOpenSelected.Text = AppText.Get("Grid.Menu.OpenSelected");
        MenuIncognito.Text = AppText.Get("Grid.Menu.Incognito");
        MenuEditTags.Text = AppText.Get("Grid.Menu.EditTags");
        MenuManageCategories.Text = AppText.Get("Grid.Menu.ManageCategories");
        MenuDrive.Text = AppText.Get("Grid.Menu.Drive");
        MenuAccount.Text = AppText.Get("Grid.Menu.Account");
        MenuCompose.Text = AppText.Get("Grid.Menu.Compose");
        MenuCopyEmail.Text = AppText.Get("Grid.Menu.CopyEmail");
        MenuOpenFolder.Text = AppText.Get("Grid.Menu.ProfileFolder");
        MenuCreateProfile.Text = AppText.Get("Grid.Menu.CreateProfile");
    }
}
