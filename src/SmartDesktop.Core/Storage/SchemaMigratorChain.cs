using System.Text.Json.Nodes;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// schema 迁移链：按版本号把旧文档逐级升级到当前版本（DESIGN.md 3.5）。
/// </summary>
/// <remarks>
/// 链上每一步以 <see cref="ISchemaMigrator.FromVersion"/> 索引；
/// 缺少某一级的迁移器时升级失败，读取端据此返回
/// <see cref="JsonLoadStatus.UnsupportedVersion"/>，而不是猜测性地改写用户数据。
/// </remarks>
public sealed class SchemaMigratorChain
{
    /// <summary>空链：不做任何迁移，只接受当前版本。</summary>
    public static SchemaMigratorChain Empty { get; } = new([], SchemaVersions.Current);

    private readonly Dictionary<int, ISchemaMigrator> _steps;

    /// <summary>链的目标版本（升级终点）。</summary>
    public int CurrentVersion { get; }

    /// <summary>构造迁移链。</summary>
    /// <param name="migrators">迁移器集合；同一 <c>FromVersion</c> 不允许重复。</param>
    /// <param name="currentVersion">升级终点版本，默认 <see cref="SchemaVersions.Current"/>。</param>
    /// <exception cref="ArgumentException">迁移器非法（版本不递增或 <c>FromVersion</c> 重复）。</exception>
    public SchemaMigratorChain(IEnumerable<ISchemaMigrator> migrators, int currentVersion = SchemaVersions.Current)
    {
        ArgumentNullException.ThrowIfNull(migrators);

        _steps = [];
        foreach (ISchemaMigrator migrator in migrators)
        {
            ArgumentNullException.ThrowIfNull(migrator);

            if (migrator.ToVersion <= migrator.FromVersion)
            {
                throw new ArgumentException(
                    $"迁移器 {migrator.GetType().Name} 的 ToVersion({migrator.ToVersion}) 必须大于 FromVersion({migrator.FromVersion})。",
                    nameof(migrators));
            }

            if (!_steps.TryAdd(migrator.FromVersion, migrator))
            {
                throw new ArgumentException(
                    $"FromVersion {migrator.FromVersion} 存在重复的迁移器。",
                    nameof(migrators));
            }
        }

        CurrentVersion = currentVersion;
    }

    /// <summary>尝试把文档从指定版本升级到 <see cref="CurrentVersion"/>。</summary>
    /// <param name="document">源文档。</param>
    /// <param name="fromVersion">文档当前的 schema 版本。</param>
    /// <param name="upgraded">升级后的文档；失败时为 <see langword="null"/>。</param>
    /// <param name="error">失败原因；成功时为 <see langword="null"/>。</param>
    /// <returns>是否升级成功。</returns>
    public bool TryUpgrade(JsonObject document, int fromVersion, out JsonObject? upgraded, out string? error)
    {
        ArgumentNullException.ThrowIfNull(document);

        upgraded = null;
        error = null;

        if (fromVersion == CurrentVersion)
        {
            upgraded = document;
            return true;
        }

        if (fromVersion > CurrentVersion)
        {
            error = $"文档 schema 版本 {fromVersion} 高于当前支持的版本 {CurrentVersion}。";
            return false;
        }

        JsonObject current = document;
        int version = fromVersion;
        while (version < CurrentVersion)
        {
            if (!_steps.TryGetValue(version, out ISchemaMigrator? migrator))
            {
                error = $"缺少 schema 版本 {version} 的迁移器，无法升级到 {CurrentVersion}。";
                return false;
            }

            try
            {
                current = migrator.Migrate(current) ?? throw new InvalidOperationException(
                    $"迁移器 {migrator.GetType().Name} 返回了 null。");
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                error = $"schema 迁移 {migrator.FromVersion} → {migrator.ToVersion} 失败：{ex.Message}";
                return false;
            }

            version = migrator.ToVersion;

            // 每一步都把版本号写回文档，避免迁移器遗漏导致下一级读取到旧版本号。
            current["schemaVersion"] = version;
        }

        upgraded = current;
        return true;
    }
}
