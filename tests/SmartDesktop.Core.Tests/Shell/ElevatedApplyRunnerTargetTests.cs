using System.Text.Json;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 提权子进程 <c>moveToFile</c> / <c>restoreToPublicDesktop</c> 的目标侧与源侧白名单测试
/// （DESIGN.md 7.5 / 7.6、ADR-15、ADR-19）。
/// </summary>
/// <remarks>
/// <para>
/// <strong>安全声明</strong>：本测试用<strong>临时目录冒充公共桌面</strong>
/// （<see cref="ElevatedApplyRunner.RunCore"/> 的 <c>publicDesktopOverride</c>），
/// 绝不向真实 <c>C:\Users\Public\Desktop</c> 发起任何写操作，也不发起任何提权。
/// </para>
/// <para>
/// 仓库白名单根通过临时目录里的本地状态指针注入（ADR-14），因此"白名单根读不到"
/// 这条拒绝路径可以被真实复现。
/// </para>
/// </remarks>
public sealed class ElevatedApplyRunnerTargetTests
{
    [Fact]
    public void moveToFile_正常移动到仓库files目录()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WritePublicDesktopFile("报告.txt", "content");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "报告.txt",
            TargetDirectory = fixture.FilesDirectory
        });

        int exitCode = fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.Equal(ElevatedApplyRunner.ExitSuccess, exitCode);
        Assert.True(item.IsSuccess, item.Error);
        Assert.False(File.Exists(source));
        Assert.Equal("content", File.ReadAllText(Path.Combine(fixture.FilesDirectory, "报告.txt")));
    }

    [Fact]
    public void moveToFile_同名冲突加序号后缀且不覆盖()
    {
        using var fixture = new ElevationFixture();

        File.WriteAllText(Path.Combine(fixture.FilesDirectory, "报告.txt"), "已有内容");
        string source = fixture.WritePublicDesktopFile("报告.txt", "新内容");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "报告.txt",
            TargetDirectory = fixture.FilesDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.True(item.IsSuccess, item.Error);
        // 7.6：同名冲突加 (2) 后缀，原有文件内容不被覆盖。
        Assert.Equal("已有内容", File.ReadAllText(Path.Combine(fixture.FilesDirectory, "报告.txt")));
        Assert.Equal("新内容", File.ReadAllText(Path.Combine(fixture.FilesDirectory, "报告 (2).txt")));
    }

    [Fact]
    public void moveToFile_目标目录在白名单外_被拒绝且源文件保留()
    {
        using var fixture = new ElevationFixture();

        string outside = fixture.Combine("outside");
        Directory.CreateDirectory(outside);

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "victim.txt",
            TargetDirectory = outside
        });

        int exitCode = fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.Equal(ElevatedApplyRunner.ExitPartialFailure, exitCode);
        Assert.False(item.IsSuccess);
        Assert.Contains("不在仓库白名单目录", item.Error);
        Assert.True(File.Exists(source));
        Assert.False(File.Exists(Path.Combine(outside, "victim.txt")));
    }

    [Fact]
    public void moveToFile_目标目录为仓库根本身_被拒绝()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "victim.txt",
            TargetDirectory = fixture.RepositoryRoot
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("不在仓库白名单目录", item.Error);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void moveToFile_targetDirectory缺失_被拒绝且源文件保留()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "victim.txt",
            TargetDirectory = null
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("缺少目标目录", item.Error);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void moveToFile_白名单根读不到_被拒绝且源文件保留()
    {
        using var fixture = new ElevationFixture(useMissingPointer: true);

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = "victim.txt",
            TargetDirectory = fixture.FilesDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("无法确定仓库位置", item.Error);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void moveToFile_targetName含目录分隔符_被拒绝()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = source,
            TargetName = @"..\..\Windows\System32\evil.dll",
            TargetDirectory = fixture.FilesDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("目录分隔符", item.Error);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void moveToFile_源不在公共桌面内_被拒绝()
    {
        using var fixture = new ElevationFixture();

        string outside = fixture.WriteRepositoryFile(RepositoryLayout.FilesDirectoryName, "secret.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = outside,
            TargetName = "secret.txt",
            TargetDirectory = fixture.LinksDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("不在公共桌面目录内", item.Error);
        Assert.True(File.Exists(outside));
    }

    [Fact]
    public void restoreToPublicDesktop_正常复制且原文件保留()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WriteRepositoryFile(RepositoryLayout.LinksDirectoryName, "Foo.lnk", "lnk-bytes");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = "Foo.lnk"
        });

        int exitCode = fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.Equal(ElevatedApplyRunner.ExitSuccess, exitCode);
        Assert.True(item.IsSuccess, item.Error);
        // ADR-19 决策 2：复制而非移动，links 里的真源必须原样保留。
        Assert.True(File.Exists(source));
        Assert.Equal("lnk-bytes", File.ReadAllText(Path.Combine(fixture.PublicDesktop, "Foo.lnk")));
    }

    [Fact]
    public void restoreToPublicDesktop_同名已存在_不覆盖且视为成功()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WriteRepositoryFile(RepositoryLayout.LinksDirectoryName, "Foo.lnk", "仓库版本");
        fixture.WritePublicDesktopFile("Foo.lnk", "公共桌面已有版本");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = "Foo.lnk"
        });

        int exitCode = fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        // ADR-19 决策 4：幂等 —— 不覆盖，记为成功。
        Assert.Equal(ElevatedApplyRunner.ExitSuccess, exitCode);
        Assert.True(item.IsSuccess, item.Error);
        Assert.Equal("公共桌面已有版本", File.ReadAllText(Path.Combine(fixture.PublicDesktop, "Foo.lnk")));
    }

    [Fact]
    public void restoreToPublicDesktop_源在白名单外_被拒绝()
    {
        using var fixture = new ElevationFixture();

        string outside = fixture.Combine("outside.txt");
        File.WriteAllText(outside, "must not be copied");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = outside,
            TargetName = "outside.txt"
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("不在仓库白名单目录", item.Error);
        Assert.False(File.Exists(Path.Combine(fixture.PublicDesktop, "outside.txt")));
    }

    [Fact]
    public void restoreToPublicDesktop_源在公共桌面内_被拒绝()
    {
        using var fixture = new ElevationFixture();

        // ADR-19 决策 5：写入方向的源必须在仓库白名单内，不能是公共桌面里的文件。
        string source = fixture.WritePublicDesktopFile("already-there.lnk", "x");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = "copied.lnk"
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("不在仓库白名单目录", item.Error);
        Assert.False(File.Exists(Path.Combine(fixture.PublicDesktop, "copied.lnk")));
    }

    [Fact]
    public void restoreToPublicDesktop_带targetDirectory_被拒绝()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WriteRepositoryFile(RepositoryLayout.LinksDirectoryName, "Foo.lnk", "lnk-bytes");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = "Foo.lnk",
            TargetDirectory = fixture.FilesDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        // ADR-19 决策 3：目标固定为公共桌面，不接受 payload 指定。
        Assert.False(item.IsSuccess);
        Assert.Contains("不接受指定目标目录", item.Error);
        Assert.False(File.Exists(Path.Combine(fixture.PublicDesktop, "Foo.lnk")));
    }

    [Theory]
    [InlineData(@"..\evil.lnk")]
    [InlineData("..")]
    [InlineData(@"sub\Foo.lnk")]
    [InlineData("Foo*.lnk")]
    [InlineData("Foo.lnk:stream")]
    public void restoreToPublicDesktop_targetName非法_被拒绝(string targetName)
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WriteRepositoryFile(RepositoryLayout.LinksDirectoryName, "Foo.lnk", "lnk-bytes");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = targetName
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.NotNull(item.Error);
        Assert.Empty(Directory.GetFileSystemEntries(fixture.PublicDesktop));
    }

    [Fact]
    public void restoreToPublicDesktop_白名单根读不到_被拒绝()
    {
        using var fixture = new ElevationFixture(useMissingPointer: true);

        string source = fixture.WriteRepositoryFile(RepositoryLayout.LinksDirectoryName, "Foo.lnk", "lnk-bytes");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = ElevationOperationKinds.RestoreToPublicDesktop,
            SourcePath = source,
            TargetName = "Foo.lnk"
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("无法确定仓库位置", item.Error);
        Assert.Empty(Directory.GetFileSystemEntries(fixture.PublicDesktop));
    }

    [Fact]
    public void 未知操作类型仍被拒绝()
    {
        using var fixture = new ElevationFixture();

        string source = fixture.WritePublicDesktopFile("victim.txt", "must survive");
        string payloadPath = fixture.WritePayload(new ElevationOperation
        {
            Op = "deleteEverything",
            SourcePath = source,
            TargetName = "victim.txt",
            TargetDirectory = fixture.FilesDirectory
        });

        fixture.Run(payloadPath);

        ElevationOperationResult item = Assert.Single(fixture.ReadResult(payloadPath).Operations);

        Assert.False(item.IsSuccess);
        Assert.Contains("不支持的操作类型", item.Error);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void 单项失败不阻断其余项()
    {
        using var fixture = new ElevationFixture();

        string good = fixture.WritePublicDesktopFile("good.txt", "content");
        string bad = fixture.Combine("not-in-public-desktop.txt");
        File.WriteAllText(bad, "must survive");

        string payloadPath = fixture.WritePayload(
            new ElevationOperation
            {
                Op = ElevationOperationKinds.MoveToFile,
                SourcePath = bad,
                TargetName = "bad.txt",
                TargetDirectory = fixture.FilesDirectory
            },
            new ElevationOperation
            {
                Op = ElevationOperationKinds.MoveToFile,
                SourcePath = good,
                TargetName = "good.txt",
                TargetDirectory = fixture.FilesDirectory
            });

        int exitCode = fixture.Run(payloadPath);

        ElevationResultDocument document = fixture.ReadResult(payloadPath);

        Assert.Equal(ElevatedApplyRunner.ExitPartialFailure, exitCode);
        Assert.Equal(2, document.Operations.Count);
        Assert.False(document.Operations[0].IsSuccess);
        Assert.True(document.Operations[1].IsSuccess, document.Operations[1].Error);
        Assert.True(File.Exists(bad));
        Assert.True(File.Exists(Path.Combine(fixture.FilesDirectory, "good.txt")));
    }

    /// <summary>测试夹具：临时目录冒充公共桌面 + 临时仓库 + 临时本地状态指针。</summary>
    private sealed class ElevationFixture : IDisposable
    {
        private readonly TempDirectory _temp = new();

        internal ElevationFixture(bool useMissingPointer = false)
        {
            PublicDesktop = _temp.Combine("public-desktop");
            RepositoryRoot = _temp.Combine("repo");
            LinksDirectory = Path.Combine(RepositoryRoot, RepositoryLayout.LinksDirectoryName);
            FilesDirectory = Path.Combine(RepositoryRoot, RepositoryLayout.FilesDirectoryName);

            Directory.CreateDirectory(PublicDesktop);
            Directory.CreateDirectory(LinksDirectory);
            Directory.CreateDirectory(FilesDirectory);

            string statePath = useMissingPointer
                ? _temp.Combine("never-written.json")
                : _temp.Combine("state.json");

            LocalState = new LocalStateStore(statePath);
            if (!useMissingPointer)
            {
                LocalState.Write(new LocalStateSnapshot { RootPath = RepositoryRoot });
            }
        }

        internal string PublicDesktop { get; }

        internal string RepositoryRoot { get; }

        internal string LinksDirectory { get; }

        internal string FilesDirectory { get; }

        internal LocalStateStore LocalState { get; }

        internal string Combine(params string[] parts) => _temp.Combine(parts);

        internal string WritePublicDesktopFile(string fileName, string content)
        {
            string path = Path.Combine(PublicDesktop, fileName);
            File.WriteAllText(path, content);
            return path;
        }

        internal string WriteRepositoryFile(string directoryName, string fileName, string content)
        {
            string path = Path.Combine(RepositoryRoot, directoryName, fileName);
            File.WriteAllText(path, content);
            return path;
        }

        internal string WritePayload(params ElevationOperation[] operations)
        {
            // payload 不得落在 .smartsd 内（子进程硬性拒绝），因此放临时目录根下。
            string path = _temp.Combine($"payload-{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonSerializer.Serialize(new ElevationPayload { Operations = [.. operations] }));
            return path;
        }

        internal int Run(string payloadPath) =>
            ElevatedApplyRunner.RunCore(payloadPath, LocalState, PublicDesktop);

        internal ElevationResultDocument ReadResult(string payloadPath)
        {
            string resultPath = ElevatedApplyRunner.GetResultPath(payloadPath);
            Assert.True(File.Exists(resultPath), $"result 文件未生成：{resultPath}");

            ElevationResultDocument? document =
                JsonSerializer.Deserialize<ElevationResultDocument>(File.ReadAllText(resultPath));

            Assert.NotNull(document);
            return document!;
        }

        public void Dispose() => _temp.Dispose();
    }
}
