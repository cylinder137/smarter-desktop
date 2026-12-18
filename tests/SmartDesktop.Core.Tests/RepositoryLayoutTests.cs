using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// 仓库布局与桌面目录名派生规则测试（DESIGN.md 3.1）。
/// </summary>
public sealed class RepositoryLayoutTests
{
    [Theory]
    [InlineData("工作桌面", "工作桌面")]
    [InlineData("工作/桌面", "工作桌面")]
    [InlineData("a\\b:c*d?e\"f<g>h|i", "abcdefghi")]
    [InlineData("  前后空白  ", "前后空白")]
    [InlineData("报告. ", "报告")]
    [InlineData("游戏桌面", "游戏桌面")]
    public void SanitizeFolderName_RemovesIllegalCharacters(string displayName, string expected)
    {
        Assert.Equal(expected, RepositoryLayout.SanitizeFolderName(displayName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("///")]
    public void SanitizeFolderName_FallsBackToDefaultName(string displayName)
    {
        Assert.Equal("新建桌面1", RepositoryLayout.SanitizeFolderName(displayName));
        Assert.Equal("新建桌面7", RepositoryLayout.SanitizeFolderName(displayName, fallbackIndex: 7));
    }

    [Theory]
    [InlineData("links", true)]
    [InlineData("LINKS", true)]
    [InlineData("files", true)]
    [InlineData("Files", true)]
    [InlineData(".smartsd", true)]
    [InlineData("工作桌面", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsReservedFolderName_MatchesReservedNames(string? folderName, bool expected)
    {
        Assert.Equal(expected, RepositoryLayout.IsReservedFolderName(folderName));
    }

    [Fact]
    public void PathHelpers_ComposeDocumentedLayout()
    {
        const string root = @"D:\SmartDesktop";

        Assert.Equal(Path.Combine(root, "links"), RepositoryLayout.GetLinksDirectory(root));
        Assert.Equal(Path.Combine(root, "files"), RepositoryLayout.GetFilesDirectory(root));
        Assert.Equal(Path.Combine(root, ".smartsd"), RepositoryLayout.GetDataDirectory(root));
        Assert.Equal(Path.Combine(root, ".smartsd", "links.json"), RepositoryLayout.GetLinksFilePath(root));
        Assert.Equal(Path.Combine(root, ".smartsd", "desktops.json"), RepositoryLayout.GetDesktopsFilePath(root));
        Assert.Equal(Path.Combine(root, ".smartsd", "settings.json"), RepositoryLayout.GetSettingsFilePath(root));
    }

    [Fact]
    public void IsInitialized_ReflectsDataDirectoryExistence()
    {
        using var dir = new TempDirectory();

        Assert.False(RepositoryLayout.IsInitialized(dir.Root));

        Directory.CreateDirectory(RepositoryLayout.GetDataDirectory(dir.Root));

        Assert.True(RepositoryLayout.IsInitialized(dir.Root));
    }
}
