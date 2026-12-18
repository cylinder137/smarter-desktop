namespace SmartDesktop.Core.Models;

/// <summary>
/// 界面主题（DESIGN.md 6.4 外观组、ADR-013）。
/// </summary>
/// <remarks>
/// 序列化时写枚举名：<c>"System"</c> / <c>"Light"</c> / <c>"Dark"</c>。
/// </remarks>
public enum AppTheme
{
    /// <summary>跟随系统。</summary>
    System,

    /// <summary>浅色。</summary>
    Light,

    /// <summary>深色。</summary>
    Dark
}
