using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 【桌面】增删改查与切换契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 5.3 / 5.6：切换前校验、同步 .lnk、改已知文件夹路径、刷新 Shell、
/// 更新 <c>currentDesktopId</c>，失败回滚；删除桌面时先备份 .lnk 再归档普通文件。
/// 文件仓库（<see cref="DesktopKind.Files"/>）不可删除。
/// </remarks>
public interface IDesktopService
{
    /// <summary>读取全部【桌面】定义。</summary>
    /// <returns>桌面定义列表，含文件仓库。</returns>
    IReadOnlyList<DesktopDefinition> GetDesktops();

    /// <summary>新建一个普通【桌面】。</summary>
    /// <param name="displayName">显示名；目录名由其派生（3.1）。</param>
    /// <param name="initialShortcutIds">初始链接清单；为 <see langword="null"/> 时由实现方决定默认清单。</param>
    /// <returns>新建的桌面定义。</returns>
    DesktopDefinition Create(string displayName, IEnumerable<string>? initialShortcutIds = null);

    /// <summary>重命名桌面显示名（不动磁盘结构）。</summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="newDisplayName">新的显示名。</param>
    void Rename(string desktopId, string newDisplayName);

    /// <summary>删除一个【桌面】。</summary>
    /// <param name="desktopId">桌面 id；文件仓库不可删除。</param>
    /// <param name="keepFiles">是否把桌面内的普通文件归档到 <c>files</c>。</param>
    void Delete(string desktopId, bool keepFiles);

    /// <summary>切换到指定【桌面】。</summary>
    /// <param name="desktopId">目标桌面 id。</param>
    /// <param name="error">失败时给出面向用户的中文错误文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否切换成功；失败时保持旧桌面路径不变。</returns>
    bool SwitchTo(string desktopId, out string? error);

    /// <summary>用给定集合整体替换某个桌面的链接清单。</summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">新的链接库条目 id 集合。</param>
    void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds);

    /// <summary>把若干链接库条目加入某个桌面的清单（已存在则忽略）。</summary>
    /// <param name="desktopId">桌面 id。</param>
    /// <param name="shortcutIds">待加入的链接库条目 id 集合。</param>
    void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds);
}
