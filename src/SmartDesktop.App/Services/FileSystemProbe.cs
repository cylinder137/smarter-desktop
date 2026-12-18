using System.IO;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IFileSystemProbe"/> 的真实实现（向导步骤 1，DESIGN.md 4.2）。
/// </summary>
/// <remarks>
/// 只做只读探测 + 一次"写临时文件再删掉"的可写性验证，不改动用户数据。
/// </remarks>
public sealed class FileSystemProbe : IFileSystemProbe
{
    /// <summary>推荐根目录使用的子文件夹名。</summary>
    public const string SuggestedFolderName = "SmartDesktop";

    /// <summary>判定为"大容量"的可用空间下限（10 GB）。</summary>
    public const long RecommendedFreeBytes = 10L * 1024 * 1024 * 1024;

    /// <inheritdoc/>
    public IReadOnlyList<RootCandidate> GetRootCandidates()
    {
        var candidates = new List<RootCandidate>();
        string systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? "C:\\";

        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType != DriveType.Fixed)
            {
                continue;
            }

            bool isSystem;
            long freeBytes;
            try
            {
                if (!drive.IsReady)
                {
                    continue;
                }

                isSystem = string.Equals(drive.RootDirectory.FullName, systemRoot, StringComparison.OrdinalIgnoreCase);
                freeBytes = drive.AvailableFreeSpace;
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            string path = Path.Combine(drive.RootDirectory.FullName, SuggestedFolderName);
            bool recommended = !isSystem && freeBytes >= RecommendedFreeBytes;
            candidates.Add(new RootCandidate(path, drive.Name, freeBytes, recommended));
        }

        return candidates
            .OrderByDescending(c => c.IsRecommended)
            .ThenByDescending(c => c.FreeBytes)
            .ToList();
    }

    /// <inheritdoc/>
    public string? ValidateRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "先选一个文件夹吧。";
        }

        string full;
        try
        {
            full = Path.GetFullPath(path.Trim());
        }
        catch (Exception)
        {
            return "这个路径看起来不太对，换一个试试。";
        }

        if (!Path.IsPathRooted(full))
        {
            return "需要填完整的路径，比如 D:\\SmartDesktop。";
        }

        string? root = Path.GetPathRoot(full);
        if (root is not null && string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
        {
            return "不能直接放在盘符根目录里，往下建一个文件夹吧。";
        }

        if (File.Exists(full))
        {
            return "这里已经有一个同名文件了，换个位置。";
        }

        if (!Directory.Exists(full))
        {
            return null;
        }

        if (!IsWritable(full))
        {
            return "这个文件夹不能写入，换一个位置。";
        }

        return null;
    }

    private static bool IsWritable(string directory)
    {
        string probe = Path.Combine(directory, $".smartdesktop-probe-{Guid.NewGuid():N}.tmp");

        try
        {
            using (FileStream stream = File.Create(probe))
            {
                stream.Flush();
            }

            File.Delete(probe);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
