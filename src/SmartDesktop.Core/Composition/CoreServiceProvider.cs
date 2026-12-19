using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Desktops;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Migration;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Composition;

/// <summary>
/// Core 组合根：App 获取实现的唯一合法路径（DESIGN.md 8.4、ADR-11、ADR-17）。
/// </summary>
/// <remarks>
/// <para>
/// 对外只暴露<strong>契约接口类型</strong>的 public 成员，App 层按接口类型反射取值，
/// 不依赖成员名、不引用任何实现类（8.4）。
/// </para>
/// <para>
/// 尚未交付实现的契约（B / C / D 轨在途）对应的成员在取值时抛
/// <see cref="AppServicesUnavailableException"/>：调用方按"缺项"处理，不做静默降级
/// （ADR-17 组合根加载器契约）。
/// </para>
/// </remarks>
public sealed class CoreServiceProvider
{
    private readonly IJsonStore _store;
    private readonly LocalStateStore _localState;
    private readonly string? _repositoryRootPath;
    private readonly Dictionary<Type, object> _overrides;
    private readonly Dictionary<Type, Func<object>> _factories;
    private readonly Dictionary<Type, object> _instances = [];
    private readonly object _sync = new();
    private readonly object _libraryLinksSync = new();
    private LibraryLinksStore? _libraryLinks;
    private string? _libraryLinksRoot;

    /// <summary>构造组合根。</summary>
    /// <remarks>
    /// 仓库根目录未显式给出时，从本地状态指针（ADR-14）读取；
    /// 两者都拿不到时，需要仓库根目录的契约会抛 <see cref="AppServicesUnavailableException"/>。
    /// </remarks>
    public CoreServiceProvider()
        : this(null, null, null, null)
    {
    }

    /// <summary>构造组合根。</summary>
    /// <param name="repositoryRootPath">仓库根目录；为 <see langword="null"/> 时从本地状态指针读取。</param>
    /// <param name="overrides">宿主或测试注入的实现（按契约接口类型）；优先于内置实现。</param>
    /// <param name="store">JSON 存储；为 <see langword="null"/> 时新建默认实现。</param>
    /// <param name="localState">本地状态指针；为 <see langword="null"/> 时新建默认实现。</param>
    public CoreServiceProvider(
        string? repositoryRootPath,
        IReadOnlyDictionary<Type, object>? overrides = null,
        IJsonStore? store = null,
        LocalStateStore? localState = null)
    {
        _store = store ?? new JsonStore();
        _localState = localState ?? new LocalStateStore(store: _store);
        _repositoryRootPath = string.IsNullOrWhiteSpace(repositoryRootPath)
            ? null
            : Path.GetFullPath(repositoryRootPath);
        _overrides = overrides is null
            ? new Dictionary<Type, object>()
            : new Dictionary<Type, object>(overrides);
        _factories = BuildFactories();
    }

    /// <summary>已知文件夹读写（B 轨实现）。</summary>
    public IKnownFolderService KnownFolders => Resolve<IKnownFolderService>();

    /// <summary>桌面刷新（B 轨实现）。</summary>
    public IShellRefreshService ShellRefresh => Resolve<IShellRefreshService>();

    /// <summary>快捷方式解析（C 轨实现）。</summary>
    public IShortcutParser ShortcutParsing => Resolve<IShortcutParser>();

    /// <summary>快捷方式扫描（C 轨实现）。</summary>
    public IShortcutScanner ShortcutScanning => Resolve<IShortcutScanner>();

    /// <summary>链接库读写（C 轨实现）。</summary>
    public ILibraryService Library => Resolve<ILibraryService>();

    /// <summary>桌面管理（D 轨实现，ADR-10）。</summary>
    public IDesktopService Desktops => Resolve<IDesktopService>();

    /// <summary>文件搬迁（D 轨实现）。</summary>
    public IFileMigrationService FileMigration => Resolve<IFileMigrationService>();

    /// <summary>开机自启（B 轨实现）。</summary>
    public IStartupService Startup => Resolve<IStartupService>();

    /// <summary>健康检查（B 轨实现）。</summary>
    public IHealthService Health => Resolve<IHealthService>();

    /// <summary>管理员授权（B 轨实现）。</summary>
    public IElevationService Elevation => Resolve<IElevationService>();

