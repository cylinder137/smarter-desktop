using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 延迟解析依赖集合（修复"未初始化 → 装不出依赖 → 进程退出 → 永远初始化不了"的死锁）。
/// </summary>
/// <remarks>
/// 覆盖三件事：
/// 1. 取不到的契约在<strong>访问时</strong>才抛面向用户的异常，不在构造时；
/// 2. 解析失败<strong>不缓存</strong>，仓库建好后同一契约能重新解析成功（向导第 1 步的关键）；
/// 3. 解析成功会缓存，同一契约两次访问拿到同一实例。
/// </remarks>
public sealed class LazyAppServicesTests
{
    private static LazyAppServices Create(
        Func<Type, object> resolver,
        out FakeFileSystemProbe fileSystem,
        out FakeWindowHost windows)
    {
        fileSystem = new FakeFileSystemProbe();
        windows = new FakeWindowHost();

        return new LazyAppServices(
            resolver,
            fileSystem,
            new FakeShellLauncher(),
            new FakeFolderPicker(),
            new FakeDialogService(),
            new FakeElevationPayloadWriter(),
            windows);
    }

    [Fact]
    public void UnavailableContract_ThrowsOnlyWhenAccessed()
    {
        LazyAppServices services = Create(
            _ => throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。"),
            out _,
            out _);

        // 构造不抛：进程能起来，才能走向导。
        AppServicesUnavailableException ex = Assert.Throws<AppServicesUnavailableException>(
            () => _ = services.Settings);

        Assert.Contains("还没找到仓库位置", ex.Message);
    }

    [Fact]
    public void AppSidePorts_AreAvailableWithoutRepository()
    {
        LazyAppServices services = Create(
            _ => throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。"),
            out FakeFileSystemProbe fileSystem,
            out FakeWindowHost windows);

        // App 侧端口本就不依赖仓库根：向导第 1 步靠它们枚举候选目录、弹窗、选文件夹。
        Assert.Same(fileSystem, services.FileSystem);
        Assert.Same(windows, services.Windows);
        Assert.NotNull(services.Dialogs);
        Assert.NotNull(services.FolderPicker);
        Assert.NotNull(services.Shell);
        Assert.NotNull(services.ElevationPayloads);
    }

    [Fact]
    public void FailedResolution_IsNotCached_SoLaterAccessCanSucceed()
    {
        var settings = new FakeSettingsStore();
        bool repositoryReady = false;

        LazyAppServices services = Create(
            contractType => contractType == typeof(ISettingsStore) && repositoryReady
                ? settings
                : throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。"),
            out _,
            out _);

        // 仓库还没建好：取不到。
        Assert.Throws<AppServicesUnavailableException>(() => _ = services.Settings);

        // 向导第 1 步建好仓库。
        repositoryReady = true;

        // 失败没有被缓存，重新解析即成功 —— 这正是向导能继续往下走的前提。
        Assert.Same(settings, services.Settings);
    }

    [Fact]
    public void SuccessfulResolution_IsCached()
    {
        var settings = new FakeSettingsStore();
        int resolveCount = 0;

        LazyAppServices services = Create(
            contractType =>
            {
                resolveCount++;
                return contractType == typeof(ISettingsStore)
                    ? settings
                    : throw new AppServicesUnavailableException("还没装上。");
            },
            out _,
            out _);

        Assert.Same(settings, services.Settings);
        Assert.Same(settings, services.Settings);

        // 第二次访问命中缓存，不再向组合根取值。
        Assert.Equal(1, resolveCount);
    }

    [Fact]
    public void Desktops_AddShortcuts_ResolvesLazilyFromCompositionRoot()
    {
        var settings = new FakeSettingsStore();
        var desktops = new FakeDesktopService(settings);
        DesktopDefinition created = desktops.Create("工作桌面");

        LazyAppServices services = Create(
            contractType => contractType switch
            {
                _ when contractType == typeof(ISettingsStore) => settings,
                _ when contractType == typeof(IDesktopService) => desktops,
                _ => throw new AppServicesUnavailableException("还没装上。")
            },
            out _,
            out _);

        // ADR-17 决策 1 收口：IDesktopLinkEditor 端口已删除，职责由 IDesktopService 承担（ADR-18 §3）。
        services.Desktops.AddShortcuts(created.Id, ["a"]);

        Assert.Contains("a", desktops.Desktops.Single(d => d.Id == created.Id).ShortcutIds);
    }

    [Fact]
    public void CanResolve_DoesNotThrowAndDoesNotCacheFailure()
    {
        var settings = new FakeSettingsStore();
        bool repositoryReady = false;

        LazyAppServices services = Create(
            contractType => contractType == typeof(ISettingsStore) && repositoryReady
                ? settings
                : throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。"),
            out _,
            out _);

        Assert.False(services.CanResolve<ISettingsStore>());

        repositoryReady = true;

        // 探测不缓存失败结果。
        Assert.True(services.CanResolve<ISettingsStore>());
        Assert.Same(settings, services.Settings);
    }
}

