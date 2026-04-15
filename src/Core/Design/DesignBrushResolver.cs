using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using Windows.UI;

namespace AiteProfiles.Core.Design;

internal static class DesignBrushResolver
{
    public static SolidColorBrush ResolveBrush(string resourceKey, string fallbackHex)
    {
        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue(resourceKey, out var resource) &&
            resource is SolidColorBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(ParseColor(fallbackHex));
    }

    private static Color ParseColor(string hex)
    {
        if (hex.Length == 7)
        {
            return new Color
            {
                A = 0xFF,
                R = Convert.ToByte(hex[1..3], 16),
                G = Convert.ToByte(hex[3..5], 16),
                B = Convert.ToByte(hex[5..7], 16),
            };
        }

        return new Color
        {
            A = Convert.ToByte(hex[1..3], 16),
            R = Convert.ToByte(hex[3..5], 16),
            G = Convert.ToByte(hex[5..7], 16),
            B = Convert.ToByte(hex[7..9], 16),
        };
    }
}
