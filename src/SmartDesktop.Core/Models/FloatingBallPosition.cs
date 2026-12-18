namespace SmartDesktop.Core.Models;

/// <summary>
/// 悬浮球停靠位置（DESIGN.md 3.4 / 5.2）。
/// </summary>
/// <remarks>
/// 3.4 的 <c>settings.json</c> 示例只给出 <c>BottomRight</c>；5.2 要求"松手后吸附到最近屏幕边缘"，
/// 因此枚举补齐四个角。若与最终 UI 方案不符，走 ADR 调整。
/// </remarks>
public enum FloatingBallPosition
{
    /// <summary>右下角（默认）。</summary>
    BottomRight,

    /// <summary>左下角。</summary>
    BottomLeft,

    /// <summary>右上角。</summary>
    TopRight,

    /// <summary>左上角。</summary>
    TopLeft
}
