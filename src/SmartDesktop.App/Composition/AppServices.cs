using SmartDesktop.App.Ports;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.App.Composition;

/// <summary>
/// <see cref="IAppServices"/> 的不可变实现：只做装配，不含业务逻辑（ADR-11）。
/// </summary>
/// <remarks>
/// 由组合根或测试项目的假实现填充；App 内部一律通过 <see cref="IAppServices"/> 消费。
/// </remarks>
public sealed class AppServices : IAppServices
{
    /// <summary>构造依赖集合。</summary>
    /// <param name="knownFolders">已知文件夹读写。</param>
    /// <param name="shellRefresh">Shell 刷新。</param>
    /// <param name="shortcutParser">.lnk 解析。</param>
    /// <param name="shortcutScanner">快捷方式扫描。</param>
    /// <param name="library">链接库治理。</param>
    /// <param name="desktops">桌面增删改查与切换。</param>
    /// <param name="fileMigration">普通文件迁移。</param>
    /// <param name="startup">开机自启。</param>
    /// <param name="health">健康检查。</param>
    /// <param name="elevation">提权子进程。</param>
    /// <param name="settings">设置读写。</param>
    /// <param name="windowStyles">悬浮球窗口样式。</param>
    /// <param name="desktopLinks">桌面链接清单编辑。</param>
    /// <param name="libraryItems">链接库条目治理。</param>
    /// <param name="repository">仓库初始化。</param>
    /// <param name="fileSystem">文件系统探测。</param>
    /// <param name="shell">打开路径。</param>
    /// <param name="folderPicker">文件夹选择。</param>
    /// <param name="dialogs">对话框服务。</param>
    /// <param name="elevationPayloads">提权 payload 写盘。</param>
    /// <param name="windows">窗口显示控制。</param>
    /// <exception cref="ArgumentNullException">任一依赖为 <see langword="null"/>。</exception>
    public AppServices(
        IKnownFolderService knownFolders,
        IShellRefreshService shellRefresh,
        IShortcutParser shortcutParser,
        IShortcutScanner shortcutScanner,
        ILibraryService library,
        IDesktopService desktops,
        IFileMigrationService fileMigration,
        IStartupService startup,
        IHealthService health,
        IElevationService elevation,
        ISettingsStore settings,
        IWindowStyleService windowStyles,
        IDesktopLinkEditor desktopLinks,
        ILibraryItemEditor libraryItems,
        IRepositoryInitializer repository,
        IFileSystemProbe fileSystem,
        IShellLauncher shell,
        IFolderPicker folderPicker,
        IDialogService dialogs,
        IElevationPayloadWriter elevationPayloads,
        IWindowHost windows)
    {
        ArgumentNullException.ThrowIfNull(knownFolders);
        ArgumentNullException.ThrowIfNull(shellRefresh);
        ArgumentNullException.ThrowIfNull(shortcutParser);
        ArgumentNullException.ThrowIfNull(shortcutScanner);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(desktops);
        ArgumentNullException.ThrowIfNull(fileMigration);
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(elevation);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(windowStyles);
        ArgumentNullException.ThrowIfNull(desktopLinks);
        ArgumentNullException.ThrowIfNull(libraryItems);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(folderPicker);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(elevationPayloads);
        ArgumentNullException.ThrowIfNull(windows);

        KnownFolders = knownFolders;
        ShellRefresh = shellRefresh;
        ShortcutParser = shortcutParser;
        ShortcutScanner = shortcutScanner;
        Library = library;
        Desktops = desktops;
        FileMigration = fileMigration;
        Startup = startup;
        Health = health;
        Elevation = elevation;
        Settings = settings;
        WindowStyles = windowStyles;
        DesktopLinks = desktopLinks;
        LibraryItems = libraryItems;
        Repository = repository;
        FileSystem = fileSystem;
        Shell = shell;
        FolderPicker = folderPicker;
        Dialogs = dialogs;
        ElevationPayloads = elevationPayloads;
        Windows = windows;
    }

    /// <inheritdoc/>
    public IKnownFolderService KnownFolders { get; }

    /// <inheritdoc/>
    public IShellRefreshService ShellRefresh { get; }

    /// <inheritdoc/>
    public IShortcutParser ShortcutParser { get; }

    /// <inheritdoc/>
    public IShortcutScanner ShortcutScanner { get; }

    /// <inheritdoc/>
    public ILibraryService Library { get; }

    /// <inheritdoc/>
    public IDesktopService Desktops { get; }

    /// <inheritdoc/>
    public IFileMigrationService FileMigration { get; }

    /// <inheritdoc/>
    public IStartupService Startup { get; }

    /// <inheritdoc/>
    public IHealthService Health { get; }

    /// <inheritdoc/>
    public IElevationService Elevation { get; }

    /// <inheritdoc/>
    public ISettingsStore Settings { get; }

    /// <inheritdoc/>
    public IWindowStyleService WindowStyles { get; }

    /// <inheritdoc/>
    public IDesktopLinkEditor DesktopLinks { get; }

    /// <inheritdoc/>
    public ILibraryItemEditor LibraryItems { get; }

    /// <inheritdoc/>
    public IRepositoryInitializer Repository { get; }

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
}