    /// <summary>设置读写（A 轨实现）。</summary>
    public ISettingsStore Settings => Resolve<ISettingsStore>();

    /// <summary>悬浮球窗口样式（B 轨实现，ADR-18 §1）。</summary>
    public IWindowStyleService WindowStyle => Resolve<IWindowStyleService>();

    /// <summary>链接库条目治理（C 轨实现，ADR-18 §2）。</summary>
    public ILibraryItemEditor LibraryItemEditor => Resolve<ILibraryItemEditor>();

    /// <summary>仓库初始化（A2 轨实现，ADR-18 §5）。</summary>
    public IRepositoryInitializer RepositoryInitialization => Resolve<IRepositoryInitializer>();

    /// <summary>清理旧桌面文件夹残留快捷方式（C 轨实现，6.4 / ADR-17 G7）。</summary>
    public ILegacyShortcutCleaner LegacyShortcutCleaner => Resolve<ILegacyShortcutCleaner>();

    /// <summary>图标提取（B 轨实现，ADR-024）。</summary>
    /// <remarks>
    /// <strong>不要仓库根</strong>：未初始化 / 卸载场景也要能取图标，
    /// 因此本工厂不调用 <c>RequireRepositoryRoot()</c>。
    /// </remarks>
    public IIconService Icons => Resolve<IIconService>();

    /// <summary>备份清单（C 轨实现，ADR-026）。</summary>
    /// <remarks>
    /// <strong>要仓库根</strong>：清单文件是 <c>&lt;root&gt;\.smartsd\backup-manifest.json</c>。
    /// 仓库根未知或实现未交付时抛 <see cref="AppServicesUnavailableException"/>，
    /// 调用方必须降级为「禁止删除」，不得导致进程退出。
    /// </remarks>
    public IBackupManifestStore BackupManifestStore => Resolve<IBackupManifestStore>();

    /// <summary>备份闸门（C 轨实现，ADR-027）。</summary>
    /// <remarks>
    /// <strong>要仓库根</strong>：闸门要读备份清单（<c>&lt;root&gt;\.smartsd\backup-manifest.json</c>）。
    /// 缺能力时同样按可降级方式失败：默认拒绝删除，而不是放行。
    /// </remarks>
    public IBackupGate BackupGate => Resolve<IBackupGate>();

    /// <summary>
    /// 提权子进程入口（B 轨实现，DESIGN.md 2.2 / 7.5）。
    /// </summary>
    /// <param name="args">进程启动参数；形状为 <c>--elevated-apply &lt;payloadPath&gt;</c> 时才会真正执行。</param>
    /// <returns>子进程退出码。</returns>
    /// <remarks>
    /// App 层不得直接引用 <c>ElevatedApplyRunner</c>（8.4），因此进程入口判断走这里。
    /// 本方法注入组合根自己的本地状态指针，保证子进程读到的仓库白名单根与父进程一致（ADR-14 / ADR-15）。
    /// </remarks>
    public int RunElevatedApply(string[] args) => ElevatedApplyRunner.Run(args, _localState);

    /// <summary>
    /// 卸载还原入口（F 轨「卸载还原逻辑」，DESIGN.md 8.7 / 9.1；E 轨代做）。
    /// </summary>
    /// <param name="args">进程启动参数；含 <c>--uninstall-restore</c> 时才会真正执行。</param>
    /// <returns>进程退出码。</returns>
    /// <remarks>
    /// <para>
    /// App 层不得直接引用 <see cref="UninstallRestoreRunner"/>（8.4），因此进程入口判断走这里。
    /// </para>
    /// <para>
    /// <strong>刻意不走 <see cref="IHealthService"/></strong>：它的工厂要 <c>ISettingsStore</c> → 要仓库根目录，
    /// 卸载时仓库可能已掉线或已被删除，届时连健康检查都解析不出来，桌面会停在即将消失的目录上。
    /// 本方法只解析 <see cref="IKnownFolderService"/> / <see cref="IShellRefreshService"/> /
    /// <see cref="IStartupService"/> —— 这三项的工厂都不调用 <c>RequireRepositoryRoot()</c>，卸载场景始终可用。
    /// </para>
    /// </remarks>
    public int RunUninstallRestore(string[] args) => UninstallRestoreRunner.Run(
        args,
        _localState,
        Resolve<IKnownFolderService>(),
        Resolve<IShellRefreshService>(),
        Resolve<IStartupService>());

