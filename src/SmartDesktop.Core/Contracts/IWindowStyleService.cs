namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 窗口扩展样式契约（DESIGN.md 2.2、ADR-18 §1）。
/// </summary>
/// <remarks>
/// 为悬浮球追加"不抢焦点 + 不进 Alt-Tab"扩展样式。
/// 需要 <c>GetWindowLongPtr</c> / <c>SetWindowLongPtr</c>，
/// 因此 P/Invoke 声明必须集中在 <c>Core/Native/**</c>（8.5、ADR-16），
/// App 层不得直接调用（8.8）。
/// </remarks>
public interface IWindowStyleService
{
    /// <summary>为悬浮球窗口追加"不抢焦点 + 不进 Alt-Tab"扩展样式。</summary>
    /// <param name="windowHandle">窗口句柄（<c>HWND</c>）。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否已成功追加样式。</returns>
    bool TryApplyFloatingBallStyles(nint windowHandle, out string? error);
}
