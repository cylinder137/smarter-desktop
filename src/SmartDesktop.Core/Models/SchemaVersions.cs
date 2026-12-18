namespace SmartDesktop.Core.Models;

/// <summary>
/// 三份 JSON 的 schema 版本常量。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 3.5：<c>schemaVersion</c> 不匹配时读取端走 <c>ISchemaMigrator</c> 链升级；
/// 当前仅有版本 1，迁移接口为预留。
/// </remarks>
public static class SchemaVersions
{
    /// <summary>当前代码读写的 schema 版本。</summary>
    public const int Current = 1;
}
