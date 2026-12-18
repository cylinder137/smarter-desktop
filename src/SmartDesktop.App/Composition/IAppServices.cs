using SmartDesktop.App.Ports;
using SmartDesktop.Core.Contracts;

namespace SmartDesktop.App.Composition;

/// <summary>
/// App 层可见的全部依赖：8.4 冻结的 11 个契约 + E 轨补充的端口。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 8.4「App 获取实现的唯一合法路径是 Contracts 接口 + Core 组合根」与 ADR-11。
/// App 只认本接口，不引用任何 Core 实现类（8.4）。
/// </para>
/// <para>
/// 端口（<c>App/Ports</c>）是 8.4 尚未覆盖、但 E 轨界面必需的能力；
/// 在 Core 补齐契约前由测试项目的假实现或 Core 组合根提供（ADR-014 提案）。
/// </para>
/// </remarks>
public interface IAppServices
{
    /// <summary>已知文件夹读写（B 轨）。</summary>
    IKnownFolderService KnownFolders { get; }

    /// <summary>Shell 刷新（B 轨）。</summary>
    IShellRefreshService ShellRefresh { get; }

    /// <summary>.lnk 解析与可达性判定（C 轨）。</summary>
    IShortcutParser ShortcutParser { get; }

    /// <summary>快捷方式扫描（C 轨）。</summary>
    IShortcutScanner ShortcutScanner { get; }

    /// <summary>链接库治理（C 轨）。</summary>
    ILibraryService Library { get; }

    /// <summary>桌面增删改查与切换（D 轨）。</summary>
    IDesktopService Desktops { get; }

    /// <summary>普通文件迁移（D 轨）。</summary>
    IFileMigrationService FileMigration { get; }

    /// <summary>开机自启（B 轨）。</summary>
    IStartupService Startup { get; }

    /// <summary>健康检查与回退（B 轨）。</summary>
    IHealthService Health { get; }

    /// <summary>UAC 提权子进程（B 轨）。</summary>
    IElevationService Elevation { get; }

    /// <summary>设置读写（A 轨）。</summary>
    ISettingsStore Settings { get; }

    /// <summary>悬浮球窗口样式（端口）。</summary>
    IWindowStyleService WindowStyles { get; }

    /// <summary>桌面链接清单编辑（端口）。</summary>
    IDesktopLinkEditor DesktopLinks { get; }

    /// <summary>链接库条目治理（端口）。</summary>
    ILibraryItemEditor LibraryItems { get; }

    /// <summary>仓库初始化（端口）。</summary>
    IRepositoryInitializer Repository { get; }

    /// <summary>文件系统探测（端口）。</summary>
    IFileSystemProbe FileSystem { get; }

    /// <summary>打开路径（端口）。</summary>
    IShellLauncher Shell { get; }

    /// <summary>文件夹选择（端口）。</summary>
    IFolderPicker FolderPicker { get; }

    /// <summary>对话框服务（端口）。</summary>
    IDialogService Dialogs { get; }

    /// <summary>提权 payload 写盘（端口）。</summary>
    IElevationPayloadWriter ElevationPayloads { get; }

    /// <summary>窗口显示控制（端口）。</summary>
    IWindowHost Windows { get; }
}
