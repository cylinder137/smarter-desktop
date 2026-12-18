using System.Runtime.InteropServices;

namespace SmartDesktop.Core.Native;

/// <summary>
/// Shell 互操作的 P/Invoke 声明（DESIGN.md 8.5：全部集中在 <c>Core/Native/</c>）。
/// </summary>
/// <remarks>
/// <para>
/// 全部使用源生成互操作 <see cref="LibraryImportAttribute"/>（8.5：不使用 <c>DllImport</c>），
/// 因此需要项目开启 <c>AllowUnsafeBlocks</c>。
/// </para>
/// <para>
/// 签名与错误码来源（Microsoft Learn）：
/// </para>
/// <list type="bullet">
/// <item><description>SHGetKnownFolderPath：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shgetknownfolderpath</description></item>
/// <item><description>SHSetKnownFolderPath：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shsetknownfolderpath</description></item>
/// <item><description>SHChangeNotify：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify</description></item>
/// <item><description>SendMessageTimeoutW：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw</description></item>
/// <item><description>FindWindowW / FindWindowExW / EnumWindows / PostMessageW：https://learn.microsoft.com/windows/win32/api/winuser/</description></item>
/// <item><description>IsWindow：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-iswindow</description></item>
/// <item><description>GetWindowLongPtrW：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-getwindowlongptrw</description></item>
/// <item><description>SetWindowLongPtrW：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowlongptrw</description></item>
/// <item><description>SetWindowPos：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos</description></item>
/// <item><description>CoInitializeEx / CoCreateInstance / CoTaskMemFree：https://learn.microsoft.com/windows/win32/api/combaseapi/ 与 https://learn.microsoft.com/windows/win32/api/ole2/nf-ole2-cotaskmemfree</description></item>
/// </list>
/// <para>
/// 约定：返回 <c>HRESULT</c> 的函数一律以 <see cref="int"/> 返回，由调用方显式判负（8.5：所有 HRESULT 必须检查）。
/// 返回 <c>HRESULT</c> 但在 COM 语义上"不是错误"的情况（如 <c>S_FALSE</c>）由调用方按文档处理。
/// </para>
/// </remarks>
internal static partial class ShellNativeMethods
{
    /// <summary>读取已知文件夹路径。</summary>
    /// <param name="rfid">Known Folder ID。</param>
    /// <param name="dwFlags">KF_FLAG_*，本项目恒为 <see cref="ShellConstants.KfFlagDefault"/>。</param>
    /// <param name="hToken">访问令牌；<c>NULL</c> 表示当前用户。</param>
    /// <param name="ppszPath">成功时返回由 COM 任务分配器分配的字符串，调用方必须 <see cref="CoTaskMemFree"/>。</param>
    /// <returns><c>S_OK</c> 或错误码。</returns>
    [LibraryImport("shell32.dll", EntryPoint = "SHGetKnownFolderPath")]
    internal static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, nint hToken, out nint ppszPath);

    /// <summary>重定向已知文件夹路径。</summary>
    /// <param name="rfid">Known Folder ID。</param>
    /// <param name="dwFlags">KF_FLAG_*，本项目恒为 <see cref="ShellConstants.KfFlagDefault"/>。</param>
    /// <param name="hToken">访问令牌；<c>NULL</c> 表示当前用户。</param>
    /// <param name="pszPath">目标路径，必须真实存在且可访问（7.1.2）。</param>
    /// <returns><c>S_OK</c> 或错误码。</returns>
    [LibraryImport("shell32.dll", EntryPoint = "SHSetKnownFolderPath")]
    internal static partial int SHSetKnownFolderPath(in Guid rfid, uint dwFlags, nint hToken, [MarshalAs(UnmanagedType.LPWStr)] string pszPath);

    /// <summary>通知 Shell 某项或某类变化。</summary>
    /// <param name="wEventId">SHCNE_*。</param>
    /// <param name="uFlags">SHCNF_*。</param>
    /// <param name="dwItem1">依 <paramref name="uFlags"/> 而定：PIDL、路径字符串指针或 <c>NULL</c>。</param>
    /// <param name="dwItem2">同上，本项目恒为 <c>NULL</c>。</param>
    [LibraryImport("shell32.dll", EntryPoint = "SHChangeNotify")]
    internal static partial void SHChangeNotify(int wEventId, uint uFlags, nint dwItem1, nint dwItem2);

    /// <summary>释放由 COM 任务分配器分配的内存。</summary>
    /// <param name="pv">待释放指针，可为 <c>NULL</c>。</param>
    [LibraryImport("ole32.dll", EntryPoint = "CoTaskMemFree")]
    internal static partial void CoTaskMemFree(nint pv);

    /// <summary>初始化当前线程的 COM 套间。</summary>
    /// <param name="pvReserved">保留，必须为 <c>NULL</c>。</param>
    /// <param name="dwCoInit">COINIT_*。</param>
    /// <returns><c>S_OK</c> / <c>S_FALSE</c> / <c>RPC_E_CHANGED_MODE</c> / 其他错误码。</returns>
    [LibraryImport("ole32.dll", EntryPoint = "CoInitializeEx")]
    internal static partial int CoInitializeEx(nint pvReserved, uint dwCoInit);

    /// <summary>注销当前线程的 COM 套间。</summary>
    [LibraryImport("ole32.dll", EntryPoint = "CoUninitialize")]
    internal static partial void CoUninitialize();

    /// <summary>创建 COM 对象。</summary>
    /// <param name="rclsid">类 ID。</param>
    /// <param name="pUnkOuter">聚合对象，本项目恒为 <c>NULL</c>。</param>
    /// <param name="dwClsContext">CLSCTX_*。</param>
    /// <param name="riid">接口 ID。</param>
    /// <param name="ppv">成功时返回接口指针，调用方负责 <c>Marshal.Release</c>。</param>
    /// <returns><c>S_OK</c> 或错误码。</returns>
    [LibraryImport("ole32.dll", EntryPoint = "CoCreateInstance")]
    internal static partial int CoCreateInstance(in Guid rclsid, nint pUnkOuter, uint dwClsContext, in Guid riid, out nint ppv);

    /// <summary>带超时的同步消息发送。</summary>
    /// <param name="hWnd">目标窗口，广播时为 <see cref="ShellConstants.HwndBroadcast"/>。</param>
    /// <param name="msg">消息 ID。</param>
    /// <param name="wParam">消息参数。</param>
    /// <param name="lParam">消息参数；<c>WM_SETTINGCHANGE</c> 时为字符串指针。</param>
    /// <param name="fuFlags">SMTO_*。</param>
    /// <param name="uTimeout">超时（毫秒）。</param>
    /// <param name="lpdwResult">消息处理结果；超时返回时为 0。</param>
    /// <returns>成功返回非零；超时或失败返回 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    internal static partial nint SendMessageTimeoutW(
        nint hWnd,
        uint msg,
        nint wParam,
        nint lParam,
        uint fuFlags,
        uint uTimeout,
        out nint lpdwResult);

    /// <summary>按类名 / 标题查找顶层窗口。</summary>
    /// <param name="lpClassName">窗口类名，可为 <see langword="null"/>。</param>
    /// <param name="lpWindowName">窗口标题，可为 <see langword="null"/>。</param>
    /// <returns>窗口句柄；未找到时为 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint FindWindowW(string? lpClassName, string? lpWindowName);

    /// <summary>在父窗口的子窗口链中按类名查找窗口。</summary>
    /// <param name="hWndParent">父窗口。</param>
    /// <param name="hWndChildAfter">从该子窗口之后开始查找；0 表示从头开始。</param>
    /// <param name="lpszClass">窗口类名。</param>
    /// <param name="lpszWindow">窗口标题，可为 <see langword="null"/>。</param>
    /// <returns>窗口句柄；未找到时为 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint FindWindowExW(nint hWndParent, nint hWndChildAfter, string? lpszClass, string? lpszWindow);

    /// <summary>枚举所有顶层窗口。</summary>
    /// <param name="lpEnumFunc">回调函数指针（<c>WNDENUMPROC</c>）。</param>
    /// <param name="lParam">透传给回调的应用自定义值。</param>
    /// <returns>非零表示枚举完成；回调返回 <c>FALSE</c> 提前终止时为 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "EnumWindows", SetLastError = true)]
    internal static partial int EnumWindows(nint lpEnumFunc, nint lParam);

    /// <summary>投递消息到窗口消息队列（不等待处理）。</summary>
    /// <param name="hWnd">目标窗口。</param>
    /// <param name="msg">消息 ID。</param>
    /// <param name="wParam">消息参数。</param>
    /// <param name="lParam">消息参数。</param>
    /// <returns>是否投递成功。</returns>
    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>判断句柄是否为一个有效窗口。</summary>
    /// <param name="hWnd">待判断的窗口句柄。</param>
    /// <returns>是有效窗口返回 <see langword="true"/>。</returns>
    [LibraryImport("user32.dll", EntryPoint = "IsWindow", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindow(nint hWnd);

    /// <summary>读取窗口的扩展样式（64 位入口）。</summary>
    /// <param name="hWnd">窗口句柄。</param>
    /// <param name="nIndex">GWL_*，本项目恒为 <see cref="ShellConstants.GwlExStyle"/>。</param>
    /// <returns>当前样式值；失败时为 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    internal static partial nint GetWindowLongPtrW(nint hWnd, int nIndex);

    /// <summary>设置窗口的扩展样式（64 位入口）。</summary>
    /// <param name="hWnd">窗口句柄。</param>
    /// <param name="nIndex">GWL_*，本项目恒为 <see cref="ShellConstants.GwlExStyle"/>。</param>
    /// <param name="dwNewLong">新的样式值。</param>
    /// <returns>先前的样式值；失败时为 0（需配合 <c>GetLastError</c> 判定）。</returns>
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    internal static partial nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

    /// <summary>读取窗口的扩展样式（32 位入口，<c>GetWindowLongPtrW</c> 在 32 位系统上不存在）。</summary>
    /// <param name="hWnd">窗口句柄。</param>
    /// <param name="nIndex">GWL_*。</param>
    /// <returns>当前样式值；失败时为 0。</returns>
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    internal static partial int GetWindowLongW(nint hWnd, int nIndex);

    /// <summary>设置窗口的扩展样式（32 位入口）。</summary>
    /// <param name="hWnd">窗口句柄。</param>
    /// <param name="nIndex">GWL_*。</param>
    /// <param name="dwNewLong">新的样式值。</param>
    /// <returns>先前的样式值；失败时为 0（需配合 <c>GetLastError</c> 判定）。</returns>
    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    internal static partial int SetWindowLongW(nint hWnd, int nIndex, int dwNewLong);

    /// <summary>改变窗口的位置、大小与 Z 序；本项目只用它让新扩展样式立即生效。</summary>
    /// <param name="hWnd">窗口句柄。</param>
    /// <param name="hWndInsertAfter">Z 序位置句柄；配合 SWP_NOZORDER 时忽略。</param>
    /// <param name="x">新 X 坐标；配合 SWP_NOMOVE 时忽略。</param>
    /// <param name="y">新 Y 坐标；配合 SWP_NOMOVE 时忽略。</param>
    /// <param name="cx">新宽度；配合 SWP_NOSIZE 时忽略。</param>
    /// <param name="cy">新高度；配合 SWP_NOSIZE 时忽略。</param>
    /// <param name="uFlags">SWP_* 标志组合。</param>
    /// <returns>是否成功。</returns>
    [LibraryImport("user32.dll", EntryPoint = "SetWindowPos", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
}
