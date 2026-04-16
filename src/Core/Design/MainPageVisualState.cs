using AiteProfiles.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;

namespace AiteProfiles.Core.Design;

internal static class MainPageVisualState
{
    public static void ApplyCategoryTab(Button button, TextBlock textBlock, bool isActive)
    {
        button.Background = isActive 
            ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["SelectionBrush"] 
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        
        button.BorderBrush = isActive
            ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["BorderSoftBrush"]
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        textBlock.FontWeight = isActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Medium;
        textBlock.Foreground = isActive 
            ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextPrimaryBrush"] 
            : (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextMutedBrush"];
    }

    public static Brush ResolveProfileRowBackground(
        ProfileListItemViewModel? item,
        bool isHovered,
        bool isSelected,
        Brush idleBrush,
        Brush hoverBrush,
        Brush selectedBrush)
    {
        if (item is null)
        {
            return idleBrush;
        }

        return isSelected
            ? selectedBrush
            : (isHovered ? hoverBrush : idleBrush);
    }
}