    /// <summary>
    /// 数据路径打印入口（F 轨卸载界面提示数据位置 / 「同时删除数据目录」复选框，DESIGN.md 8.7）。
    /// </summary>
    /// <param name="args">进程启动参数；含 <c>--print-data-paths</c> 时才会真正执行，可选 <c>--out &lt;绝对路径&gt;</c>。</param>
    /// <returns>进程退出码。</returns>
    /// <remarks>
    /// 只读本地状态指针（ADR-14），不需要仓库根目录；仓库不可用时 <c>repositoryRoot</c> 输出空串。
    /// </remarks>
    public int PrintDataPaths(string[] args) => DataPathPrinter.Run(args, _localState);

    /// <summary>解析一个契约实现；缺实现时抛面向用户的异常。</summary>
    /// <typeparam name="T">契约接口类型。</typeparam>
    /// <returns>契约实现。</returns>
    /// <exception cref="AppServicesUnavailableException">该能力尚未实现或仓库位置未知。</exception>
    public T Resolve<T>()
        where T : class
    {
        lock (_sync)
        {
            if (_overrides.TryGetValue(typeof(T), out object? overridden) && overridden is T typedOverride)
            {
                return typedOverride;
            }

            if (_instances.TryGetValue(typeof(T), out object? cached) && cached is T typedCached)
            {
                return typedCached;
            }

            if (!_factories.TryGetValue(typeof(T), out Func<object>? factory))
            {
                throw new AppServicesUnavailableException($"「{DisplayName(typeof(T))}」这项能力还没装上。");
            }

            object created = factory();
            if (created is not T typed)
            {
                throw new AppServicesUnavailableException($"「{DisplayName(typeof(T))}」这项能力还没装上。");
            }

            _instances[typeof(T)] = typed;
            return typed;
        }
    }

    private Dictionary<Type, Func<object>> BuildFactories()
    {
        return new Dictionary<Type, Func<object>>
        {
            [typeof(IKnownFolderService)] = () => new KnownFolderService(),
            [typeof(IShellRefreshService)] = () => new ShellRefreshService(),
            [typeof(IShortcutParser)] = () => new ShortcutParser(),
            [typeof(IShortcutScanner)] = () => new ShortcutScanner(Resolve<IShortcutParser>()),
            [typeof(ILibraryService)] = () => new LibraryService(
                ResolveLibraryLinksStore(),
                Resolve<IShortcutParser>(),
                Resolve<IShortcutScanner>()),
            [typeof(IStartupService)] = () => new StartupService(),
            [typeof(IHealthService)] = () => new HealthService(
                Resolve<ISettingsStore>(),
                Resolve<IKnownFolderService>(),
                Resolve<IShellRefreshService>(),
                _localState),
            [typeof(IElevationService)] = () => new ElevationService(),
            [typeof(ISettingsStore)] = () => new SettingsStore(
                _store,
                RepositoryLayout.GetSettingsFilePath(RequireRepositoryRoot()),
                _localState),
            [typeof(IRepositoryInitializer)] = () => new RepositoryInitializer(_store, _localState),
            [typeof(IDesktopService)] = () => new DesktopService(
                _store,
                RequireRepositoryRoot(),
                Resolve<ISettingsStore>(),
                Resolve<ILibraryService>(),
                Resolve<IShortcutParser>(),
                Resolve<IKnownFolderService>(),
                Resolve<IShellRefreshService>()),
            [typeof(IFileMigrationService)] = () => new FileMigrationService(
                RequireRepositoryRoot(),
                Resolve<IKnownFolderService>(),
                Resolve<IElevationService>()),
            [typeof(IWindowStyleService)] = () => new WindowStyleService(),
            [typeof(ILibraryItemEditor)] = () => new LibraryItemEditor(
                ResolveLibraryLinksStore(),
                Resolve<IShortcutParser>(),
                Resolve<IElevationService>(),
                Resolve<IKnownFolderService>(),
                Resolve<ILibraryService>()),
            [typeof(ILegacyShortcutCleaner)] = () => new LegacyShortcutCleaner(),

            // ADR-024：图标提取**不要**仓库根（未初始化 / 卸载场景也要能取图标）。
            [typeof(IIconService)] = () => throw NotYetDelivered("图标提取", "B 轨"),

            // ADR-026 / ADR-027：备份清单与备份闸门**要**仓库根（读 <root>\.smartsd\backup-manifest.json）。
            [typeof(IBackupManifestStore)] = () => throw BackupCapabilityUnavailable("备份清单"),
            [typeof(IBackupGate)] = () => throw BackupCapabilityUnavailable("备份闸门"),
        };
    }

