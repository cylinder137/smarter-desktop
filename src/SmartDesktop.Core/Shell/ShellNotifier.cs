using System.Runtime.InteropServices;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// Shell 通知的底层封装：<c>SHChangeNotify</c> 与 <c>WM_SETTINGCHANGE("ShellState")</c> 广播。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 5.4 的两级刷新主手段，以及 7.1.4 注册表兜底的第 3 步。
/// 抽成独立 helper 是因为 <see cref="KnownFolderService"/>（兜底路径）与
/// <see cref="ShellRefreshService"/>（正常路径）都要广播同一套通知，避免两处实现漂移。
/// </para>
/// <para>
/// <strong>明确不做</strong>：不重启 explorer.exe（5.4）。
/// </para>
/// </remarks>
internal static class ShellNotifier
{
    /// <summary>通知 Shell 文件关联发生变化，强制桌面重新枚举（5.4 主手段第 1 步）。</summary>
    internal static void NotifyAssociationsChanged()
    {
        ShellNativeMethods.SHChangeNotify(
            ShellConstants.ShcneAssocChanged,
            ShellConstants.ShcnfIdList,
            0,
            0);
    }

    /// <summary>通知 Shell 某个具体路径的项发生了变化（5.4 主手段第 3 步）。</summary>
    /// <param name="path">发生增删改的条目路径。</param>
    internal static void NotifyItemChanged(string path)
    {
        nint buffer = Marshal.StringToHGlobalUni(path);
        try
        {
            ShellNativeMethods.SHChangeNotify(
                ShellConstants.ShcneUpdateItem,
                ShellConstants.ShcnfPathW,
                buffer,
                0);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// 向 <c>HWND_BROADCAST</c> 广播 <c>WM_SETTINGCHANGE</c>，<c>lParam = "ShellState"</c>。
    /// </summary>
    /// <returns>广播是否在超时内完成；超时或失败返回 <see langword="false"/>。</returns>
    /// <remarks>
    /// 使用 <c>SendMessageTimeout</c> + <c>SMTO_ABORTIFHUNG</c> + 2 秒超时（5.4）：
    /// 目标窗口无响应时立即放弃，避免 Shell 卡死把本程序一起拖死。
    /// <c>lParam</c> 指向的字符串必须在调用期间保持有效，因此用非托管内存并在 finally 里释放。
    /// </remarks>
    internal static bool BroadcastShellStateChanged()
    {
        nint buffer = Marshal.StringToHGlobalUni(ShellConstants.ShellStateText);
        try
        {
            nint result = ShellNativeMethods.SendMessageTimeoutW(
                ShellConstants.HwndBroadcast,
                ShellConstants.WmSettingChange,
                0,
                buffer,
                ShellConstants.SmtoAbortIfHung,
                ShellConstants.BroadcastTimeoutMs,
                out _);

            if (result == 0)
            {
                AppLog.Warn(AppLogCategories.Shell, 
                    $"WM_SETTINGCHANGE(\"ShellState\") 广播未在 {ShellConstants.BroadcastTimeoutMs} ms 内完成，" +
                    $"可能是某个顶层窗口无响应；错误码 {Marshal.GetLastPInvokeError()}。");
                return false;
            }

            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
