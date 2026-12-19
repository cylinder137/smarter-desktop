namespace SmartDesktop.Core.Native;

/// <summary>
/// Shell 互操作用到的全部 Win32 / Shell / COM 常量（DESIGN.md 8.5：禁止魔法数字）。
/// </summary>
/// <remarks>
/// <para>
/// 取值来源（Microsoft Learn）：
/// </para>
/// <list type="bullet">
/// <item><description>SHChangeNotify 事件与标志：https://learn.microsoft.com/windows/win32/api/shlobj_core/nf-shlobj_core-shchangenotify</description></item>
/// <item><description>SHCNE_* 枚举：https://learn.microsoft.com/windows/win32/api/shlobj_core/ne-shlobj_core-shcne</description></item>
/// <item><description>SHCNF_* 枚举：https://learn.microsoft.com/windows/win32/api/shlobj_core/ne-shlobj_core-shcnf</description></item>
/// <item><description>WM_SETTINGCHANGE：https://learn.microsoft.com/windows/win32/winmsg/wm-settingchange</description></item>
/// <item><description>SendMessageTimeout / SMTO_ABORTIFHUNG：https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw</description></item>
/// <item><description>虚拟键码（VK_F5）：https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes</description></item>
/// <item><description>注册表值类型（REG_SZ / REG_EXPAND_SZ）：https://learn.microsoft.com/windows/win32/sysinfo/registry-value-types</description></item>
/// <item><description>CLSCTX / COINIT：https://learn.microsoft.com/windows/win32/api/combaseapi/nf-combaseapi-cocreateinstance</description></item>
/// <item><description>STGM 标志：https://learn.microsoft.com/windows/win32/api/wtypes/ne-wtypes-stgm</description></item>
/// </list>
/// <para>
/// 附录 A 只列了刷新相关的 8 个常量；本类在其基础上补齐实现所需的其余常量，
/// 不改变附录 A 已给出的任何取值。
/// </para>
/// </remarks>
internal static class ShellConstants
{
    // ── SHChangeNotify 事件 ID（附录 A）────────────────────────────────────

    /// <summary>SHCNE_CREATE：目录内新增了项。</summary>
    public const int ShcneCreate = 0x00000002;

    /// <summary>SHCNE_UPDATEDIR：目录内容发生变化。</summary>
    public const int ShcneUpdateDir = 0x00001000;

    /// <summary>SHCNE_UPDATEITEM：单个项发生变化（5.4 主手段的逐项通知）。</summary>
    public const int ShcneUpdateItem = 0x00002000;

    /// <summary>SHCNE_ASSOCCHANGED：文件关联发生变化，强制桌面重新枚举（5.4 主手段）。</summary>
    public const int ShcneAssocChanged = 0x08000000;

    // ── SHChangeNotify 标志（附录 A）──────────────────────────────────────

    /// <summary>SHCNF_IDLIST：dwItem1 / dwItem2 为 PIDL（本项目传 NULL）。</summary>
    public const uint ShcnfIdList = 0x0000;

    /// <summary>SHCNF_PATHW：dwItem1 为 Unicode 路径字符串。</summary>
    public const uint ShcnfPathW = 0x0005;

    // ── 窗口消息与广播（附录 A）──────────────────────────────────────────

    /// <summary>WM_SETTINGCHANGE：系统设置变化通知。</summary>
    public const uint WmSettingChange = 0x001A;

    /// <summary>HWND_BROADCAST：向所有顶层窗口广播。</summary>
    public const int HwndBroadcast = 0xFFFF;

    /// <summary>SMTO_ABORTIFHUNG：目标窗口无响应时立即返回，避免本进程被拖死。</summary>
    public const uint SmtoAbortIfHung = 0x0002;

    /// <summary>广播超时（毫秒）。5.4 规定 2 秒。</summary>
    public const uint BroadcastTimeoutMs = 2000;

    /// <summary>广播 <c>WM_SETTINGCHANGE</c> 时 <c>lParam</c> 携带的字符串（5.4 / 7.1.4）。</summary>
    public const string ShellStateText = "ShellState";

    // ── 兜底"强制刷新"用到的窗口类名与按键 ───────────────────────────────

    /// <summary>桌面宿主窗口类名（Windows 经典布局）。</summary>
    public const string ProgmanClassName = "Progman";

    /// <summary>壁纸层窗口类名（Windows 10/11 常见布局，SHELLDLL_DefView 挂在它下面）。</summary>
    public const string WorkerWClassName = "WorkerW";

    /// <summary>桌面图标列表视图宿主类名。</summary>
    public const string ShellDefViewClassName = "SHELLDLL_DefView";

    /// <summary>WM_KEYDOWN。</summary>
    public const uint WmKeyDown = 0x0100;

    /// <summary>WM_KEYUP。</summary>
    public const uint WmKeyUp = 0x0101;

    /// <summary>VK_F5：资源管理器"刷新"快捷键（5.4 兜底手段）。</summary>
    public const int VkF5 = 0x74;

    // ── 已知文件夹 ───────────────────────────────────────────────────────

    /// <summary>KF_FLAG_DEFAULT：不附加任何行为标志。</summary>
    public const uint KfFlagDefault = 0x00000000;

    // ── 注册表（附录 B）──────────────────────────────────────────────────

    /// <summary>REG_SZ。</summary>
    public const int RegSz = 1;

    /// <summary>REG_EXPAND_SZ。</summary>
    public const int RegExpandSz = 2;

    /// <summary><c>HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders</c>。</summary>
    public const string UserShellFoldersKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";

    /// <summary><c>HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders</c>。</summary>
    public const string ShellFoldersKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";

    /// <summary>两个键下的桌面值名。</summary>
    public const string DesktopValueName = "Desktop";

