using System.Globalization;
using System.Text;
using SmartDesktop.Core.Shell.Native;

namespace SmartDesktop.Core.Shell;

/// <summary>
/// Shell 层的文件日志（DESIGN.md 7.7）。
/// </summary>
/// <remarks>
/// <para>
/// 落点：<c>%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log</c>，只记路径与结果，
/// <strong>不记录用户文件内容</strong>（7.7）。
/// </para>
/// <para>
/// 7.7 规定"切换桌面路径这类系统级操作<strong>先写日志再执行</strong>"，因此破坏性操作
/// 必须先调用 <see cref="Intent"/> 落盘意图，再真正动系统状态，便于事后排查"改到一半"的现场。
/// </para>
/// <para>
/// 日志失败绝不阻断业务：写不进去时静默降级（开发期可在调试器输出里看到）。
/// </para>
/// <para>
/// 归属说明：8.3 的解决方案结构里有 <c>Core/Diagnostics</c>，但 9.1 的轨道表没有给任何轨道分配它。
/// B 轨只在<strong>自己的目录</strong>内提供这份最小实现，不擅自创建未认领目录；
/// 若后续有轨道统一产出 <c>Core/Diagnostics</c>，应由该轨道提供正式日志组件并替换本类（需 ADR）。
/// </para>
/// </remarks>
public static class ShellLog
{
    private static readonly object Sync = new();

    /// <summary>日志目录（<c>%LOCALAPPDATA%\SmartDesktop\logs</c>）。</summary>
    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ShellConstants.LogDirectoryName,
        "logs");

    /// <summary>写入一条"即将执行破坏性操作"的意图日志（7.7：先写日志再执行）。</summary>
    /// <param name="operation">操作名，如 <c>SetDesktopPath</c>。</param>
    /// <param name="detail">关键参数（只允许路径与标志，不含文件内容）。</param>
    public static void Intent(string operation, string detail) =>
        Write("INTENT", $"{operation} | {detail}");

    /// <summary>写入一般信息。</summary>
    /// <param name="message">消息。</param>
    public static void Info(string message) => Write("INFO", message);

    /// <summary>写入警告。</summary>
    /// <param name="message">消息。</param>
    public static void Warn(string message) => Write("WARN", message);

    /// <summary>写入错误。</summary>
    /// <param name="message">消息。</param>
    /// <param name="exception">可选的异常，仅记录类型与消息，不含堆栈中的用户数据。</param>
    public static void Error(string message, Exception? exception = null)
    {
        string detail = exception is null
            ? message
            : $"{message} | {exception.GetType().Name}: {exception.Message}";

        Write("ERROR", detail);
    }

    private static void Write(string level, string message)
    {
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{level}] [B/Shell] {message}\n");

        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(LogDirectory);
                string path = Path.Combine(
                    LogDirectory,
                    DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ShellConstants.LogFileExtension);

                File.AppendAllText(path, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
        catch (Exception ex)
        {
            // 日志不可用时不得影响主流程；仅在调试器里留痕。
            System.Diagnostics.Debug.WriteLine($"[ShellLog] 写入失败：{ex.GetType().Name} {ex.Message}");
        }
    }
}