    /// <summary>
    /// 某项能力尚未交付时的缺项异常（ADR-17 组合根加载器契约）。
    /// </summary>
    /// <param name="displayName">面向用户的能力名称。</param>
    /// <param name="track">负责实现的轨道。</param>
    /// <returns>可被调用方捕获并降级处理的异常。</returns>
    private static Exception NotYetDelivered(string displayName, string track)
    {
        AppLog.Warn(AppLogCategories.Unspecified, $"组合根缺少能力：{displayName}（待 {track} 交付）。");
        return new AppServicesUnavailableException($"「{displayName}」这项能力还没装上。");
    }

    /// <summary>
    /// 备份相关能力的缺项处理（ADR-026 / ADR-027）。
    /// </summary>
    /// <remarks>
    /// 备份清单与备份闸门都绑定 <c>&lt;root&gt;\.smartsd\backup-manifest.json</c>，
    /// 因此**要仓库根**；仓库根未知时同样不可用。
    /// 两种情况都抛可捕获的 <see cref="AppServicesUnavailableException"/>，
    /// 调用方据此降级为「禁止删除」，绝不导致进程退出。
    /// </remarks>
    /// <param name="displayName">面向用户的能力名称。</param>
    /// <returns>可被调用方捕获并降级处理的异常。</returns>
    private Exception BackupCapabilityUnavailable(string displayName)
    {
        try
        {
            RequireRepositoryRoot();
        }
        catch (AppServicesUnavailableException)
        {
            return new AppServicesUnavailableException("还没找到仓库位置，暂时不能管理其他用户桌面的图标。");
        }

        AppLog.Warn(AppLogCategories.Unspecified, $"组合根缺少能力：{displayName}（待实现轨交付）。");
        return new AppServicesUnavailableException($"「{displayName}」这项能力还没装上，暂时不能删除其他用户桌面的图标。");
    }

    private string RequireRepositoryRoot()
    {
        if (!string.IsNullOrWhiteSpace(_repositoryRootPath))
        {
            return _repositoryRootPath;
        }

        LocalStateSnapshot snapshot = _localState.Read();
        if (!string.IsNullOrWhiteSpace(snapshot.RootPath))
        {
            return snapshot.RootPath;
        }

        throw new AppServicesUnavailableException("还没找到仓库位置，请先完成一次初始化。");
    }

    private LibraryLinksStore ResolveLibraryLinksStore()
    {
        string root = RequireRepositoryRoot();

        lock (_libraryLinksSync)
        {
            if (_libraryLinks is null || !string.Equals(_libraryLinksRoot, root, StringComparison.OrdinalIgnoreCase))
            {
                _libraryLinks = new LibraryLinksStore(_store, root);
                _libraryLinksRoot = root;
            }

            return _libraryLinks;
        }
    }

    private static string DisplayName(Type contractType) => contractType.Name switch
    {
        nameof(IKnownFolderService) => "已知文件夹读写",
        nameof(IShellRefreshService) => "桌面刷新",
        nameof(IShortcutParser) => "快捷方式解析",
        nameof(IShortcutScanner) => "快捷方式扫描",
        nameof(ILibraryService) => "快捷方式仓库",
        nameof(IDesktopService) => "桌面管理",
        nameof(IFileMigrationService) => "文件搬迁",
        nameof(IStartupService) => "开机自启",
        nameof(IHealthService) => "健康检查",
        nameof(IElevationService) => "管理员授权",
        nameof(ISettingsStore) => "设置读写",
        nameof(IWindowStyleService) => "悬浮球窗口样式",
        nameof(ILibraryItemEditor) => "图标仓库治理",
        nameof(IRepositoryInitializer) => "仓库初始化",
        nameof(ILegacyShortcutCleaner) => "旧桌面残留清理",
        nameof(IIconService) => "图标提取",
        nameof(IBackupManifestStore) => "备份清单",
        nameof(IBackupGate) => "备份闸门",
        _ => contractType.Name,
    };
}
