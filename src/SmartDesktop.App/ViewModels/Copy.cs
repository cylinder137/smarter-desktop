namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 界面文案常量（DESIGN.md 6.5：面向普通用户，不用工程术语）。
/// </summary>
/// <remarks>
/// 6.5 已确定的表达方式集中放在这里，避免各 ViewModel 各写一套而走样。
/// 新增文案时同样遵守：说人话、按钮用动词短语。
/// </remarks>
public static class Copy
{
    /// <summary>切换桌面主按钮。</summary>
    public const string SwitchToDesktop = "换到这套桌面";

    /// <summary>把桌面文件挪走（对应"迁移普通文件至 files 目录"）。</summary>
    public const string MoveFilesAway = "把文件挪走";

    /// <summary>把公共桌面图标收进仓库。</summary>
    public const string CollectIntoLibrary = "收进仓库";

    /// <summary>检查图标还有效吗（对应"核验可达性"）。</summary>
    public const string CheckIcons = "检查图标";

    /// <summary>更新链接库主按钮。</summary>
    public const string UpdateLibrary = "更新链接库";

    /// <summary>链接库的用户-facing 名称（对应"链接库 / 快捷方式唯一副本库"）。</summary>
    public const string LibraryName = "快捷方式仓库";

    /// <summary>链接库首次出现时的说明。</summary>
    public const string LibraryFirstTimeHint =
        "快捷方式仓库：所有桌面图标只在这里存一份，换桌面时由它分发到各套桌面。";

    /// <summary>失效图标的说法（对应"目标不可达 / 失效快捷方式"）。</summary>
    public const string BrokenIcon = "这个图标用不了了";

    /// <summary>公共桌面项的说法。</summary>
    public const string CommonItems = "所有人都能看到的桌面图标";

    /// <summary>换一套桌面（对应"FOLDERID_Desktop 路径切换"）。</summary>
    public const string SwitchDesktop = "换一套桌面";

    /// <summary>管理桌面入口。</summary>
    public const string ManageDesktops = "管理桌面";

    /// <summary>文件仓库桌面名。</summary>
    public const string FilesDesktop = "文件仓库";

    /// <summary>默认桌面名。</summary>
    public const string DefaultDesktop = "默认桌面";

    /// <summary>尚未接入实现层时的统一提示前缀。</summary>
    public const string NotReady = "程序还没准备好";
}
