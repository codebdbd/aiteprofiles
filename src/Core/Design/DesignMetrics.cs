using Microsoft.UI.Xaml;
using Windows.UI;
using System;

namespace AiteProfiles.Core.Design;

internal static class DesignMetrics
{
    public const int PopupBottomMargin = 10;
    public const int PopupHiddenOffset = 24;
    public const int PopupAnimationDurationMs = 180;
    public const int PopupAnimationFrameMs = 8;
    public static readonly TimeSpan SignalToggleDebounce = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan FocusMonitorInterval = TimeSpan.FromMilliseconds(120);
    public static readonly Thickness CategoryDialogPrimaryOptionMargin = new(0, 0, 0, 8);
    public const double ActiveOpacity = 1.0;
    public const double InactiveTabOpacity = 0.7;
    public const double HiddenOpacity = 0.0;
    public static readonly Color TransparentColor = Color.FromArgb(0, 0, 0, 0);
}

internal static class DesignBrushTokens
{
    public const string ProfilesRowBrushKey = "ProfilesGridRowBrush";
    public const string ProfilesRowHoverBrushKey = "ProfilesGridRowHoverBrush";
    public const string ProfilesRowSelectedBrushKey = "ProfilesGridRowSelectedBrush";
    public const string SelectionBrushKey = "SelectionBrush";
    public const string PanelBackdropBaseBrushKey = "PanelBackdropBaseBrush";

    public const string ProfilesRowFallbackHex = "#00000000";
    public const string ProfilesRowHoverFallbackHex = "#12FFFFFF";
    public const string ProfilesRowSelectedFallbackHex = "#30465C";
    public const string ToggleActiveFallbackHex = "#26FFFFFF";
    public const string ToggleInactiveFallbackHex = "#191919";
}
