namespace SmartDesktop.Core.Models;

/// <summary>
/// 带 <c>schemaVersion</c> 字段、可被 <c>IJsonStore</c> 校验与迁移的文档根。
/// </summary>
/// <remarks>
/// <c>links.json</c>、<c>desktops.json</c>、<c>settings.json</c> 三份文档实现本接口。
/// 属性刻意可写：<c>IJsonStore</c> 写入前会把版本戳成 <see cref="SchemaVersions.Current"/>。
/// </remarks>
public interface ISchemaVersioned
{
    /// <summary>文档的 schema 版本号。</summary>
    int SchemaVersion { get; set; }
}
