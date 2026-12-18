using Microsoft.VisualBasic.FileIO;
using SmartDesktop.Core.Diagnostics;

namespace SmartDesktop.Core.Migration;

/// <summary>
/// 单项移动的结果。
/// </summary>
internal enum MoveOutcome
{
    /// <summary>移动成功。</summary>
    Moved,

    /// <summary>移动失败；<strong>原文件必须仍然完好</strong>（7.6）。</summary>
    Failed
}

/// <summary>
/// 实际执行移动动作的后端（DESIGN.md 7.6）。
/// </summary>
/// <remarks>
/// 抽出这一层的唯一目的是<strong>可测性</strong>：跨卷失败必须保留原文件这条铁律，
/// 在只有单个卷的测试机上无法用真实 IO 复现（跨卷移动由操作系统决定，无法注入失败）。
/// 生产实现见 <see cref="PhysicalFileMoveBackend"/>；测试用假实现模拟"复制到一半失败"。
/// </remarks>
internal interface IFileMoveBackend
{
    /// <summary>判断源与目标是否跨卷。</summary>
    /// <param name="sourcePath">源路径。</param>
    /// <param name="targetPath">目标路径。</param>
    /// <returns>跨卷返回 <see langword="true"/>。</returns>
    bool IsCrossVolume(string sourcePath, string targetPath);

    /// <summary>同卷移动（原子重命名）。</summary>
    /// <param name="longSource">带 <c>\\?\</c> 前缀的源路径。</param>
    /// <param name="longTarget">带 <c>\\?\</c> 前缀的目标路径。</param>
    /// <param name="isDirectory">是否为目录。</param>
    void MoveSameVolume(string longSource, string longTarget, bool isDirectory);

    /// <summary>跨卷移动。</summary>
    /// <param name="longSource">带 <c>\\?\</c> 前缀的源路径。</param>
    /// <param name="longTarget">带 <c>\\?\</c> 前缀的目标路径。</param>
    /// <param name="isDirectory">是否为目录。</param>
    /// <param name="useRecycleBin">删除源这一步是否走回收站。</param>
    void MoveCrossVolume(string longSource, string longTarget, bool isDirectory, bool useRecycleBin);
}

/// <summary>
/// <see cref="IFileMoveBackend"/> 的生产实现：同卷 <see cref="File.Move(string, string)"/> /
/// <see cref="Directory.Move"/>，跨卷 <c>Microsoft.VisualBasic.FileIO.FileSystem</c>（7.6）。
/// </summary>
/// <remarks>
/// 跨卷时若 <c>useRecycleBin</c> 为真，则"复制 + 校验 + 把源送回收站"三步分开做，
/// 复制或校验失败时源文件完全不动；这正是 7.6"绝不搬一半丢一半"的落地点。
/// </remarks>
internal sealed class PhysicalFileMoveBackend : IFileMoveBackend
{
    /// <summary>默认实例。</summary>
    internal static PhysicalFileMoveBackend Instance { get; } = new();

