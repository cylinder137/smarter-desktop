namespace SmartDesktop.App.Ports;

/// <summary>
/// 桌面链接清单编辑端口：读写某个【桌面】的 <c>shortcutIds</c>。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 6.2「编辑链接（桌面级）：勾选即写入该桌面的 shortcutIds」、
/// 6.2「拖拽：把链接库条目拖到某个桌面行上」、4.5「把该条目加入至少一个【桌面】的清单」。
/// </para>
/// <para>
/// 8.4 冻结的 <c>IDesktopService</c> 只有 Get / Create / Rename / Delete / SwitchTo，
/// 没有清单写入口，因此 E 轨先定义本端口（ADR-014 提案）。
/// </para>
/// </remarks>
public interface IDesktopLinkEditor
{
    /// <summary>用给定集合整体替换某个桌面的链接清单。</summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">新的链接库条目 id 集合。</param>
    void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds);

    /// <summary>把若干链接库条目加入某个桌面的清单（已存在则忽略）。</summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">待加入的链接库条目 id 集合。</param>
    void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds);
}
