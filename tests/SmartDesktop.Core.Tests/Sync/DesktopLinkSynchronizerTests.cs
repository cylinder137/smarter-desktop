using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Tests.Shortcuts;

namespace SmartDesktop.Core.Tests.Sync;

/// <summary>
/// <see cref="DesktopLinkSynchronizer"/> 的桌面 ← 清单同步（7.2.2）测试。
/// </summary>
public sealed class DesktopLinkSynchronizerTests
{
    [Fact]
    public void Synchronize_CopiesManifestItemsIntoDesktop()
    {
        using var dir = new TempDirectory();
        string links = dir.Combine("links");
        string desktop = dir.Combine("desktop");
        Directory.CreateDirectory(links);

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(links, "App.lnk", target);

        var manifest = new List<LibraryItem>
        {
            new() { Id = "id1", FileName = "App.lnk", NormalizedTarget = target.ToLowerInvariant() }
        };

        var synchronizer = new DesktopLinkSynchronizer(links);
        IReadOnlyList<string> errors = synchronizer.Synchronize(desktop, manifest, CancellationToken.None);

        Assert.Empty(errors);
        Assert.True(File.Exists(Path.Combine(desktop, "App.lnk")));
    }

    [Fact]
    public void Synchronize_RemovesExtraShortcuts_KeepsRegularFiles()
    {
        using var dir = new TempDirectory();
        string links = dir.Combine("links");
        string desktop = dir.Combine("desktop");
        Directory.CreateDirectory(links);
        Directory.CreateDirectory(desktop);

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");

        LnkFixture.Create(links, "App.lnk", target);
        LnkFixture.Create(desktop, "Stray.lnk", target);
        string regularFile = Path.Combine(desktop, "notes.txt");
        File.WriteAllText(regularFile, "keep me");

        var manifest = new List<LibraryItem> { new() { Id = "id1", FileName = "App.lnk" } };

        var synchronizer = new DesktopLinkSynchronizer(links);
        IReadOnlyList<string> errors = synchronizer.Synchronize(desktop, manifest, CancellationToken.None);

        Assert.Empty(errors);
        Assert.True(File.Exists(Path.Combine(desktop, "App.lnk")));
        Assert.False(File.Exists(Path.Combine(desktop, "Stray.lnk")));
        Assert.True(File.Exists(regularFile));
    }

    [Fact]
    public void Synchronize_OverwritesManifestItemWithDifferentContent()
    {
        using var dir = new TempDirectory();
        string links = dir.Combine("links");
        string desktop = dir.Combine("desktop");
        Directory.CreateDirectory(links);
        Directory.CreateDirectory(desktop);

        string target1 = dir.Combine("a.exe");
        string target2 = dir.Combine("longer-name.exe");
        File.WriteAllText(target1, "a");
        File.WriteAllText(target2, "b");

        LnkFixture.Create(links, "App.lnk", target1);
        string desktopLnk = LnkFixture.Create(desktop, "App.lnk", target2);
        File.SetLastWriteTimeUtc(desktopLnk, DateTime.UtcNow.AddHours(1));

        var manifest = new List<LibraryItem> { new() { Id = "id1", FileName = "App.lnk" } };

        var synchronizer = new DesktopLinkSynchronizer(links);
        IReadOnlyList<string> errors = synchronizer.Synchronize(desktop, manifest, CancellationToken.None);

        Assert.Empty(errors);
        Assert.Equal(target1, new ShortcutParser().Parse(Path.Combine(desktop, "App.lnk")).TargetPath, ignoreCase: true);
    }

    [Fact]
    public void Synchronize_IsIdempotent()
    {
        using var dir = new TempDirectory();
        string links = dir.Combine("links");
        string desktop = dir.Combine("desktop");
        Directory.CreateDirectory(links);

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(links, "App.lnk", target);

        var manifest = new List<LibraryItem> { new() { Id = "id1", FileName = "App.lnk" } };

        var synchronizer = new DesktopLinkSynchronizer(links);
        Assert.Empty(synchronizer.Synchronize(desktop, manifest, CancellationToken.None));
        Assert.Empty(synchronizer.Synchronize(desktop, manifest, CancellationToken.None));

        string[] files = Directory.GetFiles(desktop);
        Assert.Equal("App.lnk", Path.GetFileName(Assert.Single(files)));
    }
}
