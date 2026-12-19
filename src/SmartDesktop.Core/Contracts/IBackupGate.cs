namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 备份闸门契约（ADR-027）。
/// </summary>
/// <remarks>
/// 「有这个备份在」才允许维护：清单缺失或校验失败时，
/// 同步器与删除流程都必须拒绝删除（只允许只读扫描与补齐）。
/// </remarks>
public interface IBackupGate
{
    /// <summary>维护前的整体闸门校验。</summary>
    /// <returns>是否允许进入维护；不允许时给出中文原因。</returns>
    bool CanMaintain(out string? reason);

    /// <summary>单项删除闸门：该 .lnk 是否已备份覆盖。</summary>
    /// <remarks>同步器与删除流程都必须调用；未覆盖必须拒绝删除。</remarks>
    bool CanDelete(string sourcePath, out string? reason);
}
