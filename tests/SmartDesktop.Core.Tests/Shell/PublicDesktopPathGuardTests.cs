using SmartDesktop.Core.Shell;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 提权子进程路径白名单（DESIGN.md 7.5）的边界测试。
/// </summary>
/// <remarks>
/// <see cref="PublicDesktopPathGuard.TryValidate"/> 接受"公共桌面根目录"作为参数，
/// 因此这里用临时目录冒充公共桌面，不需要碰真实的 <c>C:\Users\Public\Desktop</c>。
/// </remarks>
public sealed class PublicDesktopPathGuardTests
{
    [Fact]
    public void 公共桌面内的文件_校验通过()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "chrome.lnk");
        File.WriteAllText(file, "x");

        bool ok = PublicDesktopPathGuard.TryValidate(file, root, out string normalized, out string? error);

        Assert.True(ok, error);
        Assert.Equal(file, normalized);
        Assert.Null(error);
    }

    [Fact]
    public void 公共桌面目录本身_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        bool ok = PublicDesktopPathGuard.TryValidate(root, root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("不允许操作公共桌面目录本身", error);
    }

    [Fact]
    public void 公共桌面外的路径_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        string outside = temp.WriteAllText("outside.txt", "x");

        bool ok = PublicDesktopPathGuard.TryValidate(outside, root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("不在公共桌面目录内", error);
    }

    [Fact]
    public void 相对路径穿越出公共桌面_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);
        string outside = temp.WriteAllText("outside.txt", "x");

        string traversal = Path.Combine(root, "..", "outside.txt");

        bool ok = PublicDesktopPathGuard.TryValidate(traversal, root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("不在公共桌面目录内", error);
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void 相对路径_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        bool ok = PublicDesktopPathGuard.TryValidate("chrome.lnk", root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("必须是绝对路径", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void 空路径_拒绝(string? candidate)
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        bool ok = PublicDesktopPathGuard.TryValidate(candidate, root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("路径为空", error);
    }

    [Fact]
    public void 通配符_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        bool ok = PublicDesktopPathGuard.TryValidate(Path.Combine(root, "*.lnk"), root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("通配符", error);
    }

    [Fact]
    public void 备用数据流_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, "chrome.lnk");
        File.WriteAllText(file, "x");

        bool ok = PublicDesktopPathGuard.TryValidate(file + ":stream", root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("备用数据流", error);
    }

    [Fact]
    public void 不存在的文件_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        bool ok = PublicDesktopPathGuard.TryValidate(Path.Combine(root, "missing.lnk"), root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("文件不存在", error);
    }

    [Fact]
    public void 公共桌面内的文件夹_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        string sub = Path.Combine(root, "folder");
        Directory.CreateDirectory(sub);

        bool ok = PublicDesktopPathGuard.TryValidate(sub, root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("不支持处理公共桌面中的文件夹", error);
    }

    [Fact]
    public void 子目录内的文件_允许()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        string sub = Path.Combine(root, "sub");
        Directory.CreateDirectory(sub);
        string file = Path.Combine(sub, "app.lnk");
        File.WriteAllText(file, "x");

        bool ok = PublicDesktopPathGuard.TryValidate(file, root, out string normalized, out string? error);

        Assert.True(ok, error);
        Assert.Equal(file, normalized);
    }

    [Fact]
    public void 路径链上存在重解析点_拒绝()
    {
        using var temp = new TempDirectory();
        string root = temp.Combine("public-desktop");
        Directory.CreateDirectory(root);

        string outside = temp.Combine("outside");
        Directory.CreateDirectory(outside);
        string target = Path.Combine(outside, "secret.txt");
        File.WriteAllText(target, "x");

        string link = Path.Combine(root, "link");
        try
        {
            Directory.CreateSymbolicLink(link, outside);
        }
        catch (Exception)
        {
            // 需要开发者模式或管理员权限；环境不支持时跳过该用例。
            return;
        }

        bool ok = PublicDesktopPathGuard.TryValidate(Path.Combine(link, "secret.txt"), root, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("重解析点", error);
        Assert.True(File.Exists(target));
    }
}
