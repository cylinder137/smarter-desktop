using System.Text;
using System.Text.Json;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Storage;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Tests.Shortcuts;

namespace SmartDesktop.Core.Tests.Sync;

/// <summary>
/// <see cref="LibraryItemEditor"/> 的治理动作测试（任务书 §7.4 必测清单）。
/// </summary>
public sealed class LibraryItemEditorTests
{
    [Fact]
    public void Rename_ChangesFileNameAndDisplayName_KeepsIdAndTarget()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        h.Editor.Rename(item.Id, "Renamed");

        LibraryItem updated = Assert.Single(h.Library.GetItems());
        Assert.Equal("Renamed.lnk", updated.FileName);
        Assert.Equal("Renamed", updated.DisplayName);
        Assert.Equal(item.Id, updated.Id);
        Assert.Equal(item.TargetPath, updated.TargetPath);
        Assert.Equal(item.NormalizedTarget, updated.NormalizedTarget);
        Assert.True(File.Exists(dir.Combine("links", "Renamed.lnk")));
        Assert.False(File.Exists(dir.Combine("links", "App.lnk")));
    }

    [Fact]
    public void Rename_FileInUse_DoesNotChangeJson()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        string linksFile = dir.Combine("links", "App.lnk");
        using (File.Open(linksFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            h.Editor.Rename(item.Id, "Renamed");
        }

        LibraryItem updated = Assert.Single(h.Library.GetItems());
        Assert.Equal("App.lnk", updated.FileName);
        Assert.True(File.Exists(linksFile));
        Assert.False(File.Exists(dir.Combine("links", "Renamed.lnk")));
    }

    [Fact]
    public void Rename_FileNameConflict_IsMadeUnique()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string t1 = dir.Combine("a.exe");
        string t2 = dir.Combine("b.exe");
        File.WriteAllText(t1, "a");
        File.WriteAllText(t2, "b");
        LibraryItem item1 = AddItem(h.Library, dir, "Chrome.lnk", t1);
        LibraryItem item2 = AddItem(h.Library, dir, "Other.lnk", t2);

        h.Editor.Rename(item2.Id, "Chrome");

        IReadOnlyList<LibraryItem> items = h.Library.GetItems();
        Assert.Equal(2, items.Count);
        Assert.Equal(2, items.Select(i => i.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains(items, i => i.FileName == "Chrome.lnk");
        LibraryItem renamed = items.Single(i => i.Id == item2.Id);
        Assert.NotEqual("Chrome.lnk", renamed.FileName);
        Assert.StartsWith("Chrome", renamed.FileName);
        Assert.True(File.Exists(dir.Combine("links", renamed.FileName)));
    }

    [Fact]
    public void Rename_ItemDoesNotExist_DoesNotThrow()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);

        h.Editor.Rename("nonexistent-id", "Whatever");

        Assert.Empty(h.Library.GetItems());
    }

    [Fact]
    public void GetCommonItemIds_EmptyLibrary_ReturnsEmpty()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);

        IReadOnlySet<string> common = h.Editor.GetCommonItemIds();

        Assert.Empty(common);
    }

    [Fact]
    public void GetCommonItemIds_MissingIsCommonField_TreatedAsFalse()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);

        const string json =
            "{\"schemaVersion\":1,\"updatedAt\":\"2026-01-01T00:00:00Z\",\"items\":[" +
            "{\"id\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"displayName\":\"Old\",\"fileName\":\"Old.lnk\",\"removed\":false}]}";
        WriteLinksJson(dir, json);

        Assert.Empty(h.Editor.GetCommonItemIds());
        Assert.False(Assert.Single(h.Library.GetItems()).IsCommon);
    }

    [Fact]
    public void TrySetCommon_True_ElevationSuccess_WritesIsCommon()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        bool ok = h.Editor.TrySetCommon(item.Id, true, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(1, h.Elevation.CallCount);
        Assert.True(Assert.Single(h.Library.GetItems()).IsCommon);

        string payloadJson = File.ReadAllText(h.Elevation.LastPayloadPath!);
        ElevationPayload? payload = JsonSerializer.Deserialize<ElevationPayload>(payloadJson);
        ElevationOperation op = Assert.Single(payload!.Operations);
        Assert.Equal(ElevationOperationKinds.RestoreToPublicDesktop, op.Op);
        Assert.Equal(Path.Combine(dir.Root, "links", "App.lnk"), op.SourcePath);
        Assert.Equal("App.lnk", op.TargetName);
        Assert.Null(op.TargetDirectory);
        Assert.DoesNotContain("targetDirectory", payloadJson);
    }

    [Fact]
    public void TrySetCommon_True_ElevationFails_DoesNotWriteAndGivesError()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir, _ => new ElevationResult { IsSuccess = false, ErrorMessage = "写入公共桌面失败。" });
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        bool ok = h.Editor.TrySetCommon(item.Id, true, out string? error);

        Assert.False(ok);
        Assert.Equal("写入公共桌面失败。", error);
        Assert.False(Assert.Single(h.Library.GetItems()).IsCommon);
    }

    [Fact]
    public void TrySetCommon_True_ElevationCancelled_DoesNotWriteAndGivesError()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir, _ => new ElevationResult { IsSuccess = false, IsCancelled = true });
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        bool ok = h.Editor.TrySetCommon(item.Id, true, out string? error);

        Assert.False(ok);
        Assert.False(string.IsNullOrEmpty(error));
        Assert.False(Assert.Single(h.Library.GetItems()).IsCommon);
    }

    [Fact]
    public void TrySetCommon_True_PublicDesktopAlreadyHasFile_DoesNotElevate()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        File.WriteAllText(Path.Combine(h.KnownFolders.PublicDesktop, "App.lnk"), "existing");

        bool ok = h.Editor.TrySetCommon(item.Id, true, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(0, h.Elevation.CallCount);
        Assert.True(Assert.Single(h.Library.GetItems()).IsCommon);
    }

    [Fact]
    public void TrySetCommon_False_OnlyChangesFlag_NoElevation_FileUntouched()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        string publicFile = Path.Combine(h.KnownFolders.PublicDesktop, "App.lnk");
        File.WriteAllText(publicFile, "existing");

        Assert.True(h.Editor.TrySetCommon(item.Id, true, out _));
        Assert.Equal(0, h.Elevation.CallCount);

        bool ok = h.Editor.TrySetCommon(item.Id, false, out string? error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.False(Assert.Single(h.Library.GetItems()).IsCommon);
        Assert.Equal(0, h.Elevation.CallCount);
        Assert.True(File.Exists(publicFile));
    }

    [Fact]
    public void TryCreateShortcut_CreatesAndCanBeParsedBack()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");

        bool ok = h.Editor.TryCreateShortcut(target, "My App", out string? error);

        Assert.True(ok);
        Assert.Null(error);
        LibraryItem item = Assert.Single(h.Library.GetItems());
        Assert.Equal("My App.lnk", item.FileName);
        Assert.False(item.IsCommon);

        string linksLnk = dir.Combine("links", "My App.lnk");
        Assert.True(File.Exists(linksLnk));
        ShortcutInfo info = new ShortcutParser().Parse(linksLnk);
        Assert.Equal(target, info.TargetPath, ignoreCase: true);
    }

    [Fact]
    public void TryCreateShortcut_TargetDoesNotExist_ReturnsFalse()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);

        bool ok = h.Editor.TryCreateShortcut(dir.Combine("missing.exe"), "X", out string? error);

        Assert.False(ok);
        Assert.Equal("目标不存在。", error);
        Assert.Empty(h.Library.GetItems());
    }

    [Fact]
    public void TryCreateShortcut_DuplicateTarget_ReturnsFalse()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        AddItem(h.Library, dir, "App.lnk", target);

        bool ok = h.Editor.TryCreateShortcut(target, "App Copy", out string? error);

        Assert.False(ok);
        Assert.Equal("链接库里已经有指向这个位置的图标了。", error);
        Assert.Single(h.Library.GetItems());
    }

    [Fact]
    public void TryCreateShortcut_FileNameConflict_IsMadeUnique()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string t1 = dir.Combine("a.exe");
        string t2 = dir.Combine("b.exe");
        File.WriteAllText(t1, "a");
        File.WriteAllText(t2, "b");
        AddItem(h.Library, dir, "Tool.lnk", t1);

        bool ok = h.Editor.TryCreateShortcut(t2, "Tool", out string? error);

        Assert.True(ok);
        Assert.Null(error);
        IReadOnlyList<LibraryItem> items = h.Library.GetItems();
        Assert.Equal(2, items.Count);
        Assert.Equal(2, items.Select(i => i.FileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Reconcile_ReportsMissingOrphanAndCheckedCount()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem ok = AddItem(h.Library, dir, "App.lnk", target);

        LnkFixture.Create(dir.Combine("links"), "Orphan.lnk", target);

        string gone = dir.Combine("gone.exe");
        File.WriteAllText(gone, "x");
        LibraryItem missing = AddItem(h.Library, dir, "Gone.lnk", gone);
        File.Delete(dir.Combine("links", "Gone.lnk"));

        LibraryReconcileReport report = h.Editor.Reconcile();

        Assert.Equal(2, report.CheckedCount);
        Assert.Contains(missing.Id, report.MissingItemIds);
        Assert.DoesNotContain(ok.Id, report.MissingItemIds);
        Assert.Contains("Orphan.lnk", report.OrphanFileNames);
    }

    [Fact]
    public void Reconcile_OnlyMarksDoesNotDelete()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        LnkFixture.Create(dir.Combine("links"), "Orphan.lnk", target);
        File.Delete(dir.Combine("links", "App.lnk"));

        LibraryReconcileReport report = h.Editor.Reconcile();

        Assert.Contains(item.Id, report.MissingItemIds);
        Assert.Contains("Orphan.lnk", report.OrphanFileNames);
        // 孤儿只报告不删除。
        Assert.True(File.Exists(dir.Combine("links", "Orphan.lnk")));
        // 缺失条目只标记不删除。
        Assert.True(Assert.Single(h.Library.GetItems()).IsBroken);
    }

    [Fact]
    public void Reconcile_LinksDirectoryMissing_DoesNotThrow()
    {
        using var dir = new TempDirectory();
        EditorHarness h = CreateEditor(dir);
        string target = dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LibraryItem item = AddItem(h.Library, dir, "App.lnk", target);

        Directory.Delete(dir.Combine("links"), recursive: true);

        LibraryReconcileReport report = h.Editor.Reconcile();

        Assert.Empty(report.OrphanFileNames);
        Assert.Contains(item.Id, report.MissingItemIds);
        Assert.Equal(1, report.CheckedCount);
    }

    // ── 辅助 ────────────────────────────────────────────────────────────────

    private sealed record EditorHarness(
        LibraryItemEditor Editor,
        LibraryService Library,
        RecordingElevationService Elevation,
        StubKnownFolderService KnownFolders);

    private static EditorHarness CreateEditor(TempDirectory dir, Func<string, ElevationResult>? elevationHandler = null)
    {
        var store = new JsonStore();
        var links = new LibraryLinksStore(store, dir.Root);
        var parser = new ShortcutParser();
        var scanner = new ShortcutScanner(parser);
        var library = new LibraryService(links, parser, scanner);
        var elevation = new RecordingElevationService(elevationHandler ?? (_ => new ElevationResult { IsSuccess = true }));

        string publicDesktop = dir.Combine("public-desktop");
        Directory.CreateDirectory(publicDesktop);
        var knownFolders = new StubKnownFolderService(publicDesktop);

        var editor = new LibraryItemEditor(links, parser, elevation, knownFolders, library);
        return new EditorHarness(editor, library, elevation, knownFolders);
    }

    private static LibraryItem AddItem(LibraryService library, TempDirectory dir, string fileName, string targetPath)
    {
        string source = LnkFixture.Create(dir.Root, fileName, targetPath);
        var parser = new ShortcutParser();
        ShortcutInfo info = parser.Parse(source);
        string? normalized = parser.NormalizeTarget(info, source);

        var item = new LibraryItem
        {
            DisplayName = Path.GetFileNameWithoutExtension(fileName),
            FileName = fileName,
            TargetPath = info.TargetPath ?? targetPath,
            NormalizedTarget = normalized ?? string.Empty,
            Arguments = info.Arguments,
            WorkingDirectory = info.WorkingDirectory,
            Description = info.Description,
            IsFolder = info.IsFolder,
            IconPath = info.IconPath
        };

        return library.Upsert(item, source);
    }

    private static void WriteLinksJson(TempDirectory dir, string json)
    {
        string dataDir = dir.Combine(".smartsd");
        Directory.CreateDirectory(dataDir);
        File.WriteAllText(dir.Combine(".smartsd", "links.json"), json, Encoding.UTF8);
    }

    private sealed class RecordingElevationService : IElevationService
    {
        private readonly Func<string, ElevationResult> _handler;

        public RecordingElevationService(Func<string, ElevationResult> handler) => _handler = handler;

        public int CallCount { get; private set; }

        public string? LastPayloadPath { get; private set; }

        public Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct)
        {
            CallCount++;
            LastPayloadPath = payloadPath;
            return Task.FromResult(_handler(payloadPath));
        }
    }

    private sealed class StubKnownFolderService : IKnownFolderService
    {
        public StubKnownFolderService(string publicDesktop) => PublicDesktop = publicDesktop;

        public string PublicDesktop { get; }

        public string GetDesktopPath() => PublicDesktop;

        public string GetPublicDesktopPath() => PublicDesktop;

        public bool TrySetDesktopPath(string path, out string? error)
        {
            error = null;
            return true;
        }
    }
}
