using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Native;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// <see cref="IElevationService"/> 的实现（父进程侧）：以 <c>runas</c> 动词重新启动同一 exe，
/// 执行 <c>--elevated-apply &lt;payload.json&gt;</c>，再轮询读取 result 文件。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 2.2 / 7.5 / 7.7：
/// </para>
/// <list type="bullet">
/// <item><description>父子进程只通过 payload / result 文件通信，不做共享内存。</description></item>
/// <item><description>用户拒绝 UAC 时返回 <see cref="ElevationResult.IsCancelled"/>，调用方降级为"该项留在公共桌面"（R-03）。</description></item>
/// <item><description>某项失败不阻断其余项，逐项结果由 result 文件带回。</description></item>
/// </list>
/// <para>
/// MSDN：https://learn.microsoft.com/dotnet/api/system.diagnostics.processstartinfo.verb
/// </para>
/// </remarks>
public sealed class ElevationService : IElevationService
{
    private static readonly TimeSpan ResultPollInterval = TimeSpan.FromMilliseconds(200);
    private const int ResultPollAttempts = 10;

    /// <inheritdoc/>
    public async Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct)
    {
        DateTime startedAt = DateTime.UtcNow;

        if (string.IsNullOrWhiteSpace(payloadPath))
        {
            return Failure(payloadPath, startedAt, "payload 路径为空，未发起提权。");
        }

        if (!Path.IsPathFullyQualified(payloadPath))
        {
            return Failure(payloadPath, startedAt, "payload 路径必须是绝对路径，未发起提权。");
        }

        if (!File.Exists(payloadPath))
        {
            return Failure(payloadPath, startedAt, "payload 文件不存在，未发起提权。");
        }

        if (ElevatedApplyRunner.IsInsideRepositoryDataDirectory(payloadPath))
        {
            return Failure(payloadPath, startedAt, "payload 不允许放在仓库 .smartsd 数据目录内，未发起提权。");
        }

        string? executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            return Failure(payloadPath, startedAt, "无法确定当前可执行文件路径，未发起提权。");
        }

        string resultPath = ElevatedApplyRunner.GetResultPath(payloadPath);

        // 7.7：删除上一次遗留的 result 属于破坏性操作，先写日志再执行。
        AppLog.Intent(AppLogCategories.Shell, "RunElevated", $"exe={executable} payload={payloadPath} result={resultPath}");

        try
        {
            if (File.Exists(resultPath))
            {
                File.Delete(resultPath);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "清理旧 result 文件失败", ex);
            return Failure(payloadPath, startedAt, "无法清理上一次的提权结果文件，未发起提权。");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = $"{ElevatedApplyRunner.Switch} \"{payloadPath}\"",
            UseShellExecute = true, // runas 动词必须走 ShellExecute
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process process;
        try
        {
            process = Process.Start(startInfo) ?? throw new InvalidOperationException("进程启动返回 null。");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ShellConstants.ErrorCancelled)
        {
            // R-03：用户在 UAC 提示上点了"否"。
            AppLog.Warn(AppLogCategories.Shell, "用户拒绝了 UAC 提权。");
            return new ElevationResult
            {
                PayloadPath = payloadPath,
                IsCancelled = true,
                IsSuccess = false,
                ExitCode = ShellConstants.ErrorCancelled,
                ErrorMessage = "已取消提权，相关项将保留在公共桌面。",
                StartedAt = startedAt,
                CompletedAt = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "启动提权子进程失败", ex);
            return Failure(payloadPath, startedAt, "无法启动提权子进程。");
        }

        int exitCode;
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            exitCode = process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            AppLog.Warn(AppLogCategories.Shell, "等待提权子进程被取消；子进程可能仍在后台执行。");
            return new ElevationResult
            {
                PayloadPath = payloadPath,
                IsSuccess = false,
                ErrorMessage = "等待提权子进程被取消，子进程可能仍在执行。",
                StartedAt = startedAt,
                CompletedAt = DateTime.UtcNow
            };
        }
        finally
        {
            process.Dispose();
        }

        ElevationResultDocument? document = await TryReadResultAsync(resultPath, ct).ConfigureAwait(false);

        if (document is null)
        {
            AppLog.Error(AppLogCategories.Shell, $"提权子进程未写出可解析的 result 文件（退出码 {exitCode}）：{resultPath}");
            return new ElevationResult
            {
                PayloadPath = payloadPath,
                IsSuccess = false,
                ExitCode = exitCode,
                ErrorMessage = "提权子进程没有返回结果文件。",
                StartedAt = startedAt,
                CompletedAt = DateTime.UtcNow
            };
        }

        bool allSucceeded = document.Operations.Count > 0
            && document.Operations.All(o => o.IsSuccess)
            && document.ErrorMessage is null;

        return new ElevationResult
        {
            PayloadPath = payloadPath,
            ResultFilePath = resultPath,
            IsSuccess = exitCode == ElevatedApplyRunner.ExitSuccess && allSucceeded,
            IsCancelled = false,
            ExitCode = exitCode,
            ErrorMessage = document.ErrorMessage,
            StartedAt = document.StartedAt,
            CompletedAt = document.CompletedAt,
            Operations = document.Operations
        };
    }

    private static ElevationResult Failure(string? payloadPath, DateTime startedAt, string message) =>
        new()
        {
            PayloadPath = payloadPath ?? string.Empty,
            IsSuccess = false,
            ErrorMessage = message,
            StartedAt = startedAt,
            CompletedAt = DateTime.UtcNow
        };

    private static async Task<ElevationResultDocument?> TryReadResultAsync(string resultPath, CancellationToken ct)
    {
        for (int attempt = 0; attempt < ResultPollAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            if (File.Exists(resultPath))
            {
                try
                {
                    string json = await File.ReadAllTextAsync(resultPath, Encoding.UTF8, ct).ConfigureAwait(false);
                    ElevationResultDocument? document =
                        JsonSerializer.Deserialize<ElevationResultDocument>(json, JsonSerialization.ReadOptions);

                    if (document is not null)
                    {
                        return document;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
                {
                    // 文件可能仍被占用或尚未写完，下一轮重试。
                    AppLog.Warn(AppLogCategories.Shell, $"读取 result 文件失败（第 {attempt + 1} 次）：{ex.GetType().Name}");
                }
            }

            await Task.Delay(ResultPollInterval, ct).ConfigureAwait(false);
        }

        return null;
    }
}
