using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using AiteProfiles.Core.Design;
using AiteProfiles.ViewModels;

namespace AiteProfiles.Views.Components;

public sealed partial class ProfilesTabsBar : UserControl
{
    public ProfilesTabsBar()
    {
        this.InitializeComponent();
    }

    public event RoutedEventHandler? AllTabClick;
    public event RoutedEventHandler? FavoritesTabClick;
    public event RoutedEventHandler? FarmTabClick;

    private void HandleAllTabClick(object sender, RoutedEventArgs e) => AllTabClick?.Invoke(sender, e);
    private void HandleFavoritesTabClick(object sender, RoutedEventArgs e) => FavoritesTabClick?.Invoke(sender, e);
    private void HandleFarmTabClick(object sender, RoutedEventArgs e) => FarmTabClick?.Invoke(sender, e);

    public bool FocusSearch()
    {
        var focused = SearchBox.Focus(FocusState.Programmatic);
        SearchBox.SelectAll();
        return focused;
    }

    public void ApplyActiveTab(ProfileCategoryTab activeTab)
    {
        MainPageVisualState.ApplyCategoryTab(AllTabText, AllTabUnderline, activeTab == ProfileCategoryTab.All);
        MainPageVisualState.ApplyCategoryTab(FavoritesTabText, FavoritesTabUnderline, activeTab == ProfileCategoryTab.Favorites);
        MainPageVisualState.ApplyCategoryTab(FarmTabText, FarmTabUnderline, activeTab == ProfileCategoryTab.Farm);
    }
}
