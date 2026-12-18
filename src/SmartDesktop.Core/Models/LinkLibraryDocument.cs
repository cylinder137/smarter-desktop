using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// <c>links.json</c> 文档根（DESIGN.md 3.2）。
/// </summary>
public sealed record LinkLibraryDocument : ISchemaVersioned
{
    /// <inheritdoc/>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = SchemaVersions.Current;

    /// <summary>文档最后更新时间（UTC）。</summary>
    [JsonPropertyName("updatedAt")]
    public DateTime UpdatedAt { get; init; }

    /// <summary>链接库条目集合。</summary>
    [JsonPropertyName("items")]
    public List<LibraryItem> Items { get; init; } = [];
}
