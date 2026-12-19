namespace SmartDesktop.Core.Models;

/// <summary>
/// 【桌面】类型（DESIGN.md 3.3）。
/// </summary>
public enum DesktopKind
{
    /// <summary>普通桌面。</summary>
    Normal,

    /// <summary>文件仓库（<c>&lt;root&gt;\files</c>）：不可删除，可重命名显示名。</summary>
    Files,

    /// <summary>外部用户桌面（ADR-023）：运行时枚举得到，<strong>不写入</strong> <c>desktops.json</c>。</summary>
    External
}
