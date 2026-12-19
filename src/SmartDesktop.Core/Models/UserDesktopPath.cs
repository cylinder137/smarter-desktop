using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 一个用户及其桌面目录（ADR-022 决策 5）。
/// </summary>
/// <remarks>
/// 字段集合以 ADR-022 决策 5 为准（模型五字段）：用户名 / <see cref="DesktopPath"/> /
/// <see cref="Exists"/> / <see cref="HasShortcut"/> / <see cref="Accessible"/>。
/// <para>
/// 缺失 Desktop 的用户如实返回 <see cref="DesktopPath"/> = <see langword="null"/>（决策 2）；
/// 无权限的目录一律跳过并只记日志（决策 3），因此本模型不含「跳过原因」字段 ——
/// 原因只进日志，不进数据（7.7）。
/// </para>
/// </remarks>
public sealed record UserDesktopPath
{
    /// <summary>用户名：<c>C:\Users</c> 下的目录名。</summary>
    [JsonPropertyName("userName")]
    public string UserName { get; init; } = string.Empty;

    /// <summary>桌面绝对路径；缺失或不可访问时为 <see langword="null"/>（ADR-022 决策 2）。</summary>
    [JsonPropertyName("desktopPath")]
    public string? DesktopPath { get; init; }

    /// <summary>该用户的 Desktop 目录是否存在。</summary>
    [JsonPropertyName("exists")]
    public bool Exists { get; init; }

    /// <summary>该桌面里是否有快捷方式。</summary>
    [JsonPropertyName("hasShortcut")]
    public bool HasShortcut { get; init; }

    /// <summary>是否可访问（能否读取该桌面里的内容）。</summary>
    [JsonPropertyName("accessible")]
    public bool Accessible { get; init; }
}
