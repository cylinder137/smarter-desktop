using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.App.ViewModels;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 桌面页（DESIGN.md 6.2）：指示条、切换、新建（默认沿用当前桌面清单）、删除、拖拽加入。
/// </summary>
public sealed class DesktopsPageViewModelTests
{
    private static LibraryItem Item(string id, string name) => new()
    {
        Id = id,
        DisplayName = name,
        FileName = name + ".lnk",
        TargetPath = $@"C:\Apps\{name}.exe",
        NormalizedTarget = $@"c:\apps\{name}.exe",
        AddedAt = DateTime.UtcNow,
        LastSeenAt = DateTime.UtcNow,
        SourcePaths = []
    };

    [Fact]
    public async Task Refresh_FillsRowsAndCurrentSummary()
    {
        var bundle = new FakeBundle();
        DesktopDefinition first = bundle.Desktops.Create("游戏桌面", ["a"]);
        bundle.Desktops.Create("工作桌面");
        bundle.Settings.Save(bundle.Settings.Current with { CurrentDesktopId = first.Id });

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();

        Assert.Equal(2, page.Rows.Count);
        Assert.Contains("游戏桌面", page.CurrentSummary);
        Assert.Contains("共 1 个图标", page.CurrentSummary);
        Assert.True(page.Rows[0].IsCurrent);
    }

    [Fact]
    public async Task Switch_ChangesCurrentDesktop()
    {
        var bundle = new FakeBundle();
        DesktopDefinition current = bundle.Desktops.Create("游戏桌面");
        DesktopDefinition target = bundle.Desktops.Create("工作桌面");
        bundle.Settings.Save(bundle.Settings.Current with { CurrentDesktopId = current.Id });

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.SelectedRow = page.Rows.Single(r => r.Id == target.Id);
        await page.SwitchCommand.ExecuteAsync(null);

        Assert.Equal(target.Id, bundle.Desktops.LastSwitchedId);
        Assert.Equal(target.Id, bundle.Settings.Current.CurrentDesktopId);
    }

    [Fact]
    public async Task Switch_Failure_ShowsErrorAndKeepsDesktop()
    {
        var bundle = new FakeBundle();
        DesktopDefinition current = bundle.Desktops.Create("游戏桌面");
        DesktopDefinition target = bundle.Desktops.Create("工作桌面");
        bundle.Settings.Save(bundle.Settings.Current with { CurrentDesktopId = current.Id });
        bundle.Desktops.SwitchResult = false;
        bundle.Desktops.SwitchError = "目标文件夹不见了";

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.SelectedRow = page.Rows.Single(r => r.Id == target.Id);
        await page.SwitchCommand.ExecuteAsync(null);

        Assert.Contains(bundle.Dialogs.Errors, e => e.Message.Contains("目标文件夹不见了"));
        Assert.Equal(current.Id, bundle.Settings.Current.CurrentDesktopId);
    }

    [Fact]
    public async Task Create_UsesCurrentDesktopShortcutsAndOpensLinkPicker()
    {
        var bundle = new FakeBundle();
        DesktopDefinition current = bundle.Desktops.Create("游戏桌面", ["a", "b"]);
        bundle.Settings.Save(bundle.Settings.Current with { CurrentDesktopId = current.Id });
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam"));
        bundle.Library.Items.Add(Item("c", "VSCode"));

        bundle.Dialogs.InputAnswers.Enqueue("工作桌面");
        bundle.Dialogs.LinkAnswers.Enqueue(["a", "c"]);

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();
        await page.CreateCommand.ExecuteAsync(null);

        DesktopDefinition created = bundle.Desktops.Desktops.Single(d => d.DisplayName == "工作桌面");

        // 6.2：创建时默认勾选当前桌面清单，随后弹出勾选面板并按用户选择落盘。
        Assert.Single(bundle.Dialogs.LinkRequests);
        Assert.Equal(["a", "c"], created.ShortcutIds);
    }

    [Fact]
    public async Task Delete_AsksTwiceAndPassesKeepFiles()
    {
        var bundle = new FakeBundle();
        DesktopDefinition target = bundle.Desktops.Create("工作桌面");

        bundle.Dialogs.ConfirmAnswers.Enqueue(true);
        bundle.Dialogs.ConfirmAnswers.Enqueue(true);

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();
        await page.DeleteCommand.ExecuteAsync(page.Rows.Single(r => r.Id == target.Id));

        Assert.Equal(2, bundle.Dialogs.Confirms.Count);
        Assert.Contains(bundle.Desktops.Deleted, d => d.Id == target.Id && d.KeepFiles);
    }

    [Fact]
    public async Task Delete_FilesDesktop_IsRefused()
    {
        var bundle = new FakeBundle();
        bundle.Desktops.Desktops.Add(new DesktopDefinition
        {
            Id = "d-files",
            DisplayName = "文件仓库",
            FolderName = "files",
            Path = @"D:\SmartDesktop\files",
            Kind = DesktopKind.Files
        });

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();
        await page.DeleteCommand.ExecuteAsync(page.Rows.Single(r => r.Id == "d-files"));

        Assert.Empty(bundle.Desktops.Deleted);
        Assert.NotEmpty(bundle.Dialogs.Warnings);
    }

    [Fact]
    public async Task DropLinksOnRow_AddsShortcutToDesktop()
    {
        var bundle = new FakeBundle();
        DesktopDefinition target = bundle.Desktops.Create("工作桌面");

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.DropLinksOnRow(target.Id, ["a", "b"]);

        DesktopDefinition updated = bundle.Desktops.Desktops.Single(d => d.Id == target.Id);
        Assert.Equal(["a", "b"], updated.ShortcutIds);
    }

    [Fact]
    public async Task SuggestNewDesktopName_SkipsUsedFolderNames()
    {
        var bundle = new FakeBundle();
        bundle.Desktops.Create("新建桌面1");

        var page = new DesktopsPageViewModel(bundle.Services);
        await page.RefreshAsync();

        bundle.Dialogs.InputAnswers.Enqueue("新建桌面2");
        await page.CreateCommand.ExecuteAsync(null);

        Assert.Equal("新建桌面2", bundle.Dialogs.Inputs[0].DefaultValue);
        Assert.Contains(bundle.Desktops.Desktops, d => d.DisplayName == "新建桌面2");
    }
}
