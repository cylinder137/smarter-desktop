using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 链接库（links）治理契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 3.2 / 7.2：全局唯一副本 + 每桌面清单；
/// <c>removed</c> 条目在"更新链接库"时不回填（7.2.4）；
/// 失效项只标记不自动删除（7.3.3）。
/// <para>
/// <strong>维护前需过备份闸门</strong>（ADR-027）：执行扫描 / 同步 / 删除类动作前，
/// 必须先确认备份清单存在且覆盖将被删除的每一个 .lnk；未覆盖一律拒绝删除。
/// </para>
/// </remarks>
public interface ILibraryService
{
    /// <summary>读取链接库条目。</summary>
    /// <param name="includeRemoved">是否包含 <c>removed = true</c> 的条目。</param>
    /// <returns>链接库条目列表。</returns>
    IReadOnlyList<LibraryItem> GetItems(bool includeRemoved = false);

    /// <summary>新增或更新一个链接库条目，并把副本收进 links 目录。</summary>
    /// <param name="item">待写入的条目；id 由规范化目标决定。</param>
    /// <param name="lnkSourcePath">来源 .lnk 路径，用于复制副本与记录来源。</param>
    /// <returns>落库后的条目。</returns>
    LibraryItem Upsert(LibraryItem item, string lnkSourcePath);

    /// <summary>标记或取消标记条目为"已移除"。</summary>
    /// <param name="id">条目 id。</param>
    /// <param name="removed">是否标记为已移除。</param>
    void SetRemoved(string id, bool removed);

    /// <summary>执行"更新链接库"：全量扫描 + 去重取最新 + 可达性核验 + 生成报告。</summary>
    /// <param name="scanRoots">扫描源根目录集合（各桌面目录、旧私人桌面、公共桌面）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>本次更新的变更报告。</returns>
    LinkUpdateReport UpdateLibrary(IEnumerable<string> scanRoots, CancellationToken ct);

    /// <summary>对 links 下全部 .lnk 做可达性核验。</summary>
    /// <param name="ct">取消令牌。</param>
    /// <returns>核验结果；只标记不删除。</returns>
    ReachabilityAudit AuditReachability(CancellationToken ct);
}
