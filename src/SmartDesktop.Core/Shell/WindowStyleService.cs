using System.Runtime.InteropServices;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IWindowStyleService"/> 的实现：为悬浮球窗口追加"不抢焦点 + 不进 Alt-Tab"扩展样式。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 2.2 与 ADR-18 §1：悬浮球窗口需追加
/// <c>WS_EX_NOACTIVATE</c>（点击不抢焦点，不打断用户当前输入）与
/// <c>WS_EX_TOOLWINDOW</c>（不出现在 Alt-Tab 与任务栏）。
/// </para>
/// <para>
/// MSDN：
/// </para>
/// <list type="bullet">
/// <item><description>WS_EX_* 扩展窗口样式：https://learn.microsoft.com/windows/win32/winmsg/extended-window-styles</description></item>
/// <item><description>GetWindowLongPtrW：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowlongptrw</description></item>
/// <item><description>SetWindowLongPtrW：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowlongptrw</description></item>
/// <item><description>SetWindowPos：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos</description></item>
/// </list>
/// <para>
/// <strong>实现要点</strong>：
/// </para>
/// <list type="number">
/// <item><description>
/// 先用 <c>IsWindow</c> 校验句柄 —— 往无效句柄写样式会静默失败且返回 0，
/// 与"原样式本来就是 0"无法区分，因此句柄有效性必须单独判。
/// </description></item>
/// <item><description>
/// 读 → 按位或 → 写回，<strong>只追加不覆盖</strong>：窗口上已有的其他扩展样式必须保留。
/// </description></item>
/// <item><description>
/// <c>SetWindowLongPtr</c> 返回 0 既可能是"失败"也可能是"原值恰好为 0"，
/// 因此写完必须<strong>回读校验</strong>目标位是否真的置上，不能只看返回值。
/// </description></item>
/// <item><description>
/// 写成功后调用 <c>SetWindowPos(SWP_FRAMECHANGED | SWP_NOACTIVATE | ...)</c>，
/// 让新样式立即生效；这一步<strong>失败不算整体失败</strong>（样式已写入），
/// 只记日志，避免把"刷新边框失败"误报成"样式没设上"。
/// </description></item>
/// <item><description>
/// 32 位进程下 <c>GetWindowLongPtrW</c> / <c>SetWindowLongPtrW</c> 不存在，
/// 按指针宽度改用 <c>GetWindowLongW</c> / <c>SetWindowLongW</c>。
/// </description></item>
/// </list>
/// </remarks>
public sealed class WindowStyleService : IWindowStyleService
{
    /// <inheritdoc/>
    public bool TryApplyFloatingBallStyles(nint windowHandle, out string? error)
    {
        error = null;

        if (windowHandle == 0)
        {
            error = "窗口句柄为空，无法设置悬浮球样式。";
            AppLog.Warn(AppLogCategories.Shell, "悬浮球样式设置失败：句柄为 0。");
            return false;
        }

        if (!ShellNativeMethods.IsWindow(windowHandle))
        {
            error = "窗口句柄无效（窗口可能尚未创建或已关闭），无法设置悬浮球样式。";
            AppLog.Warn(AppLogCategories.Shell, $"悬浮球样式设置失败：句柄无效 hwnd={windowHandle}");
            return false;
        }

        // 7.7：改窗口样式属于系统级操作，先写意图日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "ApplyFloatingBallStyles", $"hwnd={windowHandle}");

        nint current;
        try
        {
            current = GetWindowLongPtr(windowHandle, ShellConstants.GwlExStyle);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"读取窗口扩展样式失败：hwnd={windowHandle}", ex);
            error = "读取窗口当前样式失败，悬浮球可能仍会抢焦点。";
            return false;
        }

        nint desired = current | ShellConstants.WsExNoActivate | ShellConstants.WsExToolWindow;
        if (desired == current)
        {
            // 样式已经齐全，幂等成功，不做任何写入。
            AppLog.Info(AppLogCategories.Shell, $"悬浮球样式已就位，无需重复设置：hwnd={windowHandle}");
            return true;
        }

        nint previous;
        try
        {
            previous = SetWindowLongPtr(windowHandle, ShellConstants.GwlExStyle, desired);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"写入窗口扩展样式失败：hwnd={windowHandle}", ex);
            error = "写入窗口样式失败，悬浮球可能仍会抢焦点。";
            return false;
        }

        // 返回 0 既可能是失败、也可能是原值恰好为 0，因此以回读为准。
        nint verified;
        try
        {
            verified = GetWindowLongPtr(windowHandle, ShellConstants.GwlExStyle);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"回读窗口扩展样式失败：hwnd={windowHandle}", ex);
            error = "无法确认窗口样式是否生效，悬浮球可能仍会抢焦点。";
            return false;
        }

        if ((verified & ShellConstants.WsExNoActivate) == 0 || (verified & ShellConstants.WsExToolWindow) == 0)
        {
            int lastError = Marshal.GetLastPInvokeError();
            AppLog.Error(
                AppLogCategories.Shell,
                $"窗口扩展样式回读校验未通过：hwnd={windowHandle} previous={previous} verified={verified} lastError={lastError}");
            error = "窗口样式设置未生效，悬浮球可能仍会抢焦点。";
            return false;
        }

        // 让新样式立即生效；失败不推翻已成功的样式写入。
        if (!ShellNativeMethods.SetWindowPos(
                windowHandle,
                0,
                0,
                0,
                0,
                0,
                ShellConstants.SwpNoSize | ShellConstants.SwpNoMove | ShellConstants.SwpNoZOrder
                    | ShellConstants.SwpNoActivate | ShellConstants.SwpFrameChanged))
        {
            AppLog.Warn(
                AppLogCategories.Shell,
                $"SetWindowPos 刷新边框失败（样式已写入，忽略）：hwnd={windowHandle} lastError={Marshal.GetLastPInvokeError()}");
        }

        AppLog.Info(AppLogCategories.Shell, $"悬浮球样式已追加：hwnd={windowHandle} before={current} after={verified}");
        return true;
    }

    private static nint GetWindowLongPtr(nint hWnd, int index) =>
        IntPtr.Size == 8
            ? ShellNativeMethods.GetWindowLongPtrW(hWnd, index)
            : ShellNativeMethods.GetWindowLongW(hWnd, index);

    private static nint SetWindowLongPtr(nint hWnd, int index, nint value) =>
        IntPtr.Size == 8
            ? ShellNativeMethods.SetWindowLongPtrW(hWnd, index, value)
            : ShellNativeMethods.SetWindowLongW(hWnd, index, (int)value);
}
