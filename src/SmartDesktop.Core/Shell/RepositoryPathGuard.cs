using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 仓库白名单根校验：提权子进程只能把文件写到 <c>&lt;root&gt;\links</c> 或 <c>&lt;root&gt;\files</c> 之下。
/// </summary>
/// <remarks>
/// <para>
/// 依据 ADR-15 第 3 条与 ADR-19 决策 4：<strong>白名单根来自本地状态指针（ADR-14），
/// 绝不来自 payload</strong> —— payload 是攻击者可构造的文件，若目标根由它决定，
/// 子进程就成了"把公共桌面的文件挪到任意目录"的提权工具。
/// </para>
/// <para>
/// 校验规则与 <see cref="PublicDesktopPathGuard"/> 同构（从严）：
/// </para>
/// <list type="number">
/// <item><description>必须是完全限定的绝对路径，不含通配符。</description></item>
/// <item><description>规范化（消解 <c>.</c> / <c>..</c>）后必须落在白名单目录之内。</description></item>
/// <item><description>不允许出现备用数据流（路径中除盘符外不得再出现 <c>:</c>）。</description></item>
/// <item><description>从仓库根到目标之间的每一级目录、以及目标本身，都不得是重解析点。</description></item>
/// </list>
/// <para>
/// <c>&lt;root&gt;</c> 本身、<c>&lt;root&gt;\.smartsd</c> 以及任何其他子目录一律不在白名单内。
/// </para>
/// </remarks>
internal static class RepositoryPathGuard
{
    private static readonly string[] WhitelistedDirectoryNames =
    [
        RepositoryLayout.LinksDirectoryName,
        RepositoryLayout.FilesDirectoryName
    ];

    /// <summary>校验一个<strong>文件</strong>路径是否位于仓库白名单根之下。</summary>
    /// <param name="candidate">待校验路径（<c>restoreToPublicDesktop</c> 的源路径）。</param>
    /// <param name="repositoryRoot">仓库根目录，取自本地状态指针。</param>
    /// <param name="normalized">校验通过时返回规范化后的路径。</param>
    /// <param name="error">校验失败时返回面向用户的中文原因。</param>
    /// <returns>是否允许操作。</returns>
    internal static bool TryValidateFileWithinWhitelist(
        string? candidate,
        string repositoryRoot,
        out string normalized,
        out string? error)
    {
        normalized = string.Empty;

        if (!TryNormalize(candidate, out string full, out error))
        {
            return false;
        }

        if (!IsWithinWhitelist(full, repositoryRoot, allowWhitelistedDirectoryItself: false))
        {
            error = "源路径不在仓库白名单目录（links / files）内";
            return false;
        }

        if (Directory.Exists(full))
        {
            error = "v1 不支持处理文件夹";
            return false;
        }

        if (!File.Exists(full))
        {
            error = "文件不存在（可能已被移动或删除）";
            return false;
        }

        if (HasReparsePointOnPath(repositoryRoot, full))
        {
            error = "路径链上存在重解析点（符号链接 / 目录联接），拒绝操作";
            return false;
        }

        normalized = full;
        error = null;
        return true;
    }

    /// <summary>校验一个<strong>目录</strong>路径是否位于仓库白名单根之下。</summary>
    /// <param name="candidate">待校验目录（<c>moveToFile</c> 的 <c>targetDirectory</c>）。</param>
    /// <param name="repositoryRoot">仓库根目录，取自本地状态指针。</param>
    /// <param name="normalized">校验通过时返回规范化后的路径。</param>
    /// <param name="error">校验失败时返回面向用户的中文原因。</param>
    /// <returns>是否允许作为目标目录。</returns>
    /// <remarks>
    /// 允许目标目录<strong>等于</strong> <c>&lt;root&gt;\links</c> 或 <c>&lt;root&gt;\files</c> 本身
    /// （D 轨迁移正是往 <c>&lt;root&gt;\files</c> 根下搬），也允许它们的子目录；
    /// 但不允许 <c>&lt;root&gt;</c> 本身，也不允许任何白名单之外的目录。
    /// </remarks>
    internal static bool TryValidateDirectoryWithinWhitelist(
        string? candidate,
        string repositoryRoot,
        out string normalized,
        out string? error)
    {
        normalized = string.Empty;

        if (!TryNormalize(candidate, out string full, out error))
        {
            return false;
        }

        if (!IsWithinWhitelist(full, repositoryRoot, allowWhitelistedDirectoryItself: true))
        {
            error = "目标目录不在仓库白名单目录（links / files）内";
            return false;
        }

        if (!Directory.Exists(full))
        {
            // 子进程不创建目录：凭空造目录会让"目标落在哪"变得不可预期。
            error = "目标目录不存在";
            return false;
        }

        if (HasReparsePointOnPath(repositoryRoot, full))
        {
            error = "路径链上存在重解析点（符号链接 / 目录联接），拒绝操作";
            return false;
        }

        normalized = full;
        error = null;
        return true;
    }

