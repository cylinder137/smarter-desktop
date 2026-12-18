using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 普通文件迁移计划（DESIGN.md 4.3 / 7.6）。
/// </summary>
/// <remarks>
/// <c>Plan</c> 只读扫描、不移动任何文件；<c>Execute</c> 按勾选项执行。
/// </remarks>
public sealed record MigrationPlan
{
    /// <summary>计划生成时间（UTC）。</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>迁入目标目录（<c>&lt;root&gt;\files</c>）。</summary>
    public string TargetDirectory { get; init; } = string.Empty;

    /// <summary>扫描源根目录。</summary>
    public List<string> SourceRoots { get; init; } = [];

    /// <summary>计划项；默认全选。</summary>
    public List<MigrationPlanItem> Items { get; init; } = [];

    /// <summary>已勾选项数量。</summary>
    [JsonIgnore]
    public int SelectedCount => Items.Count(i => i.Selected);

    /// <summary>已勾选项合计大小（字节）。</summary>
    [JsonIgnore]
    public long SelectedTotalBytes => Items.Where(i => i.Selected).Sum(i => i.SizeBytes);

    /// <summary>已勾选项中是否存在需要提权的项。</summary>
    [JsonIgnore]
    public bool RequiresElevation => Items.Any(i => i.Selected && i.RequiresElevation);
}
