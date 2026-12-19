using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 提权 payload 中的一个操作（DESIGN.md 7.5）。
/// </summary>
public sealed record ElevationOperation
{
    /// <summary>操作类型，取值见 <see cref="ElevationOperationKinds"/>。</summary>
    [JsonPropertyName("op")]
    public string Op { get; init; } = string.Empty;

    /// <summary>源路径；必须位于公共桌面目录内，子进程需校验。</summary>
    [JsonPropertyName("sourcePath")]
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>目标名称（可选）。</summary>
    [JsonPropertyName("targetName")]
    public string? TargetName { get; init; }

    /// <summary>
    /// 目标目录（可选，ADR-15）。子进程必须校验它落在仓库白名单根之下，
    /// 白名单根来自本地状态指针，不来自本字段。
    /// </summary>
    [JsonPropertyName("targetDirectory")]
    public string? TargetDirectory { get; init; }

    /// <summary>
    /// 目标用户名（可选，ADR-25 / ADR-026）。
    /// </summary>
    /// <remarks>
    /// <strong>只是意图声明，不是白名单根</strong>：子进程必须自行枚举用户桌面，
    /// 用自己枚举到的集合复核目标路径（ADR-15 第 3 条同一原则）。
    /// </remarks>
    [JsonPropertyName("owner")]
    public string? Owner { get; init; }

    /// <summary>
    /// 删除凭据：备份清单中记录的源文件哈希（ADR-026 / ADR-027）。
    /// </summary>
    /// <remarks>
    /// 子进程必须独立复核备份副本存在且哈希匹配，否则拒绝该项删除。
    /// </remarks>
    [JsonPropertyName("backupEntrySha256")]
    public string? BackupEntrySha256 { get; init; }

    /// <summary>删除凭据：备份清单中登记的源路径（ADR-026 / ADR-027）。</summary>
    [JsonPropertyName("backupSourcePath")]
    public string? BackupSourcePath { get; init; }
}
