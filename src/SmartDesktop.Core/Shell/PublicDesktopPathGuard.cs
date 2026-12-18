using SmartDesktop.Core.Diagnostics;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 公共桌面路径白名单校验：提权子进程只能操作公共桌面目录内的路径（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// <para>
/// 7.5 明确要求："子进程必须做参数校验：只允许操作 payload 中明确列出的路径，
/// 且必须位于公共桌面目录内，防止被利用为任意文件提权工具。"
/// </para>
/// <para>
/// 本类是该要求唯一的落地点，校验规则从严：
/// </para>
/// <list type="number">
/// <item><description>必须是完全限定的绝对路径，不含通配符。</description></item>
/// <item><description>规范化（消解 <c>.</c> / <c>..</c>）后必须严格位于公共桌面目录<strong>之内</strong>，不能是目录本身。</description></item>
/// <item><description>不允许出现备用数据流（路径中除盘符外不得再出现 <c>:</c>）。</description></item>
/// <item><description>从公共桌面到目标之间的每一级目录、以及目标本身，都不得是重解析点（符号链接 / 目录联接），防止跳出白名单。</description></item>
/// <item><description>v1 只处理文件，目录一律拒绝（目录删除风险过高，需单独 ADR）。</description></item>
/// </list>
/// </remarks>
internal static class PublicDesktopPathGuard
{
    /// <summary>校验候选路径是否允许在提权子进程中操作。</summary>
    /// <param name="candidate">payload 中声明的源路径。</param>
    /// <param name="publicDesktopRoot">公共桌面目录绝对路径。</param>
    /// <param name="normalized">校验通过时返回规范化后的路径。</param>
    /// <param name="error">校验失败时返回面向用户的中文原因。</param>
    /// <returns>是否允许操作。</returns>
    internal static bool TryValidate(
        string? candidate,
        string publicDesktopRoot,
        out string normalized,
        out string? error)
    {
        normalized = string.Empty;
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

        string root;
        string full;
        try
        {
            root = TrimTrailingSeparators(Path.GetFullPath(publicDesktopRoot));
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

        if (string.Equals(TrimTrailingSeparators(full), root, StringComparison.OrdinalIgnoreCase))
        {
            error = "不允许操作公共桌面目录本身";
            return false;
        }

        string rootWithSeparator = root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            error = "路径不在公共桌面目录内";
            return false;
        }

        if (Directory.Exists(full))
        {
            error = "v1 不支持处理公共桌面中的文件夹";
            return false;
        }

        if (!File.Exists(full))
        {
            error = "文件不存在（可能已被移动或删除）";
            return false;
        }

        if (HasReparsePointOnPath(root, full))
        {
            error = "路径链上存在重解析点（符号链接 / 目录联接），拒绝操作";
            return false;
        }

        normalized = full;
        return true;
    }

    private static bool ContainsAlternateDataStream(string fullPath)
    {
        // 盘符后的第一个字符是 ':'，其余位置再出现 ':' 即为备用数据流或非法路径。
        int firstColon = fullPath.IndexOf(':');
        return firstColon >= 0 && fullPath.IndexOf(':', firstColon + 1) >= 0;
    }

    private static bool HasReparsePointOnPath(string root, string fullPath)
    {
        try
        {
            var attributes = File.GetAttributes(fullPath);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return true;
            }

            // 逐级向上检查，直到（但不含）公共桌面目录本身。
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
