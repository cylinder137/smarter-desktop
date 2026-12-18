using System.Text;
using SmartDesktop.Core.Native;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// <c>Core/Native</c> 唯一 COM 声明（ADR-16）的往返测试。
/// </summary>
/// <remarks>
/// <para>
/// 这些用例确实会创建 <c>ShellLink</c> COM 对象，但**只读写临时目录里的 .lnk**，
/// 不触碰真实桌面、启动文件夹或注册表，因此可以在 CI 上稳定运行。
/// </para>
/// <para>
/// 覆盖重点是 ADR-16 收敛时改动过的三处签名：
/// <c>IShellLinkW.GetPath</c> 的 <c>pfd</c> 由 <c>out WIN32_FIND_DATAW</c> 改为
/// <c>nint</c>（调用方传 <c>0</c>）、<c>IPersistFile.GetClassID</c> 改为
/// <c>[PreserveSig] int</c>、以及 <c>Load</c> 失败时必须以 HRESULT 判负而不是抛异常。
/// </para>
/// </remarks>
public sealed class ShellLinkInteropTests
{
    private static string SampleTarget => Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Fact]
    public void 写入后再读回_目标参数与描述保持一致()
    {
        using var temp = new TempDirectory();
        string lnk = temp.Combine("roundtrip.lnk");
        string target = SampleTarget;

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();

            Assert.False(ShellHResult.Failed(link.SetPath(target)));
            Assert.False(ShellHResult.Failed(link.SetArguments("--tray")));
            Assert.False(ShellHResult.Failed(link.SetDescription("B2 往返测试")));

            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Save(lnk, true)));
        }

        Assert.True(File.Exists(lnk), "Save 返回成功后 .lnk 应当落盘。");

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Load(lnk, ShellConstants.StgmRead)));

            // pfd 传 0：验证 nint 签名下封送仍然正确（结构体版签名无法传 NULL）。
            var path = new StringBuilder(ShellConstants.PathBufferLength);
            Assert.False(ShellHResult.Failed(link.GetPath(path, path.Capacity, 0, ShellConstants.SlgpRawPath)));
            Assert.Equal(target, path.ToString(), StringComparer.OrdinalIgnoreCase);

            var arguments = new StringBuilder(ShellConstants.PathBufferLength);
            Assert.False(ShellHResult.Failed(link.GetArguments(arguments, arguments.Capacity)));
            Assert.Equal("--tray", arguments.ToString());

            var description = new StringBuilder(ShellConstants.PathBufferLength);
            Assert.False(ShellHResult.Failed(link.GetDescription(description, description.Capacity)));
            Assert.Equal("B2 往返测试", description.ToString());
        }
    }

    [Fact]
    public void GetPath_传空pfd与SLGP_DEFAULT_返回可解析的绝对路径()
    {
        using var temp = new TempDirectory();
        string lnk = temp.Combine("default-flags.lnk");
        string target = SampleTarget;

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            Assert.False(ShellHResult.Failed(link.SetPath(target)));

            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Save(lnk, true)));
        }

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Load(lnk, ShellConstants.StgmRead)));

            var path = new StringBuilder(ShellConstants.PathBufferLength);
            Assert.False(ShellHResult.Failed(link.GetPath(path, path.Capacity, 0, ShellConstants.SlgpDefault)));

            string value = path.ToString();
            Assert.True(Path.IsPathFullyQualified(value), $"SLGP_DEFAULT 应当返回绝对路径，实际为「{value}」。");
            Assert.Equal("notepad.exe", Path.GetFileName(value), StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Load_不存在的文件_返回失败HRESULT而不是抛异常()
    {
        using var temp = new TempDirectory();
        string missing = temp.Combine("missing.lnk");

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            var persist = (ShellLinkInterop.IPersistFile)link;

            int hr = persist.Load(missing, ShellConstants.StgmRead);

            Assert.True(ShellHResult.Failed(hr), $"加载不存在的 .lnk 应当返回失败 HRESULT，实际为 0x{hr:X8}。");
            Assert.False(string.IsNullOrWhiteSpace(ShellHResult.Describe(hr)));
        }
    }

    [Fact]
    public void GetClassID_返回HRESULT且类ID为CLSID_ShellLink()
    {
        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            var persist = (ShellLinkInterop.IPersistFile)link;

            // ADR-16：IPersist::GetClassID 一律返回 int HRESULT，由调用方显式判负。
            int hr = persist.GetClassID(out Guid classId);

            Assert.False(ShellHResult.Failed(hr), $"GetClassID 失败：{ShellHResult.Describe(hr)}");
            Assert.Equal(ShellConstants.ClsidShellLink, classId);
        }
    }

    [Fact]
    public void 热键读写_使用WORD语义不溢出()
    {
        using var temp = new TempDirectory();
        string lnk = temp.Combine("hotkey.lnk");

        // 0xFFFF 作为 WORD 是合法取值；若声明误用 short 会被当成 -1。
        const ushort Hotkey = 0xFFFF;

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            Assert.False(ShellHResult.Failed(link.SetPath(SampleTarget)));
            Assert.False(ShellHResult.Failed(link.SetHotkey(Hotkey)));

            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Save(lnk, true)));
        }

        using (new ShellLinkInterop.ComApartment())
        {
            ShellLinkInterop.IShellLinkW link = ShellLinkInterop.CreateShellLink();
            var persist = (ShellLinkInterop.IPersistFile)link;
            Assert.False(ShellHResult.Failed(persist.Load(lnk, ShellConstants.StgmRead)));

            Assert.False(ShellHResult.Failed(link.GetHotkey(out ushort hotkey)));
            Assert.Equal(Hotkey, hotkey);
        }
    }
}
