using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 健康检查与原桌面回退（DESIGN.md 5.5）的测试。
/// </summary>
/// <remarks>
/// 全部依赖走假实现（DESIGN.md 9.2 / 9.5：不引入 Mock 框架），
/// 因此<strong>不会改动真实的系统桌面路径</strong>。
/// </remarks>
public sealed class HealthServiceTests
{
    [Fact]
    public void 未初始化_报告NotInitialized且不要求回退()
    {
        using var temp = new TempDirectory();
        var settings = new FakeSettingsStore(new AppSettings());
        var service = new HealthService(settings, new FakeKnownFolderService(temp.Root), new FakeShellRefreshService());

        HealthReport report = service.Check();

        Assert.False(report.IsInitialized);
        Assert.Contains(report.Issues, i => i.Code == HealthIssueCode.NotInitialized);
        Assert.False(report.RequiresFallback);
    }

    [Fact]
    public void 已初始化且一切正常_报告健康()
    {
        using var temp = new TempDirectory();
        string root = CreateInitializedRoot(temp);
        string desktop = temp.Combine("desktop");
        Directory.CreateDirectory(desktop);

        var settings = new FakeSettingsStore(new AppSettings
        {
            RootPath = root,
            OriginalDesktopPath = desktop,
            CurrentDesktopId = "d1"
        });

        var service = new HealthService(settings, new FakeKnownFolderService(desktop), new FakeShellRefreshService());

        HealthReport report = service.Check();

        Assert.True(report.IsInitialized);
        Assert.True(report.IsRootVolumeReady);
        Assert.True(report.IsCurrentDesktopAvailable);
        Assert.Empty(report.Issues);
        Assert.True(report.IsHealthy);
    }

    [Fact]
    public void 当前桌面目录不存在_报告问题并要求回退()
    {
        using var temp = new TempDirectory();
        string root = CreateInitializedRoot(temp);
        string missingDesktop = temp.Combine("gone");

        var settings = new FakeSettingsStore(new AppSettings
        {
            RootPath = root,
            OriginalDesktopPath = temp.Root
        });

        var service = new HealthService(settings, new FakeKnownFolderService(missingDesktop), new FakeShellRefreshService());

        HealthReport report = service.Check();

        Assert.False(report.IsCurrentDesktopAvailable);
        Assert.Contains(report.Issues, i => i.Code == HealthIssueCode.CurrentDesktopMissing);
        Assert.True(report.RequiresFallback);
    }

    [Fact]
    public void 仓库卷不可用_报告RootVolumeUnavailable()
    {
        using var temp = new TempDirectory();
        var settings = new FakeSettingsStore(new AppSettings
        {
            RootPath = "Z:\\SmartDesktop",
            OriginalDesktopPath = temp.Root
        });

        var service = new HealthService(settings, new FakeKnownFolderService(temp.Root), new FakeShellRefreshService());

        HealthReport report = service.Check();

        Assert.False(report.IsRootVolumeReady);
        Assert.Contains(report.Issues, i => i.Code == HealthIssueCode.RootVolumeUnavailable);
    }

    [Fact]
    public void 需要回退但原始桌面缺失_报告OriginalDesktopMissing()
    {
        using var temp = new TempDirectory();
        string root = CreateInitializedRoot(temp);

        var settings = new FakeSettingsStore(new AppSettings
        {
            RootPath = root,
            OriginalDesktopPath = temp.Combine("no-such-original")
        });

        var service = new HealthService(settings, new FakeKnownFolderService(temp.Combine("gone")), new FakeShellRefreshService());

        HealthReport report = service.Check();

        Assert.Contains(report.Issues, i => i.Code == HealthIssueCode.OriginalDesktopMissing);
    }

    [Fact]
    public void 检查过程不改动系统状态()
    {
        using var temp = new TempDirectory();
        string root = CreateInitializedRoot(temp);
        var known = new FakeKnownFolderService(temp.Root);

        var settings = new FakeSettingsStore(new AppSettings { RootPath = root, OriginalDesktopPath = temp.Root });
        var service = new HealthService(settings, known, new FakeShellRefreshService());

        service.Check();

        Assert.Empty(known.SetCalls);
    }

    [Fact]
    public void 恢复原桌面成功_调用已知文件夹并刷新Shell()
    {
        using var temp = new TempDirectory();
        string original = temp.Combine("original");
        Directory.CreateDirectory(original);

        var known = new FakeKnownFolderService(temp.Root);
        var refresh = new FakeShellRefreshService();
        var settings = new FakeSettingsStore(new AppSettings { OriginalDesktopPath = original });

        var service = new HealthService(settings, known, refresh);

        bool ok = service.TryRestoreOriginalDesktop(out string? error);

        Assert.True(ok, error);
        Assert.Null(error);
        Assert.Equal(original, Assert.Single(known.SetCalls));
        Assert.Equal(1, refresh.AssociationsChangedCount);
    }

