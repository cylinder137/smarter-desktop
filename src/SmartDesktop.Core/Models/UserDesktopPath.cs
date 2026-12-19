using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一个用户及其桌面目录（ADR-022）。
/// </summary>
/// <remarks>
/// 跨用户枚举的结果；不可访问的用户如实记录 <see cref="SkipReason"/>，不报错、不中断整批。
/// </remarks>
public sealed record UserDesktopPath
{
    /// <summary>用户名：<c>C:\Users</c> 下的目录名。</summary>
    [JsonPropertyName("userName")]
    public string UserName { get; init; } = string.Empty;

    /// <summary>用户目录绝对路径。</summary>
    [JsonPropertyName("profilePath")]
    public string ProfilePath { get; init; } = string.Empty;

    /// <summary>桌面绝对路径；缺失 / 无权限时为 <see langword="null"/>。</summary>
    [JsonPropertyName("desktopPath")]
    public string? DesktopPath { get; init; }

    /// <summary>是否当前用户。</summary>
    [JsonPropertyName("isCurrentUser")]
    public bool IsCurrentUser { get; init; }

    /// <summary>跳过原因（重解析点 / 无权限 / 无 Desktop），面向用户的中文文案。</summary>
    [JsonPropertyName("skipReason")]
    public string? SkipReason { get; init; }
}
