using System.Text;

namespace SmartDesktop.Core.Models;

/// <summary>
/// 仓库根目录的固定布局与保留名（DESIGN.md 3.1）。
/// </summary>
/// <remarks>
/// 路径一律为逻辑拼接，真实盘符与用户名由调用方从 <c>settings.rootPath</c> 取得，
/// 不得硬编码用户名（0.4）。
/// </remarks>
public static class RepositoryLayout
{
    /// <summary>链接库目录名（<c>&lt;root&gt;\links</c>），保留名。</summary>
    public const string LinksDirectoryName = "links";

    /// <summary>文件仓库目录名（<c>&lt;root&gt;\files</c>），保留名。</summary>
    public const string FilesDirectoryName = "files";

    /// <summary>程序数据目录名（<c>&lt;root&gt;\.smartsd</c>），隐藏，保留名。</summary>
    public const string DataDirectoryName = ".smartsd";

    /// <summary>链接库文件名。</summary>
    public const string LinksFileName = "links.json";

    /// <summary>桌面清单文件名。</summary>
    public const string DesktopsFileName = "desktops.json";

    /// <summary>设置文件名。</summary>
    public const string SettingsFileName = "settings.json";

    /// <summary>默认桌面的显示名（4.6）。</summary>
    public const string DefaultDesktopDisplayName = "默认桌面";

    /// <summary>文件仓库桌面的显示名（3.3）。</summary>
    public const string FilesDesktopDisplayName = "文件仓库";

    /// <summary>链接库目录绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetLinksDirectory(string rootPath) => Path.Combine(rootPath, LinksDirectoryName);

    /// <summary>文件仓库目录绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetFilesDirectory(string rootPath) => Path.Combine(rootPath, FilesDirectoryName);

    /// <summary>程序数据目录绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetDataDirectory(string rootPath) => Path.Combine(rootPath, DataDirectoryName);

    /// <summary><c>links.json</c> 绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetLinksFilePath(string rootPath) => Path.Combine(GetDataDirectory(rootPath), LinksFileName);

    /// <summary><c>desktops.json</c> 绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetDesktopsFilePath(string rootPath) => Path.Combine(GetDataDirectory(rootPath), DesktopsFileName);

    /// <summary><c>settings.json</c> 绝对路径。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>拼接后的路径。</returns>
    public static string GetSettingsFilePath(string rootPath) => Path.Combine(GetDataDirectory(rootPath), SettingsFileName);

    /// <summary>根目录是否已完成初始化（4.6：存在 <c>.smartsd</c> 即视为已初始化）。</summary>
    /// <param name="rootPath">仓库根目录。</param>
    /// <returns>数据目录是否存在。</returns>
    public static bool IsInitialized(string rootPath) => Directory.Exists(GetDataDirectory(rootPath));

    /// <summary>判断文件夹名是否为保留名（<c>links</c> / <c>files</c> / <c>.smartsd</c>），不得用作桌面名。</summary>
    /// <param name="folderName">待判断的文件夹名。</param>
    /// <returns>是否为保留名（大小写不敏感）。</returns>
    public static bool IsReservedFolderName(string? folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
        {
            return false;
        }

        return string.Equals(folderName, LinksDirectoryName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(folderName, FilesDirectoryName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(folderName, DataDirectoryName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 由显示名派生桌面文件夹名（3.1）：去除非法字符，空名回退为 <c>新建桌面n</c>。
    /// </summary>
    /// <param name="displayName">桌面显示名。</param>
    /// <param name="fallbackIndex">名称被清空时使用的序号 n。</param>
    /// <returns>
    /// 可用作文件夹名的名称。非法字符集合取 <see cref="Path.GetInvalidFileNameChars"/>，
    /// 它是 3.1 列出的 <c>\ / : * ? " &lt; &gt; |</c> 的超集（Windows 额外拒绝控制字符）；
    /// 同时去掉首尾空白与尾随点号，避免生成无法创建的目录名。
    /// </returns>
    /// <remarks>
    /// 本方法<strong>不处理重名</strong>：目录名唯一性（冲突加序号）由调用方按 3.1 / T-01 负责。
    /// </remarks>
    public static string SanitizeFolderName(string displayName, int fallbackIndex = 1)
    {
        ArgumentNullException.ThrowIfNull(displayName);

        char[] invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(displayName.Length);
        foreach (char c in displayName)
        {
            if (Array.IndexOf(invalid, c) < 0)
            {
                builder.Append(c);
            }
        }

        string name = builder.ToString().Trim().TrimEnd('.', ' ');
        return name.Length == 0 ? $"新建桌面{fallbackIndex}" : name;
    }
}
