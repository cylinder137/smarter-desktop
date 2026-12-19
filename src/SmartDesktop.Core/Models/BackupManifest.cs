using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 备份清单（<c>&lt;root&gt;\.smartsd\backup-manifest.json</c>，ADR-026）。
/// </summary>
/// <remarks>
/// 清单是<strong>索引</strong>而不是备份本体：备份本体在 <c>&lt;root&gt;\links</c>。
/// 它的存在与否就是「首次运行 / 备份是否已完成」的判据。
/// </remarks>
public sealed record BackupManifest : ISchemaVersioned
{
    /// <inheritdoc/>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = SchemaVersions.Current;

    /// <summary>备份完成时间（UTC）。</summary>
    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; init; }

    /// <summary>本次扫描根列表。</summary>
    [JsonPropertyName("scanRoots")]
    public List<string> ScanRoots { get; init; } = [];

    /// <summary>已备份条目。</summary>
    [JsonPropertyName("entries")]
    public List<BackupManifestEntry> Entries { get; init; } = [];
}