    /// <inheritdoc/>
    public bool IsCrossVolume(string sourcePath, string targetPath)
    {
        if (LongPath.IsUncPath(sourcePath) || LongPath.IsUncPath(targetPath))
        {
            // UNC 目标一律按跨卷处理（网络盘不支持原子重命名）。
            return true;
        }

        string? sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourcePath));
        string? targetRoot = Path.GetPathRoot(Path.GetFullPath(targetPath));

        return !string.Equals(sourceRoot, targetRoot, StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc/>
    public void MoveSameVolume(string longSource, string longTarget, bool isDirectory)
    {
        if (isDirectory)
        {
            Directory.Move(longSource, longTarget);
        }
        else
        {
            File.Move(longSource, longTarget);
        }
    }

    /// <inheritdoc/>
    public void MoveCrossVolume(string longSource, string longTarget, bool isDirectory, bool useRecycleBin)
    {
        if (!useRecycleBin)
        {
            // 7.6 指定的跨卷手段。
            if (isDirectory)
            {
                FileSystem.MoveDirectory(longSource, longTarget, UIOption.OnlyErrorDialogs, UICancelOption.DoNothing);
            }
            else
            {
                FileSystem.MoveFile(longSource, longTarget, UIOption.OnlyErrorDialogs, UICancelOption.DoNothing);
            }

            return;
        }

        // 契约参数语义：跨卷"复制后删除源文件"这一步走回收站，源被误删时仍可恢复。
        if (isDirectory)
        {
            CopyDirectory(longSource, longTarget);
            FileSystem.DeleteDirectory(longSource, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            return;
        }

        long expectedLength = new FileInfo(longSource).Length;
        File.Copy(longSource, longTarget, overwrite: false);

        if (new FileInfo(longTarget).Length != expectedLength)
        {
            TryDeleteFile(longTarget);
            throw new IOException("跨卷复制后大小校验不一致，已放弃并保留原文件。");
        }

        FileSystem.DeleteFile(longSource, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
    }

    private static void CopyDirectory(string longSource, string longTarget)
    {
        Directory.CreateDirectory(longTarget);

        foreach (string file in Directory.EnumerateFiles(longSource, "*", System.IO.SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(longSource, file);
            string destination = Path.Combine(longTarget, relative);
            string? parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.Copy(file, destination, overwrite: false);
        }

        foreach (string directory in Directory.EnumerateDirectories(longSource, "*", System.IO.SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(longSource, directory);
            Directory.CreateDirectory(Path.Combine(longTarget, relative));
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Migration, $"清理残留目标文件失败：{LongPath.StripPrefix(path)}（{ex.GetType().Name}）");
        }
    }
}

/// <summary>
/// 文件 / 目录的安全移动引擎（DESIGN.md 7.6 / 7.8）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>铁律</strong>：跨卷大文件失败时<strong>必须保留原文件</strong>，绝不"搬一半丢一半"。
/// 本类在每次失败后都会回查源是否仍然存在：源在 → 判为失败且原文件保留；
/// 源已消失且目标完整 → 判为成功（部分实现会在删除源之后才抛异常）；
/// 源已消失且目标缺失 / 不完整 → 判为失败并给出最高级别的告警文案。
/// </para>
/// <para>
/// 长路径统一走 <see cref="LongPath"/>（7.8）。
/// </para>
/// </remarks>
internal static class FileMover
{
    /// <summary>移动一个文件或目录到目标路径。</summary>
    /// <param name="sourcePath">源路径（绝对路径）。</param>
    /// <param name="targetPath">目标路径（绝对路径）；<strong>调用方保证不与现有项冲突</strong>。</param>
    /// <param name="isDirectory">是否为目录。</param>
    /// <param name="useRecycleBin">
    /// 跨卷时是否把"删除源"这一步走回收站（契约 <c>IFileMigrationService.Execute</c> 的参数语义）。
    /// 同卷是原子重命名，不存在删除动作，该参数不生效。
    /// </param>
    /// <param name="error">失败时给出面向用户的中文文案。</param>
    /// <param name="backend">移动后端；为 <see langword="null"/> 时用生产实现。</param>
    /// <returns>移动结果。</returns>
    internal static MoveOutcome TryMove(
        string sourcePath,
        string targetPath,
        bool isDirectory,
        bool useRecycleBin,
        out string? error,
        IFileMoveBackend? backend = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);

        error = null;
        IFileMoveBackend mover = backend ?? PhysicalFileMoveBackend.Instance;
        string longSource = LongPath.ToLongPath(sourcePath);
        string longTarget = LongPath.ToLongPath(targetPath);

        if (!Exists(longSource, isDirectory))
        {
            error = "源文件已不存在（可能已被移动或删除）。";
            return MoveOutcome.Failed;
        }

        if (Exists(longTarget, isDirectory))
        {
            // 计划阶段已处理同名冲突；执行期再次出现冲突说明目标被别的进程占用，绝不覆盖。
            error = "目标路径已存在同名项，为避免覆盖已放弃移动。";
            return MoveOutcome.Failed;
        }

        bool crossVolume = mover.IsCrossVolume(sourcePath, targetPath);

        // 7.7：破坏性操作先写意图日志再执行。
        AppLog.Intent(AppLogCategories.Migration, 
            isDirectory ? "MoveDirectory" : "MoveFile",
            $"source={LongPath.StripPrefix(longSource)} target={LongPath.StripPrefix(longTarget)} crossVolume={crossVolume} recycleBin={useRecycleBin}");

        try
        {
            string? parent = Path.GetDirectoryName(longTarget);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            if (crossVolume)
            {
                mover.MoveCrossVolume(longSource, longTarget, isDirectory, useRecycleBin);
            }
            else
            {
                mover.MoveSameVolume(longSource, longTarget, isDirectory);
            }

            return MoveOutcome.Moved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            string reason = DescribeFailure(ex);
            return VerifyAfterFailure(longSource, longTarget, isDirectory, reason, out error);
        }
    }
    /// <summary>把一项移回原处（4.7 回退用）。</summary>
    /// <param name="movedPath">当前所在路径。</param>
    /// <param name="originalPath">原路径。</param>
    /// <param name="isDirectory">是否为目录。</param>
    /// <param name="error">失败原因。</param>
    /// <returns>是否成功移回。</returns>
    internal static bool TryMoveBack(string movedPath, string originalPath, bool isDirectory, out string? error) =>
        TryMove(movedPath, originalPath, isDirectory, useRecycleBin: false, out error) == MoveOutcome.Moved;

    private static MoveOutcome VerifyAfterFailure(
        string longSource,
        string longTarget,
        bool isDirectory,
        string originalError,
        out string? error)
    {
        bool sourceStillThere = Exists(longSource, isDirectory);
        bool targetThere = Exists(longTarget, isDirectory);

        if (sourceStillThere)
        {
            // 7.6：原文件保留，判失败，不中断整批（由调用方决定）。
            // 目标路径在移动前已确认不存在，因此这里留下的只可能是本次移动产生的残缺副本，
            // 清掉它回到"移动前"的干净状态（源完好 → 删目标不丢数据）。
            if (targetThere)
            {
                TryDeletePartialTarget(longTarget, isDirectory);
            }

            error = $"{originalError}（原文件已保留）";
            AppLog.Warn(AppLogCategories.Migration, $"移动失败但原文件保留：{LongPath.StripPrefix(longSource)}");
            return MoveOutcome.Failed;
        }

        if (targetThere && (isDirectory || new FileInfo(longTarget).Length > 0))
        {
            // 源已消失、目标存在：实际已经搬完，异常只是收尾阶段报的。
            AppLog.Warn(AppLogCategories.Migration, $"移动在收尾阶段抛异常，但源已消失且目标完整，判为成功：{LongPath.StripPrefix(longTarget)}");
            error = null;
            return MoveOutcome.Moved;
        }

        error = $"严重：移动失败且原文件已不在原处，请立即检查 {LongPath.StripPrefix(longSource)}（{originalError}）。";
        AppLog.Error(AppLogCategories.Migration, error);
        return MoveOutcome.Failed;
    }

    private static bool Exists(string longPath, bool isDirectory) =>
        isDirectory ? Directory.Exists(longPath) : File.Exists(longPath);

    private static void TryDeletePartialTarget(string longTarget, bool isDirectory)
    {
        try
        {
            if (isDirectory)
            {
                Directory.Delete(longTarget, recursive: true);
            }
            else
            {
                File.Delete(longTarget);
            }

            AppLog.Warn(AppLogCategories.Migration, $"已清理失败移动留下的残缺目标：{LongPath.StripPrefix(longTarget)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Migration, $"清理残缺目标失败：{LongPath.StripPrefix(longTarget)}（{ex.GetType().Name}）");
        }
    }

    private static string DescribeFailure(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "没有权限移动该项（可能需要管理员权限）。",
        IOException io when IsSharingViolation(io) => "文件正被其他程序占用，已跳过。",
        IOException => "文件被占用或磁盘空间不足，已跳过。",
        _ => $"移动失败（{ex.GetType().Name}）。"
    };

    private static bool IsSharingViolation(IOException ex) =>
        ex.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021);
}
