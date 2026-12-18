using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一次全量可达性核验的结果（DESIGN.md 5.7 第 3 步）。
/// </summary>
/// <remarks>
/// 核验只标记、不删除；"移除失效项"是 UI 侧的批量逻辑删除操作（7.3.3）。
/// </remarks>
public sealed record ReachabilityAudit
{
    /// <summary>核验完成时间（UTC）。</summary>
    public DateTime CheckedAt { get; init; }

    /// <summary>逐条核验结果。</summary>
    public List<ReachabilityAuditItem> Items { get; init; } = [];

    /// <summary>核验条目总数。</summary>
    [JsonIgnore]
    public int TotalCount => Items.Count;

    /// <summary>正常条目数。</summary>
    [JsonIgnore]
    public int ReachableCount => Count(ReachabilityStatus.Reachable);

    /// <summary>已失效条目数。</summary>
    [JsonIgnore]
    public int BrokenCount => Count(ReachabilityStatus.Broken);

    /// <summary>无目标条目数。</summary>
    [JsonIgnore]
    public int NoTargetCount => Count(ReachabilityStatus.NoTarget);

    /// <summary>未检测（网络路径）条目数。</summary>
    [JsonIgnore]
    public int UncheckedCount => Count(ReachabilityStatus.UncheckedNetwork);

    /// <summary>已失效条目明细。</summary>
    [JsonIgnore]
    public IReadOnlyList<ReachabilityAuditItem> BrokenItems =>
        Items.Where(i => i.Reachability.Status == ReachabilityStatus.Broken).ToList();

    /// <summary>空核验结果，用于"未执行核验"的占位。</summary>
    public static ReachabilityAudit Empty { get; } = new();

    private int Count(ReachabilityStatus status) => Items.Count(i => i.Reachability.Status == status);
}
