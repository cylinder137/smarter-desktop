namespace SmartDesktop.Core.Models;

/// <summary>
/// 健康检查发现的一个问题。
/// </summary>
public sealed record HealthIssue
{
    /// <summary>问题类型。</summary>
    public HealthIssueCode Code { get; init; }

    /// <summary>面向用户的中文说明。</summary>
    public string Message { get; init; } = string.Empty;
}
