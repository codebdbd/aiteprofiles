using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AiteProfiles.Core.Imaging;

public static class IconUtilities
{
    private static readonly Regex FillRegex = new(
        "fill\\s*=\\s*\"(?!none\\b|currentColor\\b)[^\"]+\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex StrokeRegex = new(
        "stroke\\s*=\\s*\"(?!none\\b|currentColor\\b)[^\"]+\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool LogIconDiagnostics(
        string iconPath,
        string owner,
        ILogger logger,
        (int Width, int Height)? requestedSize = null)
    {
        var fullPath = Path.GetFullPath(iconPath);
        if (!File.Exists(fullPath))
        {
            logger.LogWarning("[{Owner}] icon file is missing: {Path}", owner, fullPath);
            return false;
        }

        var info = new FileInfo(fullPath);
        if (info.Length <= 0)
        {
            logger.LogWarning("[{Owner}] icon file is empty: {Path}", owner, fullPath);
            return false;
        }

        var size = requestedSize ?? (24, 24);
        logger.LogDebug(
            "[{Owner}] icon file found: {Path}; requested={Width}x{Height}; bytes={Bytes}",
            owner,
            fullPath,
            size.Width,
            size.Height,
            info.Length);
        return true;
    }

    public static string ColorizeIcon(string path, string colorHex)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return path;
        }

        var normalizedColor = NormalizeHexColor(colorHex);
        if (normalizedColor is null)
        {
            return fullPath;
        }

        var extension = Path.GetExtension(fullPath);
        if (!string.Equals(extension, ".svg", StringComparison.OrdinalIgnoreCase))
        {
            return fullPath;
        }

        string svgText;
        try
        {
            svgText = File.ReadAllText(fullPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Read SVG failed: {ex.GetType().Name}");
            return fullPath;
        }

        if (string.IsNullOrWhiteSpace(svgText))
        {
            return fullPath;
        }

        var tintedSvg = ApplySvgColor(svgText, normalizedColor);
        if (string.Equals(svgText, tintedSvg, StringComparison.Ordinal))
        {
            return fullPath;
        }

        var cacheDir = Path.Combine(Path.GetTempPath(), "AiteProfiles", "icon-cache");
        Directory.CreateDirectory(cacheDir);

        var stamp = File.GetLastWriteTimeUtc(fullPath).Ticks.ToString();
        var cacheKey = ComputeSha256($"{fullPath}|{stamp}|{normalizedColor}");
        var outputPath = Path.Combine(cacheDir, $"{cacheKey}.svg");
        if (File.Exists(outputPath))
        {
            return outputPath;
        }

        File.WriteAllText(outputPath, tintedSvg, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return outputPath;
    }

    private static string? NormalizeHexColor(string colorHex)
    {
        if (string.IsNullOrWhiteSpace(colorHex))
        {
            return null;
        }

        var raw = colorHex.Trim();
        if (Regex.IsMatch(raw, "^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant))
        {
            return raw.ToUpperInvariant();
        }

        if (Regex.IsMatch(raw, "^#[0-9A-Fa-f]{8}$", RegexOptions.CultureInvariant))
        {
            return raw.ToUpperInvariant();
        }

        if (Regex.IsMatch(raw, "^[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant))
        {
            return $"#{raw.ToUpperInvariant()}";
        }

        if (Regex.IsMatch(raw, "^[0-9A-Fa-f]{8}$", RegexOptions.CultureInvariant))
        {
            return $"#{raw.ToUpperInvariant()}";
        }

        return null;
    }

    private static string ApplySvgColor(string svg, string colorHex)
    {
        var result = FillRegex.Replace(svg, $"fill=\"{colorHex}\"");
        result = StrokeRegex.Replace(result, $"stroke=\"{colorHex}\"");
        return result;
    }

    private static string ComputeSha256(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
