using System.Globalization;
using System.Text;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Diagnostics;

/// <summary>
/// 日志类别常量：每条日志都要能一眼看出是哪个轨道的哪一层写的（DESIGN.md 7.7）。
/// </summary>
/// <remarks>
/// 类别直接写进日志行的第二个方括号，形如 <c>[B/Shell]</c>。新增类别时按「轨道/模块」命名，
/// 不要新增不带轨道前缀的类别，否则事后排查无法定位责任模块。
/// </remarks>
public static class AppLogCategories
{
    /// <summary>A 轨存储层（JSON 原子读写、Schema 迁移）。</summary>
    public const string Storage = "A/Storage";

    /// <summary>B 轨 Shell 互操作层（KnownFolder、刷新、自启、提权、健康检查）。</summary>
    public const string Shell = "B/Shell";

    /// <summary>C 轨快捷方式解析。</summary>
    public const string Shortcuts = "C/Shortcuts";

    /// <summary>C 轨扫描同步。</summary>
    public const string Sync = "C/Sync";

    /// <summary>D 轨文件迁移与归档。</summary>
    public const string Migration = "D/Migration";

    /// <summary>D 轨桌面定义与切换。</summary>
    public const string Desktops = "D/Desktops";

    /// <summary>未归类（仅用于过渡期，正式代码应显式指定类别）。</summary>
    public const string Unspecified = "Core/Unspecified";
}

/// <summary>
/// 全程序集唯一的文件日志入口（DESIGN.md 7.7 / 8.3 <c>Core/Diagnostics</c>，9.1 归 B 轨维护）。
/// </summary>
/// <remarks>
/// <para>
/// 落点：<c>%LOCALAPPDATA%\SmartDesktop\logs\yyyy-MM-dd.log</c>，按本地日期分文件、UTF-8 无 BOM、
/// LF 换行、只追加。内容<strong>只记路径与结果，不记录用户文件内容</strong>（7.7）。
/// </para>
/// <para>
/// 7.7 规定「切换桌面路径这类系统级操作<strong>先写日志再执行</strong>」，因此破坏性操作
/// 必须先调用 <see cref="Intent(string, string, string)"/> 落盘意图，再真正动系统状态，
/// 便于事后排查「改到一半」的现场。
/// </para>
/// <para>
/// 日志失败绝不阻断业务：写不进去时静默降级（仅在调试器输出里留痕）。
/// </para>
/// <para>
/// 本类取代原先位于 <c>Core/Shell/ShellLog.cs</c> 的 Shell 专用日志：日志是跨轨公共能力，
/// C / D 轨记录迁移与同步结果时也走这里，不再各自造轮子。
/// </para>
/// </remarks>
public static class AppLog
{
    private static readonly object Sync = new();

    private static string? _directoryOverride;

    /// <summary>
    /// 默认日志目录（<c>%LOCALAPPDATA%\SmartDesktop\logs</c>）。
    /// </summary>
    /// <remarks>在系统盘上，与仓库盘解耦：仓库盘掉线时日志仍可写（ADR-14 的同源考虑）。</remarks>
    public static string DefaultLogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ShellConstants.LogDirectoryName,
        "logs");

    /// <summary>当前生效的日志目录。</summary>
    public static string LogDirectory => _directoryOverride ?? DefaultLogDirectory;

    /// <summary>
    /// 日志目录覆盖（仅供测试把日志写进临时目录，避免污染真实 <c>%LOCALAPPDATA%</c>）。
    /// </summary>
    internal static string? LogDirectoryOverride
    {
        get => _directoryOverride;
        set => _directoryOverride = value;
    }

    /// <summary>写入一条「即将执行破坏性操作」的意图日志（7.7：先写日志再执行）。</summary>
    /// <param name="category">日志类别，取 <see cref="AppLogCategories"/> 中的常量。</param>
    /// <param name="operation">操作名，如 <c>SetDesktopPath</c>。</param>
    /// <param name="detail">关键参数（只允许路径与标志，不含文件内容）。</param>
    public static void Intent(string category, string operation, string detail) =>
        Write(category, "INTENT", $"{operation} | {detail}");

    /// <summary>写入一般信息。</summary>
    /// <param name="category">日志类别。</param>
    /// <param name="message">消息。</param>
    public static void Info(string category, string message) => Write(category, "INFO", message);

    /// <summary>写入警告。</summary>
    /// <param name="category">日志类别。</param>
    /// <param name="message">消息。</param>
    public static void Warn(string category, string message) => Write(category, "WARN", message);

    /// <summary>写入错误，含异常类型、消息与堆栈（7.7 要求记录失败堆栈）。</summary>
    /// <param name="category">日志类别。</param>
    /// <param name="message">面向用户的中文说明。</param>
    /// <param name="exception">可选异常；记录 <see cref="Exception.ToString"/>（含堆栈），堆栈中的路径属允许内容。</param>
    public static void Error(string category, string message, Exception? exception = null)
    {
        string detail = exception is null ? message : $"{message} | {exception}";
        Write(category, "ERROR", detail);
    }

    private static void Write(string category, string level, string message)
    {
        // 类别与级别只允许出现在方括号里，避免日志内容被伪造出「假级别」。
        string safeCategory = string.IsNullOrWhiteSpace(category) ? AppLogCategories.Unspecified : category;
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} [{level}] [{safeCategory}] {message}\n");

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
            System.Diagnostics.Debug.WriteLine($"[AppLog] 写入失败：{ex.GetType().Name} {ex.Message}");
        }
    }
}
