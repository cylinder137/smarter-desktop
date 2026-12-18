using System.Text;
using SmartDesktop.Core.Diagnostics;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// 数据路径打印入口：同一 exe 以 <c>--print-data-paths [--out &lt;文件&gt;]</c> 启动后由本类接管
/// （F 轨卸载流程需要，DESIGN.md 8.7）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>为什么需要它。</strong>8.7 要求卸载界面「明确提示数据位置」并提供「同时删除数据目录」复选框，
/// 但仓库根目录只记录在 <c>%LOCALAPPDATA%\SmartDesktop\state.json</c> 里 —— 安装器是静态脚本，
/// 拿不到这个路径，只能问程序本身。
/// </para>
/// <para>
/// <strong>不依赖仓库根目录</strong>：只读本地状态指针（ADR-14）。仓库盘掉线、仓库目录已被删除时照常可输出
/// （<c>repositoryRoot</c> 为空串），因此卸载场景下始终可用。
/// </para>
/// <para>
/// <strong>输出格式</strong>：每行 <c>key=value</c>，CRLF 换行，UTF-8 带 BOM（便于 Inno Setup 的
/// <c>LoadStringFromFile</c> 读取）。同时写标准输出 —— 父进程重定向了 stdout 时可直接捕获。
/// </para>
/// <para>
/// 入口接线：本类位于 Core 实现层，App 不得直接引用（8.4），由组合根暴露
/// <c>CoreServiceProvider.PrintDataPaths(string[])</c> 供进程入口反射调用。
/// </para>
/// </remarks>
public static class DataPathPrinter
{
    /// <summary>数据路径打印命令行开关。</summary>
    public const string Switch = "--print-data-paths";

    /// <summary>可选的输出文件选项（后跟一个绝对路径）。</summary>
    public const string OutOption = "--out";

    /// <summary>退出码：已输出。</summary>
    public const int ExitSuccess = 0;

    /// <summary>退出码：命令行不含本开关，或 <c>--out</c> 缺值 / 不是绝对路径，未输出。</summary>
    public const int ExitInvalidInvocation = 2;

    /// <summary>退出码：写入 <c>--out</c> 指定的文件失败。</summary>
    public const int ExitWriteFailed = 3;

    /// <summary>判断当前命令行是否为数据路径打印调用。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <returns>含 <see cref="Switch"/> 时返回 <see langword="true"/>。</returns>
    public static bool IsPrintDataPathsInvocation(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        foreach (string arg in args)
        {
            if (string.Equals(arg, Switch, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>执行数据路径打印。</summary>
    /// <param name="args">进程启动参数。</param>
    /// <param name="localState">本地状态指针（ADR-14），仓库根目录的唯一来源。</param>
    /// <param name="startupShortcutPath">
    /// 自启快捷方式路径；为 <see langword="null"/> 时取 <see cref="StartupService.ShortcutPath"/>。
    /// 显式传入便于测试注入，避免依赖真实「启动」文件夹。
    /// </param>
    /// <returns>进程退出码。</returns>
    public static int Run(string[] args, LocalStateStore localState, string? startupShortcutPath = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(localState);

        if (!IsPrintDataPathsInvocation(args))
        {
            AppLog.Error(AppLogCategories.Shell, $"数据路径打印参数非法：{string.Join(' ', args)}");
            return ExitInvalidInvocation;
        }

        string? outPath = ReadOptionValue(args, OutOption);
        bool hasOutOption = HasFlag(args, OutOption);

        if (hasOutOption && (string.IsNullOrWhiteSpace(outPath) || !Path.IsPathFullyQualified(outPath)))
        {
            // 相对路径会落到安装器的当前工作目录这类不可控位置，一律拒绝（与提权 payload 同一原则）。
            AppLog.Error(AppLogCategories.Shell, $"--out 必须是绝对路径，拒绝执行：{outPath ?? "(缺值)"}");
            return ExitInvalidInvocation;
        }

        LocalStateSnapshot pointer = ReadPointer(localState);

        string report = BuildReport(
            pointer,
            localState.StateFilePath,
            AppLog.LogDirectory,
            startupShortcutPath ?? new StartupService().ShortcutPath);

        TryWriteToConsole(report);

        if (outPath is null)
        {
            return ExitSuccess;
        }

        try
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outPath, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            AppLog.Info(AppLogCategories.Shell, $"数据路径已写入：{outPath}");
            return ExitSuccess;
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, $"数据路径写入失败：{outPath}", ex);
            return ExitWriteFailed;
        }
    }

    /// <summary>生成 <c>key=value</c> 报告文本（纯函数，便于测试）。</summary>
    /// <param name="pointer">本地状态指针内容。</param>
    /// <param name="stateFilePath">指针文件绝对路径。</param>
    /// <param name="logDirectory">日志目录绝对路径。</param>
    /// <param name="startupShortcutPath">自启快捷方式绝对路径。</param>
    /// <returns>报告文本，CRLF 换行，末行带换行。</returns>
    public static string BuildReport(
        LocalStateSnapshot pointer,
        string stateFilePath,
        string logDirectory,
        string startupShortcutPath)
    {
        ArgumentNullException.ThrowIfNull(pointer);

        string localDataDirectory = Path.GetDirectoryName(Path.GetFullPath(stateFilePath)) ?? string.Empty;

        var builder = new StringBuilder();
        Append(builder, "repositoryRoot", pointer.RootPath);
        Append(builder, "localDataDirectory", localDataDirectory);
        Append(builder, "localStateFile", stateFilePath);
        Append(builder, "logDirectory", logDirectory);
        Append(builder, "startupShortcut", startupShortcutPath);
        Append(builder, "originalDesktopPath", pointer.OriginalDesktopPath);
        Append(builder, "systemDefaultDesktopPath", pointer.SystemDefaultDesktopPath);

        return builder.ToString();
    }

    private static void Append(StringBuilder builder, string key, string? value)
    {
        // 值里出现换行会破坏"每行一个 key=value"的约定；路径正常不会有，这里只做防御。
        string sanitized = (value ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty);
        builder.Append(key).Append('=').Append(sanitized).Append("\r\n");
    }

    private static LocalStateSnapshot ReadPointer(LocalStateStore localState)
    {
        try
        {
            return localState.Read();
        }
        catch (Exception ex)
        {
            AppLog.Error(AppLogCategories.Shell, "读取本地状态指针失败，按空指针输出", ex);
            return new LocalStateSnapshot();
        }
    }

    private static void TryWriteToConsole(string report)
    {
        try
        {
            Console.Out.Write(report);
            Console.Out.Flush();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or UnauthorizedAccessException)
        {
            // WPF 进程没有控制台时写标准输出会失败：不是错误，--out 才是安装器依赖的通道。
            AppLog.Info(AppLogCategories.Shell, $"写标准输出失败（忽略）：{ex.GetType().Name}");
        }
    }

    private static bool HasFlag(string[] args, string flag)
    {
        foreach (string arg in args)
        {
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string? ReadOptionValue(string[] args, string option)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
