using System.Globalization;
using System.Text;

namespace SmartDesktop.Core.Migration;

/// <summary>
/// D 轨（迁移归档）自带的最小日志入口（DESIGN.md 7.7）。
/// </summary>
/// <remarks>
/// <para>
/// 7.7 要求"破坏性操作先写日志再执行"，且日志只记路径与结果，<strong>不记录用户文件内容</strong>。
/// </para>
/// <para>
/// <strong>归属说明</strong>：7.7 的统一日志入口 <c>Core/Diagnostics/**</c> 由 B2 轨建立（9.1 归 B 轨）。
/// 在 B2 落地前，D 轨按任务书约定<strong>只在自己拥有的目录内</strong>提供这份最小实现，
/// 不擅自创建未认领的 <c>Core/Diagnostics/**</c>。B2 落地后应统一切换到正式日志组件，
/// 并在 DEVLOG 说明（切换属 D 轨自己的目录内改动，不越界）。
/// </para>
/// <para>
/// 落点与 B 轨 <c>ShellLog</c> 保持一致（<c>%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log</c>），
/// 标签用 <c>[D/Migration]</c> 区分来源。日志失败绝不阻断业务。
/// </para>
/// </remarks>
internal static class MigrationLog
{
    private static readonly object Sync = new();

    /// <summary>日志目录（<c>%LOCALAPPDATA%\SmartDesktop\logs</c>）。</summary>
    internal static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmartDesktop",
        "logs");

    /// <summary>写入一条"即将执行破坏性操作"的意图日志（7.7：先写日志再执行）。</summary>
    /// <param name="operation">操作名，如 <c>MigrateFile</c>。</param>
    /// <param name="detail">关键参数（只允许路径与标志，不含文件内容）。</param>
    internal static void Intent(string operation, string detail) =>
        Write("INTENT", $"{operation} | {detail}");

    /// <summary>写入一般信息。</summary>
    /// <param name="message">消息。</param>
    internal static void Info(string message) => Write("INFO", message);

    /// <summary>写入警告。</summary>
    /// <param name="message">消息。</param>
    internal static void Warn(string message) => Write("WARN", message);

    /// <summary>写入错误。</summary>
    /// <param name="message">消息。</param>
    /// <param name="exception">可选异常，仅记录类型与消息。</param>
    internal static void Error(string message, Exception? exception = null)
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
            $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{level}] [D/Migration] {message}\n");

        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(LogDirectory);
                string path = Path.Combine(
                    LogDirectory,
                    DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log");

                File.AppendAllText(path, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
        catch (Exception ex)
        {
            // 日志不可用时不得影响主流程；仅在调试器里留痕。
            System.Diagnostics.Debug.WriteLine($"[MigrationLog] 写入失败：{ex.GetType().Name} {ex.Message}");
        }
    }
}
