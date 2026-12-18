using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Ports;

/// <summary>
/// 悬浮球窗口样式端口：为窗口追加 <c>WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW</c>。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 2.2 / 8.6：悬浮球点击不抢焦点、不出现在 Alt-Tab 中。
/// </para>
/// <para>
/// 该能力需要 P/Invoke（<c>GetWindowLongPtr</c> / <c>SetWindowLongPtr</c>），而 8.5 要求
/// 所有 P/Invoke 集中在 <c>Core/Shell/Native/</c>、8.8 禁止裸 P/Invoke 出现在 App 层，
/// 8.4 冻结的 11 个契约里也没有对应接口。因此 E 轨先在 App 层定义本端口，
/// 真实现待 Core 补契约后由 B 轨提供（见 <c>docs/adr/ADR-014-e-track-missing-contracts.md</c>）。
/// 端口未接通时悬浮球仍可用，只是点击会抢焦点。
/// </para>
/// </remarks>
public interface IWindowStyleService
{
    /// <summary>为悬浮球窗口追加"不抢焦点 + 不进 Alt-Tab"扩展样式。</summary>
    /// <param name="windowHandle">窗口句柄（<c>HWND</c>）。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否已成功追加样式。</returns>
    bool TryApplyFloatingBallStyles(nint windowHandle, out string? error);
}
