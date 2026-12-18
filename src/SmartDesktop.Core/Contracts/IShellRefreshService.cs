namespace SmartDesktop.Core.Contracts;

/// <summary>
/// Shell 刷新契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 5.4 的两级刷新：主手段为 <c>SHChangeNotify</c> + 广播
/// <c>WM_SETTINGCHANGE("ShellState")</c>；兜底为"强制刷新"（尽力而为）。
/// 明确不做的事：不重启 explorer.exe。
/// </remarks>
public interface IShellRefreshService
{
    /// <summary>通知 Shell 某个路径的内容已变化。</summary>
    /// <param name="path">发生增删改的条目路径。</param>
    void NotifyPathChanged(string path);

    /// <summary>通知 Shell 关联发生变化，强制桌面重新枚举。</summary>
    void NotifyAssociationsChanged();

    /// <summary>执行兜底的"强制刷新"。</summary>
    /// <returns>是否已尽力执行成功；不保证 Shell 一定刷新。</returns>
    bool ForceRefresh();
}
