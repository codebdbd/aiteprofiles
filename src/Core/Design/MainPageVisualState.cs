using AiteProfiles.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml;

namespace AiteProfiles.Core.Design;

internal static class MainPageVisualState
{
    public static void ApplyCategoryTab(TextBlock textBlock, Border underline, bool isActive)
    {
        textBlock.FontWeight = isActive ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
        textBlock.Opacity = isActive ? DesignMetrics.ActiveOpacity : DesignMetrics.InactiveTabOpacity;
        underline.Opacity = isActive ? DesignMetrics.ActiveOpacity : DesignMetrics.HiddenOpacity;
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
