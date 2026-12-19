using System.Reflection;
using SmartDesktop.Core.Composition;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Storage;

/// <summary>
/// 组合根测试（DESIGN.md 8.4、ADR-11、ADR-17 的组合根加载器契约）。
/// </summary>
/// <remarks>
/// 按 9.5，Core 侧测试只允许放在 <c>Storage/</c> 与 <c>Models/</c> 两个子目录下，
/// 因此组合根的测试暂放 <c>Storage/</c>；建议 DOC 轨在 9.5 表补一行 <c>Composition/</c>。
/// </remarks>
public sealed class CoreServiceProviderTests
{
    private static readonly Type[] ContractSurface =
    [
        typeof(IKnownFolderService),
        typeof(IShellRefreshService),
        typeof(IShortcutParser),
        typeof(IShortcutScanner),
        typeof(ILibraryService),
        typeof(IDesktopService),
        typeof(IFileMigrationService),
        typeof(IStartupService),
        typeof(IHealthService),
        typeof(IElevationService),
        typeof(ISettingsStore),
        typeof(IWindowStyleService),
        typeof(ILibraryItemEditor),
        typeof(IRepositoryInitializer),
        typeof(ILegacyShortcutCleaner),
        typeof(IIconService),
        typeof(IBackupManifestStore),
        typeof(IBackupGate),
    ];

    [Fact]
    public void 类型全名与无参构造符合加载器契约()
    {
        Type? type = Type.GetType("SmartDesktop.Core.Composition.CoreServiceProvider, SmartDesktop.Core", throwOnError: false);

        Assert.NotNull(type);
        Assert.NotNull(type!.GetConstructor(Type.EmptyTypes));
    }

    [Fact]
    public void 公开成员只暴露契约接口()
    {
        using var dir = new TempDirectory();
        var provider = CreateProvider(dir);

        PropertyInfo[] properties = provider.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.NotEmpty(properties);

        foreach (PropertyInfo property in properties)
        {
            Assert.True(property.PropertyType.IsInterface, $"{property.Name} 的类型不是接口");
            Assert.Equal("SmartDesktop.Core.Contracts", property.PropertyType.Namespace);
        }

        foreach (Type contract in ContractSurface)
        {
            Assert.Contains(properties, p => p.PropertyType == contract);
        }
    }

    [Fact]
    public void 有仓库根时能解析已交付的契约()
    {
        using var dir = new TempDirectory();
        var provider = CreateProvider(dir);

        Assert.NotNull(provider.KnownFolders);
        Assert.NotNull(provider.ShellRefresh);
        Assert.NotNull(provider.ShortcutParsing);
        Assert.NotNull(provider.ShortcutScanning);
        Assert.NotNull(provider.Library);
        Assert.NotNull(provider.Startup);
        Assert.NotNull(provider.Health);
        Assert.NotNull(provider.Elevation);
        Assert.NotNull(provider.Settings);
        Assert.NotNull(provider.RepositoryInitialization);
        Assert.NotNull(provider.LibraryItemEditor);
        Assert.NotNull(provider.LegacyShortcutCleaner);
    }

    [Fact]
    public void 全部契约均已交付可解析()
    {
        using var dir = new TempDirectory();
        var provider = CreateProvider(dir);

        // D 轨已交付：桌面管理与文件搬迁不再抛异常。
        Assert.NotNull(provider.Desktops);
        Assert.NotNull(provider.FileMigration);

        // B 轨已交付：悬浮球窗口样式（ADR-18 §1）不再抛异常。
        Assert.NotNull(provider.WindowStyle);

        // C 轨已交付：链接库条目治理（ADR-18 §2）不再抛异常。
        Assert.NotNull(provider.LibraryItemEditor);
    }