    [Fact]
    public void 未记录原始桌面_恢复失败()
    {
        using var temp = new TempDirectory();
        var known = new FakeKnownFolderService(temp.Root);
        var service = new HealthService(new FakeSettingsStore(new AppSettings()), known, new FakeShellRefreshService());

        bool ok = service.TryRestoreOriginalDesktop(out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Empty(known.SetCalls);
    }

    [Fact]
    public void 原始桌面目录不存在_恢复失败()
    {
        using var temp = new TempDirectory();
        var known = new FakeKnownFolderService(temp.Root);
        var settings = new FakeSettingsStore(new AppSettings { OriginalDesktopPath = temp.Combine("gone") });
        var service = new HealthService(settings, known, new FakeShellRefreshService());

        bool ok = service.TryRestoreOriginalDesktop(out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Empty(known.SetCalls);
    }

    [Fact]
    public void 设置桌面路径失败_恢复失败并透传错误()
    {
        using var temp = new TempDirectory();
        string original = temp.Combine("original");
        Directory.CreateDirectory(original);

        var known = new FakeKnownFolderService(temp.Root) { SetResult = false, SetError = "模拟失败" };
        var refresh = new FakeShellRefreshService();
        var settings = new FakeSettingsStore(new AppSettings { OriginalDesktopPath = original });

        var service = new HealthService(settings, known, refresh);

        bool ok = service.TryRestoreOriginalDesktop(out string? error);

        Assert.False(ok);
        Assert.Equal("模拟失败", error);
        Assert.Equal(0, refresh.AssociationsChangedCount);
    }

    [Fact]
    public void 仓库盘掉线_靠本地指针判定已初始化并要求回退()
    {
        using var temp = new TempDirectory();

        // UNC 路径在本机必然不可达，用它模拟「仓库所在卷已掉线」。
        const string offlineRoot = @"\\sd-offline\share\repo";
        string original = temp.Combine("original");
        Directory.CreateDirectory(original);

        var pointer = new LocalStateStore(temp.Combine("state.json"));
        pointer.Write(new LocalStateSnapshot
        {
            RootPath = offlineRoot,
            OriginalDesktopPath = original,
            CurrentDesktopId = "d1"
        });

        // 仓库盘掉线时 SettingsStore 读不到 settings.json，返回默认设置（RootPath 为空）。
        var settings = new FakeSettingsStore(new AppSettings());
        var service = new HealthService(
            settings,
            new FakeKnownFolderService(original),
            new FakeShellRefreshService(),
            pointer);

        HealthReport report = service.Check();

        // R-01：不能因读不到 settings 就报「未初始化」——那会让 RequiresFallback 恒为 false。
        Assert.True(report.IsInitialized);
        Assert.Equal(offlineRoot, report.RootPath);
        Assert.Equal("d1", report.CurrentDesktopId);
        Assert.False(report.IsRootVolumeReady);
        Assert.True(report.RequiresFallback);
        Assert.DoesNotContain(report.Issues, i => i.Code == HealthIssueCode.NotInitialized);
        Assert.Contains(report.Issues, i => i.Code == HealthIssueCode.RootVolumeUnavailable);
        // 回退依据来自指针，原始桌面目录存在，不应报无法回退。
        Assert.DoesNotContain(report.Issues, i => i.Code == HealthIssueCode.OriginalDesktopMissing);
    }

    [Fact]
    public void 仓库盘掉线_回退依据来自本地指针()
    {
        using var temp = new TempDirectory();
        string original = temp.Combine("original");
        Directory.CreateDirectory(original);

        var pointer = new LocalStateStore(temp.Combine("state.json"));
        pointer.Write(new LocalStateSnapshot { OriginalDesktopPath = original });

        var known = new FakeKnownFolderService(temp.Root);
        var settings = new FakeSettingsStore(new AppSettings());
        var service = new HealthService(settings, known, new FakeShellRefreshService(), pointer);

        bool ok = service.TryRestoreOriginalDesktop(out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(original, Assert.Single(known.SetCalls));
    }

    [Fact]
    public void settings有值时优先于本地指针()
    {
        using var temp = new TempDirectory();
        string root = CreateInitializedRoot(temp);
        string settingsOriginal = temp.Combine("settings-original");
        string pointerOriginal = temp.Combine("pointer-original");
        Directory.CreateDirectory(settingsOriginal);
        Directory.CreateDirectory(pointerOriginal);

        var pointer = new LocalStateStore(temp.Combine("state.json"));
        pointer.Write(new LocalStateSnapshot
        {
            RootPath = @"\\sd-offline\share\repo",
            OriginalDesktopPath = pointerOriginal
        });

        var settings = new FakeSettingsStore(new AppSettings
        {
            RootPath = root,
            OriginalDesktopPath = settingsOriginal
        });

        var service = new HealthService(
            settings,
            new FakeKnownFolderService(settingsOriginal),
            new FakeShellRefreshService(),
            pointer);

        HealthReport report = service.Check();

        // ADR-14：settings.json 是权威源，指针只是兜底副本。
        Assert.Equal(root, report.RootPath);
        Assert.Equal(settingsOriginal, report.OriginalDesktopPath);
        Assert.True(report.IsInitialized);
        Assert.True(report.IsRootVolumeReady);
    }

    private static string CreateInitializedRoot(TempDirectory temp)
    {
        string root = temp.Combine("repo");
        Directory.CreateDirectory(Path.Combine(root, RepositoryLayout.DataDirectoryName));
        return root;
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        public FakeSettingsStore(AppSettings current) => Current = current;

        public AppSettings Current { get; private set; }

        public void Save(AppSettings settings) => Current = settings;
    }

    private sealed class FakeKnownFolderService : IKnownFolderService
    {
        private readonly string _desktopPath;

        public FakeKnownFolderService(string desktopPath) => _desktopPath = desktopPath;

        public List<string> SetCalls { get; } = [];

        public bool SetResult { get; init; } = true;

        public string? SetError { get; init; }

        public string GetDesktopPath() => _desktopPath;

        public string GetPublicDesktopPath() => _desktopPath;

        public bool TrySetDesktopPath(string path, out string? error)
        {
            SetCalls.Add(path);
            error = SetResult ? null : SetError ?? "设置失败";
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
}
