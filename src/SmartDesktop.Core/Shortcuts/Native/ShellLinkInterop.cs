using System.Runtime.InteropServices;
using System.Text;

namespace SmartDesktop.Core.Shortcuts.Native;

/// <summary>
/// .lnk 解析所需的 COM 互操作声明（DESIGN.md 7.3.1 / 8.5）。
/// </summary>
/// <remarks>
/// 使用 <c>[ComImport]</c> 显式声明 <c>IShellLinkW</c> 与 <c>IPersistFile</c>，不使用动态
/// late-binding，以获得可预测的内存行为（8.5）。仅声明读取路径所需的方法，不包含
/// <c>DllImport</c> / <c>LibraryImport</c>：COM 对象由调用方通过
/// <c>Type.GetTypeFromCLSID</c> + <c>Activator.CreateInstance</c> 实例化（走
/// <c>CoCreateInstance</c>），再经运行时 QueryInterface 转成 <c>IShellLinkW</c>。
/// </remarks>
internal static class ShellLinkIds
{
    /// <summary><c>CLSID_ShellLink</c>。</summary>
    public static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");

    /// <summary><c>IID_IShellLinkW</c>。</summary>
    public static readonly Guid IidIShellLinkW = new("000214F9-0000-0000-C000-000000000046");

    /// <summary><c>IID_IPersistFile</c>。</summary>
    public static readonly Guid IidIPersistFile = new("0000010B-0000-0000-C000-000000000046");
}

/// <summary>
/// <c>IShellLinkW</c> 接口（只读解析所需的方法）。
/// </summary>
[ComImport]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[Guid("000214F9-0000-0000-C000-000000000046")]
internal interface IShellLinkW
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);

    void GetIDList(out IntPtr ppidl);

    void SetIDList(IntPtr pidl);

    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);

    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);

    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);

    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);

    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);

    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);

    void GetHotkey(out ushort pwHotkey);

    void SetHotkey(ushort wHotkey);

    void GetShowCmd(out int piShowCmd);

    void SetShowCmd(int iShowCmd);

    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);

    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);

    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);

    void Resolve(IntPtr hwnd, uint fFlags);

    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
}

/// <summary>
/// <c>IPersistFile</c> 接口（用于把 .lnk 文件载入 <see cref="IShellLinkW"/>）。
/// </summary>
[ComImport]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
[Guid("0000010B-0000-0000-C000-000000000046")]
internal interface IPersistFile
{
    void GetClassID(out Guid pClassID);

    void IsDirty();

    void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);

    void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);

    void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);

    void GetCurFile([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFileName);
}

/// <summary>
/// <c>IShellLinkW.GetPath</c> / <c>IPersistFile.Load</c> 用到的常量。
/// </summary>
internal static class ShellLinkConstants
{
    /// <summary><c>STGM_READ</c>：只读方式打开持久化对象。</summary>
    public const uint StgmRead = 0x00000000;

    /// <summary><c>SLGP_RAWPATH</c>：取原始目标路径（保留未展开的环境变量与相对形式），交由规范化层统一处理。</summary>
    public const uint SlgpRawPath = 0x00000004;
}
