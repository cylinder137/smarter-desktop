using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 提权 payload 中的一个操作（DESIGN.md 7.5）。
/// </summary>
public sealed record ElevationOperation
{
    /// <summary>操作类型，取值见 <see cref="ElevationOperationKinds"/>。</summary>
    [JsonPropertyName("op")]
    public string Op { get; init; } = string.Empty;

    /// <summary>源路径；必须位于公共桌面目录内，子进程需校验。</summary>
    [JsonPropertyName("sourcePath")]
    public string SourcePath { get; init; } = string.Empty;

    /// <summary>目标名称（可选）。</summary>
    [JsonPropertyName("targetName")]
    public string? TargetName { get; init; }

    /// <summary>
    /// 目标目录（可选，ADR-15）。子进程必须校验它落在仓库白名单根之下，
    /// 白名单根来自本地状态指针，不来自本字段。
    /// </summary>
    [JsonPropertyName("targetDirectory")]
    public string? TargetDirectory { get; init; }
}
