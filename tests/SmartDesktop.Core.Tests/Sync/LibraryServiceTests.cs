using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Storage;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Tests.Shortcuts;

namespace SmartDesktop.Core.Tests.Sync;

/// <summary>
/// <see cref="LibraryService"/> 的去重、removed 语义、更新报告与可达性核验测试。
/// </summary>
public sealed class LibraryServiceTests
{
    private static LibraryService CreateService(TempDirectory dir)
    {
        var store = new JsonStore();
        var parser = new ShortcutParser();
        var scanner = new ShortcutScanner(parser);
        return new LibraryService(store, dir.Root, parser, scanner);
    }

    private static LibraryItem BuildItem(ShortcutParser parser, string lnkPath)
    {
        ShortcutInfo info = parser.Parse(lnkPath);
        string normalized = parser.NormalizeTarget(info, lnkPath)!;
        return new LibraryItem
        {
            DisplayName = Path.GetFileNameWithoutExtension(lnkPath),
            FileName = Path.GetFileName(lnkPath),
            TargetPath = info.TargetPath ?? string.Empty,
            NormalizedTarget = normalized,
            Arguments = info.Arguments,
            WorkingDirectory = info.WorkingDirectory,
            Description = info.Description,
            IsFolder = info.IsFolder,
            IconPath = info.IconPath
        };
    }

    [Fact]
    public void Upsert_NewItem_CopiesIntoLinksAndPersists()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);
        var parser = new ShortcutParser();

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        string source = LnkFixture.Create(dir.Root, "App.lnk", target);

        LibraryItem saved = service.Upsert(BuildItem(parser, source), source);

        Assert.NotNull(saved);
        Assert.Equal(LinkId.FromNormalizedTarget(target.ToLowerInvariant()), saved.Id);
        Assert.True(File.Exists(dir.Combine("links", "App.lnk")));
        Assert.Single(service.GetItems());
    }

    [Fact]
    public void Upsert_SameTarget_DedupsById()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);
        var parser = new ShortcutParser();

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        string source1 = LnkFixture.Create(dir.Root, "App.lnk", target);
        string source2 = LnkFixture.Create(dir.Root, "App-2.lnk", target);

        service.Upsert(BuildItem(parser, source1), source1);
        service.Upsert(BuildItem(parser, source2), source2);

        Assert.Single(service.GetItems());
    }

    [Fact]
    public void UpdateLibrary_SameNameDifferentTarget_GetsDistinctFileNames()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);

        string src1 = dir.Combine("src1");
        string src2 = dir.Combine("src2");
        string target1 = dir.Combine("chrome1.exe");
        string target2 = dir.Combine("chrome2.exe");
        File.WriteAllText(target1, "1");
        File.WriteAllText(target2, "2");
        LnkFixture.Create(src1, "chrome.lnk", target1);
        LnkFixture.Create(src2, "chrome.lnk", target2);

        LinkUpdateReport report = service.UpdateLibrary([src1, src2], CancellationToken.None);

        Assert.Equal(2, report.AddedCount);
        IReadOnlyList<LibraryItem> items = service.GetItems();
        Assert.Equal(2, items.Count);
        Assert.Equal(2, items.Select(i => i.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(2, items.Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void UpdateLibrary_RemovedItem_IsNotBackfilled()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);

        string src = dir.Combine("src");
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(src, "App.lnk", target);

        LinkUpdateReport first = service.UpdateLibrary([src], CancellationToken.None);
        Assert.Equal(1, first.AddedCount);
        LibraryItem item = Assert.Single(service.GetItems());

        service.SetRemoved(item.Id, true);

        LinkUpdateReport second = service.UpdateLibrary([src], CancellationToken.None);
        Assert.Equal(0, second.AddedCount);
        Assert.Equal(1, second.IgnoredCount);

        LibraryItem removedItem = Assert.Single(service.GetItems(includeRemoved: true));
        Assert.True(removedItem.Removed);
    }

    [Fact]
    public void UpdateLibrary_TakesLatestSource()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);

        string src = dir.Combine("src");
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");

        // 阶段一：入库旧来源。
        string older = LnkFixture.Create(src, "App.lnk", target, arguments: "--old");
        File.SetLastWriteTimeUtc(older, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        LinkUpdateReport first = service.UpdateLibrary([src], CancellationToken.None);
        Assert.Equal(1, first.AddedCount);

        LibraryItem item = Assert.Single(service.GetItems());
        string linksCopy = dir.Combine("links", item.FileName);
        File.SetLastWriteTimeUtc(linksCopy, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        // 阶段二：出现更新的同目标来源（4.4 取最新）。
        string newer = LnkFixture.Create(src, "App-2.lnk", target, arguments: "--new");
        File.SetLastWriteTimeUtc(newer, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        LinkUpdateReport second = service.UpdateLibrary([src], CancellationToken.None);

        Assert.Equal(1, second.UpdatedCount);
        LibraryItem updated = Assert.Single(service.GetItems());
        Assert.Equal("--new", updated.Arguments);
        Assert.Equal("--new", new ShortcutParser().Parse(linksCopy).Arguments);
    }

    [Fact]
    public void AuditReachability_ClassifiesBrokenAndUnc()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);
        var parser = new ShortcutParser();

        string brokenTarget = dir.Combine("missing.exe");
        string source1 = LnkFixture.Create(dir.Root, "Broken.lnk", brokenTarget);
        service.Upsert(BuildItem(parser, source1), source1);

        string uncSource = LnkFixture.Create(dir.Root, "Unc.lnk", @"\\server\share\file.exe");
        service.Upsert(BuildItem(parser, uncSource), uncSource);

        ReachabilityAudit audit = service.AuditReachability(CancellationToken.None);

        Assert.Equal(1, audit.BrokenCount);
        Assert.Equal(1, audit.UncheckedCount);
    }

    [Fact]
    public void AuditReachability_MissingLnkCopy_MarksIsBroken()
    {
        using var dir = new TempDirectory();
        LibraryService service = CreateService(dir);
        var parser = new ShortcutParser();

        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        string source = LnkFixture.Create(dir.Root, "App.lnk", target);
        LibraryItem saved = service.Upsert(BuildItem(parser, source), source);

        // 直接删除 links 里的副本，模拟 7.2.5 的「元数据与投影分离」。
        File.Delete(dir.Combine("links", saved.FileName));

        ReachabilityAudit audit = service.AuditReachability(CancellationToken.None);

        LibraryItem item = Assert.Single(service.GetItems());
        Assert.True(item.IsBroken);
        Assert.Equal(1, audit.BrokenCount);
    }
}
