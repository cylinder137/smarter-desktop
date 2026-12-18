using System.IO;
using SmartDesktop.App.Composition;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 进程入口接线（App → 组合根反射）的测试。
/// </summary>
/// <remarks>
/// <para>
/// 覆盖三个入口：<c>--elevated-apply</c>（B 轨）、<c>--uninstall-restore</c> 与 <c>--print-data-paths</c>（F 轨）。
/// App 不得引用 Core 实现类（8.4），因此这三个入口都靠<strong>方法名反射</strong>调用组合根 ——
/// 组合根改了方法名或签名，这里会立刻失败。
/// </para>
/// <para>
/// <strong>安全性</strong>：本文件只传<strong>不含开关</strong>的参数给还原 / 提权入口，
/// Core 侧会在参数校验阶段直接返回，<strong>不会触碰真实桌面、公共桌面或任何用户文件</strong>。
/// 唯一真正执行的入口是 <c>--print-data-paths</c>，它只读本地状态指针并写临时文件。
/// </para>
/// </remarks>
public sealed class CoreEntryPointTests
{
    [Fact]
    public void 打印数据路径_能反射调到组合根并写出文件()
    {
        string directory = Path.Combine(Path.GetTempPath(), "smartdesktop-app-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string outPath = Path.Combine(directory, "paths.txt");

        try
        {
            bool entered = AppServicesLoader.TryPrintDataPaths(
                [AppServicesLoader.PrintDataPathsSwitch, "--out", outPath],
                out int exitCode);

            Assert.True(entered, "组合根上应存在 PrintDataPaths(string[]) 且返回 int。");
            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(outPath));

            string content = File.ReadAllText(outPath);
            Assert.Contains("repositoryRoot=", content);
            Assert.Contains("localStateFile=", content);
            Assert.Contains("logDirectory=", content);
            Assert.Contains("startupShortcut=", content);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
                // 断言已完成，清理失败不影响结论。
            }
        }
    }

    [Fact]
    public void 卸载还原_参数不含开关时零副作用并返回非法调用码()
    {
        bool entered = AppServicesLoader.TryRunUninstallRestore(["--tray"], out int exitCode);

        Assert.True(entered, "组合根上应存在 RunUninstallRestore(string[]) 且返回 int。");

        // UninstallRestoreRunner.ExitInvalidInvocation：参数校验阶段就返回，不动桌面、不删自启。
        Assert.Equal(4, exitCode);
    }

    [Fact]
    public void 提权入口_参数不含开关时零副作用并返回非法payload码()
    {
        bool entered = AppServicesLoader.TryRunElevatedApply(["--tray"], out int exitCode);

        Assert.True(entered, "组合根上应存在 RunElevatedApply(string[]) 且返回 int。");

        // ElevatedApplyRunner.ExitInvalidPayload：不会读取任何 payload，也不会执行任何操作。
        Assert.Equal(2, exitCode);
    }

    [Fact]
    public void 三个入口开关常量互不相同()
    {
        string[] switches =
        [
            AppServicesLoader.ElevatedApplySwitch,
            AppServicesLoader.UninstallRestoreSwitch,
            AppServicesLoader.PrintDataPathsSwitch,
            AppServicesLoader.ExitSwitch
        ];

        Assert.Equal(switches.Length, switches.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(switches, s => Assert.StartsWith("--", s, StringComparison.Ordinal));
    }
}
