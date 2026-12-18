using System.Runtime.InteropServices;

namespace SmartDesktop.Core.Tests.Shortcuts;

/// <summary>
/// 测试夹具：用 Windows 脚本宿主（WScript.Shell）创建真实 .lnk 文件。
/// </summary>
/// <remarks>
/// 仅测试项目使用；生产代码（Core）解析 .lnk 走 <c>IShellLinkW</c>，此处只是造数，
/// 因此允许用 <c>dynamic</c> + <c>Type.GetTypeFromProgID</c>（8.5 的 late-binding 禁令针对生产实现）。
/// </remarks>
internal static class LnkFixture
{
    /// <summary>在指定目录创建一个指向目标路径的 .lnk。</summary>
    /// <param name="directory">目标目录。</param>
    /// <param name="fileName">.lnk 文件名。</param>
    /// <param name="targetPath">目标路径（文件或文件夹）。</param>
    /// <param name="arguments">可选启动参数。</param>
    /// <param name="workingDirectory">可选工作目录。</param>
    /// <param name="description">可选说明。</param>
    /// <returns>创建的 .lnk 绝对路径。</returns>
    public static string Create(
        string directory,
        string fileName,
        string targetPath,
        string? arguments = null,
        string? workingDirectory = null,
        string? description = null)
    {
        Directory.CreateDirectory(directory);
        string lnkPath = Path.Combine(directory, fileName);

        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell = Activator.CreateInstance(shellType!)!;
        dynamic shortcut = shell.CreateShortcut(lnkPath);
        shortcut.TargetPath = targetPath;
        if (arguments is not null)
        {
            shortcut.Arguments = arguments;
        }

        if (workingDirectory is not null)
        {
            shortcut.WorkingDirectory = workingDirectory;
        }

        if (description is not null)
        {
            shortcut.Description = description;
        }

        shortcut.Save();
        return lnkPath;
    }
}
