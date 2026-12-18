namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 桌面选择请求（6.3「加入某个桌面」）。
/// </summary>
/// <param name="Title">标题。</param>
/// <param name="Prompt">提示语。</param>
/// <param name="Options">可选桌面，元素为 (id, 显示名)。</param>
public sealed record ChooseDesktopRequest(
    string Title,
    string Prompt,
    IReadOnlyList<(string Id, string DisplayName)> Options);
