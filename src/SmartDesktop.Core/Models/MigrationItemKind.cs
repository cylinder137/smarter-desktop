namespace SmartDesktop.Core.Models;

/// <summary>
/// 可迁移项的类型（DESIGN.md 4.3）。
/// </summary>
public enum MigrationItemKind
{
    /// <summary>普通文件。</summary>
    File,

    /// <summary>文件夹。</summary>
    Directory,

    /// <summary>网络快捷方式（.url），在向导中单列一组，由用户决定是否一并迁移。</summary>
    NetworkShortcut
}
