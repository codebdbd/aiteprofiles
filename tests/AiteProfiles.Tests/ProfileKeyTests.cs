using AiteProfiles.Core;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class ProfileKeyTests
{
    [Fact]
    public void Build_ReturnsCorrectFormat()
    {
        var result = ProfileKey.Build("Profile 1", "/path/to/profile");
        Assert.Equal("Profile 1::/path/to/profile", result);
    }

    [Fact]
    public void Build_EmptyStrings_ReturnsEmptyFormat()
    {
        var result = ProfileKey.Build("", "");
        Assert.Equal("::", result);
    }

    [Fact]
    public void Build_SpecialCharacters_Included()
    {
        var result = ProfileKey.Build("Default", @"C:\Users\test\Chrome");
        Assert.Contains("Default", result);
        Assert.Contains(@"C:\Users\test\Chrome", result);
    }

    [Fact]
    public void Build_DifferentInputs_DifferentOutputs()
    {
        var key1 = ProfileKey.Build("Profile 1", "/path/1");
        var key2 = ProfileKey.Build("Profile 2", "/path/2");
        Assert.NotEqual(key1, key2);
    }

    [Fact]
    public void Build_SameInputs_SameOutput()
    {
        var key1 = ProfileKey.Build("Profile 1", "/path/1");
        var key2 = ProfileKey.Build("Profile 1", "/path/1");
        Assert.Equal(key1, key2);
    }

    [Fact]
    public void Build_FolderAndPath_AreSeparators()
    {
        var result = ProfileKey.Build("folder", "path");
        Assert.StartsWith("folder::", result);
        Assert.EndsWith("::path", result);
    }
}
