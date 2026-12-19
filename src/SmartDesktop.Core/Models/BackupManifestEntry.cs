using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 备份清单的一条记录（ADR-026）。
/// </summary>
/// <remarks>
/// 记录"源文件 → links 内副本"的对应关系与哈希；
/// 删除闸门据此判断"删了能不能恢复"。
/// </remarks>
public sealed record BackupManifestEntry
{
    /// <summary>源 .lnk 绝对路径（他人桌面上的原文件）。</summary>
    [JsonPropertyName("sourcePath")]
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>所属用户名。</summary>
    [JsonPropertyName("owner")]
    public string Owner { get; init; } = string.Empty;

    /// <summary><c>&lt;root&gt;\links</c> 内副本文件名。</summary>
    [JsonPropertyName("linksFileName")]
    public string LinksFileName { get; init; } = string.Empty;

    /// <summary>源文件大小（字节）。</summary>
    [JsonPropertyName("sizeBytes")]
    public long SizeBytes { get; init; }

    /// <summary>源文件最后写入时间（UTC）。</summary>
    [JsonPropertyName("lastWriteTimeUtc")]
    public DateTime LastWriteTimeUtc { get; init; }

    /// <summary>源文件哈希（小写十六进制，SHA-256）。</summary>
    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = string.Empty;

    /// <summary>入库时间（UTC）。</summary>
    [JsonPropertyName("backedUpAt")]
    public DateTime BackedUpAt { get; init; }
}
