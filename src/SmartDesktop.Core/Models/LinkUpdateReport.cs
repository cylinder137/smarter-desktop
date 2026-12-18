using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// "更新链接库"的变更报告（DESIGN.md 5.7 第 4 步）。
/// </summary>
/// <remarks>
/// 报告口径：新增 N / 更新 M / 已移除 K / 失效 J，并列出失效项与被忽略项。
/// 各计数由明细列表派生，避免明细与计数不一致。
/// </remarks>
public sealed record LinkUpdateReport
{
    /// <summary>开始时间（UTC）。</summary>
    public DateTime StartedAt { get; init; }

    /// <summary>完成时间（UTC）。</summary>
    public DateTime CompletedAt { get; init; }

    /// <summary>本次新增的条目。</summary>
    public List<LibraryItem> Added { get; init; } = [];

    /// <summary>本次更新（取最新副本）的条目。</summary>
    public List<LibraryItem> Updated { get; init; } = [];

    /// <summary>当前处于"已移除"状态的条目。</summary>
    public List<LibraryItem> Removed { get; init; } = [];

    /// <summary>被忽略的重新出现项（<c>removed = true</c> 不回填）。</summary>
    public List<IgnoredShortcutEntry> Ignored { get; init; } = [];

    /// <summary>本次可达性核验结果。</summary>
    public ReachabilityAudit Audit { get; init; } = ReachabilityAudit.Empty;

    /// <summary>扫描 / 复制过程中记录的错误（路径 + 原因），不影响其余项。</summary>
    public List<string> Errors { get; init; } = [];

    /// <summary>新增数。</summary>
    [JsonIgnore]
    public int AddedCount => Added.Count;

    /// <summary>更新数。</summary>
    [JsonIgnore]
    public int UpdatedCount => Updated.Count;

    /// <summary>已移除数。</summary>
    [JsonIgnore]
    public int RemovedCount => Removed.Count;

    /// <summary>失效数。</summary>
    [JsonIgnore]
    public int BrokenCount => Audit.BrokenCount;

    /// <summary>被忽略的重新出现项数量。</summary>
    [JsonIgnore]
    public int IgnoredCount => Ignored.Count;
}
