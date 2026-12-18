using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 悬浮球的手动摆放位置（DESIGN.md 5.2、ADR-18 §7）。
/// </summary>
/// <remarks>
/// 多显示器时记录所在显示器与相对百分比，换分辨率后不跑偏；
/// 为 <see langword="null"/> 时使用默认停靠位置。
/// </remarks>
public sealed record FloatingBallPlacement
{
    /// <summary>所在显示器标识（设备名或显示器 id）。</summary>
    [JsonPropertyName("monitorId")]
    public string MonitorId { get; init; } = string.Empty;

    /// <summary>相对水平位置，0 表示最左、1 表示最右。</summary>
    [JsonPropertyName("xPercent")]
    public double XPercent { get; init; }

    /// <summary>相对垂直位置，0 表示最上、1 表示最下。</summary>
    [JsonPropertyName("yPercent")]
    public double YPercent { get; init; }
}