    // ── HRESULT / Win32 错误码 ───────────────────────────────────────────

    /// <summary>S_OK。</summary>
    public const int SOk = 0x00000000;

    /// <summary>S_FALSE（COM 已初始化，返回"假"但不是失败）。</summary>
    public const int SFalse = 0x00000001;

    /// <summary>RPC_E_CHANGED_MODE：当前线程已按另一种套间模型初始化。</summary>
    public const int RpcEChangedMode = unchecked((int)0x80010106);

    /// <summary>ERROR_CANCELLED：用户在 UAC 提示上点了"否"。</summary>
    public const int ErrorCancelled = 1223;

    /// <summary>ERROR_ACCESS_DENIED。</summary>
    public const int ErrorAccessDenied = 5;

    /// <summary>
    /// E_ACCESSDENIED（HRESULT）：目标位置不可写——文件带只读属性、权限不足，
    /// 或该路径已被一个目录占用。<c>IPersistFile.Save</c> 在这三种情况下都返回它。
    /// </summary>
    public const int HrAccessDenied = unchecked((int)0x80070005);

    /// <summary>ERROR_SHARING_VIOLATION 映射的 HRESULT：目标文件正被其他程序占用。</summary>
    public const int HrSharingViolation = unchecked((int)0x80070020);

    /// <summary>ERROR_PATH_NOT_FOUND 映射的 HRESULT：目标目录不存在。</summary>
    public const int HrPathNotFound = unchecked((int)0x80070003);

    // ── COM ──────────────────────────────────────────────────────────────

    /// <summary>CLSCTX_INPROC_SERVER。</summary>
    public const uint ClsctxInprocServer = 0x1;

    /// <summary>COINIT_APARTMENTTHREADED（STA）。</summary>
    public const uint CoInitApartmentThreaded = 0x2;

    /// <summary>STGM_READ：只读打开（<c>IPersistFile.Load</c>）。</summary>
    public const uint StgmRead = 0x00000000;

    /// <summary>CLSID_ShellLink。</summary>
    public static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");

    /// <summary>IID_IShellLinkW。</summary>
    public static readonly Guid IidShellLinkW = new("000214F9-0000-0000-C000-000000000046");

    // ── IShellLink 细节 ──────────────────────────────────────────────────

    /// <summary>SLGP_DEFAULT：<c>GetPath</c> 返回解析后的目标路径。</summary>
    public const uint SlgpDefault = 0x00000000;

    /// <summary>
    /// SLGP_RAWPATH：<c>GetPath</c> 返回 .lnk 里存的原始目标字符串，不做环境变量展开与
    /// 相对路径解析，交由调用方的规范化层统一处理（DESIGN.md 7.3.1）。
    /// </summary>
    public const uint SlgpRawPath = 0x00000004;

    /// <summary>SW_SHOWNORMAL：普通窗口显示。</summary>
    public const int SwShowNormal = 1;

    /// <summary>读取 .lnk 目标路径时使用的缓冲区字符数（大于 MAX_PATH，兼容长路径）。</summary>
    public const int PathBufferLength = 1024;

    // ── 提权子进程命令行 ─────────────────────────────────────────────────

    /// <summary>提权子进程入口开关（DESIGN.md 2.2 / 7.5）。</summary>
    public const string ElevatedApplySwitch = "--elevated-apply";

    /// <summary>开机自启参数（DESIGN.md 5.1）。</summary>
    public const string TraySwitch = "--tray";

    /// <summary>自启快捷方式文件名（DESIGN.md 5.1）。</summary>
    public const string StartupShortcutFileName = "SmartDesktop.lnk";

    /// <summary>日志目录名（DESIGN.md 7.7）。</summary>
    public const string LogDirectoryName = "SmartDesktop";

    /// <summary>日志文件名前缀（<c>yyyy-MM-dd.log</c>）。</summary>
    public const string LogFileExtension = ".log";

    // ── 窗口扩展样式（DESIGN.md 2.2、ADR-18 §1）──────────────────────────

    /// <summary>GWL_EXSTYLE：<c>GetWindowLongPtr</c> / <c>SetWindowLongPtr</c> 的窗口扩展样式索引。</summary>
    public const int GwlExStyle = -20;

    /// <summary>WS_EX_NOACTIVATE：窗口不抢焦点，点击不打断用户当前输入。</summary>
    public const nint WsExNoActivate = 0x08000000;

    /// <summary>WS_EX_TOOLWINDOW：工具窗口，不出现在 Alt-Tab 与任务栏。</summary>
    public const nint WsExToolWindow = 0x00000080;

    // ── SetWindowPos 标志（样式变更后让新样式立即生效）────────────────────

    /// <summary>SWP_NOSIZE：保持当前大小。</summary>
    public const uint SwpNoSize = 0x0001;

    /// <summary>SWP_NOMOVE：保持当前位置。</summary>
    public const uint SwpNoMove = 0x0002;

    /// <summary>SWP_NOZORDER：保持当前 Z 序。</summary>
    public const uint SwpNoZOrder = 0x0004;

    /// <summary>SWP_NOACTIVATE：不激活窗口（与 WS_EX_NOACTIVATE 的语义一致）。</summary>
    public const uint SwpNoActivate = 0x0010;

    /// <summary>SWP_FRAMECHANGED：强制重算窗口边框，使新的扩展样式立即生效。</summary>
    public const uint SwpFrameChanged = 0x0020;

    // ── 窗口句柄校验相关错误码 ───────────────────────────────────────────

    /// <summary>ERROR_INVALID_WINDOW_HANDLE：句柄不是有效窗口。</summary>
    public const int ErrorInvalidWindowHandle = 1400;
}
