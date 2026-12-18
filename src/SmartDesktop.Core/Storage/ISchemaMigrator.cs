using System.Text.Json.Nodes;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// 单步 schema 迁移器（DESIGN.md 3.5）。
/// </summary>
/// <remarks>
/// 当前只有版本 1，本接口为<strong>预留</strong>：升级到版本 2 时新增一个
/// <c>FromVersion = 1, ToVersion = 2</c> 的实现并注册进 <see cref="SchemaMigratorChain"/>，
/// 读取端无需改动。
/// </remarks>
public interface ISchemaMigrator
{
    /// <summary>源版本。</summary>
    int FromVersion { get; }

    /// <summary>目标版本，必须大于 <see cref="FromVersion"/>。</summary>
    int ToVersion { get; }

    /// <summary>把文档从 <see cref="FromVersion"/> 升级到 <see cref="ToVersion"/>。</summary>
    /// <param name="document">源版本文档；实现方可以就地修改并返回同一实例。</param>
    /// <returns>升级后的文档。</returns>
    JsonObject Migrate(JsonObject document);
}
