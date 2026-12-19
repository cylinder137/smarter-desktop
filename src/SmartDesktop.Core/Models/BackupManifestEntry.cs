using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 备份清单的一条记录（ADR-026 决策 2、DESIGN.md 3.2.1）。
/// </summary>
/// <remarks>
/// 记录"源文件 → links 内副本"的对应关系与副本指纹；
/// 删除闸门据此判断"删了能不能恢复"。
/// 字段名与 JSON 键名以 DESIGN.md 3.2.1 的 <c>backup-manifest.json</c> 示例为准。
/// </remarks>
public sealed record BackupManifestEntry
{
    /// <summary>被备份的源 .lnk 绝对路径。</summary>
    [JsonPropertyName("sourcePath")]
    public string SourcePath { get; init; } = string.Empty;

    /// <summary><c>links</c> 目录内的副本文件名。</summary>
    [JsonPropertyName("linkFileName")]
    public string LinkFileName { get; init; } = string.Empty;

    /// <summary>副本大小（字节）。</summary>
    [JsonPropertyName("size")]
    public long Size { get; init; }

    /// <summary>副本最后写入时间（UTC）。</summary>
    [JsonPropertyName("writtenAt")]
    public DateTime WrittenAt { get; init; }

    /// <summary>副本的 SHA-256（小写十六进制）；删除闸门以此为凭据（ADR-025 决策 4）。</summary>
    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = string.Empty;
}
