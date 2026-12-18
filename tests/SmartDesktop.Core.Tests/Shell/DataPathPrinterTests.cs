using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 数据路径打印（DESIGN.md 8.7：卸载界面提示数据位置 / 「同时删除数据目录」复选框）的测试。
/// </summary>
/// <remarks>
/// 只读本地状态指针，<strong>不读仓库、不改系统状态</strong>；自启快捷方式路径一律显式注入，
/// 不碰真实的「启动」文件夹。
/// </remarks>
public sealed class DataPathPrinterTests
{
    private const string StartupShortcut = @"X:\fake-startup\SmartDesktop.lnk";

    [Fact]
    public void 报告包含全部键()
    {
        var pointer = new LocalStateSnapshot
        {
            RootPath = @"X:\repo",
            OriginalDesktopPath = @"X:\original",
            SystemDefaultDesktopPath = @"X:\system-default"
        };

        string report = DataPathPrinter.BuildReport(
            pointer,
            @"X:\local\SmartDesktop\state.json",
            @"X:\local\SmartDesktop\logs",
            StartupShortcut);

        Assert.Contains("repositoryRoot=X:\\repo\r\n", report);
        Assert.Contains("localDataDirectory=X:\\local\\SmartDesktop\r\n", report);
        Assert.Contains("localStateFile=X:\\local\\SmartDesktop\\state.json\r\n", report);
        Assert.Contains("logDirectory=X:\\local\\SmartDesktop\\logs\r\n", report);
        Assert.Contains($"startupShortcut={StartupShortcut}\r\n", report);
        Assert.Contains("originalDesktopPath=X:\\original\r\n", report);
        Assert.Contains("systemDefaultDesktopPath=X:\\system-default\r\n", report);
    }

    [Fact]
    public void 空指针_仓库根与桌面路径输出空值()
    {
        string report = DataPathPrinter.BuildReport(
            new LocalStateSnapshot(),
            @"X:\local\SmartDesktop\state.json",
            @"X:\local\SmartDesktop\logs",
            StartupShortcut);

        // 仓库盘掉线 / 指针缺失时仍要能输出：键必须存在，值为空。
        Assert.Contains("repositoryRoot=\r\n", report);
        Assert.Contains("originalDesktopPath=\r\n", report);
        Assert.Contains("systemDefaultDesktopPath=\r\n", report);
    }

    [Fact]
    public void 带out_写入文件且内容与报告一致()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot { RootPath = temp.Combine("repo") });
        string outPath = temp.Combine("out", "paths.txt");

        int code = DataPathPrinter.Run(
            [DataPathPrinter.Switch, DataPathPrinter.OutOption, outPath],
            pointer,
            StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitSuccess, code);
        Assert.True(File.Exists(outPath));

        string content = File.ReadAllText(outPath);
        Assert.Contains($"repositoryRoot={temp.Combine("repo")}\r\n", content);
        Assert.Contains($"localStateFile={pointer.StateFilePath}\r\n", content);
        Assert.Contains($"startupShortcut={StartupShortcut}\r\n", content);
    }

    [Fact]
    public void 不带out_只写标准输出并成功()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot());

        int code = DataPathPrinter.Run([DataPathPrinter.Switch], pointer, StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitSuccess, code);
    }

    [Fact]
    public void 不含开关_非法调用()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot());

        int code = DataPathPrinter.Run(["--tray"], pointer, StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitInvalidInvocation, code);
    }

    [Fact]
    public void out为相对路径_拒绝()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot());

        int code = DataPathPrinter.Run(
            [DataPathPrinter.Switch, DataPathPrinter.OutOption, "paths.txt"],
            pointer,
            StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitInvalidInvocation, code);
        Assert.False(File.Exists("paths.txt"));
    }

    [Fact]
    public void out缺值_拒绝()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot());

        int code = DataPathPrinter.Run(
            [DataPathPrinter.Switch, DataPathPrinter.OutOption],
            pointer,
            StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitInvalidInvocation, code);
    }

    [Fact]
    public void out父路径是文件_返回写入失败()
    {
        using var temp = new TempDirectory();
        LocalStateStore pointer = CreatePointer(temp, new LocalStateSnapshot());

        // 父路径已存在为文件 → Directory.CreateDirectory 抛 IOException。
        string blocker = temp.WriteAllText("blocker", "x");
        string outPath = Path.Combine(blocker, "paths.txt");

        int code = DataPathPrinter.Run(
            [DataPathPrinter.Switch, DataPathPrinter.OutOption, outPath],
            pointer,
            StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitWriteFailed, code);
    }

    [Fact]
    public void 指针文件缺失_仍能输出()
    {
        using var temp = new TempDirectory();
        var pointer = new LocalStateStore(temp.Combine("missing-state.json"));
        string outPath = temp.Combine("paths.txt");

        int code = DataPathPrinter.Run(
            [DataPathPrinter.Switch, DataPathPrinter.OutOption, outPath],
            pointer,
            StartupShortcut);

        Assert.Equal(DataPathPrinter.ExitSuccess, code);
        Assert.Contains("repositoryRoot=\r\n", File.ReadAllText(outPath));
    }

    private static LocalStateStore CreatePointer(TempDirectory temp, LocalStateSnapshot snapshot)
    {
        var store = new LocalStateStore(temp.Combine("state.json"));
        store.Write(snapshot);
        return store;
    }
}
