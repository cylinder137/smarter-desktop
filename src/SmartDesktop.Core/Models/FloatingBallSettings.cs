using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 悬浮球设置，对应 <c>settings.json</c> 的 <c>floatingBall</c> 节点（DESIGN.md 3.4）。
/// </summary>
public sealed record FloatingBallSettings
{
    /// <summary>停靠位置。</summary>
    [JsonPropertyName("position")]
    public FloatingBallPosition Position { get; init; } = FloatingBallPosition.BottomRight;

    /// <summary>用户手动摆放后的位置；为 <see langword="null"/> 时用默认停靠位置（5.2、ADR-18 §6）。</summary>
    [JsonPropertyName("placement")]
    public FloatingBallPlacement? Placement { get; init; }

    /// <summary>相对停靠角的水平偏移（像素）。</summary>
    [JsonPropertyName("offsetX")]
    public int OffsetX { get; init; } = 24;

    /// <summary>相对停靠角的垂直偏移（像素）。</summary>
    [JsonPropertyName("offsetY")]
    public int OffsetY { get; init; } = 24;

    /// <summary>空闲时是否自动隐藏。</summary>
    [JsonPropertyName("autoHideOnIdle")]
    public bool AutoHideOnIdle { get; init; }

    /// <summary>空闲多少秒后隐藏。</summary>
    [JsonPropertyName("idleHideSeconds")]
    public int IdleHideSeconds { get; init; } = 30;
}