/// <summary>
/// 向导第 1 步在"仓库尚未初始化"时必须能跑（DESIGN.md 4.2）。
/// </summary>
public sealed class ChooseRootStepNotInitializedTests
{
    [Fact]
    public async Task Step1_WithoutRepository_StillInitializesAndSavesSettings()
    {
        var bundle = new FakeBundle();
        bundle.FileSystem.Candidates.Add(
            new Ports.Models.RootCandidate(@"D:\SmartDesktop", "D:", 200L * 1024 * 1024 * 1024, true));

        // 模拟 Core 组合根的真实行为：只有需要仓库根目录的契约在未初始化时取不到，
        // 其余（已知文件夹 / 解析 / 扫描 / 自启 / 提权 / 仓库初始化器）照常可解析。
        bool repositoryReady = false;
        var lazy = new LazyAppServices(
            contractType =>
            {
                if (!repositoryReady && RequiresRepositoryRoot(contractType))
                {
                    throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。");
                }

                return ResolveFromBundle(bundle, contractType);
            },
            bundle.FileSystem,
            bundle.Shell,
            bundle.FolderPicker,
            bundle.Dialogs,
            bundle.ElevationPayloads,
            bundle.Windows);

        // 仓库初始化器建好仓库后，本地状态指针即有 rootPath（ADR-14），需要仓库根的契约随之可解析。
        bundle.Repository.Initialized += () => repositoryReady = true;

        var wizard = new ViewModels.WizardViewModel(lazy);
        await wizard.StartAsync();

        // 第 1 步加载不因读不到设置而失败：候选目录来自 App 侧端口。
        Assert.Equal(0, wizard.CurrentIndex);

        var step1 = (ViewModels.Wizard.ChooseRootStepViewModel)wizard.CurrentStep;
        Assert.Equal(@"D:\SmartDesktop", step1.RootPath);

        // 提交：建仓库 → 仓库建好后设置才可解析 → 落盘 rootPath 与 originalDesktopPath。
        await wizard.NextCommand.ExecuteAsync(null);

        Assert.Equal(1, wizard.CurrentIndex);
        Assert.Equal(@"D:\SmartDesktop", bundle.Repository.LastRootPath);
        Assert.Equal(@"D:\SmartDesktop", bundle.Settings.Current.RootPath);
        Assert.Equal(@"C:\Users\Test\Desktop", bundle.Settings.Current.OriginalDesktopPath);
    }

    /// <summary>该契约是否需要仓库根目录（与 Core 组合根的工厂一致）。</summary>
    /// <param name="contractType">契约接口类型。</param>
    /// <returns>需要仓库根时为 <see langword="true"/>。</returns>
    /// <remarks>
    /// 对应 <c>CoreServiceProvider.BuildFactories</c> 里调用 <c>RequireRepositoryRoot()</c> 的四项，
    /// 外加间接依赖设置的 <see cref="IHealthService"/>。
    /// </remarks>
    private static bool RequiresRepositoryRoot(Type contractType) =>
        contractType == typeof(ILibraryService)
        || contractType == typeof(ISettingsStore)
        || contractType == typeof(IDesktopService)
        || contractType == typeof(IFileMigrationService)
        || contractType == typeof(IHealthService);

    private static object ResolveFromBundle(FakeBundle bundle, Type contractType)
    {
        if (contractType == typeof(ISettingsStore)) return bundle.Settings;
        if (contractType == typeof(IKnownFolderService)) return bundle.KnownFolders;
        if (contractType == typeof(IShellRefreshService)) return bundle.ShellRefresh;
        if (contractType == typeof(IShortcutParser)) return bundle.ShortcutParser;
        if (contractType == typeof(IShortcutScanner)) return bundle.ShortcutScanner;
        if (contractType == typeof(ILibraryService)) return bundle.Library;
        if (contractType == typeof(IDesktopService)) return bundle.Desktops;
        if (contractType == typeof(IFileMigrationService)) return bundle.FileMigration;
        if (contractType == typeof(IStartupService)) return bundle.Startup;
        if (contractType == typeof(IHealthService)) return bundle.Health;
        if (contractType == typeof(IElevationService)) return bundle.Elevation;
        if (contractType == typeof(IWindowStyleService)) return bundle.WindowStyles;
        if (contractType == typeof(ILibraryItemEditor)) return bundle.LibraryItems;
        if (contractType == typeof(IRepositoryInitializer)) return bundle.Repository;

        throw new AppServicesUnavailableException($"「{contractType.Name}」这项能力还没装上。");
    }
}
