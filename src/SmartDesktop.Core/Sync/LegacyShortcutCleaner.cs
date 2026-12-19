using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// <see cref="ILegacyShortcutCleaner"/> 的默认实现：删除旧桌面文件夹里的残留快捷方式（.lnk / .url）。
/// </summary>
/// <remarks>
/// <para>只删顶层 .lnk / .url，不动普通文件与子目录；旧桌面文件夹是用户自己的桌面（用户权限即可），
/// 不需要提权。</para>
/// </remarks>
public sealed class LegacyShortcutCleaner : ILegacyShortcutCleaner
{
    /// <inheritdoc/>
    public LegacyCleanupReport Cleanup(string oldDesktopPath, CancellationToken ct = default)
    {
        DateTime startedAt = DateTime.UtcNow;
        var errors = new List<string>();
        int failedCount = 0;

        if (string.IsNullOrWhiteSpace(oldDesktopPath))
        {
            errors.Add("旧桌面路径为空。");
            return Build(startedAt, 0, failedCount, errors);
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(oldDesktopPath);
        }
        catch (Exception ex)
        {
            errors.Add($"旧桌面路径无效：{ex.Message}");
            return Build(startedAt, 0, failedCount, errors);
        }

        // 没有旧桌面文件夹 → 视为零残留，不算失败（与设置页统计口径一致）。
        if (!Directory.Exists(fullPath))
        {
            return Build(startedAt, 0, failedCount, errors);
        }

        int deletedCount = 0;
        foreach (string file in ListShortcutFiles(fullPath, errors))
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                File.Delete(file);
                deletedCount++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failedCount++;
                errors.Add($"删除失败：{file}（{ex.GetType().Name}）");
            }
        }

        return Build(startedAt, deletedCount, failedCount, errors);
    }

    private static List<string> ListShortcutFiles(string directory, List<string> errors)
    {
        var result = new List<string>();
        foreach (string pattern in new[] { "*.lnk", "*.url" })
        {
            try
            {
                result.AddRange(Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"枚举旧桌面文件夹失败：{directory}（{ex.GetType().Name}）");
            }
        }

        return result;
    }

    private static LegacyCleanupReport Build(
        DateTime startedAt,
        int deletedCount,
        int failedCount,
        IReadOnlyList<string> errors) =>
        new()
        {
            DeletedCount = deletedCount,
            FailedCount = failedCount,
            Errors = errors,
            StartedAt = startedAt,
            CompletedAt = DateTime.UtcNow
        };
}
