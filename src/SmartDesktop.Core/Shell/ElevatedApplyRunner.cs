using System.Text;
using System.Text.Json;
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
/// <strong>安全边界（7.5）</strong>：本类只能删除"payload 中明确列出、且经
/// <see cref="PublicDesktopPathGuard"/> 校验位于公共桌面目录内"的文件；
/// 不接受任何其他路径、不接受未知的 <c>op</c>、不启动任何进程、不写公共桌面以外的任何位置。
/// 因此即使 payload 被篡改，攻击面也被限制在"删除公共桌面里已有的文件"。
/// </para>
/// <para>
/// <strong>已知限制</strong>：7.5 的 payload 形状只有 <c>sourcePath</c> + <c>targetName</c>，
/// 没有目标目录字段，因此 <c>moveToLibrary</c> 在 v1 的语义是"把该项移出公共桌面"
/// （副本已由调用方放进 links，见 <see cref="ElevationOperationKinds.MoveToLibrary"/> 的注释），
/// <c>targetName</c> 只用于日志与报告。7.6 中"公共桌面普通文件迁移到 files"需要目标目录，
/// 现有 payload 无法表达，需单独 ADR 补充字段后才能支持。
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
    public static int Run(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (!IsElevatedApplyInvocation(args))
        {
            AppLog.Error(AppLogCategories.Shell, $"提权子进程参数非法：{string.Join(' ', args)}");
            return ExitInvalidPayload;
        }

        return Run(args[1]);
    }

    /// <summary>执行一个 payload 文件。</summary>
    /// <param name="payloadPath">payload JSON 绝对路径。</param>
    /// <returns>进程退出码。</returns>
    public static int Run(string payloadPath)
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
                publicDesktop = new KnownFolderService().GetPublicDesktopPath();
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
            foreach (ElevationOperation operation in payload.Operations)
            {
                results.Add(ExecuteOperation(operation, publicDesktop));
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

    private static ElevationOperationResult ExecuteOperation(ElevationOperation operation, string publicDesktop)
    {
        if (!string.Equals(operation.Op, ElevationOperationKinds.MoveToLibrary, StringComparison.Ordinal))
        {
            // 7.5：未知 op 一律拒绝——新增取值必须走 ADR，否则子进程就成了任意操作执行器。
            AppLog.Warn(AppLogCategories.Shell, $"拒绝未知操作类型：{operation.Op}");
            return Failure(operation, $"不支持的操作类型：{operation.Op}");
        }

        if (!PublicDesktopPathGuard.TryValidate(operation.SourcePath, publicDesktop, out string normalized, out string? validationError))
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
}
