using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using AiteProfiles.Core.Localization;
using AiteProfiles.Core.Design;
using AiteProfiles.ViewModels;

namespace AiteProfiles.Views.Components;

public sealed partial class ProfilesTabsBar : UserControl
{
    public ProfilesTabsBar()
    {
        this.InitializeComponent();
        AllTabText.Text = AppText.Get("Tabs.All");
        FavoritesTabText.Text = AppText.Get("Tabs.Favorites");
        FarmTabText.Text = AppText.Get("Tabs.Farm");
        ScanButton.Content = AppText.Get("Tabs.Scan");
    }

    public event RoutedEventHandler? AllTabClick;
    public event RoutedEventHandler? FavoritesTabClick;
    public event RoutedEventHandler? FarmTabClick;
    public event RoutedEventHandler? ScanClick;

    private void HandleAllTabClick(object sender, RoutedEventArgs e) => AllTabClick?.Invoke(sender, e);
    private void HandleFavoritesTabClick(object sender, RoutedEventArgs e) => FavoritesTabClick?.Invoke(sender, e);
    private void HandleFarmTabClick(object sender, RoutedEventArgs e) => FarmTabClick?.Invoke(sender, e);
    private void HandleScanClick(object sender, RoutedEventArgs e) => ScanClick?.Invoke(sender, e);

    public bool FocusSearch()
    {
        return SearchBox.Focus(FocusState.Programmatic);
    }

    public void ApplyActiveTab(ProfileCategoryTab activeTab)
    {
        MainPageVisualState.ApplyCategoryTab(AllTabButton, AllTabText, activeTab == ProfileCategoryTab.All);
        MainPageVisualState.ApplyCategoryTab(FavoritesTabButton, FavoritesTabText, activeTab == ProfileCategoryTab.Favorites);
        MainPageVisualState.ApplyCategoryTab(FarmTabButton, FarmTabText, activeTab == ProfileCategoryTab.Farm);
    }
}
