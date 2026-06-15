using AiteProfiles.Domain.Chrome;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class ChromeLauncherTests
{
    [Fact]
    public void IsValidUrl_Http_ReturnsTrue()
    {
        var result = ChromeLauncher.IsValidUrlPublic("http://example.com");
        Assert.True(result);
    }

    [Fact]
    public void IsValidUrl_Https_ReturnsTrue()
    {
        var result = ChromeLauncher.IsValidUrlPublic("https://example.com");
        Assert.True(result);
    }

    [Fact]
    public void IsValidUrl_Empty_ReturnsFalse()
    {
        var result = ChromeLauncher.IsValidUrlPublic("");
        Assert.False(result);
    }

    [Fact]
    public void IsValidUrl_Dash_ReturnsFalse()
    {
        var result = ChromeLauncher.IsValidUrlPublic("--profile-directory");
        Assert.False(result);
    }

    [Fact]
    public void IsValidUrl_Invalid_ReturnsFalse()
    {
        var result = ChromeLauncher.IsValidUrlPublic("not-a-url");
        Assert.False(result);
    }

    [Fact]
    public void EnsureChromeExecutable_Null_Throws()
    {
        Assert.Throws<FileNotFoundException>(() =>
            ChromeLauncher.EnsureChromeExecutablePublic(null));
    }

    [Fact]
    public void EnsureChromeExecutable_Empty_Throws()
    {
        Assert.Throws<FileNotFoundException>(() =>
            ChromeLauncher.EnsureChromeExecutablePublic(""));
    }

    [Fact]
    public void EnsureChromeExecutable_Whitespace_Throws()
    {
        Assert.Throws<FileNotFoundException>(() =>
            ChromeLauncher.EnsureChromeExecutablePublic("  "));
    }
}
