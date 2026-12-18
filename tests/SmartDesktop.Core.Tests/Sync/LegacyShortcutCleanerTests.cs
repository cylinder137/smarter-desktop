using SmartDesktop.Core.Models;
using SmartDesktop.Core.Sync;

namespace SmartDesktop.Core.Tests.Sync;

/// <summary>
/// <see cref="LegacyShortcutCleaner"/> 的清理动作测试（6.4 桌面仓库组）。
/// </summary>
public sealed class LegacyShortcutCleanerTests
{
    [Fact]
    public void Cleanup_DeletesLnkAndUrl_ReturnsCount()
    {
        using var dir = new TempDirectory();
        string desktop = dir.Combine("old-desktop");
        Directory.CreateDirectory(desktop);
        string lnk = Path.Combine(desktop, "App.lnk");
        string url = Path.Combine(desktop, "Site.url");
        File.WriteAllText(lnk, "x");
        File.WriteAllText(url, "y");

        var cleaner = new LegacyShortcutCleaner();
        LegacyCleanupReport report = cleaner.Cleanup(desktop);

        Assert.Equal(2, report.DeletedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.False(File.Exists(lnk));
        Assert.False(File.Exists(url));
    }

    [Fact]
    public void Cleanup_LeavesRegularFilesAndSubdirectories()
    {
        using var dir = new TempDirectory();
        string desktop = dir.Combine("old-desktop");
        Directory.CreateDirectory(desktop);

        string regular = Path.Combine(desktop, "notes.txt");
        string subdir = Path.Combine(desktop, "sub");
        Directory.CreateDirectory(subdir);
        string nestedLnk = Path.Combine(subdir, "nested.lnk");
        string lnk = Path.Combine(desktop, "App.lnk");

        File.WriteAllText(regular, "keep");
        File.WriteAllText(nestedLnk, "keep");
        File.WriteAllText(lnk, "x");

        var cleaner = new LegacyShortcutCleaner();
        LegacyCleanupReport report = cleaner.Cleanup(desktop);

        Assert.Equal(1, report.DeletedCount);
        Assert.False(File.Exists(lnk));
        Assert.True(File.Exists(regular));
        Assert.True(File.Exists(nestedLnk));
    }

    [Fact]
    public void Cleanup_EmptyPath_ReturnsZeroWithError()
    {
        var cleaner = new LegacyShortcutCleaner();

        LegacyCleanupReport report = cleaner.Cleanup("");

        Assert.Equal(0, report.DeletedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.NotEmpty(report.Errors);
    }

    [Fact]
    public void Cleanup_NonexistentFolder_ReturnsZeroNoError()
    {
        using var dir = new TempDirectory();
        var cleaner = new LegacyShortcutCleaner();

        LegacyCleanupReport report = cleaner.Cleanup(dir.Combine("does-not-exist"));

        Assert.Equal(0, report.DeletedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Empty(report.Errors);
    }
}
