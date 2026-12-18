namespace SmartDesktop.Core.Migration;

/// <summary>
/// 长路径统一处理（DESIGN.md 7.8：目标路径超过 MAX_PATH 时统一使用 <c>\\?\</c> 前缀）。
/// </summary>
/// <remarks>
/// <para>
/// <c>\\?\</c> 前缀会让 Win32 跳过路径规范化，因此传入的路径必须是<strong>已经完全限定、
/// 且不含 <c>.</c> / <c>..</c> 段</strong>的路径；本类统一先 <see cref="Path.GetFullPath(string)"/> 再加前缀。
/// </para>
/// <para>
/// 本类只做<strong>前缀转换</strong>，不做存在性判断；调用方负责判断文件 / 目录是否存在。
/// </para>
/// </remarks>
internal static class LongPath
{
    private const string ExtendedPrefix = @"\\?\";
    private const string UncPrefix = @"\\";
    private const string ExtendedUncPrefix = @"\\?\UNC\";

    /// <summary>把路径转换为带 <c>\\?\</c> 前缀的长路径形式。</summary>
    /// <param name="path">任意路径；相对路径会先按当前目录展开。</param>
    /// <returns>
    /// 带 <c>\\?\</c> 前缀的完全限定路径；UNC 路径转换为 <c>\\?\UNC\server\share</c> 形式；
    /// 已带前缀的路径原样返回。
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> 为空或含非法字符。</exception>
    internal static string ToLongPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (path.StartsWith(ExtendedPrefix, StringComparison.Ordinal))
        {
            return path;
        }

        string full = Path.GetFullPath(path);

        if (full.StartsWith(UncPrefix, StringComparison.Ordinal))
        {
            // \\server\share → \\?\UNC\server\share
            return ExtendedUncPrefix + full[UncPrefix.Length..];
        }

        return ExtendedPrefix + full;
    }

    /// <summary>判断两个路径是否指向同一位置（大小写不敏感、忽略尾部分隔符）。</summary>
    /// <param name="left">左路径。</param>
    /// <param name="right">右路径。</param>
    /// <returns>是否等价。</returns>
    internal static bool AreSamePath(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return string.Equals(Trim(left), Trim(right), StringComparison.OrdinalIgnoreCase);

        static string Trim(string value)
        {
            string full = value.StartsWith(ExtendedPrefix, StringComparison.Ordinal)
                ? StripPrefix(value)
                : Path.GetFullPath(value);

            string trimmed = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return trimmed.Length == 0 ? full : trimmed;
        }
    }

    /// <summary>去掉 <c>\\?\</c> 前缀，还原为普通路径形式（用于日志与面向用户的文案）。</summary>
    /// <param name="path">可能带前缀的路径。</param>
    /// <returns>不带前缀的路径。</returns>
    internal static string StripPrefix(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        if (path.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return UncPrefix + path[ExtendedUncPrefix.Length..];
        }

        return path.StartsWith(ExtendedPrefix, StringComparison.Ordinal)
            ? path[ExtendedPrefix.Length..]
            : path;
    }

    /// <summary>判断给定路径是否为 UNC 网络路径。</summary>
    /// <param name="path">待判断路径。</param>
    /// <returns>是 UNC 路径返回 <see langword="true"/>。</returns>
    internal static bool IsUncPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        if (path.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return path.StartsWith(UncPrefix, StringComparison.Ordinal) && !path.StartsWith(ExtendedPrefix, StringComparison.Ordinal);
    }
}
