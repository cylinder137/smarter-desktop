namespace SmartDesktop.Core.Models;

/// <summary>
/// 迁移计划中的一项（DESIGN.md 4.3）。
/// </summary>
/// <remarks>
/// <see cref="Selected"/> 刻意可写：向导 UI 需要逐项勾选 / 取消勾选。
/// </remarks>
public sealed record MigrationPlanItem
{
    /// <summary>源路径（绝对路径）。</summary>
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>该项所在的扫描根目录。</summary>
    public string SourceRoot { get; init; } = string.Empty;

    /// <summary>显示名称（文件名或目录名）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>项类型。</summary>
    public MigrationItemKind Kind { get; init; } = MigrationItemKind.File;

    /// <summary>大小（字节）；文件夹为递归合计或 0，由实现方决定。</summary>
    public long SizeBytes { get; init; }

    /// <summary>最后修改时间（UTC）。</summary>
    public DateTime LastWriteTimeUtc { get; init; }

    /// <summary>是否位于公共桌面（移动需要提权，7.5）。</summary>
    public bool RequiresElevation { get; init; }

    /// <summary>计划迁入的目标路径（已处理同名冲突序号后缀）。</summary>
    public string PlannedTargetPath { get; init; } = string.Empty;

    /// <summary>是否勾选迁移；默认勾选（4.3）。</summary>
    public bool Selected { get; set; } = true;
}
