namespace SmartDesktop.Core.Models;

/// <summary>
/// 单项迁移结果状态（DESIGN.md 4.3 / 7.6）。
/// </summary>
public enum MigrationStatus
{
    /// <summary>已成功迁入目标目录。</summary>
    Moved,

    /// <summary>迁移失败；原文件保留不动。</summary>
    Failed,

    /// <summary>未勾选或被用户跳过。</summary>
    Skipped
}
