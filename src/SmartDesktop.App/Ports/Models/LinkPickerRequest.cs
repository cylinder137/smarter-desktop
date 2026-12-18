namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 链接勾选请求（6.2 编辑链接面板）。
/// </summary>
/// <param name="Title">标题。</param>
/// <param name="Prompt">提示语。</param>
/// <param name="Items">全部可勾选条目。</param>
/// <param name="SelectedIds">初始勾选的条目 id 集合。</param>
public sealed record LinkPickerRequest(
    string Title,
    string Prompt,
    IReadOnlyList<LinkPickerItem> Items,
    IReadOnlySet<string> SelectedIds);

/// <summary>
/// 链接勾选面板中的一行。
/// </summary>
/// <param name="Id">链接库条目 id。</param>
/// <param name="DisplayName">显示名。</param>
/// <param name="TargetPath">指向位置。</param>
/// <param name="IsCommon">是否为"所有人都能看到的桌面图标"（通用项，6.2 单列分区）。</param>
/// <param name="IsBroken">这个图标是否用不了了。</param>
public sealed record LinkPickerItem(
    string Id,
    string DisplayName,
    string TargetPath,
    bool IsCommon,
    bool IsBroken);
