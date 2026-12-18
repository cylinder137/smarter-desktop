using System.Runtime.InteropServices;
using System.Text;

namespace SmartDesktop.Core.Shell.Native;

/// <summary>
/// <c>IShellLinkW</c> / <c>IPersistFile</c> 的显式 COM 声明，以及 <c>ShellLink</c> 对象的创建入口
/// （DESIGN.md 8.5：COM 互操作使用 <c>ComImport</c> 显式声明，不使用 late-binding）。
/// </summary>
/// <remarks>
/// <para>
/// 接口定义来源（Microsoft Learn）：
/// </para>
/// <list type="bullet">
/// <item><description>IShellLinkW：https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-ishelllinkw</description></item>
/// <item><description>IPersistFile：https://learn.microsoft.com/windows/win32/api/objidl/nn-objidl-ipersistfile</description></item>
/// <item><description>WIN32_FIND_DATAW：https://learn.microsoft.com/windows/win32/api/minwinbase/ns-minwinbase-win32_find_dataw</description></item>
/// <item><description>CLSID_ShellLink：https://learn.microsoft.com/windows/win32/shell/links#creating-a-shortcut</description></item>
/// </list>
/// <para>
/// 方法顺序必须与 COM vtable 顺序完全一致，因此这里逐个保留 <c>[PreserveSig]</c> 并返回
/// <c>HRESULT</c> 原始值，由调用方显式检查（8.5）。只声明本项目用得到的成员，
/// 但**占位成员不可省略**——vtable 靠顺序绑定，缺一个方法后面的全部错位。
/// </para>
/// </remarks>
internal static class ShellLinkInterop
{
    /// <summary>
    /// <c>IShellLinkW</c>：读写 .lnk 的目标、参数、工作目录、图标与显示方式。
    /// </summary>
    /// <remarks>最小支持 Windows Vista（Unicode 版本）。</remarks>
    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellLinkW
    {
        /// <summary>读取目标路径。</summary>
        /// <param name="pszFile">输出缓冲区。</param>
        /// <param name="cch">缓冲区字符数。</param>
        /// <param name="pfd">可选的 <c>WIN32_FIND_DATAW</c>。</param>
        /// <param name="fFlags">SLGP_*。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetPath(
            [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile,
            int cch,
            out Win32FindDataW pfd,
            uint fFlags);

        /// <summary>读取目标的 PIDL（本项目未使用，仅占位）。</summary>
        /// <param name="ppidl">输出 PIDL。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetIDList(out nint ppidl);

        /// <summary>设置目标的 PIDL（本项目未使用，仅占位）。</summary>
        /// <param name="pidl">目标 PIDL。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetIDList(nint pidl);

        /// <summary>读取描述。</summary>
        /// <param name="pszName">输出缓冲区。</param>
        /// <param name="cch">缓冲区字符数。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);

        /// <summary>设置描述。</summary>
        /// <param name="pszName">描述文本。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);

        /// <summary>读取工作目录。</summary>
        /// <param name="pszDir">输出缓冲区。</param>
        /// <param name="cch">缓冲区字符数。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);

        /// <summary>设置工作目录。</summary>
        /// <param name="pszDir">工作目录。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);

        /// <summary>读取命令行参数。</summary>
        /// <param name="pszArgs">输出缓冲区。</param>
        /// <param name="cch">缓冲区字符数。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);

        /// <summary>设置命令行参数。</summary>
        /// <param name="pszArgs">参数字符串。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);

        /// <summary>读取热键（本项目未使用，仅占位）。</summary>
        /// <param name="pwHotkey">输出热键。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetHotkey(out short pwHotkey);

        /// <summary>设置热键（本项目未使用，仅占位）。</summary>
        /// <param name="wHotkey">热键。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetHotkey(short wHotkey);

        /// <summary>读取显示方式。</summary>
        /// <param name="piShowCmd">输出 SW_*。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetShowCmd(out int piShowCmd);

        /// <summary>设置显示方式。</summary>
        /// <param name="iShowCmd">SW_*。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetShowCmd(int iShowCmd);

        /// <summary>读取图标位置。</summary>
        /// <param name="pszIconPath">输出缓冲区。</param>
        /// <param name="cch">缓冲区字符数。</param>
        /// <param name="piIcon">输出图标索引。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);

        /// <summary>设置图标位置。</summary>
        /// <param name="pszIconPath">图标文件路径。</param>
        /// <param name="iIcon">图标索引。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);

        /// <summary>设置相对路径（本项目未使用，仅占位）。</summary>
        /// <param name="pszPathRel">相对路径。</param>
        /// <param name="dwReserved">保留，必须为 0。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);

        /// <summary>解析快捷方式（本项目未使用，仅占位）。</summary>
        /// <param name="hwnd">父窗口。</param>
        /// <param name="fFlags">SLR_*。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int Resolve(nint hwnd, uint fFlags);

        /// <summary>设置目标路径。</summary>
        /// <param name="pszFile">目标路径。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    /// <summary>
    /// <c>IPersistFile</c>：把 <c>IShellLinkW</c> 读写到磁盘上的 .lnk 文件。
    /// </summary>
    /// <remarks>继承自 <c>IPersist</c>，第一个方法必须是 <c>GetClassID</c>。</remarks>
    [ComImport]
    [Guid("0000010B-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPersistFile
    {
        /// <summary>读取类 ID。</summary>
        /// <param name="pClassID">输出类 ID。</param>
        void GetClassID(out Guid pClassID);

        /// <summary>对象是否有未保存的修改。</summary>
        /// <returns><c>S_OK</c> 表示有修改；<c>S_FALSE</c> 表示没有。</returns>
        [PreserveSig]
        int IsDirty();

        /// <summary>从文件加载对象。</summary>
        /// <param name="pszFileName">.lnk 路径。</param>
        /// <param name="dwMode">STGM_*。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);

        /// <summary>保存对象到文件。</summary>
        /// <param name="pszFileName">目标 .lnk 路径；<see langword="null"/> 表示保存到当前文件。</param>
        /// <param name="fRemember">是否记住该路径。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int Save([MarshalAs(UnmanagedType.LPWStr)] string? pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);

        /// <summary>通知对象保存已完成。</summary>
        /// <param name="pszFileName">文件路径。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

        /// <summary>读取当前文件路径。</summary>
        /// <param name="ppszFileName">输出路径。</param>
        /// <returns>HRESULT。</returns>
        [PreserveSig]
        int GetCurFileName([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    /// <summary>
    /// <c>WIN32_FIND_DATAW</c>：<c>IShellLinkW.GetPath</c> 的附带输出，本项目只读取、不使用其内容。
    /// </summary>
    /// <remarks>
    /// 保留完整布局（592 字节）是为了让封送层按真实结构体大小分配内存；
    /// 只声明部分字段会导致缓冲区越界。
    /// </remarks>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Win32FindDataW
    {
        /// <summary>文件属性。</summary>
        public uint FileAttributes;

        /// <summary>创建时间。</summary>
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;

        /// <summary>最后访问时间。</summary>
        public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;

        /// <summary>最后写入时间。</summary>
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;

        /// <summary>文件大小高 32 位。</summary>
        public uint FileSizeHigh;

        /// <summary>文件大小低 32 位。</summary>
        public uint FileSizeLow;

        /// <summary>保留字段 0。</summary>
        public uint Reserved0;

        /// <summary>保留字段 1。</summary>
        public uint Reserved1;

        /// <summary>文件名（MAX_PATH）。</summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string FileName;

        /// <summary>8.3 短文件名。</summary>
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
        public string AlternateFileName;
    }

    /// <summary>
    /// 当前线程的 COM 套间守卫：进入时按 STA 初始化，退出时按需注销。
    /// </summary>
    /// <remarks>
    /// .NET 线程默认可能处于 MTA，而 Shell 的 <c>ShellLink</c> 对象按 STA 语义工作最稳；
    /// 线程已被初始化为另一种套间（<c>RPC_E_CHANGED_MODE</c>）时不再重复初始化、也不注销，
    /// 由调用方已有的套间负责生命周期。
    /// </remarks>
    internal sealed class ComApartment : IDisposable
    {
        private readonly bool _owns;

        /// <summary>按 STA 初始化当前线程的 COM 套间。</summary>
        /// <exception cref="InvalidOperationException">COM 初始化返回了不可恢复的错误码。</exception>
        public ComApartment()
        {
            int hr = ShellNativeMethods.CoInitializeEx(0, ShellConstants.CoInitApartmentThreaded);
            if (hr is ShellConstants.SOk or ShellConstants.SFalse)
            {
                _owns = true;
                return;
            }

            if (hr == ShellConstants.RpcEChangedMode)
            {
                _owns = false;
                return;
            }

            throw new InvalidOperationException($"COM 初始化失败：{ShellHResult.Describe(hr)}");
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_owns)
            {
                ShellNativeMethods.CoUninitialize();
            }
        }
    }

    /// <summary>创建一个空的 <c>IShellLinkW</c> 实例。</summary>
    /// <returns>未绑定文件的快捷方式对象；调用方负责释放（RCW 由 GC 回收）。</returns>
    /// <exception cref="InvalidOperationException"><c>CoCreateInstance</c> 失败。</exception>
    internal static IShellLinkW CreateShellLink()
    {
        int hr = ShellNativeMethods.CoCreateInstance(
            ShellConstants.ClsidShellLink,
            0,
            ShellConstants.ClsctxInprocServer,
            ShellConstants.IidShellLinkW,
            out nint pointer);

        if (hr < 0 || pointer == 0)
        {
            throw new InvalidOperationException($"创建 ShellLink 对象失败：{ShellHResult.Describe(hr)}");
        }

        try
        {
            // GetObjectForIUnknown 内部会 AddRef，因此这里用完必须 Release 自己持有的那一份。
            return (IShellLinkW)Marshal.GetObjectForIUnknown(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }
}
