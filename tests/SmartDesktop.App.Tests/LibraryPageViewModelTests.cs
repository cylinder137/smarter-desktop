using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.App.ViewModels;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 快捷方式库页（DESIGN.md 6.3）：搜索、筛选、移除所选、更新链接库、进入页面对账。
/// </summary>
public sealed class LibraryPageViewModelTests
{
    private static LibraryItem Item(string id, string name, bool broken = false, bool removed = false) => new()
    {
        Id = id,
        DisplayName = name,
        FileName = name + ".lnk",
        TargetPath = $@"C:\Apps\{name}.exe",
        NormalizedTarget = $@"c:\apps\{name}.exe",
        IsBroken = broken,
        Removed = removed,
        AddedAt = DateTime.UtcNow,
        LastSeenAt = DateTime.UtcNow,
        SourcePaths = [$@"C:\Users\Test\Desktop\{name}.lnk"]
    };

    [Fact]
    public async Task Refresh_ShowsAllItemsIncludingRemoved()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam", removed: true));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        Assert.Equal(2, page.Items.Count);
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task Search_FiltersByNameAndTarget()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam"));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.SearchText = "steam";

        Assert.Single(page.Items);
        Assert.Equal("Steam", page.Items[0].DisplayName);
    }

    [Fact]
    public async Task Filter_Broken_ShowsOnlyBrokenItems()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam", broken: true));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.Filter = LibraryFilter.Broken;

        Assert.Single(page.Items);
        Assert.True(page.Items[0].IsBroken);
        Assert.Equal(1, page.BrokenCount);
    }

    [Fact]
    public async Task Filter_Common_UsesCommonItemIds()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam"));
        bundle.LibraryItems.TrySetCommon("b", true, out _);

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.Filter = LibraryFilter.Common;

        Assert.Single(page.Items);
        Assert.Equal("Steam", page.Items[0].DisplayName);
    }

    [Fact]
    public async Task RemoveSelected_MarksItemsRemoved()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));
        bundle.Library.Items.Add(Item("b", "Steam"));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        page.Items[0].IsSelected = true;
        await page.RemoveSelectedCommand.ExecuteAsync(null);

        Assert.True(bundle.Library.Items.Single(i => i.Id == "a").Removed);
        Assert.False(bundle.Library.Items.Single(i => i.Id == "b").Removed);
    }

    [Fact]
    public async Task UpdateLibrary_ScansDesktopsOriginalAndPublicDesktop()
    {
        var bundle = new FakeBundle();
        DesktopDefinition desktop = bundle.Desktops.Create("工作桌面");
        bundle.Settings.Save(bundle.Settings.Current with
        {
            RootPath = @"D:\SmartDesktop",
            OriginalDesktopPath = @"C:\Users\Test\Desktop"
        });

        var page = new LibraryPageViewModel(bundle.Services);
        await page.UpdateLibraryCommand.ExecuteAsync(null);

        Assert.Contains(desktop.Path, bundle.Library.LastScanRoots);
        Assert.Contains(@"C:\Users\Test\Desktop", bundle.Library.LastScanRoots);
        Assert.Contains(bundle.KnownFolders.PublicDesktopPath, bundle.Library.LastScanRoots);
        Assert.Single(bundle.Dialogs.Reports);
    }

    [Fact]
    public async Task UpdateLibrary_OffersRemovingBrokenItems()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome", broken: true));

        bundle.Library.NextUpdateReport = new LinkUpdateReport
        {
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow,
            Audit = new ReachabilityAudit
            {
                CheckedAt = DateTime.UtcNow,
                Items =
                [
                    new ReachabilityAuditItem
                    {
                        ItemId = "a",
                        DisplayName = "Chrome",
                        FileName = "Chrome.lnk",
                        LnkPath = @"D:\SmartDesktop\links\Chrome.lnk",
                        Reachability = Reachability.Broken(@"C:\Apps\Chrome.exe", "目标文件不存在")
                    }
                ]
            }
        };

        bundle.Dialogs.ConfirmAnswers.Enqueue(true);

        var page = new LibraryPageViewModel(bundle.Services);
        await page.UpdateLibraryCommand.ExecuteAsync(null);

        Assert.True(bundle.Library.Items.Single(i => i.Id == "a").Removed);
    }

    [Fact]
    public async Task Enter_RunsLightweightReconcile()
    {
        var bundle = new FakeBundle();

        var page = new LibraryPageViewModel(bundle.Services);
        await page.EnterAsync();

        Assert.Equal(1, bundle.LibraryItems.ReconcileCount);
    }

    [Fact]
    public async Task Enter_ReportsInconsistencyWithoutTouchingFiles()
    {
        var bundle = new FakeBundle();
        bundle.LibraryItems.NextReconcileReport = new LibraryReconcileReport
        {
            MissingItemIds = ["missing-id"],
            OrphanFileNames = ["stray.lnk"]
        };

        var page = new LibraryPageViewModel(bundle.Services);
        await page.EnterAsync();

        Assert.Single(bundle.Dialogs.Reports);
        Assert.Contains(bundle.Dialogs.Reports[0].Lines, l => l.Contains("stray.lnk"));
    }

    [Fact]
    public async Task AddToDesktop_AddsItemToChosenDesktop()
    {
        var bundle = new FakeBundle();
        DesktopDefinition desktop = bundle.Desktops.Create("工作桌面");
        bundle.Library.Items.Add(Item("a", "Chrome"));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        bundle.Dialogs.DesktopAnswers.Enqueue(desktop.Id);
        await page.AddToDesktopCommand.ExecuteAsync(page.Items[0]);

        Assert.Contains("a", bundle.Desktops.Desktops.Single(d => d.Id == desktop.Id).ShortcutIds);
    }

    [Fact]
    public async Task Rename_OnlyChangesDisplayName()
    {
        var bundle = new FakeBundle();
        bundle.Library.Items.Add(Item("a", "Chrome"));

        var page = new LibraryPageViewModel(bundle.Services);
        await page.RefreshAsync();

        bundle.Dialogs.InputAnswers.Enqueue("浏览器");
        await page.RenameItemCommand.ExecuteAsync(page.Items[0]);

        LibraryItem item = bundle.Library.Items.Single();
        Assert.Equal("浏览器", item.DisplayName);
        Assert.Equal(@"C:\Apps\Chrome.exe", item.TargetPath);
    }
}
