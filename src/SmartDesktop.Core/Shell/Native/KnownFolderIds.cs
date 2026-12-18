namespace SmartDesktop.Core.Shell.Native;

/// <summary>
/// 本项目用到的 Known Folder ID（DESIGN.md 7.1.1）。
/// </summary>
/// <remarks>
/// 取值来源：https://learn.microsoft.com/windows/win32/shell/knownfolderid
/// （<c>KNOWNFOLDERID</c> 结构体列表，最小支持 Windows Vista）。
/// </remarks>
internal static class KnownFolderIds
{
    /// <summary>FOLDERID_Desktop：当前用户桌面，可由用户权限重定向。</summary>
    public static readonly Guid Desktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");

    /// <summary>FOLDERID_PublicDesktop：公共桌面（<c>C:\Users\Public\Desktop</c>），改动需管理员权限。</summary>
    public static readonly Guid PublicDesktop = new("C4AA340D-F20F-4863-AFEF-F87EF2E6BA25");

    /// <summary>FOLDERID_Startup：当前用户"启动"文件夹（5.1 自启快捷方式的落点）。</summary>
    public static readonly Guid Startup = new("B97D20BB-F46A-4C97-BA10-5E360843C4AB");
}
