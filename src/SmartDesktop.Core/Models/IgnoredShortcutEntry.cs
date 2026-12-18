namespace SmartDesktop.Core.Models;

/// <summary>
/// "更新链接库"时被忽略的重新出现项（DESIGN.md 4.4 / 7.2.4）。
/// </summary>
/// <remarks>
/// 条目此前被用户标记为 <c>removed = true</c>，本次扫描又在源目录发现同一目标；
/// 按规则不回填，仅在报告中提示"有 N 个你移除过的图标又出现了"。
/// </remarks>
public sealed record IgnoredShortcutEntry
{
    /// <summary>链接库条目 id。</summary>
    public string ItemId { get; init; } = string.Empty;

    /// <summary>显示名。</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>重新出现的 .lnk 路径。</summary>
    public string LnkPath { get; init; } = string.Empty;

    /// <summary>规范化目标路径。</summary>
    public string? NormalizedTarget { get; init; }
}
