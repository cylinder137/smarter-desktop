using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 本地状态指针的内容（DESIGN.md 3.4、ADR-14）。
/// </summary>
/// <remarks>
/// 存在 <c>%LOCALAPPDATA%\SmartDesktop\state.json</c>，镜像 <c>settings.json</c> 的关键字段，
/// 仓库盘掉线时作为回退依据（R-01）。
/// <c>settings.json</c> 仍是权威源，指针只是只读兜底副本，删除后不影响主流程。
/// </remarks>
public sealed record LocalStateSnapshot
{
    /// <summary>仓库根目录。</summary>
    [JsonPropertyName("rootPath")]
    public string RootPath { get; init; } = string.Empty;

    /// <summary>初始化时捕获的用户原始桌面路径。</summary>
    [JsonPropertyName("originalDesktopPath")]
    public string OriginalDesktopPath { get; init; } = string.Empty;

    /// <summary>系统默认桌面路径（<c>%USERPROFILE%\Desktop</c>）。</summary>
    [JsonPropertyName("systemDefaultDesktopPath")]
    public string? SystemDefaultDesktopPath { get; init; }

    /// <summary>健康检查发现仓库盘不可用时是否自动回退。</summary>
    [JsonPropertyName("fallbackToOriginalDesktop")]
    public bool FallbackToOriginalDesktop { get; init; } = true;

    /// <summary>当前桌面 id。</summary>
    [JsonPropertyName("currentDesktopId")]
    public string? CurrentDesktopId { get; init; }

    /// <summary>指针最后更新时间（UTC）。</summary>
    [JsonPropertyName("updatedAt")]
    public DateTime UpdatedAt { get; init; }
}
