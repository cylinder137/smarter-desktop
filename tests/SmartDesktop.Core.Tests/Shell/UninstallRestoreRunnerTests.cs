using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 卸载还原（DESIGN.md 8.7「卸载还原逻辑」）的测试。
/// </summary>
/// <remarks>
/// 全部依赖走假实现（9.2 / 9.5：不引入 Mock 框架），因此<strong>不会改动真实的系统桌面路径</strong>，
/// 也不会碰真实的「启动」文件夹。
/// </remarks>
public sealed class UninstallRestoreRunnerTests
{
    [Fact]
    public void 正常还原_重定向桌面并清理自启()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            RootPath = temp.Combine("repo"),
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitSuccess, code);
        Assert.Equal(Path.GetFullPath(original), Assert.Single(knownFolders.SetCalls));
        Assert.Equal(1, refresh.AssociationsChangedCount);
        Assert.Equal(1, startup.DisableCalls);
    }

    [Fact]
    public void 当前桌面已是原始位置_不再重定向但仍清理自启()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(original);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitSuccess, code);
        Assert.Empty(knownFolders.SetCalls);
        Assert.Equal(0, refresh.AssociationsChangedCount);
        Assert.Equal(1, startup.DisableCalls);
    }

    [Fact]
    public void 指针缺失_不动桌面但仍清理自启()
    {
        using var temp = new TempDirectory();
        string current = CreateDirectory(temp, "switched");

        // 指针文件不存在：LocalStateStore.Read() 返回空快照，不抛异常。
        var pointer = new LocalStateStore(temp.Combine("missing-state.json"));
        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitNoOriginalDesktop, code);
        Assert.Empty(knownFolders.SetCalls);
        Assert.Equal(1, startup.DisableCalls);
    }

    [Fact]
    public void 原始桌面目录不存在_回退系统默认桌面()
    {
        using var temp = new TempDirectory();
        string systemDefault = CreateDirectory(temp, "system-default");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = temp.Combine("gone"),
            SystemDefaultDesktopPath = systemDefault
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitSuccess, code);
        Assert.Equal(Path.GetFullPath(systemDefault), Assert.Single(knownFolders.SetCalls));
    }

    [Fact]
    public void 两个候选目录都不存在_不动桌面()
    {
        using var temp = new TempDirectory();
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = temp.Combine("gone-1"),
            SystemDefaultDesktopPath = temp.Combine("gone-2")
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitTargetMissing, code);
        Assert.Empty(knownFolders.SetCalls);
        Assert.Equal(1, startup.DisableCalls);
    }

    [Fact]
    public void 重定向失败_返回还原失败但仍清理自启()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current) { SetResult = false, SetError = "拒绝访问" };
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitRestoreFailed, code);
        Assert.Equal(0, refresh.AssociationsChangedCount);
        // 自启必须照删：否则会留下指向已删除程序的启动项。
        Assert.Equal(1, startup.DisableCalls);
    }

    [Fact]
    public void 自启清理抛异常_还原成功时返回自启清理失败()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService { ThrowOnDisable = true };

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitAutoStartCleanupFailed, code);
        Assert.Equal(Path.GetFullPath(original), Assert.Single(knownFolders.SetCalls));
    }

    [Fact]
    public void 还原失败时自启清理也失败_返回还原失败码()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current) { SetResult = false };
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService { ThrowOnDisable = true };

        int code = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        // 还原失败优先：安装器最需要知道的是"桌面没还原"。
        Assert.Equal(UninstallRestoreRunner.ExitRestoreFailed, code);
    }

    [Fact]
    public void 参数不含开关_零副作用()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int code = UninstallRestoreRunner.Run(["--tray"], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitInvalidInvocation, code);
        Assert.Empty(knownFolders.SetCalls);
        Assert.Equal(0, startup.DisableCalls);
    }

    [Fact]
    public void 重复执行_第二次不再重定向()
    {
        using var temp = new TempDirectory();
        string original = CreateDirectory(temp, "original");
        string current = CreateDirectory(temp, "switched");

        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot
        {
            OriginalDesktopPath = original
        });

        var knownFolders = new FakeKnownFolderService(current);
        var refresh = new FakeShellRefreshService();
        var startup = new FakeStartupService();

        int first = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);
        int second = UninstallRestoreRunner.Run(
            [UninstallRestoreRunner.Switch], pointer, knownFolders, refresh, startup);

        Assert.Equal(UninstallRestoreRunner.ExitSuccess, first);
        Assert.Equal(UninstallRestoreRunner.ExitSuccess, second);
        Assert.Single(knownFolders.SetCalls);
        Assert.Equal(2, startup.DisableCalls);
    }

    private static string CreateDirectory(TempDirectory temp, string name)
    {
        string path = temp.Combine(name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static LocalStateStore CreatePointer(TempDirectory temp, LocalStateSnapshot snapshot)
    {
        var store = new LocalStateStore(temp.Combine("state.json"));
        store.Write(snapshot);
        return store;
    }

    private sealed class FakeKnownFolderService : IKnownFolderService
    {
        public FakeKnownFolderService(string desktopPath) => DesktopPath = desktopPath;

        /// <summary>当前桌面路径；重定向成功后跟着变，模拟真实行为。</summary>
        public string DesktopPath { get; private set; }

        public List<string> SetCalls { get; } = [];

        public bool SetResult { get; init; } = true;

        public string? SetError { get; init; }

        public string GetDesktopPath() => DesktopPath;

        public string GetPublicDesktopPath() => DesktopPath;

        public bool TrySetDesktopPath(string path, out string? error)
        {
            SetCalls.Add(path);
            error = SetResult ? null : SetError ?? "设置失败";

            if (SetResult)
            {
                DesktopPath = path;
            }

            return SetResult;
        }
    }

    private sealed class FakeShellRefreshService : IShellRefreshService
    {
        public int AssociationsChangedCount { get; private set; }

        public int PathChangedCount { get; private set; }

        public void NotifyPathChanged(string path) => PathChangedCount++;

        public void NotifyAssociationsChanged() => AssociationsChangedCount++;

        public bool ForceRefresh() => true;
    }

    private sealed class FakeStartupService : IStartupService
    {
        public int DisableCalls { get; private set; }

        public bool ThrowOnDisable { get; init; }

        public bool IsEnabled() => false;

        public void Enable()
        {
        }

        public void Disable()
        {
            DisableCalls++;

            if (ThrowOnDisable)
            {
                throw new IOException("模拟删除自启快捷方式失败");
            }
        }
    }
}
