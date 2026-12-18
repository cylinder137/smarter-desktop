using System.Text.Json;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shell;

namespace SmartDesktop.Core.Tests.Shell;

/// <summary>
/// 提权子进程入口（DESIGN.md 7.5）的参数校验与文件协议测试。
/// </summary>
/// <remarks>
/// <strong>安全声明</strong>：本测试只构造<strong>应当被拒绝</strong>的 payload
/// （公共桌面之外的路径、未知操作、非法 payload），绝不向真实公共桌面里的文件发起删除。
/// 子进程在非提权环境下运行，被拒绝的项不会产生任何文件系统副作用。
/// </remarks>
public sealed class ElevatedApplyRunnerTests
{
    [Theory]
    [InlineData(new[] { "--elevated-apply", "C:\\payload.json" }, true)]
    [InlineData(new[] { "--elevated-apply" }, false)]
    [InlineData(new[] { "--elevated-apply", "C:\\a.json", "extra" }, false)]
    [InlineData(new[] { "--elevated-apply", "  " }, false)]
    [InlineData(new[] { "--tray" }, false)]
    [InlineData(new string[0], false)]
    public void 入口参数形状校验(string[] args, bool expected)
    {
        Assert.Equal(expected, ElevatedApplyRunner.IsElevatedApplyInvocation(args));
    }

    [Fact]
    public void result文件路径为payload加后缀()
    {
        Assert.Equal("C:\\tmp\\p.json.result", ElevatedApplyRunner.GetResultPath("C:\\tmp\\p.json"));
    }

    [Theory]
    [InlineData("D:\\repo\\.smartsd\\payload.json", true)]
    [InlineData("D:\\repo\\.SMARTSD\\payload.json", true)]
    [InlineData("D:\\repo\\payload.json", false)]
    [InlineData("C:\\Users\\Public\\Desktop\\a.lnk", false)]
    public void 数据目录判定(string path, bool expected)
    {
        Assert.Equal(expected, ElevatedApplyRunner.IsInsideRepositoryDataDirectory(path));
    }

    [Fact]
    public void 公共桌面外的路径_被拒绝且文件保留()
    {
        using var temp = new TempDirectory();
        string victim = temp.WriteAllText("victim.txt", "must survive");
        string payloadPath = WritePayload(temp, new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToLibrary,
            SourcePath = victim
        });

        int exitCode = ElevatedApplyRunner.Run(payloadPath);

        ElevationResultDocument document = ReadResult(payloadPath);
        ElevationOperationResult item = Assert.Single(document.Operations);

        Assert.Equal(ElevatedApplyRunner.ExitPartialFailure, exitCode);
        Assert.False(item.IsSuccess);
        Assert.Contains("不在公共桌面目录内", item.Error);
        Assert.True(File.Exists(victim));
    }

    [Fact]
    public void 未知操作类型_被拒绝()
    {
        using var temp = new TempDirectory();
        string victim = temp.WriteAllText("victim.txt", "must survive");
        string payloadPath = WritePayload(temp, new ElevationOperation
        {
            Op = "deleteEverything",
            SourcePath = victim
        });

        int exitCode = ElevatedApplyRunner.Run(payloadPath);

        ElevationResultDocument document = ReadResult(payloadPath);
        ElevationOperationResult item = Assert.Single(document.Operations);

        Assert.Equal(ElevatedApplyRunner.ExitPartialFailure, exitCode);
        Assert.False(item.IsSuccess);
        Assert.Contains("不支持的操作类型", item.Error);
        Assert.True(File.Exists(victim));
    }

    [Fact]
    public void 单项失败不阻断其余项()
    {
        using var temp = new TempDirectory();
        string victim = temp.WriteAllText("victim.txt", "must survive");
        string payloadPath = WritePayload(
            temp,
            new ElevationOperation { Op = ElevationOperationKinds.MoveToLibrary, SourcePath = victim },
            new ElevationOperation { Op = "unknownOp", SourcePath = victim });

        ElevatedApplyRunner.Run(payloadPath);

        ElevationResultDocument document = ReadResult(payloadPath);

        Assert.Equal(2, document.Operations.Count);
        Assert.All(document.Operations, item => Assert.False(item.IsSuccess));
    }

    [Fact]
    public void payload不存在_不执行任何操作并写出结果()
    {
        using var temp = new TempDirectory();
        string payloadPath = temp.Combine("missing.json");

        int exitCode = ElevatedApplyRunner.Run(payloadPath);

        ElevationResultDocument document = ReadResult(payloadPath);

        Assert.Equal(ElevatedApplyRunner.ExitInvalidPayload, exitCode);
        Assert.Empty(document.Operations);
        Assert.NotNull(document.ErrorMessage);
    }

    [Fact]
    public void payload无法解析_不执行任何操作()
    {
        using var temp = new TempDirectory();
        string payloadPath = temp.WriteAllText("broken.json", "{ not json ");

        int exitCode = ElevatedApplyRunner.Run(payloadPath);

        ElevationResultDocument document = ReadResult(payloadPath);

        Assert.Equal(ElevatedApplyRunner.ExitInvalidPayload, exitCode);
        Assert.Empty(document.Operations);
        Assert.NotNull(document.ErrorMessage);
    }

    [Fact]
    public void payload位于数据目录内_被拒绝()
    {
        using var temp = new TempDirectory();
        string payloadPath = temp.Combine(RepositoryLayout.DataDirectoryName, "payload.json");
        Directory.CreateDirectory(Path.GetDirectoryName(payloadPath)!);
        File.WriteAllText(payloadPath, "{\"operations\":[]}");

        int exitCode = ElevatedApplyRunner.Run(payloadPath);

        Assert.Equal(ElevatedApplyRunner.ExitInvalidPayload, exitCode);
        Assert.False(File.Exists(ElevatedApplyRunner.GetResultPath(payloadPath)));
    }

    [Fact]
    public void result文件为UTF8无BOM且以LF换行()
    {
        using var temp = new TempDirectory();
        string payloadPath = WritePayload(temp, new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToLibrary,
            SourcePath = temp.Combine("nothing.txt")
        });

        ElevatedApplyRunner.Run(payloadPath);

        byte[] bytes = File.ReadAllBytes(ElevatedApplyRunner.GetResultPath(payloadPath));

        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        Assert.DoesNotContain((byte)'\r', bytes);
    }

    [Fact]
    public void 非法命令行_返回无效payload退出码()
    {
        int exitCode = ElevatedApplyRunner.Run(["--elevated-apply"]);

        Assert.Equal(ElevatedApplyRunner.ExitInvalidPayload, exitCode);
    }

    private static string WritePayload(TempDirectory temp, params ElevationOperation[] operations)
    {
        string path = temp.Combine($"payload-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new ElevationPayload { Operations = [.. operations] }));
        return path;
    }

    private static ElevationResultDocument ReadResult(string payloadPath)
    {
        string resultPath = ElevatedApplyRunner.GetResultPath(payloadPath);
        Assert.True(File.Exists(resultPath), $"result 文件未生成：{resultPath}");

        ElevationResultDocument? document =
            JsonSerializer.Deserialize<ElevationResultDocument>(File.ReadAllText(resultPath));

        Assert.NotNull(document);
        return document!;
    }
}
