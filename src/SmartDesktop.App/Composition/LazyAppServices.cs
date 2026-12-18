using SmartDesktop.App.Ports;
using SmartDesktop.App.Services;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.App.Composition;

/// <summary>
/// 延迟解析的依赖集合：每个 Core 契约在<strong>首次访问</strong>时才向组合根解析。
/// </summary>
/// <remarks>
/// <para>
/// 解决两个互相纠缠的启动死锁：
/// </para>
/// <list type="number">
/// <item><description><strong>未初始化</strong>：组合根里需要仓库根目录的契约
/// （<c>ILibraryService</c> / <c>ISettingsStore</c> / <c>IDesktopService</c> /
/// <c>IFileMigrationService</c>，以及间接依赖它们的 <c>IHealthService</c>）
/// 在本地状态指针为空时一律抛异常。而初始化向导的第 1 步正是<strong>要建这个仓库</strong>，
/// 于是"没初始化 → 装不出依赖 → 程序退出 → 永远初始化不了"。</description></item>
/// <item><description><strong>未交付</strong>：尚未交付实现的契约（如 C 轨的
/// <c>ILibraryItemEditor</c>）在组合根里是 <c>throw NotYetDelivered</c>。
/// 启动期一次性装配会把它们与"未初始化"混为一谈，导致向导整体不可达。</description></item>
/// </list>
/// <para>
/// 本类把失败点从<strong>启动时</strong>推迟到<strong>使用时</strong>：解析成功的实例会被缓存，
/// <strong>解析失败不缓存</strong>，因此向导第 1 步建好仓库后，后续步骤再访问同一契约会自动重新解析并成功。
/// 这不是静默降级 —— 取不到时抛面向用户的 <see cref="AppServicesUnavailableException"/>，
/// 错误信息指明是哪一项能力（ADR-17「缺项不静默降级」）。
/// </para>
/// <para>
/// 约束（8.4）：本类只按<strong>契约接口类型</strong>向组合根取值，不引用任何 Core 实现类。
/// </para>
/// </remarks>
public sealed class LazyAppServices : IAppServices
{
    private readonly Func<Type, object> _resolver;
    private readonly Dictionary<Type, object> _resolved = [];
    private readonly object _sync = new();

    /// <summary>构造延迟依赖集合。</summary>
    /// <param name="resolver">按契约接口类型向组合根取实现的解析器；取不到时必须抛面向用户的异常。</param>
    /// <param name="fileSystem">磁盘探测（App 侧端口）。</param>
    /// <param name="shell">打开路径（App 侧端口）。</param>
    /// <param name="folderPicker">文件夹选择（App 侧端口）。</param>
    /// <param name="dialogs">对话框服务（App 侧端口）。</param>
    /// <param name="elevationPayloads">提权 payload 写盘（App 侧端口）。</param>
    /// <param name="windows">窗口显示控制（App 侧端口）。</param>
    /// <exception cref="ArgumentNullException">任一参数为 <see langword="null"/>。</exception>
    public LazyAppServices(
        Func<Type, object> resolver,
        IFileSystemProbe fileSystem,
        IShellLauncher shell,
        IFolderPicker folderPicker,
        IDialogService dialogs,
        IElevationPayloadWriter elevationPayloads,
        IWindowHost windows)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(folderPicker);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(elevationPayloads);
        ArgumentNullException.ThrowIfNull(windows);

        _resolver = resolver;

        FileSystem = fileSystem;
        Shell = shell;
        FolderPicker = folderPicker;
        Dialogs = dialogs;
        ElevationPayloads = elevationPayloads;
        Windows = windows;
    }

    /// <inheritdoc/>
    public IKnownFolderService KnownFolders => Get<IKnownFolderService>();

    /// <inheritdoc/>
    public IShellRefreshService ShellRefresh => Get<IShellRefreshService>();

    /// <inheritdoc/>
    public IShortcutParser ShortcutParser => Get<IShortcutParser>();

    /// <inheritdoc/>
    public IShortcutScanner ShortcutScanner => Get<IShortcutScanner>();

    /// <inheritdoc/>
    public ILibraryService Library => Get<ILibraryService>();

    /// <inheritdoc/>
    public IDesktopService Desktops => Get<IDesktopService>();

    /// <inheritdoc/>
    public IFileMigrationService FileMigration => Get<IFileMigrationService>();

    /// <inheritdoc/>
    public IStartupService Startup => Get<IStartupService>();

    /// <inheritdoc/>
    public IHealthService Health => Get<IHealthService>();

    /// <inheritdoc/>
    public IElevationService Elevation => Get<IElevationService>();

    /// <inheritdoc/>
    public ISettingsStore Settings => Get<ISettingsStore>();

    /// <inheritdoc/>
    public IWindowStyleService WindowStyles => Get<IWindowStyleService>();

    /// <inheritdoc/>
    public ILibraryItemEditor LibraryItems => Get<ILibraryItemEditor>();

    /// <inheritdoc/>
    public IRepositoryInitializer Repository => Get<IRepositoryInitializer>();

    /// <inheritdoc/>
    /// <remarks>
    /// 端口职责已由 ADR-18 §3 并入 <see cref="IDesktopService"/>，这里按需转发；
    /// <see cref="DesktopLinkEditorAdapter"/> 依赖 <see cref="Desktops"/>，因此同样延迟构造。
    /// </remarks>
    public IDesktopLinkEditor DesktopLinks
    {
        get
        {
            lock (_sync)
            {
                if (!_resolved.TryGetValue(typeof(IDesktopLinkEditor), out object? cached))
                {
                    cached = new DesktopLinkEditorAdapter(Desktops);
                    _resolved[typeof(IDesktopLinkEditor)] = cached;
                }

                return (IDesktopLinkEditor)cached;
            }
        }
    }

    /// <inheritdoc/>
    public IFileSystemProbe FileSystem { get; }

    /// <inheritdoc/>
    public IShellLauncher Shell { get; }

    /// <inheritdoc/>
    public IFolderPicker FolderPicker { get; }

    /// <inheritdoc/>
    public IDialogService Dialogs { get; }

    /// <inheritdoc/>
    public IElevationPayloadWriter ElevationPayloads { get; }

    /// <inheritdoc/>
    public IWindowHost Windows { get; }

    /// <summary>
    /// 探测某个契约当前能否解析（不缓存、不抛异常）。
    /// </summary>
    /// <typeparam name="T">契约接口类型。</typeparam>
    /// <returns>能取到实现时为 <see langword="true"/>。</returns>
    /// <remarks>供启动流程判断"仓库是否已初始化"等状态，不作为依赖获取途径。</remarks>
    public bool CanResolve<T>()
        where T : class
    {
        lock (_sync)
        {
            if (_resolved.ContainsKey(typeof(T)))
            {
                return true;
            }

            try
            {
                _ = _resolver(typeof(T));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    private T Get<T>()
        where T : class
    {
        lock (_sync)
        {
            if (_resolved.TryGetValue(typeof(T), out object? cached))
            {
                return (T)cached;
            }

            // 解析失败不写缓存：向导第 1 步建好仓库后，下一次访问会重新解析并成功。
            object value = _resolver(typeof(T));
            _resolved[typeof(T)] = value;
            return (T)value;
        }
    }
}
