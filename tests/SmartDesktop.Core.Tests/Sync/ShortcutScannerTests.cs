using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Tests.Shortcuts;

namespace SmartDesktop.Core.Tests.Sync;

/// <summary>
/// <see cref="ShortcutScanner"/> 的扫描行为测试。
/// </summary>
public sealed class ShortcutScannerTests
{
    private readonly ShortcutScanner _scanner = new(new ShortcutParser());

    [Fact]
    public void Scan_CollectsLnkFiles_WithParsedInfo()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(dir.Root, "App.lnk", target, "--foo");

        IReadOnlyList<ShortcutHit> hits = _scanner.Scan([dir.Root], CancellationToken.None);

        ShortcutHit hit = Assert.Single(hits);
        Assert.Equal(ShortcutKind.Lnk, hit.Kind);
        Assert.Equal("App.lnk", hit.FileName);
        Assert.Equal(dir.Root, hit.SourceRoot);
        Assert.Equal("--foo", hit.Info.Arguments);
        Assert.True(hit.Info.HasTarget);
    }

    [Fact]
    public void Scan_SkipsNonShortcutFiles()
    {
        using var dir = new TempDirectory();
        File.WriteAllText(dir.Combine("notes.txt"), "hello");
        File.WriteAllText(dir.Combine("readme.md"), "hi");

        IReadOnlyList<ShortcutHit> hits = _scanner.Scan([dir.Root], CancellationToken.None);

        Assert.Empty(hits);
    }

    [Fact]
    public void Scan_SkipsMissingDirectories()
    {
        using var dir = new TempDirectory();
        string missing = dir.Combine("does-not-exist");

        IReadOnlyList<ShortcutHit> hits = _scanner.Scan([missing, dir.Root], CancellationToken.None);

        Assert.Empty(hits);
    }

    [Fact]
    public void Scan_CollectsUrlFiles_WithUrlKind()
    {
        using var dir = new TempDirectory();
        File.WriteAllText(dir.Combine("site.url"), "[InternetShortcut]\nURL=https://example.com\n");

        IReadOnlyList<ShortcutHit> hits = _scanner.Scan([dir.Root], CancellationToken.None);

        ShortcutHit hit = Assert.Single(hits);
        Assert.Equal(ShortcutKind.Url, hit.Kind);
        Assert.Equal("site.url", hit.FileName);
        Assert.False(hit.Info.HasTarget);
    }

    [Fact]
    public void Scan_ParseFailure_ProducesEmptyInfo()
    {
        using var dir = new TempDirectory();
        File.WriteAllText(dir.Combine("broken.lnk"), "this is not a real lnk");

        IReadOnlyList<ShortcutHit> hits = _scanner.Scan([dir.Root], CancellationToken.None);

        ShortcutHit hit = Assert.Single(hits);
        Assert.Equal(ShortcutKind.Lnk, hit.Kind);
        Assert.False(hit.Info.HasTarget);
    }
}
