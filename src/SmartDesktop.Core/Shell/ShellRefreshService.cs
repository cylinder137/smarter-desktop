using System.Runtime.InteropServices;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IShellRefreshService"/> 的实现：5.4 的两级刷新。
/// </summary>
/// <remarks>
/// <para>
/// 主手段（5.4 第 1 点）：
/// </para>
/// <list type="number">
/// <item><description><c>SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, NULL, NULL)</c> —— 强制桌面重新枚举。</description></item>
/// <item><description>向 <c>HWND_BROADCAST</c> 广播 <c>WM_SETTINGCHANGE</c>，<c>lParam = "ShellState"</c>，用 <c>SendMessageTimeout</c> + <c>SMTO_ABORTIFHUNG</c> + 2 秒超时。</description></item>
/// <item><description>目标目录内有增删时，对每个变更项调用 <c>SHChangeNotify(SHCNE_UPDATEITEM, SHCNF_PATHW, path, NULL)</c>。</description></item>
/// </list>
/// <para>
/// 兜底（5.4 第 2 点）：<see cref="ForceRefresh"/> 找到桌面图标列表宿主窗口 <c>SHELLDLL_DefView</c>
/// 并向它投递 F5，属于"尽力而为"，不作为主路径。
/// </para>
/// <para>
/// <strong>明确不做</strong>：不重启 explorer.exe（5.4）——会丢任务栏状态与未保存窗口，并有黑屏闪烁。
/// </para>
/// <para>
/// MSDN：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify
/// </para>
/// </remarks>
public sealed class ShellRefreshService : IShellRefreshService
{
    /// <inheritdoc/>
    public void NotifyPathChanged(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            AppLog.Warn(AppLogCategories.Shell, "NotifyPathChanged 收到空路径，已忽略。");
            return;
        }

        ShellNotifier.NotifyItemChanged(path);
    }

    /// <inheritdoc/>
    public void NotifyAssociationsChanged()
    {
        ShellNotifier.NotifyAssociationsChanged();
        bool broadcast = ShellNotifier.BroadcastShellStateChanged();

        AppLog.Info(AppLogCategories.Shell, $"Shell 刷新完成（SHCNE_ASSOCCHANGED + WM_SETTINGCHANGE 广播完成={broadcast}）。");
    }

    /// <inheritdoc/>
    public bool ForceRefresh()
    {
        AppLog.Intent(AppLogCategories.Shell, "ForceRefresh", "向桌面图标列表窗口投递 F5（不重启 explorer.exe）");

        nint listViewHost = FindDesktopListViewHost();
        if (listViewHost == 0)
        {
            AppLog.Warn(AppLogCategories.Shell, "ForceRefresh 未找到 SHELLDLL_DefView 窗口，放弃（用户可手动按 F5）。");
            return false;
        }

        bool down = ShellNativeMethods.PostMessageW(
            listViewHost,
            ShellConstants.WmKeyDown,
            ShellConstants.VkF5,
            0);

        bool up = ShellNativeMethods.PostMessageW(
            listViewHost,
            ShellConstants.WmKeyUp,
            ShellConstants.VkF5,
            0);

        bool posted = down || up;
        AppLog.Info(AppLogCategories.Shell, $"ForceRefresh 投递 F5 完成：down={down} up={up}");

        return posted;
    }

    /// <summary>
    /// 找到桌面图标列表的宿主窗口（<c>SHELLDLL_DefView</c>）。
    /// </summary>
    /// <returns>窗口句柄；未找到时为 0。</returns>
    /// <remarks>
    /// 经典布局下它挂在 <c>Progman</c> 下；Windows 10/11 常见布局下它挂在某个 <c>WorkerW</c> 下，
    /// 因此先试 <c>Progman</c>，再枚举顶层窗口找带该子窗口的那个。
    /// </remarks>
    private static nint FindDesktopListViewHost()
    {
        nint progman = ShellNativeMethods.FindWindowW(ShellConstants.ProgmanClassName, null);
        if (progman != 0)
        {
            nint defView = ShellNativeMethods.FindWindowExW(progman, 0, ShellConstants.ShellDefViewClassName, null);
            if (defView != 0)
            {
                return defView;
            }
        }

        nint found = 0;
        EnumWindowsProc callback = (hWnd, _) =>
        {
            nint child = ShellNativeMethods.FindWindowExW(hWnd, 0, ShellConstants.ShellDefViewClassName, null);
            if (child != 0)
            {
                found = child;
                return false; // 找到即停止枚举
            }

            return true;
        };

        nint callbackPointer = Marshal.GetFunctionPointerForDelegate(callback);
        try
        {
            ShellNativeMethods.EnumWindows(callbackPointer, 0);
        }
        finally
        {
            GC.KeepAlive(callback);
        }

        return found;
    }

    /// <summary><c>WNDENUMPROC</c> 回调。</summary>
    /// <param name="hWnd">顶层窗口句柄。</param>
    /// <param name="lParam">应用自定义值，本实现未使用。</param>
    /// <returns>继续枚举返回 <see langword="true"/>。</returns>
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);
}
