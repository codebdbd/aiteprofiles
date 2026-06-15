using AiteProfiles.Core;
using AiteProfiles.Core.Configuration;
using AiteProfiles.Core.IO;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class AppConfigTests : IDisposable
{
    private readonly string _testDir;

    public AppConfigTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"aite_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public void NormalizeUiLanguage_Null_ReturnsSystem()
    {
        var result = AppConfig.NormalizeUiLanguage(null);
        Assert.Equal(AppConfig.UiLanguageSystem, result);
    }

    [Fact]
    public void NormalizeUiLanguage_Empty_ReturnsSystem()
    {
        var result = AppConfig.NormalizeUiLanguage("");
        Assert.Equal(AppConfig.UiLanguageSystem, result);
    }

    [Fact]
    public void NormalizeUiLanguage_Russian_ReturnsRuRU()
    {
        var result = AppConfig.NormalizeUiLanguage("ru-RU");
        Assert.Equal(AppConfig.UiLanguageRussian, result);
    }

    [Fact]
    public void NormalizeUiLanguage_Ukrainian_ReturnsUkUA()
    {
        var result = AppConfig.NormalizeUiLanguage("uk-UA");
        Assert.Equal(AppConfig.UiLanguageUkrainian, result);
    }

    [Fact]
    public void NormalizeUiLanguage_Unknown_ReturnsSystem()
    {
        var result = AppConfig.NormalizeUiLanguage("fr-FR");
        Assert.Equal(AppConfig.UiLanguageSystem, result);
    }

    [Fact]
    public void NormalizeUiLanguage_Whitespace_ReturnsSystem()
    {
        var result = AppConfig.NormalizeUiLanguage("  ");
        Assert.Equal(AppConfig.UiLanguageSystem, result);
    }

    [Fact]
    public void AppDataDir_IsNotEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppConfig.AppDataDir));
    }

    [Fact]
    public void SettingsFile_IsInsideAppDataDir()
    {
        Assert.StartsWith(AppConfig.AppDataDir, AppConfig.SettingsFile);
    }

    [Fact]
    public void LogFile_IsInsideAppDataDir()
    {
        Assert.StartsWith(AppConfig.AppDataDir, AppConfig.LogFile);
    }

    [Fact]
    public void TokenFile_IsInsideAppDataDir()
    {
        Assert.StartsWith(AppConfig.AppDataDir, AppConfig.TokenFile);
    }

    [Fact]
    public void Constants_HaveExpectedValues()
    {
        Assert.Equal("AiteProfiles", AppConfig.AppName);
        Assert.Equal("Codebdbdb", AppConfig.AppOrganization);
        Assert.Equal(28282, AppConfig.HttpPort);
    }

    [Fact]
    public void ResolveResourcePath_ReturnsNonEmpty()
    {
        var result = AppConfig.ResolveResourcePath("tray.ico");
        Assert.False(string.IsNullOrWhiteSpace(result));
    }

    [Fact]
    public void GlobalShowHotkey_IsNotEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppConfig.GlobalShowHotkey));
    }

    [Fact]
    public void TokenCredName_IsNotEmpty()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppConfig.TokenCredName));
    }
}
