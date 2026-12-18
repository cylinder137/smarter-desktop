using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Storage;

/// <summary>
/// 仓库初始化测试（DESIGN.md 4.2、ADR-18 §5）。
/// </summary>
public sealed class RepositoryInitializerTests
{
    [Fact]
    public void TryInitialize_创建目录结构与三份初始JSON()
    {
        using var dir = new TempDirectory();
        string root = dir.Combine("repo");
        var initializer = new RepositoryInitializer(new JsonStore(), new LocalStateStore(dir.Combine("state.json")));

        bool ok = initializer.TryInitialize(root, out string? error);

        Assert.True(ok, error);
        Assert.Null(error);
        Assert.True(Directory.Exists(Path.Combine(root, "links")));
        Assert.True(Directory.Exists(Path.Combine(root, "files")));
        Assert.True(Directory.Exists(Path.Combine(root, ".smartsd")));
        Assert.True(File.Exists(Path.Combine(root, ".smartsd", "links.json")));
        Assert.True(File.Exists(Path.Combine(root, ".smartsd", "desktops.json")));
        Assert.True(File.Exists(Path.Combine(root, ".smartsd", "settings.json")));

        var settings = new JsonStore().Load<AppSettings>(Path.Combine(root, ".smartsd", "settings.json")).Value;
        Assert.Equal(root, settings.RootPath);
        Assert.False(string.IsNullOrWhiteSpace(settings.OriginalDesktopPath));
        Assert.NotNull(settings.SystemDefaultDesktopPath);
        Assert.EndsWith("Desktop", settings.SystemDefaultDesktopPath);
    }

    [Fact]
    public void TryInitialize_失败时不留半成品目录()
    {
        using var dir = new TempDirectory();
        string blocker = dir.WriteAllText("blocker.txt", "x");
        string root = Path.Combine(blocker, "repo");

        var initializer = new RepositoryInitializer(new JsonStore());

        bool ok = initializer.TryInitialize(root, out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.False(Directory.Exists(root));
    }

    [Fact]
    public void TryInitialize_重复执行不覆盖已有文件也不产生重复条目()
    {
        using var dir = new TempDirectory();
        string root = dir.Combine("repo");
        var initializer = new RepositoryInitializer(new JsonStore());

        Assert.True(initializer.TryInitialize(root, out _));

        string settingsPath = Path.Combine(root, ".smartsd", "settings.json");
        string before = File.ReadAllText(settingsPath);

        Assert.True(initializer.TryInitialize(root, out _));

        Assert.Equal(before, File.ReadAllText(settingsPath));

        var links = new JsonStore().Load<LinkLibraryDocument>(Path.Combine(root, ".smartsd", "links.json")).Value;
        Assert.Empty(links.Items);
    }

    [Fact]
    public void TryInitialize_与已有仓库根冲突时拒绝()
    {
        using var dir = new TempDirectory();
        var localState = new LocalStateStore(dir.Combine("state.json"));
        localState.Write(new LocalStateSnapshot { RootPath = @"E:\OtherRepo" });

        var initializer = new RepositoryInitializer(new JsonStore(), localState);

        bool ok = initializer.TryInitialize(dir.Combine("repo"), out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Contains("仓库", error);
    }

    [Fact]
    public void TryInitialize_空路径被拒绝()
    {
        var initializer = new RepositoryInitializer(new JsonStore());

        Assert.False(initializer.TryInitialize("  ", out string? error));
        Assert.NotNull(error);
    }
}
