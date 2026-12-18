using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// <c>desktops.json</c> 文档根（DESIGN.md 3.3）。
/// </summary>
public sealed record DesktopCatalogDocument : ISchemaVersioned
{
    /// <inheritdoc/>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = SchemaVersions.Current;

    /// <summary>
    /// 当前桌面 id。与 <c>settings.json</c> 的同名字段冗余保存一份，便于崩溃后恢复；
    /// <strong>以 settings 为准</strong>（3.3）。
    /// </summary>
    [JsonPropertyName("currentDesktopId")]
    public string? CurrentDesktopId { get; init; }

    /// <summary>全部【桌面】定义，含文件仓库。</summary>
    [JsonPropertyName("desktops")]
    public List<DesktopDefinition> Desktops { get; init; } = [];
}