    /// <summary>校验 <c>targetName</c> 是否为<strong>纯文件名</strong>。</summary>
    /// <param name="candidate">payload 中的 <c>targetName</c>。</param>
    /// <param name="error">校验失败时返回面向用户的中文原因。</param>
    /// <returns>是否为可安全拼接的纯文件名。</returns>
    /// <remarks>
    /// ADR-19 决策 3：禁目录分隔符、禁 <c>..</c>、禁通配符、禁备用数据流。
    /// <c>moveToFile</c> 的目标名走同一套校验 —— 否则 <c>targetName</c> 里塞
    /// <c>..\..\Windows\System32\evil.dll</c> 就能跳出白名单目录。
    /// </remarks>
    internal static bool TryValidateFileName(string? candidate, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(candidate))
        {
            error = "目标文件名缺失";
            return false;
        }

        if (candidate.AsSpan().IndexOfAny('*', '?') >= 0)
        {
            error = "目标文件名不允许包含通配符";
            return false;
        }

        if (candidate.Contains('\\') || candidate.Contains('/'))
        {
            error = "目标文件名不允许包含目录分隔符";
            return false;
        }

        if (candidate.Contains(':'))
        {
            error = "目标文件名不允许包含备用数据流或盘符";
            return false;
        }

        if (candidate is "." or "..")
        {
            error = "目标文件名不允许是相对目录名";
            return false;
        }

        if (candidate.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "目标文件名包含非法字符";
            return false;
        }

        // Windows 不允许文件名以点或空格结尾，落地时会静默截断，先在这里拒掉。
        if (candidate.EndsWith('.') || candidate.EndsWith(' '))
        {
            error = "目标文件名不允许以点或空格结尾";
            return false;
        }

        if (!string.Equals(Path.GetFileName(candidate), candidate, StringComparison.Ordinal))
        {
            error = "目标文件名必须是纯文件名";
            return false;
        }

        return true;
    }

    private static bool TryNormalize(string? candidate, out string full, out string? error)
    {
        full = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(candidate))
        {
            error = "路径为空";
            return false;
        }

        if (candidate.AsSpan().IndexOfAny('*', '?') >= 0)
        {
            error = "路径不允许包含通配符";
            return false;
        }

        if (!Path.IsPathFullyQualified(candidate))
        {
            error = "路径必须是绝对路径";
            return false;
        }

        try
        {
            full = Path.GetFullPath(candidate);
        }
        catch (Exception ex)
        {
            error = $"路径不是合法的 Windows 路径（{ex.GetType().Name}）";
            return false;
        }

        if (ContainsAlternateDataStream(full))
        {
            error = "路径不允许包含备用数据流";
            return false;
        }

        return true;
    }

    private static bool IsWithinWhitelist(string full, string repositoryRoot, bool allowWhitelistedDirectoryItself)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot))
        {
            return false;
        }

        string root;
        try
        {
            root = TrimTrailingSeparators(Path.GetFullPath(repositoryRoot));
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"仓库根目录不是合法路径：{repositoryRoot}", ex);
            return false;
        }

        string trimmedFull = TrimTrailingSeparators(full);

        foreach (string directoryName in WhitelistedDirectoryNames)
        {
            string whitelisted = TrimTrailingSeparators(Path.Combine(root, directoryName));

            if (allowWhitelistedDirectoryItself
                && string.Equals(trimmedFull, whitelisted, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (trimmedFull.StartsWith(whitelisted + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsAlternateDataStream(string fullPath)
    {
        // 盘符后的第一个字符是 ':'，其余位置再出现 ':' 即为备用数据流或非法路径。
        int firstColon = fullPath.IndexOf(':');
        return firstColon >= 0 && fullPath.IndexOf(':', firstColon + 1) >= 0;
    }

    private static bool HasReparsePointOnPath(string repositoryRoot, string fullPath)
    {
        try
        {
            string root = TrimTrailingSeparators(Path.GetFullPath(repositoryRoot));

            // 仓库根本身若是重解析点，整条信任链就不成立。
            if (Directory.Exists(root) && File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
            {
                return true;
            }

            if (File.Exists(fullPath) && File.GetAttributes(fullPath).HasFlag(FileAttributes.ReparsePoint))
            {
                return true;
            }

            // 逐级向上检查，直到（但不含）仓库根本身。
            string? current = Path.GetDirectoryName(fullPath);
            while (!string.IsNullOrEmpty(current))
            {
                string trimmed = TrimTrailingSeparators(current);
                if (string.Equals(trimmed, root, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (Directory.Exists(trimmed) && File.GetAttributes(trimmed).HasFlag(FileAttributes.ReparsePoint))
                {
                    return true;
                }

                current = Path.GetDirectoryName(trimmed);
            }

            return false;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"检查重解析点失败：{fullPath}", ex);
            return true; // 校验本身失败时按拒绝处理
        }
    }

    private static string TrimTrailingSeparators(string path)
    {
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 0 ? path : trimmed;
    }
}
