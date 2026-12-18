using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.App.ViewModels;
using SmartDesktop.App.ViewModels.Wizard;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 初始化向导（DESIGN.md 第 4 章）：5 步走通、每步可回退、失败可中断。
/// </summary>
public sealed class WizardViewModelTests
{
    private static FakeBundle CreateBundle()
    {
        var bundle = new FakeBundle();

        bundle.FileSystem.Candidates.Add(new Ports.Models.RootCandidate(@"D:\SmartDesktop", "D:", 200L * 1024 * 1024 * 1024, true));
        bundle.Settings.Save(bundle.Settings.Current with { RootPath = string.Empty });

        bundle.FileMigration.PlannedItems.Add(new MigrationPlanItem
        {
            SourcePath = @"C:\Users\Test\Desktop\setup.exe",
            SourceRoot = @"C:\Users\Test\Desktop",
            Name = "setup.exe",
            Kind = MigrationItemKind.File,
            SizeBytes = 512L * 1024 * 1024,
            PlannedTargetPath = @"D:\SmartDesktop\files\setup.exe"
        });

        bundle.FileMigration.PlannedItems.Add(new MigrationPlanItem
        {
            SourcePath = @"C:\Users\Public\Desktop\readme.txt",
            SourceRoot = @"C:\Users\Public\Desktop",
            Name = "readme.txt",
            Kind = MigrationItemKind.File,
            SizeBytes = 1024,
            RequiresElevation = true,
            PlannedTargetPath = @"D:\SmartDesktop\files\readme.txt"
        });

        bundle.ShortcutScanner.Hits.Add(new ShortcutHit
        {
            LnkPath = @"C:\Users\Public\Desktop\Chrome.lnk",
            FileName = "Chrome.lnk",
            SourceRoot = @"C:\Users\Public\Desktop",
            Info = new ShortcutInfo { TargetPath = @"C:\Program Files\Chrome\chrome.exe" }
        });

        return bundle;
    }

    [Fact]
    public async Task FullFlow_InitializesSwitchesAndEnablesAutoStart()
    {
        FakeBundle bundle = CreateBundle();
        var wizard = new WizardViewModel(bundle.Services);

        await wizard.StartAsync();
        Assert.Equal(0, wizard.CurrentIndex);

        // 步骤 1：选根目录 → 建目录结构 + 捕获原始桌面路径。
        await wizard.NextCommand.ExecuteAsync(null);
        Assert.Equal(1, wizard.CurrentIndex);
        Assert.Equal(@"D:\SmartDesktop", bundle.Repository.LastRootPath);
        Assert.Equal(@"D:\SmartDesktop", bundle.Settings.Current.RootPath);
        Assert.Equal(@"C:\Users\Test\Desktop", bundle.Settings.Current.OriginalDesktopPath);

        // 步骤 2：挪走文件（公共桌面项需要授权，本步不动）。
        await wizard.NextCommand.ExecuteAsync(null);
        Assert.Equal(2, wizard.CurrentIndex);
        MigrationPlan executed = bundle.FileMigration.ExecutedPlans.Single();
        Assert.Single(executed.Items);
        Assert.Equal(@"C:\Users\Test\Desktop\setup.exe", executed.Items[0].SourcePath);

        // 步骤 3：图标入库。
        await wizard.NextCommand.ExecuteAsync(null);
        Assert.Equal(3, wizard.CurrentIndex);
        Assert.Contains(bundle.KnownFolders.PublicDesktopPath, bundle.Library.LastScanRoots);

        // 步骤 4：收拾公共桌面（勾选"收进仓库"）。
        var step4 = (PublicDesktopStepViewModel)wizard.CurrentStep;
        step4.Items[0].CollectIntoLibrary = true;
        await wizard.NextCommand.ExecuteAsync(null);
        Assert.Equal(4, wizard.CurrentIndex);
        Assert.Single(bundle.ElevationPayloads.LastOperations);
        Assert.Equal(ElevationOperationKinds.MoveToLibrary, bundle.ElevationPayloads.LastOperations[0].Op);

        // 步骤 5：建默认桌面并切换。
        await wizard.NextCommand.ExecuteAsync(null);

        Assert.True(wizard.IsCompleted);
        Assert.Contains(bundle.Desktops.Desktops, d => d.DisplayName == RepositoryLayout.DefaultDesktopDisplayName);
        Assert.Equal(bundle.Desktops.LastSwitchedId, bundle.Settings.Current.CurrentDesktopId);
        Assert.True(bundle.Startup.Enabled);
    }

