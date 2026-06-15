using AiteProfiles.Core.IO;
using Xunit;

namespace AiteProfiles.Tests;

public sealed class AtomicFileWriterTests : IDisposable
{
    private readonly string _testDir;

    public AtomicFileWriterTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"aite_atomic_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_testDir, recursive: true); } catch { }
    }

    [Fact]
    public void WriteText_CreatesFile()
    {
        var path = Path.Combine(_testDir, "test.txt");
        AtomicFileWriter.WriteText(path, "hello");
        Assert.True(File.Exists(path));
        Assert.Equal("hello", File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_OverwritesExisting()
    {
        var path = Path.Combine(_testDir, "test.txt");
        AtomicFileWriter.WriteText(path, "first");
        AtomicFileWriter.WriteText(path, "second");
        Assert.Equal("second", File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_CreatesDirectory()
    {
        var path = Path.Combine(_testDir, "subdir", "test.txt");
        AtomicFileWriter.WriteText(path, "content");
        Assert.True(File.Exists(path));
        Assert.Equal("content", File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_EmptyString()
    {
        var path = Path.Combine(_testDir, "empty.txt");
        AtomicFileWriter.WriteText(path, "");
        Assert.True(File.Exists(path));
        Assert.Equal("", File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_LargeContent()
    {
        var path = Path.Combine(_testDir, "large.txt");
        var content = new string('x', 100_000);
        AtomicFileWriter.WriteText(path, content);
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_UnicodeContent()
    {
        var path = Path.Combine(_testDir, "unicode.txt");
        var content = "Привет мир 你好世界";
        AtomicFileWriter.WriteText(path, content);
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void WriteText_NoTempFilesLeftOnSuccess()
    {
        var path = Path.Combine(_testDir, "clean.txt");
        AtomicFileWriter.WriteText(path, "data");
        var files = Directory.GetFiles(_testDir);
        Assert.Single(files);
        Assert.Equal("clean.txt", Path.GetFileName(files[0]));
    }

    [Fact]
    public void WriteText_TempFileCleanedOnFailure()
    {
        var path = Path.Combine(_testDir, "fail.txt");
        try
        {
            AtomicFileWriter.WriteText(path, "data");
        }
        catch
        {
            // expected
        }
        var files = Directory.GetFiles(_testDir, "*.tmp");
        Assert.Empty(files);
    }
}
