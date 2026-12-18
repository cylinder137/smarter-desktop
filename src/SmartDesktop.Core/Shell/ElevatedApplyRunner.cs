using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 提权子进程入口：同一 exe 以 <c>--elevated-apply &lt;payload.json&gt;</c> 启动后由本类接管。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 2.2 / 7.5：子进程只通过 payload / result 文件与父进程通信，不做共享内存（7.7）。
/// </para>
/// <para>
/// <strong>安全边界（7.5）</strong>：本类只接受三种 <c>op</c>，且每种都做白名单校验：
/// </para>
/// <list type="bullet">
/// <item><description>
/// <c>moveToLibrary</c> / <c>moveToFile</c>：源必须经 <see cref="PublicDesktopPathGuard"/> 校验位于公共桌面目录内；
/// <c>moveToFile</c> 的目标还必须落在仓库白名单根（<c>&lt;root&gt;\links</c> / <c>&lt;root&gt;\files</c>）之下（ADR-15 第 3 条）。
/// </description></item>
/// <item><description>
/// <c>restoreToPublicDesktop</c>：方向相反 —— 源必须落在仓库白名单根之下，目标固定为公共桌面目录，
/// 且<strong>不接受</strong> payload 指定目标目录（ADR-19）。
/// </description></item>
/// </list>
/// <para>
/// 仓库白名单根取自<strong>本地状态指针</strong>（ADR-14），绝不来自 payload —— payload 是攻击者可构造的文件。
/// 未知 <c>op</c> 一律拒绝（新增取值必须走 ADR）。因此即使 payload 被篡改，攻击面也被限制在
/// "公共桌面内的文件移入仓库白名单目录"与"仓库白名单内的文件复制到公共桌面"之内。
/// </para>
/// <para>
/// 入口接线：本类位于 Core 实现层，App 不得直接引用（8.4）。E 轨需在进程入口判断
/// <see cref="IsElevatedApplyInvocation"/> 并通过组合根（ADR-11）调用 <see cref="Run(string[])"/>。
/// </para>
/// </remarks>
public static class ElevatedApplyRunner
{
    /// <summary>提权子进程命令行开关。</summary>
    public const string Switch = ShellConstants.ElevatedApplySwitch;

    /// <summary>result 文件后缀（7.5：<c>payloadPath + ".result"</c>）。</summary>
    public const string ResultFileSuffix = ".result";

    /// <summary>退出码：全部操作成功。</summary>
    public const int ExitSuccess = 0;

    /// <summary>退出码：进程正常结束，但存在失败项（7.5：单项失败不阻断其余项）。</summary>
    public const int ExitPartialFailure = 1;

    /// <summary>退出码：payload 无法读取 / 公共桌面无法定位，未执行任何操作。</summary>
    public const int ExitInvalidPayload = 2;

    /// <summary>退出码：result 文件写入失败，父进程拿不到明细。</summary>
    public const int ExitResultWriteFailed = 3;

    /// <summary>判断当前命令行是否为提权子进程调用。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <returns>是提权子进程调用时返回 <see langword="true"/>。</returns>
    public static bool IsElevatedApplyInvocation(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        return args.Length == 2
            && string.Equals(args[0], Switch, StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(args[1]);
    }

    /// <summary>按命令行参数执行提权操作。</summary>
    /// <param name="args">进程启动参数，形状为 <c>--elevated-apply &lt;payloadPath&gt;</c>。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(string[] args) => Run(args, null);

    /// <summary>按命令行参数执行提权操作。</summary>
    /// <param name="args">进程启动参数，形状为 <c>--elevated-apply &lt;payloadPath&gt;</c>。</param>
    /// <param name="localState">本地状态指针（ADR-14），提供仓库白名单根；为 <see langword="null"/> 时用默认实现。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(string[] args, LocalStateStore? localState)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (!IsElevatedApplyInvocation(args))
        {
            AppLog.Error(AppLogCategories.Shell, $"提权子进程参数非法：{string.Join(' ', args)}");
            return ExitInvalidPayload;
        }

        return Run(args[1], localState);
    }

    /// <summary>执行一个 payload 文件。</summary>
    /// <param name="payloadPath">payload JSON 绝对路径。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(string payloadPath) => Run(payloadPath, null);