    [Fact]
    public async Task Step2_Rollback_MovesFilesBack()
    {
        FakeBundle bundle = CreateBundle();
        var wizard = new WizardViewModel(bundle.Services);

        await wizard.StartAsync();
        await wizard.NextCommand.ExecuteAsync(null);
        await wizard.NextCommand.ExecuteAsync(null);

        // 此时停在步骤 3；步骤 2 已提交、步骤 3 未提交。
        Assert.Equal(2, wizard.CurrentIndex);
        Assert.Single(bundle.FileMigration.ExecutedPlans);

        // 第一次回退：步骤 3 没提交过，不需要撤销。
        await wizard.BackCommand.ExecuteAsync(null);
        Assert.Equal(1, wizard.CurrentIndex);
        Assert.Single(bundle.FileMigration.ExecutedPlans);

        // 第二次回退：撤销步骤 2 → 把文件挪回原处（4.7）。
        await wizard.BackCommand.ExecuteAsync(null);

        Assert.Equal(0, wizard.CurrentIndex);
        Assert.Equal(2, bundle.FileMigration.ExecutedPlans.Count);

        MigrationPlan reverse = bundle.FileMigration.ExecutedPlans[1];
        Assert.Equal(@"D:\SmartDesktop\files\setup.exe", reverse.Items[0].SourcePath);
        Assert.Equal(@"C:\Users\Test\Desktop\setup.exe", reverse.Items[0].PlannedTargetPath);
    }

    [Fact]
    public async Task Step1_ValidationFailure_StaysOnStep()
    {
        FakeBundle bundle = CreateBundle();
        bundle.FileSystem.ValidationError = "不能直接放在盘符根目录里";

        var wizard = new WizardViewModel(bundle.Services);
        await wizard.StartAsync();
        await wizard.NextCommand.ExecuteAsync(null);

        Assert.Equal(0, wizard.CurrentIndex);
        Assert.False(wizard.IsCompleted);
        Assert.Contains(bundle.Dialogs.Errors, e => e.Message.Contains("盘符根目录"));
        Assert.Null(bundle.Repository.LastRootPath);
    }

    [Fact]
    public async Task Step4_ElevationCancelled_DegradesToKeepingItems()
    {
        FakeBundle bundle = CreateBundle();
        bundle.Elevation.IsCancelled = true;

        var wizard = new WizardViewModel(bundle.Services);
        await wizard.StartAsync();
        await wizard.NextCommand.ExecuteAsync(null);
        await wizard.NextCommand.ExecuteAsync(null);
        await wizard.NextCommand.ExecuteAsync(null);

        var step4 = (PublicDesktopStepViewModel)wizard.CurrentStep;
        step4.Items[0].CollectIntoLibrary = true;
        await wizard.NextCommand.ExecuteAsync(null);

        // R-03：拒绝授权不中断流程，图标留在公共桌面。
        Assert.Equal(4, wizard.CurrentIndex);
        Assert.Contains(bundle.Dialogs.Reports[^1].Lines, l => l.Contains("管理员授权"));
    }

    [Fact]
    public async Task Abort_MarksWizardCancelledWithoutChangingState()
    {
        FakeBundle bundle = CreateBundle();
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);

        var wizard = new WizardViewModel(bundle.Services);
        await wizard.StartAsync();

        wizard.AbortCommand.Execute(null);

        Assert.True(wizard.IsCancelled);
        Assert.False(wizard.IsCompleted);
        Assert.Null(bundle.Repository.LastRootPath);
    }

    [Fact]
    public async Task Abort_Declined_KeepsWizardOpen()
    {
        FakeBundle bundle = CreateBundle();
        bundle.Dialogs.ConfirmAnswers.Enqueue(false);

        var wizard = new WizardViewModel(bundle.Services);
        await wizard.StartAsync();

        wizard.AbortCommand.Execute(null);

        Assert.False(wizard.IsCancelled);
    }

    [Fact]
    public async Task BackFromStep1_IsNotAllowed()
    {
        FakeBundle bundle = CreateBundle();
        var wizard = new WizardViewModel(bundle.Services);

        await wizard.StartAsync();

        Assert.False(wizard.CanGoBack);
        Assert.False(wizard.BackCommand.CanExecute(null));
    }

    [Fact]
    public async Task Steps_ExposeFiveStepsWithUserFacingTitles()
    {
        FakeBundle bundle = CreateBundle();
        var wizard = new WizardViewModel(bundle.Services);

        await wizard.StartAsync();

        Assert.Equal(5, wizard.Steps.Count);
        Assert.Equal("选择仓库位置", wizard.Steps[0].Title);
        Assert.Equal("把桌面上的大文件挪走", wizard.Steps[1].Title);
        Assert.Equal("把图标收进仓库", wizard.Steps[2].Title);
        Assert.Equal("收拾公共桌面", wizard.Steps[3].Title);
        Assert.Equal("建立默认桌面", wizard.Steps[4].Title);
        Assert.Equal("下一步", wizard.NextButtonText);
    }
}