    [Fact]
    public void 三个新契约未交付实现时按可降级缺项处理()
    {
        using var dir = new TempDirectory();
        var provider = CreateProvider(dir);
        var noRoot = new CoreServiceProvider(null, null, null, new LocalStateStore(dir.Combine("missing.json")));

        // 图标提取不要仓库根（ADR-024）：没有仓库根也只是"还没装上"。
        AppServicesUnavailableException iconError = Assert.Throws<AppServicesUnavailableException>(() => { _ = noRoot.Icons; });
        Assert.DoesNotContain("仓库位置", iconError.Message);

        // 备份清单与备份闸门要仓库根（ADR-026 / ADR-027）。
        AppServicesUnavailableException manifestError = Assert.Throws<AppServicesUnavailableException>(() => { _ = provider.BackupManifestStore; });
        Assert.Contains("暂时不能删除其他用户桌面的图标", manifestError.Message);
        Assert.Throws<AppServicesUnavailableException>(() => { _ = provider.BackupGate; });

        // 仓库根未知时同样可降级：抛可捕获异常，而不是让进程退出。
        AppServicesUnavailableException noRootError = Assert.Throws<AppServicesUnavailableException>(() => { _ = noRoot.BackupGate; });
        Assert.Contains("仓库位置", noRootError.Message);
    }

    [Fact]
    public void 宿主注入的实现优先于内置实现()
    {
        using var dir = new TempDirectory();
        var stub = new StubWindowStyleService();
        var overrides = new Dictionary<Type, object> { [typeof(IWindowStyleService)] = stub };

        var provider = new CoreServiceProvider(dir.Combine("repo"), overrides, null, new LocalStateStore(dir.Combine("state.json")));

        Assert.Same(stub, provider.WindowStyle);
    }

    [Fact]
    public void 仓库位置未知时需要仓库的契约抛异常()
    {
        using var dir = new TempDirectory();
        var provider = new CoreServiceProvider(null, null, null, new LocalStateStore(dir.Combine("missing.json")));

        Assert.Throws<AppServicesUnavailableException>(() => { _ = provider.Settings; });
    }

    [Fact]
    public void 按加载器契约反射取值能拿到契约()
    {
        using var dir = new TempDirectory();
        var provider = CreateProvider(dir);

        var slots = new Dictionary<Type, object>();
        foreach (PropertyInfo property in provider.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            object? value;
            try
            {
                value = property.GetValue(provider);
            }
            catch (Exception)
            {
                continue;
            }

            if (value is not null && !slots.ContainsKey(property.PropertyType))
            {
                slots[property.PropertyType] = value;
            }
        }

        Assert.True(slots.ContainsKey(typeof(IKnownFolderService)));
        Assert.True(slots.ContainsKey(typeof(ISettingsStore)));
        Assert.True(slots.ContainsKey(typeof(IRepositoryInitializer)));

        // D 轨已交付：桌面管理与文件搬迁应能取到。
        Assert.True(slots.ContainsKey(typeof(IDesktopService)));
        Assert.True(slots.ContainsKey(typeof(IFileMigrationService)));

        // B 轨已交付：悬浮球窗口样式应能取到（ADR-18 §1）。
        Assert.True(slots.ContainsKey(typeof(IWindowStyleService)));

        // C 轨已交付：链接库条目治理也能取到。
        Assert.True(slots.ContainsKey(typeof(ILibraryItemEditor)));

        // C 轨已交付：旧桌面残留清理也能取到（6.4 / ADR-17 G7）。
        Assert.True(slots.ContainsKey(typeof(ILegacyShortcutCleaner)));

        // 本轮新增的三个契约实现尚未交付，按"缺项"处理，不静默降级（ADR-17）。
        Assert.False(slots.ContainsKey(typeof(IIconService)));
        Assert.False(slots.ContainsKey(typeof(IBackupManifestStore)));
        Assert.False(slots.ContainsKey(typeof(IBackupGate)));
    }

    private static CoreServiceProvider CreateProvider(TempDirectory dir) =>
        new(dir.Combine("repo"), null, null, new LocalStateStore(dir.Combine("state.json")));

    private sealed class StubWindowStyleService : IWindowStyleService
    {
        public bool TryApplyFloatingBallStyles(nint windowHandle, out string? error)
        {
            error = null;
            return true;
        }
    }
}
