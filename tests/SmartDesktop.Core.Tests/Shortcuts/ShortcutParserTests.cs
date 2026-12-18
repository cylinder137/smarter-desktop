using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;

namespace SmartDesktop.Core.Tests.Shortcuts;

/// <summary>
/// <see cref="ShortcutParser"/> 的目标规范化（7.3.1）、可达性判定（7.3.2）与解析测试。
/// </summary>
public sealed class ShortcutParserTests
{
    private readonly ShortcutParser _parser = new();

    [Fact]
    public void NormalizeTarget_AbsolutePath_LowercasesAndStripsTrailingBackslash()
    {
        var info = new ShortcutInfo { TargetPath = @"C:\Program Files\Google\Chrome\Application\chrome.exe\" };

        string result = _parser.NormalizeTarget(info, @"C:\Users\X\Desktop\chrome.lnk")!;

        Assert.Equal(@"c:\program files\google\chrome\application\chrome.exe", result);
    }

    [Fact]
    public void NormalizeTarget_BareDriveRoot_NormalizesToRootForm()
    {
        var info = new ShortcutInfo { TargetPath = @"C:" };

        string result = _parser.NormalizeTarget(info, @"C:\x\a.lnk")!;

        Assert.Equal(@"c:\", result);
    }

    [Fact]
    public void NormalizeTarget_ExpandsEnvironmentVariables()
    {
        var info = new ShortcutInfo { TargetPath = @"%SystemRoot%\notepad.exe" };

        string expected = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\notepad.exe").ToLowerInvariant();
        string result = _parser.NormalizeTarget(info, @"C:\x\a.lnk")!;

        Assert.Equal(expected, result);
    }

    [Fact]
    public void NormalizeTarget_RelativePath_ResolvesAgainstWorkingDirectory()
    {
        var info = new ShortcutInfo { TargetPath = @"..\tools\app.exe", WorkingDirectory = @"C:\Work\Sub" };

        string result = _parser.NormalizeTarget(info, @"C:\Somewhere\app.lnk")!;

        Assert.Equal(@"c:\work\tools\app.exe", result);
    }

    [Fact]
    public void NormalizeTarget_RelativePath_FallsBackToLnkDirectory()
    {
        var info = new ShortcutInfo { TargetPath = @"tools\app.exe" };

        string result = _parser.NormalizeTarget(info, @"C:\Somewhere\app.lnk")!;

        Assert.Equal(@"c:\somewhere\tools\app.exe", result);
    }

    [Fact]
    public void NormalizeTarget_ShellPrefix_MapsToKnownFolder()
    {
        var info = new ShortcutInfo { TargetPath = @"shell:Personal\report.txt" };

        string expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Personal),
            "report.txt").ToLowerInvariant();
        string result = _parser.NormalizeTarget(info, @"C:\x\a.lnk")!;

        Assert.Equal(expected, result);
    }

    [Fact]
    public void NormalizeTarget_CaseInsensitive()
    {
        string upper = _parser.NormalizeTarget(
            new ShortcutInfo { TargetPath = @"C:\Program Files\Foo.EXE" }, @"C:\x\a.lnk")!;
        string lower = _parser.NormalizeTarget(
            new ShortcutInfo { TargetPath = @"c:\program files\foo.exe" }, @"C:\x\b.lnk")!;

        Assert.Equal(upper, lower);
    }

    [Fact]
    public void NormalizeTarget_UncTrailingSpace_IsTrimmed()
    {
        var info = new ShortcutInfo { TargetPath = @"\\server\share\file.exe " };

        string result = _parser.NormalizeTarget(info, @"C:\x\a.lnk")!;

        Assert.Equal(@"\\server\share\file.exe", result);
    }

    [Fact]
    public void NormalizeTarget_NoTarget_ReturnsNull()
    {
        Assert.Null(_parser.NormalizeTarget(new ShortcutInfo { TargetPath = null }, @"C:\x\a.lnk"));
        Assert.Null(_parser.NormalizeTarget(new ShortcutInfo { TargetPath = "  " }, @"C:\x\a.lnk"));
    }

    [Fact]
    public void Check_NoTarget()
    {
        Reachability reachability = _parser.Check(new ShortcutInfo { TargetPath = null }, @"C:\x\a.lnk");

        Assert.Equal(ReachabilityStatus.NoTarget, reachability.Status);
    }

    [Fact]
    public void Check_UncNetworkPath_IsUnchecked()
    {
        Reachability reachability = _parser.Check(
            new ShortcutInfo { TargetPath = @"\\server\share\file.exe" }, @"C:\x\a.lnk");

        Assert.Equal(ReachabilityStatus.UncheckedNetwork, reachability.Status);
    }

    [Fact]
    public void Check_ReachableFile()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");

        Reachability reachability = _parser.Check(
            new ShortcutInfo { TargetPath = target }, @"C:\x\a.lnk");

        Assert.Equal(ReachabilityStatus.Reachable, reachability.Status);
        Assert.True(reachability.IsReachable);
    }

    [Fact]
    public void Check_ReachableFolder()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("folder");
        Directory.CreateDirectory(target);

        Reachability reachability = _parser.Check(
            new ShortcutInfo { TargetPath = target, IsFolder = true }, @"C:\x\a.lnk");

        Assert.Equal(ReachabilityStatus.Reachable, reachability.Status);
    }

    [Fact]
    public void Check_BrokenTarget()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("missing.exe");

        Reachability reachability = _parser.Check(
            new ShortcutInfo { TargetPath = target }, @"C:\x\a.lnk");

        Assert.Equal(ReachabilityStatus.Broken, reachability.Status);
        Assert.True(reachability.IsBroken);
    }

    [Fact]
    public void Parse_ValidLnk_ExtractsFields()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        string lnk = LnkFixture.Create(dir.Root, "App.lnk", target, "--foo", dir.Root, "说明文字");

        ShortcutInfo info = _parser.Parse(lnk);

        Assert.Equal(target, info.TargetPath, ignoreCase: true);
        Assert.Equal("--foo", info.Arguments);
        Assert.Equal(dir.Root, info.WorkingDirectory);
        Assert.Equal("说明文字", info.Description);
        Assert.False(info.IsFolder);
        Assert.True(info.HasTarget);
    }

    [Fact]
    public void Parse_FolderTarget_SetsIsFolder()
    {
        using var dir = new TempDirectory();
        string target = dir.Combine("folder");
        Directory.CreateDirectory(target);
        string lnk = LnkFixture.Create(dir.Root, "Folder.lnk", target);

        ShortcutInfo info = _parser.Parse(lnk);

        Assert.True(info.IsFolder);
        Assert.Equal(target, info.TargetPath, ignoreCase: true);
    }
}
