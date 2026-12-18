using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一次迁移执行的结果报告（DESIGN.md 4.3）。
/// </summary>
/// <remarks>
/// 单文件失败不中断整批，失败项记入报告，由用户决定重试或跳过。
/// </remarks>
public sealed record MigrationResult
{
    /// <summary>开始时间（UTC）。</summary>
    public DateTime StartedAt { get; init; }

    /// <summary>完成时间（UTC）。</summary>
    public DateTime CompletedAt { get; init; }

    /// <summary>逐项结果。</summary>
    public List<MigrationResultItem> Items { get; init; } = [];

    /// <summary>成功数。</summary>
    [JsonIgnore]
    public int MovedCount => Count(MigrationStatus.Moved);

    /// <summary>失败数。</summary>
    [JsonIgnore]
    public int FailedCount => Count(MigrationStatus.Failed);

    /// <summary>跳过数。</summary>
    [JsonIgnore]
    public int SkippedCount => Count(MigrationStatus.Skipped);

    /// <summary>是否存在失败项。</summary>
    [JsonIgnore]
    public bool HasFailures => FailedCount > 0;

    /// <summary>成功迁移的合计字节数。</summary>
    [JsonIgnore]
    public long MovedBytes => Items.Where(i => i.Status == MigrationStatus.Moved).Sum(i => i.MovedBytes);

    private int Count(MigrationStatus status) => Items.Count(i => i.Status == status);
}