    /// <summary>执行一个 payload 文件。</summary>
    /// <param name="payloadPath">payload JSON 绝对路径。</param>
    /// <param name="localState">本地状态指针（ADR-14），提供仓库白名单根；为 <see langword="null"/> 时用默认实现。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(string payloadPath, LocalStateStore? localState) =>
        RunCore(payloadPath, localState, publicDesktopOverride: null);

    /// <summary>
    /// 执行一个 payload 文件（可覆盖公共桌面根，仅供测试注入，避免碰真实公共桌面）。
    /// </summary>
    /// <param name="payloadPath">payload JSON 绝对路径。</param>
    /// <param name="localState">本地状态指针。</param>
    /// <param name="publicDesktopOverride">公共桌面根覆盖；为 <see langword="null"/> 时取真实公共桌面。</param>
    /// <returns>进程退出码。</returns>
    internal static int RunCore(string payloadPath, LocalStateStore? localState, string? publicDesktopOverride)
    {
        DateTime startedAt = DateTime.UtcNow;
        var results = new List<ElevationOperationResult>();
        string? errorMessage = null;
        int exitCode;

        AppLog.Info(AppLogCategories.Shell, $"提权子进程启动：payload={payloadPath}");

        // 以下两种情况连 result 文件都不写：
        // 路径不是绝对路径时，写文件会落到当前工作目录这类不可控位置；
        // payload 位于 .smartsd 时，子进程不得往用户数据目录里写任何东西。
        if (!Path.IsPathFullyQualified(payloadPath))
        {
            AppLog.Error(AppLogCategories.Shell, $"payload 路径不是绝对路径，拒绝执行：{payloadPath}");
            return ExitInvalidPayload;
        }

        if (IsInsideRepositoryDataDirectory(payloadPath))
        {
            AppLog.Error(AppLogCategories.Shell, $"payload 位于仓库 .smartsd 数据目录内，拒绝执行：{payloadPath}");
            return ExitInvalidPayload;
        }

        ElevationPayload? payload = null;
        string? publicDesktop = null;

        if (!File.Exists(payloadPath))
        {
            errorMessage = "payload 文件不存在，未执行任何操作。";
        }
        else
        {
            try
            {
                payload = ReadPayload(payloadPath);
            }
            catch (Exception ex)
            {
                AppLog.Error(AppLogCategories.Shell, "读取 payload 失败", ex);
                errorMessage = "payload 文件无法解析，未执行任何操作。";
            }

            try
            {
                publicDesktop = publicDesktopOverride ?? new KnownFolderService().GetPublicDesktopPath();
            }
            catch (Exception ex)
            {
                AppLog.Error(AppLogCategories.Shell, "定位公共桌面失败", ex);
                errorMessage ??= "无法定位公共桌面目录，未执行任何操作。";
            }
        }

        if (payload is null || publicDesktop is null)
        {
            exitCode = ExitInvalidPayload;
        }
        else
        {
            var context = new ExecutionContext(publicDesktop, localState ?? new LocalStateStore());

            foreach (ElevationOperation operation in payload.Operations)
            {
                results.Add(ExecuteOperation(operation, context));
            }

            exitCode = results.Count > 0 && results.All(r => r.IsSuccess)
                ? ExitSuccess
                : ExitPartialFailure;
        }

        var document = new ElevationResultDocument
        {
            PayloadPath = payloadPath,
            StartedAt = startedAt,
            CompletedAt = DateTime.UtcNow,
            Operations = results,
            ErrorMessage = errorMessage
        };

        try
        {
            WriteResult(GetResultPath(payloadPath), document);
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "写入 result 文件失败", ex);
            return ExitResultWriteFailed;
        }

