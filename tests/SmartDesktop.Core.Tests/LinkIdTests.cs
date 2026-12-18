using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// 链接库条目 id 计算测试（DESIGN.md 3.2）。
/// </summary>
public sealed class LinkIdTests
{
    [Fact]
    public void FromNormalizedTarget_MatchesKnownMd5Vector()
    {
        // MD5("") 的标准值，用来确认实现确实是"UTF-8 → MD5 → 小写十六进制"。
        Assert.Equal("d41d8cd98f00b204e9800998ecf8427e", LinkId.FromNormalizedTarget(string.Empty));
    }

    [Fact]
    public void FromNormalizedTarget_IsStableAndLowercaseHex()
    {
        const string target = @"c:\program files\google\chrome\application\chrome.exe";

        string first = LinkId.FromNormalizedTarget(target);
        string second = LinkId.FromNormalizedTarget(target);

        Assert.Equal(first, second);
        Assert.Equal(LinkId.Length, first.Length);
        Assert.True(LinkId.IsValid(first));
    }

    [Fact]
    public void FromNormalizedTarget_DiffersForDifferentTargets()
    {
        Assert.NotEqual(
            LinkId.FromNormalizedTarget(@"c:\a\chrome.exe"),
            LinkId.FromNormalizedTarget(@"c:\b\chrome.exe"));
    }

    [Fact]
    public void FromNormalizedTarget_DoesNotNormalizeInput()
    {
        // 规范化是 7.3.1 的职责；本方法只做哈希，调用方传入不同大小写会得到不同 id。
        Assert.NotEqual(
            LinkId.FromNormalizedTarget(@"c:\a\chrome.exe"),
            LinkId.FromNormalizedTarget(@"C:\A\Chrome.exe"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("abc", false)]
    [InlineData("A3F1C9D2E5B64A7C8D9E0F1A2B3C4D5E", false)]
    [InlineData("a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5", false)]
    [InlineData("a3f1c9d2e5b64a7c8d9e0f1a2b3c4d5e", true)]
    public void IsValid_ChecksLengthAndLowercaseHex(string? id, bool expected)
    {
        Assert.Equal(expected, LinkId.IsValid(id));
    }

    [Fact]
    public void FromNormalizedTarget_ThrowsOnNull()
    {
        Assert.Throws<ArgumentNullException>(() => LinkId.FromNormalizedTarget(null!));
    }
}
