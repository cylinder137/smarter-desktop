using SmartDesktop.Core.Migration;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests.Migration;

/// <summary>
/// <see cref="FileMigrationService"/> 的计划与执行测试（DESIGN.md 4.3 / 7.6）。
/// </summary>
/// <remarks>
/// 全部场景在临时目录构造，<strong>不触碰真实桌面</strong>（任务书验收要求）。
/// </remarks>
public sealed class FileMigrationServiceTests
{
    private static (string Root, string Files, string Desktop, string PublicDesktop) CreateLayout(TempDirectory dir)
    {
        string root = dir.Combine("repo");
        string files = Path.Combine(root, RepositoryLayout.FilesDirectoryName);
        string desktop = dir.Combine("user-desktop");
        string publicDesktop = dir.Combine("public-desktop");

        Directory.CreateDirectory(root);
        Directory.CreateDirectory(files);
        Directory.CreateDirectory(desktop);
        Directory.CreateDirectory(publicDesktop);

        return (root, files, desktop, publicDesktop);
    }

    [Fact]
    public void Plan_只收集非lnk项_url单列_默认全选()
    {
        using var dir = new TempDirectory();
        (string root, _, string desktop, string publicDesktop) = CreateLayout(dir);

        File.WriteAllText(Path.Combine(desktop, "报告.txt"), "a");
        File.WriteAllText(Path.Combine(desktop, "站点.url"), "[InternetShortcut]\nURL=https://example.com");
        File.WriteAllText(Path.Combine(desktop, "应用.lnk"), "not-a-real-lnk");
        Directory.CreateDirectory(Path.Combine(desktop, "素材"));

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop, publicDesktop]);

        Assert.Equal(3, plan.Items.Count);
        Assert.DoesNotContain(plan.Items, i => i.Name == "应用.lnk");
        Assert.Contains(plan.Items, i => i.Name == "站点.url" && i.Kind == MigrationItemKind.NetworkShortcut);
        Assert.Contains(plan.Items, i => i.Name == "报告.txt" && i.Kind == MigrationItemKind.File);
        Assert.Contains(plan.Items, i => i.Name == "素材" && i.Kind == MigrationItemKind.Directory);
        Assert.All(plan.Items, i => Assert.True(i.Selected));
        Assert.Equal(3, plan.SelectedCount);
    }

    [Fact]
    public void Plan_同名冲突_分配序号后缀()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        // files 里已有一个同名文件；两个源目录各放一个同名文件。
        File.WriteAllText(Path.Combine(files, "报告.txt"), "existing");
        File.WriteAllText(Path.Combine(desktop, "报告.txt"), "a");
        File.WriteAllText(Path.Combine(dir.Combine("public-desktop"), "报告.txt"), "b");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop, dir.Combine("public-desktop")]);

        var targets = plan.Items.Select(i => Path.GetFileName(i.PlannedTargetPath)).ToList();
        Assert.Equal(2, plan.Items.Count);
        Assert.Contains("报告 (2).txt", targets);
        Assert.Contains("报告 (3).txt", targets);
        Assert.Equal(2, targets.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Plan_公共桌面项_标记需要提权()
    {
        using var dir = new TempDirectory();
        (string root, _, string desktop, string publicDesktop) = CreateLayout(dir);

        File.WriteAllText(Path.Combine(desktop, "私人.txt"), "a");
        File.WriteAllText(Path.Combine(publicDesktop, "公共.txt"), "b");

        var knownFolders = new FakeKnownFolderService(desktop, publicDesktop);
        var service = new FileMigrationService(root, knownFolders);
        MigrationPlan plan = service.Plan([desktop, publicDesktop]);

        Assert.False(plan.Items.Single(i => i.Name == "私人.txt").RequiresElevation);
        Assert.True(plan.Items.Single(i => i.Name == "公共.txt").RequiresElevation);
        Assert.True(plan.RequiresElevation);
    }

    [Fact]
    public void Execute_未勾选项_标记为跳过且不移动()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        string source = Path.Combine(desktop, "保留.txt");
        File.WriteAllText(source, "a");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop]);
        plan.Items[0].Selected = false;

        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        Assert.Equal(MigrationStatus.Skipped, result.Items.Single().Status);
        Assert.True(File.Exists(source));
        Assert.Empty(Directory.GetFiles(files));
    }

    [Fact]
    public void Execute_按每项PlannedTargetPath落盘()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        File.WriteAllText(Path.Combine(files, "报告.txt"), "existing");
        File.WriteAllText(Path.Combine(desktop, "报告.txt"), "new");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop]);
        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        MigrationResultItem item = result.Items.Single();
        Assert.Equal(MigrationStatus.Moved, item.Status);
        Assert.Equal(Path.Combine(files, "报告 (2).txt"), item.TargetPath);
        Assert.True(File.Exists(Path.Combine(files, "报告 (2).txt")));
        Assert.False(File.Exists(Path.Combine(desktop, "报告.txt")));
    }

    [Fact]
    public void Execute_跨卷失败_保留原文件且不中断整批()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        string failing = Path.Combine(desktop, "大文件.bin");
        string succeeding = Path.Combine(desktop, "小文件.txt");
        File.WriteAllText(failing, "big-payload");
        File.WriteAllText(succeeding, "small");

        var backend = new FakeCrossVolumeBackend { FailMidway = true, FailOnlyForFileName = "大文件.bin" };
        var service = new FileMigrationService(root, knownFolders: null, elevation: null, backend);
        MigrationPlan plan = service.Plan([desktop]);

        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        MigrationResultItem failedItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "大文件.bin");
        MigrationResultItem movedItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "小文件.txt");

        // 7.6 铁律：跨卷失败必须保留原文件，绝不"搬一半丢一半"。
        Assert.Equal(MigrationStatus.Failed, failedItem.Status);
        Assert.True(File.Exists(failing));
        Assert.Equal("big-payload", File.ReadAllText(failing));
        Assert.Contains("原文件已保留", failedItem.Error);

        // 失败留下的残缺目标必须被清理。
        Assert.False(File.Exists(Path.Combine(files, "大文件.bin")));

        // 单项失败不中断整批。
        Assert.Equal(MigrationStatus.Moved, movedItem.Status);
        Assert.True(File.Exists(Path.Combine(files, "小文件.txt")));
        Assert.Equal(1, result.MovedCount);
        Assert.Equal(1, result.FailedCount);
        Assert.True(result.HasFailures);
    }

    [Fact]
    public void Execute_文件被占用_跳过并记录其余继续()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        string locked = Path.Combine(desktop, "占用.txt");
        string normal = Path.Combine(desktop, "正常.txt");
        File.WriteAllText(locked, "locked");
        File.WriteAllText(normal, "normal");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop]);

        MigrationResult result;
        using (FileStream _ = File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = service.Execute(plan, useRecycleBin: false);
        }

        MigrationResultItem lockedItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "占用.txt");
        Assert.Equal(MigrationStatus.Failed, lockedItem.Status);
        Assert.True(File.Exists(locked));

        MigrationResultItem normalItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "正常.txt");
        Assert.Equal(MigrationStatus.Moved, normalItem.Status);
        Assert.True(File.Exists(Path.Combine(files, "正常.txt")));
    }

    [Fact]
    public void Execute_公共桌面项_走提权payload()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, string publicDesktop) = CreateLayout(dir);

        string publicFile = Path.Combine(publicDesktop, "公共.txt");
        File.WriteAllText(publicFile, "b");

        var elevation = new FakeElevationService(payloadPath => new ElevationResult
        {
            PayloadPath = payloadPath,
            IsSuccess = true,
            Operations =
            [
                new ElevationOperationResult
                {
                    Operation = new ElevationOperation { Op = "moveToFile", SourcePath = publicFile },
                    IsSuccess = true
                }
            ]
        });

        var service = new FileMigrationService(root, new FakeKnownFolderService(desktop, publicDesktop), elevation);
        MigrationPlan plan = service.Plan([publicDesktop]);
        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        Assert.NotNull(elevation.LastPayloadPath);
        Assert.Equal(MigrationStatus.Moved, result.Items.Single().Status);

        string payload = File.ReadAllText(elevation.LastPayloadPath!);
        Assert.Contains("moveToFile", payload);
        Assert.Contains("targetDirectory", payload);
        Assert.Contains(RepositoryLayout.FilesDirectoryName, payload);
    }

    [Fact]
    public void Execute_UAC被拒_该项留在公共桌面且不阻断其余项()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, string publicDesktop) = CreateLayout(dir);

        string publicFile = Path.Combine(publicDesktop, "公共.txt");
        string privateFile = Path.Combine(desktop, "私人.txt");
        File.WriteAllText(publicFile, "b");
        File.WriteAllText(privateFile, "a");

        var elevation = new FakeElevationService(payloadPath => new ElevationResult
        {
            PayloadPath = payloadPath,
            IsCancelled = true,
            IsSuccess = false,
            ErrorMessage = "已取消提权，相关项将保留在公共桌面。"
        });

        var service = new FileMigrationService(root, new FakeKnownFolderService(desktop, publicDesktop), elevation);
        MigrationPlan plan = service.Plan([desktop, publicDesktop]);
        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        MigrationResultItem publicItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "公共.txt");
        Assert.Equal(MigrationStatus.Skipped, publicItem.Status);
        Assert.True(File.Exists(publicFile));

        // R-03：其余项照常迁移。
        MigrationResultItem privateItem = result.Items.Single(i => Path.GetFileName(i.SourcePath) == "私人.txt");
        Assert.Equal(MigrationStatus.Moved, privateItem.Status);
        Assert.True(File.Exists(Path.Combine(files, "私人.txt")));
    }

    [Fact]
    public void Execute_无提权能力时_公共桌面项保留原地()
    {
        using var dir = new TempDirectory();
        (string root, _, string desktop, string publicDesktop) = CreateLayout(dir);

        string publicFile = Path.Combine(publicDesktop, "公共.txt");
        File.WriteAllText(publicFile, "b");

        var service = new FileMigrationService(root, new FakeKnownFolderService(desktop, publicDesktop));
        MigrationPlan plan = service.Plan([publicDesktop]);
        MigrationResult result = service.Execute(plan, useRecycleBin: false);

        Assert.Equal(MigrationStatus.Skipped, result.Items.Single().Status);
        Assert.True(File.Exists(publicFile));
    }

    [Fact]
    public void Rollback_把已移动文件移回原处()
    {
        using var dir = new TempDirectory();
        (string root, string files, string desktop, _) = CreateLayout(dir);

        string source = Path.Combine(desktop, "报告.txt");
        File.WriteAllText(source, "a");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop]);
        service.Execute(plan, useRecycleBin: false);

        Assert.False(File.Exists(source));

        MigrationRollbackReport report = service.RollbackLast();

        Assert.True(report.IsComplete);
        Assert.True(File.Exists(source));
        Assert.Equal("a", File.ReadAllText(source));
        Assert.False(File.Exists(Path.Combine(files, "报告.txt")));
    }

    [Fact]
    public void Rollback_原路径被占用_提示且不覆盖()
    {
        using var dir = new TempDirectory();
        (string root, _, string desktop, _) = CreateLayout(dir);

        string source = Path.Combine(desktop, "报告.txt");
        File.WriteAllText(source, "a");

        var service = new FileMigrationService(root);
        MigrationPlan plan = service.Plan([desktop]);
        service.Execute(plan, useRecycleBin: false);

        // 4.7：回退前原路径被别的东西占用了。
        File.WriteAllText(source, "占用者");

        MigrationRollbackReport report = service.RollbackLast();

        Assert.False(report.IsComplete);
        Assert.Single(report.Failed);
        Assert.Equal("占用者", File.ReadAllText(source));
    }
}
