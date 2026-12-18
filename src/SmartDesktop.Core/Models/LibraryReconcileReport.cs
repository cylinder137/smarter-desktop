using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 链接库轻量对账报告（DESIGN.md 7.2.5、ADR-18 §7）。
/// </summary>
/// <remarks>
/// 对账只**标记不删除**：报告里没有删除动作，
/// 缺失条目由用户决定是登记到链接库还是移到回收站（7.8）。
/// </remarks>
public sealed record LibraryReconcileReport
{
    /// <summary>JSON 里有、links 目录里已经没有的条目 id。</summary>
    [JsonPropertyName("missingItemIds")]
    public List<string> MissingItemIds { get; init; } = [];

    /// <summary>links 目录里有、JSON 里没有登记的文件名。</summary>
    [JsonPropertyName("orphanFileNames")]
    public List<string> OrphanFileNames { get; init; } = [];

    /// <summary>本次核对的条目总数。</summary>
    [JsonPropertyName("checkedCount")]
    public int CheckedCount { get; init; }
}
