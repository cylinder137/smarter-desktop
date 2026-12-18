using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// 桌面 ← 清单同步引擎（DESIGN.md 7.2.2）。
/// </summary>
/// <remarks>
/// 把一个【桌面】目录内的 .lnk/.url 投影，同步成与给定清单一致：清单内的覆盖，清单外的删除，
/// 缺失的从 links 补齐。同步是幂等的：重复执行结果一致。普通文件永不被动（5.3 关键约束）。
/// 差异比较按 R-05 用「文件名 + 大小 + 最后写入时间」，避免逐字节哈希全量。
/// </remarks>
public sealed class DesktopLinkSynchronizer
{
    private readonly string _linksDirectory;

    /// <summary>构造同步引擎。</summary>
    /// <param name="linksDirectory">链接库目录（<c>&lt;root&gt;\links</c>）绝对路径。</param>
    /// <exception cref="ArgumentException"><paramref name="linksDirectory"/> 为空。</exception>
    public DesktopLinkSynchronizer(string linksDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linksDirectory);
        _linksDirectory = Path.GetFullPath(linksDirectory);
    }

    /// <summary>把目标桌面目录同步成与清单一致。</summary>
    /// <param name="desktopDirectory">目标【桌面】目录绝对路径。</param>
    /// <param name="manifest">该桌面清单对应的链接库条目（由调用方按 shortcutIds 过滤后传入）。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>本次同步遇到的问题列表（中文文案）；为空表示全部成功。</returns>
    public IReadOnlyList<string> Synchronize(
        string desktopDirectory,
        IReadOnlyList<LibraryItem> manifest,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desktopDirectory);
        ArgumentNullException.ThrowIfNull(manifest);

        var errors = new List<string>();
        string desktop = Path.GetFullPath(desktopDirectory);
        Directory.CreateDirectory(desktop);

        var byFileName = new Dictionary<string, LibraryItem>(StringComparer.OrdinalIgnoreCase);
        foreach (LibraryItem item in manifest)
        {
            if (!string.IsNullOrWhiteSpace(item.FileName))
            {
                byFileName[item.FileName] = item;
            }
        }

        // 7.2.2 第一遍：处理桌面目录内已存在的快捷方式（清单内覆盖 / 清单外删除，普通文件不动）。
        foreach (string path in Directory.EnumerateFiles(desktop, "*", SearchOption.TopDirectoryOnly))
        {
            ct.ThrowIfCancellationRequested();

            if (!IsShortcutExtension(Path.GetExtension(path)))
            {
                continue;
            }

            string fileName = Path.GetFileName(path);
            if (byFileName.TryGetValue(fileName, out LibraryItem? item))
            {
                string source = Path.Combine(_linksDirectory, item.FileName);
                if (!File.Exists(source))
                {
                    errors.Add($"链接库缺少副本：{item.FileName}");
                    continue;
                }

                if (FilesDiffer(path, source))
                {
                    try
                    {
                        File.Copy(source, path, overwrite: true);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        errors.Add($"覆盖快捷方式失败：{fileName} - {ex.Message}");
                    }
                }
            }
            else
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    errors.Add($"删除多余快捷方式失败：{fileName} - {ex.Message}");
                }
            }
        }

        // 7.2.2 第二遍：补齐清单内、但桌面目录缺少的快捷方式。
        foreach (LibraryItem item in manifest)
        {
            ct.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(item.FileName))
            {
                continue;
            }

            string destination = Path.Combine(desktop, item.FileName);
            if (File.Exists(destination))
            {
                continue;
            }

            string source = Path.Combine(_linksDirectory, item.FileName);
            if (!File.Exists(source))
            {
                errors.Add($"链接库缺少副本：{item.FileName}");
                continue;
            }

            try
            {
                File.Copy(source, destination, overwrite: false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"复制快捷方式失败：{item.FileName} - {ex.Message}");
            }
        }

        return errors;
    }

    private static bool FilesDiffer(string a, string b)
    {
        var fa = new FileInfo(a);
        var fb = new FileInfo(b);
        return fa.Length != fb.Length || fa.LastWriteTimeUtc != fb.LastWriteTimeUtc;
    }

    private static bool IsShortcutExtension(string extension) =>
        extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)
        || extension.Equals(".url", StringComparison.OrdinalIgnoreCase);
}
