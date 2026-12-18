using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 启动健康检查结果（DESIGN.md 5.5）。
/// </summary>
/// <remarks>
/// <c>Check()</c> 只读，不改动系统状态；是否回退由调用方依据
/// <see cref="RequiresFallback"/> 与 <c>fallbackToOriginalDesktop</c> 决定。
/// </remarks>
public sealed record HealthReport
{
    /// <summary>检查时间（UTC）。</summary>
    public DateTime CheckedAt { get; init; }

    /// <summary>是否已完成初始化。</summary>
    public bool IsInitialized { get; init; }

    /// <summary>仓库根目录。</summary>
    public string? RootPath { get; init; }

    /// <summary>当前桌面 id。</summary>
    public string? CurrentDesktopId { get; init; }

    /// <summary>当前桌面目录路径。</summary>
    public string? CurrentDesktopPath { get; init; }

    /// <summary>初始化时捕获的原始桌面路径。</summary>
    public string? OriginalDesktopPath { get; init; }

    /// <summary>仓库根目录所在卷是否就绪。</summary>
    public bool IsRootVolumeReady { get; init; }

    /// <summary>当前桌面目录是否存在。</summary>
    public bool IsCurrentDesktopAvailable { get; init; }

    /// <summary>发现的问题列表。</summary>
    public List<HealthIssue> Issues { get; init; } = [];

    /// <summary>是否完全健康（已初始化、卷就绪、当前桌面可用且无问题）。</summary>
    [JsonIgnore]
    public bool IsHealthy => IsInitialized && IsRootVolumeReady && IsCurrentDesktopAvailable && Issues.Count == 0;

    /// <summary>是否需要回退到原始桌面。</summary>
    [JsonIgnore]
    public bool RequiresFallback => IsInitialized && (!IsRootVolumeReady || !IsCurrentDesktopAvailable);
}
