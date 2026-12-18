using System.IO;
using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.App.ViewModels;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 设置页（DESIGN.md 6.4）：改动立即落盘、危险操作二次确认、缺字段的项不做假开关。
/// </summary>
public sealed class SettingsPageViewModelTests
{
    [Fact]
    public void AutoStart_Toggle_UpdatesStartupServiceAndPersists()
    {
        var bundle = new FakeBundle();
        bundle.Settings.Save(bundle.Settings.Current with { AutoStartEnabled = false });

        var page = new SettingsPageViewModel(bundle.Services);
        page.AutoStartEnabled = true;

        Assert.True(bundle.Startup.Enabled);
        Assert.Equal(1, bundle.Startup.EnableCount);
        Assert.True(bundle.Settings.Current.AutoStartEnabled);
        Assert.True(bundle.Settings.SaveCount > 0);
    }

    [Fact]
    public void AutoStart_TurnOff_CallsDisable()
    {
        var bundle = new FakeBundle();
        bundle.Startup.Enable();

        var page = new SettingsPageViewModel(bundle.Services);
        page.AutoStartEnabled = false;

        Assert.False(bundle.Startup.Enabled);
        Assert.Equal(1, bundle.Startup.DisableCount);
        Assert.False(bundle.Settings.Current.AutoStartEnabled);
    }

    [Fact]
    public void BallPosition_Change_PersistsImmediately()
    {
        var bundle = new FakeBundle();
        var page = new SettingsPageViewModel(bundle.Services);

        page.BallPositionIndex = 1;

        Assert.Equal(FloatingBallPosition.BottomLeft, bundle.Settings.Current.FloatingBall.Position);
    }

    [Fact]
    public void BallOffset_Change_PersistsImmediately()
    {
        var bundle = new FakeBundle();
        var page = new SettingsPageViewModel(bundle.Services);

        page.OffsetX = 40;
        page.OffsetY = 12;

        Assert.Equal(40, bundle.Settings.Current.FloatingBall.OffsetX);
        Assert.Equal(12, bundle.Settings.Current.FloatingBall.OffsetY);
    }

    [Fact]
    public void IdleHideSeconds_Negative_IsClampedToOne()
    {
        var bundle = new FakeBundle();
        var page = new SettingsPageViewModel(bundle.Services);

        page.IdleHideSeconds = -5;

        Assert.Equal(1, bundle.Settings.Current.FloatingBall.IdleHideSeconds);
    }

    [Fact]
    public void RestoreOriginalDesktop_RequiresTwoConfirmations()
    {
        var bundle = new FakeBundle();
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);

        var page = new SettingsPageViewModel(bundle.Services);
        page.RestoreOriginalDesktopCommand.Execute(null);

        Assert.Equal(2, bundle.Dialogs.Confirms.Count);
        Assert.Equal(1, bundle.Health.RestoreCount);
    }

    [Fact]
    public void RestoreOriginalDesktop_SecondConfirmationDeclined_DoesNothing()
    {
        var bundle = new FakeBundle();
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);
        bundle.Dialogs.ConfirmAnswers.Enqueue(false);

        var page = new SettingsPageViewModel(bundle.Services);
        page.RestoreOriginalDesktopCommand.Execute(null);

        Assert.Equal(0, bundle.Health.RestoreCount);
    }

    [Fact]
    public void CleanupLegacy_WithoutContract_OnlyReportsCount()
    {
        var bundle = new FakeBundle();
        string legacyFolder = Path.GetTempPath();
        bundle.Settings.Save(bundle.Settings.Current with { OriginalDesktopPath = legacyFolder });
        bundle.ShortcutScanner.Hits.Add(new ShortcutHit
        {
            LnkPath = Path.Combine(legacyFolder, "old.lnk"),
            FileName = "old.lnk",
            SourceRoot = legacyFolder
        });

        var page = new SettingsPageViewModel(bundle.Services);
        page.CleanupLegacyCommand.Execute(null);

        Assert.Equal(1, page.LegacyShortcutCount);
        Assert.NotEmpty(bundle.Dialogs.Infos);
        Assert.Contains(bundle.Dialogs.Infos, i => i.Message.Contains("只统计"));
    }

    [Fact]
    public void ChangeRoot_OpensWizard()
    {
        var bundle = new FakeBundle();
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);

        var page = new SettingsPageViewModel(bundle.Services);
        page.ChangeRootCommand.Execute(null);

        Assert.Equal(1, bundle.Windows.ShowWizardCount);
    }

    [Fact]
    public void PendingFields_AreDocumentedInsteadOfFakeToggles()
    {
        var bundle = new FakeBundle();
        var page = new SettingsPageViewModel(bundle.Services);

        Assert.Contains("启动时自动切换到上次桌面", page.PendingFieldsNote);
        Assert.Contains("开机后延迟出现悬浮球的秒数", page.PendingFieldsNote);
    }
}
