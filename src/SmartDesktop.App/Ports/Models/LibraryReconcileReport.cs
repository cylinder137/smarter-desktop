namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 链接库轻量对账结果（DESIGN.md 7.2.5）。
/// </summary>
/// <param name="MissingItems">JSON 中有条目但 links 目录里找不到对应 .lnk 的条目 id。</param>
/// <param name="UnregisteredFiles">links 目录里存在但 JSON 中没有登记的 .lnk 文件名。</param>
public sealed record LibraryReconcileReport(IReadOnlyList<string> MissingItems, IReadOnlyList<string> UnregisteredFiles)
{
    /// <summary>是否完全一致。</summary>
    public bool IsClean => MissingItems.Count == 0 && UnregisteredFiles.Count == 0;
}