        AppLog.Info(AppLogCategories.Shell, $"提权子进程结束：exit={exitCode} 成功={results.Count(r => r.IsSuccess)} 失败={results.Count(r => !r.IsSuccess)}");
        return exitCode;
    }

    /// <summary>取 result 文件路径。</summary>
    /// <param name="payloadPath">payload 路径。</param>
    /// <returns><c>payloadPath + ".result"</c>。</returns>
    public static string GetResultPath(string payloadPath) => payloadPath + ResultFileSuffix;

    /// <summary>
    /// 判断路径是否位于仓库 <c>.smartsd</c> 数据目录内。
    /// </summary>
    /// <param name="path">待判断路径。</param>
    /// <returns>位于数据目录内返回 <see langword="true"/>。</returns>
    /// <remarks>
    /// payload / result 是跨进程通信文件，不属于 3.5 定义的 <c>.smartsd</c> 文档；
    /// 禁止把它们放进数据目录，既避免绕过 <c>IJsonStore</c> 的串行化写入，
    /// 也避免提权子进程往用户数据目录里写文件。
    /// </remarks>
    internal static bool IsInsideRepositoryDataDirectory(string path)
    {
        string[] segments = path.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        return segments.Any(segment =>
            string.Equals(segment, RepositoryLayout.DataDirectoryName, StringComparison.OrdinalIgnoreCase));
    }

    private static ElevationPayload ReadPayload(string payloadPath)
    {
        string json = File.ReadAllText(payloadPath, Encoding.UTF8);
        ElevationPayload? payload = JsonSerializer.Deserialize<ElevationPayload>(json, JsonSerialization.ReadOptions);

        return payload ?? throw new JsonException("payload 内容为空。");
    }

    private static ElevationOperationResult ExecuteOperation(ElevationOperation operation, ExecutionContext context)
    {
        // 7.5：按 op 分派；未知 op 一律拒绝 —— 新增取值必须走 ADR，否则子进程就成了任意操作执行器。
        if (string.Equals(operation.Op, ElevationOperationKinds.MoveToLibrary, StringComparison.Ordinal))
        {
            return ExecuteMoveToLibrary(operation, context);
        }

        if (string.Equals(operation.Op, ElevationOperationKinds.MoveToFile, StringComparison.Ordinal))
        {
            return ExecuteMoveToFile(operation, context);
        }

        if (string.Equals(operation.Op, ElevationOperationKinds.RestoreToPublicDesktop, StringComparison.Ordinal))
        {
            return ExecuteRestoreToPublicDesktop(operation, context);
        }

        AppLog.Warn(AppLogCategories.Shell, $"拒绝未知操作类型：{operation.Op}");
        return Failure(operation, $"不支持的操作类型：{operation.Op}");
    }

    /// <summary>
    /// <c>moveToLibrary</c>：把公共桌面中的 .lnk 移出（副本已由调用方放进 links）。
    /// </summary>
    /// <remarks>
    /// v1 语义是"删除公共桌面里的该项"，<c>targetName</c> 只用于日志与报告。
    /// 本分支的语义与实现<strong>保持原样</strong>，未随 ADR-15 / ADR-19 改动。
    /// </remarks>
    private static ElevationOperationResult ExecuteMoveToLibrary(ElevationOperation operation, ExecutionContext context)
    {
        if (!PublicDesktopPathGuard.TryValidate(operation.SourcePath, context.PublicDesktop, out string normalized, out string? validationError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"路径校验未通过：{operation.SourcePath}（{validationError}）");
            return Failure(operation, validationError ?? "路径校验未通过");
        }

        // 7.7：破坏性操作先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "ElevatedRemovePublicDesktopItem", $"path={normalized} targetName={operation.TargetName}");

        try
        {
            File.Delete(normalized);
            AppLog.Info(AppLogCategories.Shell, $"已从公共桌面移除：{normalized}");
            return new ElevationOperationResult { Operation = operation, IsSuccess = true };
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"权限不足，无法移除：{normalized}", ex);
            return Failure(operation, "权限不足，无法移除（提权可能未生效）");
        }
        catch (IOException ex)
        {
            // 7.5：某项失败（如文件被占用）→ 保留该项在公共桌面，报告给用户，不阻断其余项。
            AppLog.Error(AppLogCategories.Shell, $"文件被占用或无法移除：{normalized}", ex);
            return Failure(operation, "文件被占用或无法移除，已保留在公共桌面");
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"移除失败：{normalized}", ex);
            return Failure(operation, "移除失败，已保留在公共桌面");
        }
    }

    /// <summary>
    /// <c>moveToFile</c>：把公共桌面中的普通文件移到仓库白名单目录（ADR-15）。
    /// </summary>
    /// <remarks>
    /// 源侧走 <see cref="PublicDesktopPathGuard"/>（5 条防线不变）；
    /// 目标侧走 <see cref="RepositoryPathGuard"/>，白名单根取自本地状态指针而非 payload。
    /// </remarks>
    private static ElevationOperationResult ExecuteMoveToFile(ElevationOperation operation, ExecutionContext context)
    {
        if (!PublicDesktopPathGuard.TryValidate(operation.SourcePath, context.PublicDesktop, out string normalizedSource, out string? sourceError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"源路径校验未通过：{operation.SourcePath}（{sourceError}）");
            return Failure(operation, sourceError ?? "源路径校验未通过");
        }

        if (string.IsNullOrWhiteSpace(operation.TargetDirectory))
        {
            AppLog.Warn(AppLogCategories.Shell, $"moveToFile 缺少 targetDirectory：{operation.SourcePath}");
            return Failure(operation, "缺少目标目录，已保留在公共桌面");
        }

        string? repositoryRoot = context.RepositoryRoot;
        if (repositoryRoot is null)
        {
            AppLog.Warn(AppLogCategories.Shell, "本地状态指针未提供仓库根目录，拒绝 moveToFile。");
            return Failure(operation, "无法确定仓库位置（本地状态指针不可用），已保留在公共桌面");
        }

        if (!RepositoryPathGuard.TryValidateDirectoryWithinWhitelist(
                operation.TargetDirectory,
                repositoryRoot,
                out string normalizedTargetDirectory,
                out string? targetError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"目标目录校验未通过：{operation.TargetDirectory}（{targetError}）");
            return Failure(operation, targetError ?? "目标目录校验未通过，已保留在公共桌面");
        }

        if (!RepositoryPathGuard.TryValidateFileName(operation.TargetName, out string? nameError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"目标文件名校验未通过：{operation.TargetName}（{nameError}）");
            return Failure(operation, nameError ?? "目标文件名校验未通过，已保留在公共桌面");
        }

        // 真实目标 = targetDirectory + targetName；同名冲突按 7.6 / D 轨约定加 (2)(3) 后缀。
        string targetPath = ResolveNonConflictingPath(normalizedTargetDirectory, operation.TargetName!);

        // 7.7：破坏性操作先写日志再执行。
        AppLog.Intent(
            AppLogCategories.Shell,
            "ElevatedMovePublicDesktopFile",
            $"source={normalizedSource} target={targetPath} targetName={operation.TargetName}");

        return MoveFileSafely(operation, normalizedSource, targetPath);
    }

    /// <summary>
    /// <c>restoreToPublicDesktop</c>：把仓库白名单内的文件<strong>复制</strong>回公共桌面（ADR-19）。
    /// </summary>
    /// <remarks>
    /// 语义是复制而非移动 —— links 是 .lnk 真源（ADR-01），公共桌面只是它的投影之一。
    /// 同名已存在时不覆盖，记为「已存在」并视为成功（幂等）。子进程只做文件复制，不写任何 JSON；
    /// <c>isCommon = true</c> 由父进程收到成功结果后更新（C 轨职责）。
    /// </remarks>
    private static ElevationOperationResult ExecuteRestoreToPublicDesktop(ElevationOperation operation, ExecutionContext context)
    {
        // ADR-19 决策 3：目标固定为公共桌面目录，不接受 payload 指定。
        if (!string.IsNullOrWhiteSpace(operation.TargetDirectory))
        {
            AppLog.Warn(AppLogCategories.Shell, $"restoreToPublicDesktop 不接受 targetDirectory：{operation.TargetDirectory}");
            return Failure(operation, "该操作的目标固定为公共桌面，不接受指定目标目录");
        }

        if (!RepositoryPathGuard.TryValidateFileName(operation.TargetName, out string? nameError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"目标文件名校验未通过：{operation.TargetName}（{nameError}）");
            return Failure(operation, nameError ?? "目标文件名校验未通过");
        }

        string? repositoryRoot = context.RepositoryRoot;
        if (repositoryRoot is null)
        {
            AppLog.Warn(AppLogCategories.Shell, "本地状态指针未提供仓库根目录，拒绝 restoreToPublicDesktop。");
            return Failure(operation, "无法确定仓库位置（本地状态指针不可用），未做任何修改");
        }

        // 校验方向与另两个 op 相反：源必须在仓库白名单根内，而不是公共桌面内（ADR-19 决策 5）。
        if (!RepositoryPathGuard.TryValidateFileWithinWhitelist(
                operation.SourcePath,
                repositoryRoot,
                out string normalizedSource,
                out string? sourceError))
        {
            AppLog.Warn(AppLogCategories.Shell, $"源路径校验未通过：{operation.SourcePath}（{sourceError}）");
            return Failure(operation, sourceError ?? "源路径校验未通过");
        }

        string targetPath = Path.Combine(context.PublicDesktop, operation.TargetName!);

        if (File.Exists(targetPath) || Directory.Exists(targetPath))
        {
            // ADR-19 决策 4：同名已存在则不覆盖，记为「已存在」并视为成功（幂等）。
            AppLog.Info(AppLogCategories.Shell, $"公共桌面已存在同名项，按幂等成功处理，未覆盖：{targetPath}");
            return new ElevationOperationResult { Operation = operation, IsSuccess = true };
        }

        // 7.7：破坏性操作先写日志再执行。
        AppLog.Intent(
            AppLogCategories.Shell,
            "ElevatedRestoreToPublicDesktop",
            $"source={normalizedSource} target={targetPath} targetName={operation.TargetName}");

        try
        {
            File.Copy(normalizedSource, targetPath, overwrite: false);
            AppLog.Info(AppLogCategories.Shell, $"已复制回公共桌面：{targetPath}");
            return new ElevationOperationResult { Operation = operation, IsSuccess = true };
        }
        catch (UnauthorizedAccessException ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"权限不足，无法写入公共桌面：{targetPath}", ex);
            return Failure(operation, "权限不足，无法写入公共桌面（提权可能未生效）");
        }
        catch (IOException ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"文件被占用或无法写入公共桌面：{targetPath}", ex);
            return Failure(operation, "文件被占用或无法写入公共桌面");
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"复制回公共桌面失败：{targetPath}", ex);
            return Failure(operation, "复制回公共桌面失败");
        }
    }

    /// <summary>
    /// 移动文件：同卷 <see cref="File.Move(string, string)"/>，跨卷 <c>FileSystem.MoveFile</c>（7.6）。
    /// </summary>
    /// <remarks>
    /// 铁律：失败时<strong>必须保留原文件</strong>，绝不"搬一半丢一半"。
    /// 异常后回查源与目标的实际状态再判定结果。
    /// </remarks>
    private static ElevationOperationResult MoveFileSafely(ElevationOperation operation, string sourcePath, string targetPath)
    {
        bool crossVolume = IsCrossVolume(sourcePath, targetPath);

        try
        {
            if (crossVolume)
            {
                // 7.6 指定的跨卷手段。
                FileSystem.MoveFile(sourcePath, targetPath, UIOption.OnlyErrorDialogs, UICancelOption.DoNothing);
            }
            else
            {
                File.Move(sourcePath, targetPath);
            }

            AppLog.Info(AppLogCategories.Shell, $"已移动：{sourcePath} → {targetPath}（crossVolume={crossVolume}）");
            return new ElevationOperationResult { Operation = operation, IsSuccess = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            bool sourceStillThere = File.Exists(sourcePath);
            bool targetThere = File.Exists(targetPath);

            if (sourceStillThere)
            {
                // 目标路径移动前已确认不存在，因此这里留下的只可能是本次移动产生的残缺副本，清掉回到干净状态。
                if (targetThere)
                {
                    TryDeletePartialTarget(targetPath);
                }

                AppLog.Error(AppLogCategories.Shell, $"移动失败但原文件已保留：{sourcePath}", ex);
                return Failure(operation, $"移动失败，原文件已保留在公共桌面（{DescribeFailure(ex)}）");
            }

            if (targetThere && new FileInfo(targetPath).Length > 0)
            {
                // 源已消失、目标完整：实际已经搬完，异常只是收尾阶段报的。
                AppLog.Warn(AppLogCategories.Shell, $"移动在收尾阶段抛异常，但源已消失且目标完整，判为成功：{targetPath}");
                return new ElevationOperationResult { Operation = operation, IsSuccess = true };
            }

            string severe = $"严重：移动失败且原文件已不在原处，请立即检查 {sourcePath}（{DescribeFailure(ex)}）。";
            AppLog.Error(AppLogCategories.Shell, severe, ex);
            return Failure(operation, severe);
        }
    }

    /// <summary>为同名冲突分配不冲突的目标路径（7.6：<c>报告.txt</c> → <c>报告 (2).txt</c>）。</summary>
    /// <param name="targetDirectory">已通过白名单校验的目标目录。</param>
    /// <param name="targetName">已通过纯文件名校验的目标名。</param>
    /// <returns>目标目录下不与现有项冲突的绝对路径。</returns>
    private static string ResolveNonConflictingPath(string targetDirectory, string targetName)
    {
        string candidate = Path.Combine(targetDirectory, targetName);
        if (!File.Exists(candidate) && !Directory.Exists(candidate))
        {
            return candidate;
        }

        string stem = Path.GetFileNameWithoutExtension(targetName);
        string extension = Path.GetExtension(targetName);

        for (int n = 2; n < int.MaxValue; n++)
        {
            candidate = Path.Combine(targetDirectory, $"{stem} ({n}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"无法为「{targetName}」分配不冲突的目标名。");
    }

    private static bool IsCrossVolume(string sourcePath, string targetPath)
    {
        string? sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourcePath));
        string? targetRoot = Path.GetPathRoot(Path.GetFullPath(targetPath));

        return !string.Equals(sourceRoot, targetRoot, StringComparison.OrdinalIgnoreCase);
    }

    private static void TryDeletePartialTarget(string targetPath)
    {
        try
        {
            File.Delete(targetPath);
            AppLog.Warn(AppLogCategories.Shell, $"已清理失败移动留下的残缺目标：{targetPath}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn(AppLogCategories.Shell, $"清理残缺目标失败：{targetPath}（{ex.GetType().Name}）");
        }
    }

    private static string DescribeFailure(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "没有权限移动该项",
        IOException => "文件被占用或磁盘空间不足",
        _ => $"移动失败（{ex.GetType().Name}）"
    };

    private static ElevationOperationResult Failure(ElevationOperation operation, string error) =>
        new() { Operation = operation, IsSuccess = false, Error = error };

    private static void WriteResult(string resultPath, ElevationResultDocument document)
    {
        byte[] bytes = JsonSerialization.SerializeToUtf8(document, writeIndented: true);

        // 先写临时文件再原子改名，避免父进程读到写了一半的 result。
        string tempPath = resultPath + ".tmp";
        File.WriteAllBytes(tempPath, bytes);
        File.Move(tempPath, resultPath, overwrite: true);
    }

    /// <summary>单次子进程执行的上下文：公共桌面根 + 惰性读取的仓库白名单根。</summary>
    /// <remarks>
    /// 仓库根只在 <c>moveToFile</c> / <c>restoreToPublicDesktop</c> 需要时才读本地状态指针，
    /// 因此 <c>moveToLibrary</c> 在指针缺失时仍能照常工作。
    /// </remarks>
    private sealed class ExecutionContext
    {
        private readonly LocalStateStore _localState;
        private bool _repositoryRootLoaded;
        private string? _repositoryRoot;

        internal ExecutionContext(string publicDesktop, LocalStateStore localState)
        {
            PublicDesktop = publicDesktop;
            _localState = localState;
        }

        /// <summary>公共桌面目录绝对路径。</summary>
        internal string PublicDesktop { get; }

        /// <summary>仓库白名单根；读不到时为 <see langword="null"/>。</summary>
        internal string? RepositoryRoot
        {
            get
            {
                if (_repositoryRootLoaded)
                {
                    return _repositoryRoot;
                }

                _repositoryRootLoaded = true;

                try
                {
                    LocalStateSnapshot snapshot = _localState.Read();
                    _repositoryRoot = string.IsNullOrWhiteSpace(snapshot.RootPath)
                        ? null
                        : snapshot.RootPath;
                }
                catch (Exception ex)
                {
                    AppLog.Error(AppLogCategories.Shell, "读取本地状态指针失败", ex);
                    _repositoryRoot = null;
                }

                return _repositoryRoot;
            }
        }
    }
}
