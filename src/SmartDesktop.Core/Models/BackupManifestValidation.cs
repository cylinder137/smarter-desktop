using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 备份清单的校验结果（ADR-026 / ADR-027）。
/// </summary>
/// <remarks>
/// 校验通过才允许进入维护；失败项给出面向用户的中文原因。
/// </remarks>
public sealed record BackupManifestValidation
{
    /// <summary>清单是否有效（可解析 + 副本齐全 + 哈希匹配）。</summary>
    [JsonPropertyName("isValid")]
    public bool IsValid { get; init; }

    /// <summary>本次校验的条目总数。</summary>
    [JsonPropertyName("checkedCount")]
    public int CheckedCount { get; init; }

    /// <summary>副本缺失的条目。</summary>
    [JsonPropertyName("missingEntries")]
    public List<BackupManifestEntry> MissingEntries { get; init; } = [];

    /// <summary>哈希不匹配的条目。</summary>
    [JsonPropertyName("hashMismatchEntries")]
    public List<BackupManifestEntry> HashMismatchEntries { get; init; } = [];

    /// <summary>校验结论（面向用户的中文文案）。</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}
