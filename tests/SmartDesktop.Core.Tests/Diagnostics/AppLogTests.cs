using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SmartDesktop.Core.Diagnostics;

namespace SmartDesktop.Core.Tests.Diagnostics;

/// <summary>
/// 统一日志入口 <see cref="AppLog"/> 的测试（DESIGN.md 7.7）。
/// </summary>
/// <remarks>
/// 每个用例都把日志目录重定向到自己的临时目录，<strong>不写真实的 <c>%LOCALAPPDATA%</c></strong>。
/// 由于 <see cref="AppLog"/> 是进程级静态入口、且 xUnit 会并行跑不同测试类，
/// 断言一律基于「本次写入的唯一标记」而不是文件总行数，避免被其他用例的日志干扰。
/// </remarks>
public sealed class AppLogTests : IDisposable
{
    private static readonly Regex LinePattern = new(
        @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z \[[A-Z]+\] \[[^\]]+\] ",
        RegexOptions.Compiled);

    private readonly TempDirectory _temp = new();
    private readonly string? _originalOverride;

    /// <summary>初始化：把日志目录重定向到临时目录。</summary>
    public AppLogTests()
    {
        _originalOverride = AppLog.LogDirectoryOverride;
        AppLog.LogDirectoryOverride = _temp.Combine("logs");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        AppLog.LogDirectoryOverride = _originalOverride;
        _temp.Dispose();
    }

    private string LogDirectory => _temp.Combine("logs");

    private string TodayFile => Path.Combine(
        LogDirectory,
        DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log");

    [Fact]
    public void 默认日志目录_落在LOCALAPPDATA下的SmartDesktop_logs()
    {
        string expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartDesktop",
            "logs");

        Assert.Equal(expected, AppLog.DefaultLogDirectory);
    }

    [Fact]
    public void 写入后_按本地日期分文件且内容含级别与类别()
    {
        string token = $"token-{Guid.NewGuid():N}";

        AppLog.Info(AppLogCategories.Shell, $"信息 {token}");

        Assert.True(File.Exists(TodayFile), $"应当写出 {TodayFile}。");

        string[] lines = File.ReadAllLines(TodayFile, Encoding.UTF8);
        string? hit = lines.FirstOrDefault(l => l.Contains(token, StringComparison.Ordinal));

        Assert.NotNull(hit);
        Assert.Matches(LinePattern, hit);
        Assert.Contains("[INFO]", hit, StringComparison.Ordinal);
        Assert.Contains("[B/Shell]", hit, StringComparison.Ordinal);
    }

    [Fact]
    public void 意图日志_格式为操作名加竖线加参数()
    {
        string token = $"token-{Guid.NewGuid():N}";

        AppLog.Intent(AppLogCategories.Shell, "SetDesktopPath", $"target={token}");

        string content = File.ReadAllText(TodayFile, Encoding.UTF8);

        Assert.Contains($"[INTENT] [B/Shell] SetDesktopPath | target={token}", content, StringComparison.Ordinal);
    }

    [Fact]
    public void 错误日志_记录异常类型消息与堆栈()
    {
        string token = $"token-{Guid.NewGuid():N}";
        Exception exception;
        try
        {
            throw new InvalidOperationException($"模拟失败 {token}");
        }
        catch (InvalidOperationException ex)
        {
            exception = ex;
        }

        AppLog.Error(AppLogCategories.Shell, $"操作失败 {token}", exception);

        string content = File.ReadAllText(TodayFile, Encoding.UTF8);

        Assert.Contains($"[ERROR] [B/Shell] 操作失败 {token}", content, StringComparison.Ordinal);
        Assert.Contains(nameof(InvalidOperationException), content, StringComparison.Ordinal);
        Assert.Contains($"模拟失败 {token}", content, StringComparison.Ordinal);

        // 7.7 要求记录失败堆栈：堆栈行以 "   at " 开头。
        Assert.Contains("   at ", content, StringComparison.Ordinal);
    }

    [Fact]
    public void 日志文件_为UTF8无BOM且使用LF换行()
    {
        string token = $"token-{Guid.NewGuid():N}";

        AppLog.Warn(AppLogCategories.Shell, $"警告 {token}");

        byte[] bytes = File.ReadAllBytes(TodayFile);
        bool hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;

        Assert.False(hasBom, "日志文件不得带 UTF-8 BOM。");
        Assert.DoesNotContain((byte)'\r', bytes);
    }

    [Fact]
    public void 并发写入_不丢行且每行完整()
    {
        const int Count = 200;
        string prefix = $"conc-{Guid.NewGuid():N}-";

        Parallel.For(0, Count, i => AppLog.Info(AppLogCategories.Shell, $"{prefix}{i}"));

        string[] lines = File.ReadAllLines(TodayFile, Encoding.UTF8);
        string[] mine = lines.Where(l => l.Contains(prefix, StringComparison.Ordinal)).ToArray();

        Assert.Equal(Count, mine.Length);
        Assert.All(mine, line => Assert.Matches(LinePattern, line));
    }

    [Fact]
    public void 日志写入失败_静默降级不抛异常()
    {
        // 用一个「父路径是文件」的目录制造必然失败的落盘路径。
        string blocker = _temp.WriteAllText("blocker", "x");
        AppLog.LogDirectoryOverride = Path.Combine(blocker, "logs");

        Exception? thrown = Record.Exception(() =>
        {
            AppLog.Info(AppLogCategories.Shell, "写不进去也不该抛");
            AppLog.Warn(AppLogCategories.Shell, "写不进去也不该抛");
            AppLog.Error(AppLogCategories.Shell, "写不进去也不该抛", new IOException("模拟"));
            AppLog.Intent(AppLogCategories.Shell, "SetDesktopPath", "写不进去也不该抛");
        });

        Assert.Null(thrown);
    }

    [Fact]
    public void 类别为空_回落为未归类而不是写出空方括号()
    {
        string token = $"token-{Guid.NewGuid():N}";

        AppLog.Info(string.Empty, $"空类别 {token}");

        string content = File.ReadAllText(TodayFile, Encoding.UTF8);

        Assert.Contains($"[{AppLogCategories.Unspecified}]", content, StringComparison.Ordinal);
        Assert.DoesNotContain("[] ", content, StringComparison.Ordinal);
    }
}
