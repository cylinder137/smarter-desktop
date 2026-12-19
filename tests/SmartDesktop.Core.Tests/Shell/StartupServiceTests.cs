using SmartDesktop.Core.Native;
using SmartDesktop.Core.Shell;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// <c>StartupService</c>（DESIGN.md 5.1 开机自启）的行为测试。
/// </summary>
/// <remarks>
/// <para>
/// 全部用例通过内部构造注入**临时目录**作为「启动」文件夹，**不触碰真实启动文件夹**；
/// 但 <c>IShellLinkW</c> / <c>IPersistFile</c> 是真实 COM 调用，因此这些用例同时也是
/// 目标位置各种状态下的真机行为回归。
/// </para>
/// <para>
/// 覆盖重点是 2026-12-19 修复的缺陷：<c>IPersistFile.Save</c> 返回
/// <c>E_ACCESSDENIED</c>(0x80070005) 的**真实成因是目标位置不可写**
/// （已存在且只读 / 路径被目录占用），与「目标 exe 是否正在运行」无关。
/// </para>
/// </remarks>
public sealed class StartupServiceTests
{
    private static string SampleExecutable => Path.Combine(Environment.SystemDirectory, "notepad.exe");

    private static string OtherExecutable => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    private static StartupService CreateService(TempDirectory temp, string? executable = null) =>
        new(executable ?? SampleExecutable, temp.Combine("startup"));

    private static void WriteShortcut(string lnkPath, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(lnkPath)!);

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            int hr = link.SetPath(target);
            Assert.False(ShellHResult.Failed(hr), ShellHResult.Describe(hr));
            hr = ((ShellLinkInterop.IPersistFile)link).Save(lnkPath, true);
            Assert.False(ShellHResult.Failed(hr), ShellHResult.Describe(hr));
        }
    }

    [Fact]
    public void 启用后快捷方式存在且_IsEnabled为真()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        service.Enable();

        Assert.True(File.Exists(service.ShortcutPath));
        Assert.True(service.IsEnabled());
    }

    [Fact]
    public void 目标位置已存在且只读时_清除只读属性后保存成功()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        // 先放一个指向别处的只读 .lnk，模拟 E 轨现场遇到的 E_ACCESSDENIED 成因之一。
        WriteShortcut(service.ShortcutPath, OtherExecutable);
        File.SetAttributes(service.ShortcutPath, FileAttributes.ReadOnly);

        service.Enable();

        FileAttributes attributes = File.GetAttributes(service.ShortcutPath);
        Assert.False(attributes.HasFlag(FileAttributes.ReadOnly), "保存成功后不应仍带只读属性。");
        Assert.True(service.IsEnabled(), "覆盖后目标应指向当前可执行文件。");
    }

    [Fact]
    public void 目标位置被目录占用时_抛出可诊断异常且不改动该目录()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        Directory.CreateDirectory(service.ShortcutPath);
        string marker = Path.Combine(service.ShortcutPath, "marker.txt");
        File.WriteAllText(marker, "keep");

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(service.Enable);

        Assert.Contains(service.ShortcutPath, ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("目录", ex.Message, StringComparison.Ordinal);
        Assert.True(Directory.Exists(service.ShortcutPath));
        Assert.True(File.Exists(marker), "被占用的目录内容不应被改动。");
    }

    [Fact]
    public void 覆盖指向别处的已有快捷方式后_IsEnabled为真()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        WriteShortcut(service.ShortcutPath, OtherExecutable);
        Assert.False(service.IsEnabled(), "目标指向别处时应视为未启用。");

        service.Enable();

        Assert.True(service.IsEnabled());
    }

    [Fact]
    public void 可执行文件不存在时_抛异常且不创建快捷方式()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp, temp.Combine("missing.exe"));

        Assert.Throws<InvalidOperationException>(service.Enable);
        Assert.False(File.Exists(service.ShortcutPath));
    }

    [Fact]
    public void 关闭后快捷方式被删除_重复关闭不抛异常()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        service.Enable();
        Assert.True(File.Exists(service.ShortcutPath));

        service.Disable();
        Assert.False(File.Exists(service.ShortcutPath));

        service.Disable();
        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void 快捷方式目标指向别处时_IsEnabled为假()
    {
        using var temp = new TempDirectory();
        StartupService service = CreateService(temp);

        WriteShortcut(service.ShortcutPath, OtherExecutable);

        Assert.False(service.IsEnabled());
    }
}
