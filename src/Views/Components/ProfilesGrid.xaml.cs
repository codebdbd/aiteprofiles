using AiteProfiles.Core.Design;
using AiteProfiles.ViewModels;
using CommunityToolkit.WinUI.UI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
    private readonly HashSet<DataGridRow> _realizedRows = [];
    private readonly HashSet<DataGridRow> _hoveredRows = [];
    private readonly SolidColorBrush _idleRowBrush;
    private readonly SolidColorBrush _hoverRowBrush;
    private readonly SolidColorBrush _selectedRowBrush;

    public ProfilesGrid()
    {
        this.InitializeComponent();
        _idleRowBrush = DesignBrushResolver.ResolveBrush(DesignBrushTokens.ProfilesRowBrushKey, DesignBrushTokens.ProfilesRowFallbackHex);
        _hoverRowBrush = DesignBrushResolver.ResolveBrush(DesignBrushTokens.ProfilesRowHoverBrushKey, DesignBrushTokens.ProfilesRowHoverFallbackHex);
        _selectedRowBrush = DesignBrushResolver.ResolveBrush(DesignBrushTokens.ProfilesRowSelectedBrushKey, DesignBrushTokens.ProfilesRowSelectedFallbackHex);
    }

    public event EventHandler<DataGridRowEventArgs>? LoadingRow;
    public event EventHandler<DataGridRowEventArgs>? UnloadingRow;
    public event SelectionChangedEventHandler? SelectionChanged;
    public event EventHandler<DataGridColumnEventArgs>? Sorting;
    public event RightTappedEventHandler? GridRightTapped;
    public event DoubleTappedEventHandler? GridDoubleTapped;
    public event KeyEventHandler? GridKeyDown;
    public event RoutedEventHandler? SelectAllClicked;
    public event RoutedEventHandler? ProfileCheckBoxClicked;
    public event RoutedEventHandler? FavoriteCategoryClicked;
    public event RoutedEventHandler? FarmCategoryClicked;
    public event RoutedEventHandler? TagsClicked;
    public event TypedEventHandler<MenuFlyout, object>? ContextMenuOpening;
    public event RoutedEventHandler? MenuOpenClicked;
    public event RoutedEventHandler? MenuOpenSelectedClicked;
    public event RoutedEventHandler? MenuIncognitoClicked;
    public event RoutedEventHandler? MenuManageCategoriesClicked;
    public event RoutedEventHandler? MenuGeminiClicked;
    public event RoutedEventHandler? MenuGmailClicked;
    public event RoutedEventHandler? MenuDriveClicked;
    public event RoutedEventHandler? MenuAccountClicked;
    public event RoutedEventHandler? MenuComposeClicked;
    public event RoutedEventHandler? MenuCopyEmailClicked;
    public event RoutedEventHandler? MenuOpenFolderClicked;
    public event RoutedEventHandler? MenuCreateProfileClicked;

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

    public IList SelectedItems => ProfilesListView.SelectedItems;

    public IReadOnlyList<DataGridColumn> Columns => ProfilesListView.Columns;

    public bool FocusGrid() => ProfilesListView.Focus(FocusState.Programmatic);

    public void ClearSelectedItems() => ProfilesListView.SelectedItems.Clear();

    public List<ProfileListItemViewModel> GetBoundItems()
    {
        return ProfilesListView.ItemsSource is IEnumerable<ProfileListItemViewModel> items
            ? items.ToList()
            : [];
    }

    public List<ProfileListItemViewModel> GetGridSelectedItems()
    {
        return ProfilesListView.SelectedItems.OfType<ProfileListItemViewModel>().Distinct().ToList();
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
        var isMulti = selectedCount > 1;
        var isSingle = selectedCount == 1;
        var profileActionsVisible = hasSelection ? Visibility.Visible : Visibility.Collapsed;

        MenuOpen.Visibility = isSingle ? Visibility.Visible : Visibility.Collapsed;
        MenuOpenSelected.Visibility = isMulti ? Visibility.Visible : Visibility.Collapsed;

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

    public void SelectOnly(ProfileListItemViewModel item)
    {
        ProfilesListView.SelectedItem = item;
        ProfilesListView.SelectedItems.Clear();
        ProfilesListView.SelectedItems.Add(item);
    }

    public void RefreshRowVisuals()
    {
        foreach (var row in _realizedRows.ToArray())
        {
            ApplyRowVisual(row);
        }
    }

    private void HandleLoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (_realizedRows.Add(e.Row))
        {
            e.Row.PointerEntered += HandleRowPointerEntered;
            e.Row.PointerExited += HandleRowPointerExited;
        }

        ApplyRowVisual(e.Row);
        LoadingRow?.Invoke(sender, e);
    }

    private void HandleUnloadingRow(object sender, DataGridRowEventArgs e)
    {
        if (_realizedRows.Remove(e.Row))
        {
            e.Row.PointerEntered -= HandleRowPointerEntered;
            e.Row.PointerExited -= HandleRowPointerExited;
        }

        _hoveredRows.Remove(e.Row);
        UnloadingRow?.Invoke(sender, e);
    }

    private void HandleSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshRowVisuals();
        SelectionChanged?.Invoke(sender, e);
    }

    private void HandleSorting(object sender, DataGridColumnEventArgs e)
    {
        Sorting?.Invoke(sender, e);
        RefreshRowVisuals();
    }

    private void HandleRightTapped(object sender, RightTappedRoutedEventArgs e) => GridRightTapped?.Invoke(sender, e);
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

    private void HandleProfileCheckBoxClicked(object sender, RoutedEventArgs e) => ProfileCheckBoxClicked?.Invoke(sender, e);
    private void HandleFavoriteCategoryClicked(object sender, RoutedEventArgs e) => FavoriteCategoryClicked?.Invoke(sender, e);
    private void HandleFarmCategoryClicked(object sender, RoutedEventArgs e) => FarmCategoryClicked?.Invoke(sender, e);
    private void HandleTagsClicked(object sender, RoutedEventArgs e) => TagsClicked?.Invoke(sender, e);
    private void HandleContextFlyoutOpening(object sender, object e) => ContextMenuOpening?.Invoke((MenuFlyout)sender, e);
    private void HandleMenuOpenClicked(object sender, RoutedEventArgs e) => MenuOpenClicked?.Invoke(sender, e);
    private void HandleMenuOpenSelectedClicked(object sender, RoutedEventArgs e) => MenuOpenSelectedClicked?.Invoke(sender, e);
    private void HandleMenuIncognitoClicked(object sender, RoutedEventArgs e) => MenuIncognitoClicked?.Invoke(sender, e);
    private void HandleMenuManageCategoriesClicked(object sender, RoutedEventArgs e) => MenuManageCategoriesClicked?.Invoke(sender, e);
    private void HandleMenuGeminiClicked(object sender, RoutedEventArgs e) => MenuGeminiClicked?.Invoke(sender, e);
    private void HandleMenuGmailClicked(object sender, RoutedEventArgs e) => MenuGmailClicked?.Invoke(sender, e);
    private void HandleMenuDriveClicked(object sender, RoutedEventArgs e) => MenuDriveClicked?.Invoke(sender, e);
    private void HandleMenuAccountClicked(object sender, RoutedEventArgs e) => MenuAccountClicked?.Invoke(sender, e);
    private void HandleMenuComposeClicked(object sender, RoutedEventArgs e) => MenuComposeClicked?.Invoke(sender, e);
    private void HandleMenuCopyEmailClicked(object sender, RoutedEventArgs e) => MenuCopyEmailClicked?.Invoke(sender, e);
    private void HandleMenuOpenFolderClicked(object sender, RoutedEventArgs e) => MenuOpenFolderClicked?.Invoke(sender, e);
    private void HandleMenuCreateProfileClicked(object sender, RoutedEventArgs e) => MenuCreateProfileClicked?.Invoke(sender, e);

    private void HandleRowPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _ = e;
        if (sender is DataGridRow row)
        {
            _hoveredRows.Add(row);
            ApplyRowVisual(row);
        }
    }

    private void HandleRowPointerExited(object sender, PointerRoutedEventArgs e)
    {
        _ = e;
        if (sender is DataGridRow row)
        {
            _hoveredRows.Remove(row);
            ApplyRowVisual(row);
        }
    }

    private void ApplyRowVisual(DataGridRow row)
    {
        if (row.DataContext is not ProfileListItemViewModel item)
        {
            row.Background = _idleRowBrush;
            ApplyCellVisuals(row, _idleRowBrush);
            return;
        }

        var isSelected = item.IsSelected ||
                         ReferenceEquals(SelectedItem, item) ||
                         GetGridSelectedItems().Contains(item);
        var background = MainPageVisualState.ResolveProfileRowBackground(
            item,
            _hoveredRows.Contains(row),
            isSelected,
            _idleRowBrush,
            _hoverRowBrush,
            _selectedRowBrush);
        row.Background = background;
        ApplyCellVisuals(row, background);
    }

    private static void ApplyCellVisuals(DataGridRow row, Brush background)
    {
        foreach (var cell in FindDescendants<DataGridCell>(row))
        {
            cell.Background = background;
        }
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T typedChild)
            {
                yield return typedChild;
            }

            foreach (var descendant in FindDescendants<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
