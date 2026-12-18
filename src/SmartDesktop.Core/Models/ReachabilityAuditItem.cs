namespace SmartDesktop.Core.Models;

/// <summary>
/// 可达性核验的单条结果。
/// </summary>
public sealed record ReachabilityAuditItem
{
    /// <summary>链接库条目 id。</summary>
    public string ItemId { get; init; } = string.Empty;

    /// <summary>显示名。</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>links 目录内的文件名。</summary>
    public string FileName { get; init; } = string.Empty;

    /// <summary>被核验的 .lnk 绝对路径。</summary>
    public string LnkPath { get; init; } = string.Empty;

    /// <summary>判定结果。</summary>
    public Reachability Reachability { get; init; } = Reachability.NoTarget();
}
