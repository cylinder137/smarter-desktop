using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 链接库条目治理契约（DESIGN.md 6.3、7.2.5、ADR-18 §2）。
/// </summary>
/// <remarks>
/// 覆盖链接库页的行操作（重命名 / 设为通用）、工具栏【新建快捷方式】
/// 与每次进入链接库页的轻量对账。
/// </remarks>
public interface ILibraryItemEditor
{
    /// <summary>重命名条目：只改显示名与 links 内文件名，不改目标（6.3）。</summary>
    /// <param name="itemId">条目 id。</param>
    /// <param name="newDisplayName">新的显示名。</param>
    void Rename(string itemId, string newDisplayName);

    /// <summary>读取当前被标记为"所有人都能看到的桌面图标"的条目 id 集合。</summary>
    /// <returns>通用项 id 集合。</returns>
    IReadOnlySet<string> GetCommonItemIds();

    /// <summary>把条目标记为通用项，或取消通用标记。</summary>
    /// <param name="itemId">条目 id。</param>
    /// <param name="isCommon">是否作为通用项（留在 / 放回公共桌面）。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否成功。</returns>
    bool TrySetCommon(string itemId, bool isCommon, out string? error);

    /// <summary>在链接库中新建一个指向指定目标的快捷方式。</summary>
    /// <param name="targetPath">目标路径（文件或文件夹）。</param>
    /// <param name="displayName">显示名。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否成功。</returns>
    bool TryCreateShortcut(string targetPath, string displayName, out string? error);

    /// <summary>执行轻量对账：比对 links 目录实际文件与 JSON 条目（7.2.5）。</summary>
    /// <returns>对账结果；缺失条目只标记不删除。</returns>
    LibraryReconcileReport Reconcile();
}
