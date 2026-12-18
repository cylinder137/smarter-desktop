using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Desktops;
using SmartDesktop.Core.Migration;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Shortcuts;
using SmartDesktop.Core.Storage;
using SmartDesktop.Core.Sync;
using SmartDesktop.Core.Tests.Migration;
using SmartDesktop.Core.Tests.Shortcuts;

namespace SmartDesktop.Core.Tests.Desktops;

/// <summary>
/// <see cref="DesktopService"/> 的测试（DESIGN.md 5.3 / 5.6、ADR-12）。
/// </summary>
/// <remarks>
/// 全部场景在临时目录构造；系统桌面路径、Shell 刷新走假实现，
/// <strong>不会改动真实系统状态</strong>。
/// </remarks>
public sealed class DesktopServiceTests
{
    private sealed class Harness : IDisposable
    {
        internal Harness(TempDirectory dir)
        {
            Dir = dir;
            Root = dir.Combine("repo");
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(RepositoryLayout.GetLinksDirectory(Root));
            Directory.CreateDirectory(RepositoryLayout.GetFilesDirectory(Root));
            Directory.CreateDirectory(RepositoryLayout.GetDataDirectory(Root));

            Store = new JsonStore();
            Settings = new FakeSettingsStore(new AppSettings { RootPath = Root });
            Parser = new ShortcutParser();
            Library = new LibraryService(Store, Root, Parser, new ShortcutScanner(Parser));
            KnownFolders = new FakeKnownFolderService(dir.Combine("system-desktop"), dir.Combine("public-desktop"));
            Refresh = new FakeShellRefreshService();

            Service = new DesktopService(Store, Root, Settings, Library, Parser, KnownFolders, Refresh);
        }

        internal TempDirectory Dir { get; }

        internal string Root { get; }

        internal JsonStore Store { get; }

        internal FakeSettingsStore Settings { get; }

        internal ShortcutParser Parser { get; }

        internal LibraryService Library { get; }

        internal FakeKnownFolderService KnownFolders { get; }

        internal FakeShellRefreshService Refresh { get; }

        internal DesktopService Service { get; }

        /// <summary>登记一个链接库条目并返回它。</summary>
        internal LibraryItem SeedLibraryItem(string fileName, string targetPath)
        {
            string lnk = LnkFixture.Create(Dir.Combine("seed"), fileName, targetPath);
            ShortcutInfo info = Parser.Parse(lnk);
            string? normalized = Parser.NormalizeTarget(info, lnk);

            return Library.Upsert(new LibraryItem
            {
                DisplayName = Path.GetFileNameWithoutExtension(fileName),
                FileName = fileName,
                TargetPath = info.TargetPath ?? string.Empty,
                NormalizedTarget = normalized ?? string.Empty
            }, lnk);
        }

        public void Dispose() => Dir.Dispose();
    }

    [Fact]
    public void Create_按ADR12定名_目录名唯一()
    {
        using var harness = new Harness(new TempDirectory());

        DesktopDefinition first = harness.Service.Create("工作");
        DesktopDefinition second = harness.Service.Create("工作");
        DesktopDefinition third = harness.Service.Create("工作");

        // ADR-12：显示名允许重名，目录名必须唯一，冲突追加序号。
        Assert.Equal("工作", first.DisplayName);
        Assert.Equal("工作", second.DisplayName);
        Assert.Equal("工作", first.FolderName);
        Assert.Equal("工作 (2)", second.FolderName);
        Assert.Equal("工作 (3)", third.FolderName);
        Assert.True(Directory.Exists(first.Path));
        Assert.True(Directory.Exists(second.Path));
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Create_显示名为空_取最小可用的新建桌面n()
    {
        using var harness = new Harness(new TempDirectory());

        DesktopDefinition first = harness.Service.Create("   ");
        DesktopDefinition second = harness.Service.Create(string.Empty);

        Assert.Equal("新建桌面1", first.DisplayName);
        Assert.Equal("新建桌面2", second.DisplayName);
    }

    [Fact]
    public void Create_默认清单取当前桌面的链接()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem item = harness.SeedLibraryItem("App.lnk", harness.Dir.Combine("app.exe"));

        DesktopDefinition current = harness.Service.Create("当前", [item.Id]);
        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        DesktopDefinition created = harness.Service.Create("新桌面");

        Assert.Equal([item.Id], created.ShortcutIds);
    }

    [Fact]
    public void Rename_只改显示名不动目录名()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition created = harness.Service.Create("工作");

        harness.Service.Rename(created.Id, "工作改");

        DesktopDefinition reloaded = harness.Service.GetDesktops().Single(d => d.Id == created.Id);
        Assert.Equal("工作改", reloaded.DisplayName);
        Assert.Equal("工作", reloaded.FolderName);
        Assert.True(Directory.Exists(created.Path));
    }

    [Fact]
    public void Delete_先把该桌面独有的lnk备份进links()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作");

        string target = harness.Dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(desktop.Path, "OnlyHere.lnk", target);

        Assert.Empty(harness.Library.GetItems());

        harness.Service.Delete(desktop.Id, keepFiles: false);

        // AC-05：删除后其内全部 .lnk 在 links 中有备份。
        LibraryItem backedUp = harness.Library.GetItems().Single();
        Assert.Equal("OnlyHere.lnk", backedUp.FileName);
        Assert.True(File.Exists(Path.Combine(RepositoryLayout.GetLinksDirectory(harness.Root), "OnlyHere.lnk")));

        // 5.6 第 3 步：补入时记录来源路径。
        Assert.Contains(backedUp.SourcePaths, p =>
            string.Equals(p, Path.Combine(desktop.Path, "OnlyHere.lnk"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Delete_保留文件_归档到files同名子目录且不含lnk()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作桌面");

        string target = harness.Dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(desktop.Path, "App.lnk", target);
        File.WriteAllText(Path.Combine(desktop.Path, "笔记.txt"), "note");

        harness.Service.Delete(desktop.Id, keepFiles: true);

        string archive = Path.Combine(RepositoryLayout.GetFilesDirectory(harness.Root), "工作桌面");
        Assert.True(Directory.Exists(archive));
        Assert.True(File.Exists(Path.Combine(archive, "笔记.txt")));
        Assert.False(File.Exists(Path.Combine(archive, "App.lnk")));
        Assert.False(Directory.Exists(desktop.Path));
        Assert.DoesNotContain(harness.Service.GetDesktops(), d => d.Id == desktop.Id);
    }

    [Fact]
    public void Delete_归档目录已存在_加时间戳后缀()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作桌面");

        // 预先在 files 下占用同名目录。
        Directory.CreateDirectory(Path.Combine(RepositoryLayout.GetFilesDirectory(harness.Root), "工作桌面"));
        File.WriteAllText(Path.Combine(desktop.Path, "笔记.txt"), "note");

        harness.Service.Delete(desktop.Id, keepFiles: true);

        string filesDirectory = RepositoryLayout.GetFilesDirectory(harness.Root);
        string stamped = Directory.GetDirectories(filesDirectory)
            .Select(Path.GetFileName)
            .OfType<string>()
            .Single(name => name.StartsWith("工作桌面 (", StringComparison.Ordinal) && name.Contains('-'));

        Assert.Matches(@"^工作桌面 \(\d{8}-\d{6}\)$", stamped);
        Assert.True(File.Exists(Path.Combine(filesDirectory, stamped!, "笔记.txt")));
    }

    [Fact]
    public void Delete_不保留文件_删文件夹与JSON条目_链接库保留()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem shared = harness.SeedLibraryItem("Shared.lnk", harness.Dir.Combine("app.exe"));

        DesktopDefinition keep = harness.Service.Create("保留", [shared.Id]);
        DesktopDefinition drop = harness.Service.Create("删除", [shared.Id]);
        File.WriteAllText(Path.Combine(drop.Path, "笔记.txt"), "note");

        harness.Service.Delete(drop.Id, keepFiles: false);

        Assert.False(Directory.Exists(drop.Path));
        Assert.DoesNotContain(harness.Service.GetDesktops(), d => d.Id == drop.Id);
        Assert.Contains(harness.Service.GetDesktops(), d => d.Id == keep.Id);

        // 5.6 第 5 步：链接库条目保留。
        Assert.Contains(harness.Library.GetItems(), i => i.Id == shared.Id);
    }

    [Fact]
    public void Delete_文件仓库桌面_拒绝删除()
    {
        using var harness = new Harness(new TempDirectory());

        var filesDesktop = new DesktopDefinition
        {
            Id = "d-9999",
            DisplayName = RepositoryLayout.FilesDesktopDisplayName,
            FolderName = RepositoryLayout.FilesDirectoryName,
            Path = RepositoryLayout.GetFilesDirectory(harness.Root),
            Kind = DesktopKind.Files
        };

        harness.Store.Save(
            RepositoryLayout.GetDesktopsFilePath(harness.Root),
            new DesktopCatalogDocument { Desktops = [filesDesktop] });

        Assert.Throws<InvalidOperationException>(() => harness.Service.Delete(filesDesktop.Id, keepFiles: true));
        Assert.True(Directory.Exists(filesDesktop.Path));
    }

    [Fact]
    public void Delete_当前桌面被删_切到默认桌面()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("当前");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        harness.Service.Delete(current.Id, keepFiles: false);

        Assert.Equal(defaultDesktop.Id, harness.Settings.Current.CurrentDesktopId);
        Assert.Equal(defaultDesktop.Path, harness.KnownFolders.LastSetPath);
    }

    [Fact]
    public void Delete_当前桌面_先切换成功再删目录()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("当前");
        File.WriteAllText(Path.Combine(current.Path, "笔记.txt"), "note");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        // 审查修复：切换到备用桌面时，被删桌面目录必须**仍然存在**（先切换、后删除）。
        bool? targetExistedAtSwitch = null;
        harness.KnownFolders.BeforeSetDesktopPath = path =>
        {
            if (string.Equals(path, defaultDesktop.Path, StringComparison.OrdinalIgnoreCase))
            {
                targetExistedAtSwitch = Directory.Exists(current.Path);
            }
        };

        harness.Service.Delete(current.Id, keepFiles: false);

        Assert.True(targetExistedAtSwitch);
        Assert.False(Directory.Exists(current.Path));

        // 两个 currentDesktopId 都已指向备用桌面（重新读取，验证没有被旧快照覆盖）。
        Assert.Equal(defaultDesktop.Id, harness.Settings.Current.CurrentDesktopId);
        DesktopCatalogDocument document = harness.Store
            .Load<DesktopCatalogDocument>(RepositoryLayout.GetDesktopsFilePath(harness.Root)).Value;
        Assert.Equal(defaultDesktop.Id, document.CurrentDesktopId);
        Assert.DoesNotContain(document.Desktops, d => d.Id == current.Id);
    }

    [Fact]
    public void Delete_当前桌面切换失败_中止删除且原状全部保留()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("当前");
        string note = Path.Combine(current.Path, "笔记.txt");
        File.WriteAllText(note, "note");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        // 让切换到备用桌面在 5.3 第 3 步失败。
        harness.KnownFolders.FailNextSet = true;

        IOException ex = Assert.Throws<IOException>(() => harness.Service.Delete(current.Id, keepFiles: false));

        Assert.Contains("已中止删除", ex.Message);

        // 旧目录、其中的文件、JSON 条目与设置全部保持原样。
        Assert.True(Directory.Exists(current.Path));
        Assert.True(File.Exists(note));
        Assert.Contains(harness.Service.GetDesktops(), d => d.Id == current.Id);
        Assert.Equal(current.Id, harness.Settings.Current.CurrentDesktopId);

        // 系统桌面路径没有被留在一个已删除的目录上（SwitchTo 内部已回滚）。
        Assert.Equal(harness.KnownFolders.GetDesktopPath(), harness.KnownFolders.LastSetPath);
        Assert.True(Directory.Exists(defaultDesktop.Path));
    }

    [Fact]
    public void Delete_keepFiles为true且切换失败_文件仍在原桌面且未进files()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("当前");

        string target = harness.Dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(current.Path, "App.lnk", target);
        string note = Path.Combine(current.Path, "笔记.txt");
        File.WriteAllText(note, "note");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        // 让切换到备用桌面在 5.3 第 3 步失败。
        harness.KnownFolders.FailNextSet = true;

        IOException ex = Assert.Throws<IOException>(() => harness.Service.Delete(current.Id, keepFiles: true));

        Assert.Contains("已中止删除", ex.Message);

        // 审查修复：切换前置到所有变更动作之前 → 切换失败时待删桌面零改动。
        Assert.True(Directory.Exists(current.Path));
        Assert.True(File.Exists(note));
        Assert.Equal("note", File.ReadAllText(note));
        Assert.True(File.Exists(Path.Combine(current.Path, "App.lnk")));

        // 归档没有发生：files 下不得出现归档子目录。
        string filesDirectory = RepositoryLayout.GetFilesDirectory(harness.Root);
        Assert.Empty(Directory.GetDirectories(filesDirectory));
        Assert.Empty(Directory.GetFiles(filesDirectory));

        // 备份也没有发生：切换之前不做任何变更动作，links 里不得出现新副本。
        Assert.Empty(harness.Library.GetItems());
        Assert.Empty(Directory.GetFiles(RepositoryLayout.GetLinksDirectory(harness.Root)));

        Assert.Contains(harness.Service.GetDesktops(), d => d.Id == current.Id);
        Assert.Equal(current.Id, harness.Settings.Current.CurrentDesktopId);
        Assert.True(Directory.Exists(defaultDesktop.Path));
    }

    [Fact]
    public void Delete_keepFiles为true且当前桌面_切换成功后归档并删除()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("工作桌面");

        string target = harness.Dir.Combine("app.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(current.Path, "App.lnk", target);
        File.WriteAllText(Path.Combine(current.Path, "笔记.txt"), "note");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        harness.Service.Delete(current.Id, keepFiles: true);

        // 切换成功 → 归档 → 删除，全部按新顺序走完。
        Assert.Equal(defaultDesktop.Id, harness.Settings.Current.CurrentDesktopId);
        Assert.False(Directory.Exists(current.Path));
        Assert.DoesNotContain(harness.Service.GetDesktops(), d => d.Id == current.Id);

        string archive = Path.Combine(RepositoryLayout.GetFilesDirectory(harness.Root), "工作桌面");
        Assert.True(File.Exists(Path.Combine(archive, "笔记.txt")));
        Assert.False(File.Exists(Path.Combine(archive, "App.lnk")));
        Assert.True(File.Exists(Path.Combine(RepositoryLayout.GetLinksDirectory(harness.Root), "App.lnk")));
    }

    [Fact]
    public void Delete_切换成功后归档失败_中止删除且待删桌面保留()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition defaultDesktop = harness.Service.Create(RepositoryLayout.DefaultDesktopDisplayName);
        DesktopDefinition current = harness.Service.Create("工作桌面");

        string locked = Path.Combine(current.Path, "占用.txt");
        File.WriteAllText(locked, "locked");
        File.WriteAllText(Path.Combine(current.Path, "笔记.txt"), "note");

        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = current.Id });

        IOException ex;
        using (FileStream _ = File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            ex = Assert.Throws<IOException>(() => harness.Service.Delete(current.Id, keepFiles: true));
        }

        Assert.Contains("已中止删除", ex.Message);

        // 切换之后的失败：待删桌面目录与 JSON 条目必须保留，绝不删。
        Assert.True(Directory.Exists(current.Path));
        Assert.True(File.Exists(locked));
        Assert.Contains(harness.Service.GetDesktops(), d => d.Id == current.Id);

        // 当前桌面已切到备用桌面 —— 有效且安全的状态，异常消息里已写明。
        Assert.Equal(defaultDesktop.Id, harness.Settings.Current.CurrentDesktopId);
        Assert.True(Directory.Exists(defaultDesktop.Path));
    }

    [Fact]
    public void Delete_最后一个桌面_中止删除()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition only = harness.Service.Create("唯一");
        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = only.Id });

        Assert.Throws<InvalidOperationException>(() => harness.Service.Delete(only.Id, keepFiles: false));

        Assert.True(Directory.Exists(only.Path));
        Assert.Contains(harness.Service.GetDesktops(), d => d.Id == only.Id);
    }

    [Fact]
    public void SwitchTo_校验失败_不改动系统()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作");
        Directory.Delete(desktop.Path, recursive: true);

        bool ok = harness.Service.SwitchTo(desktop.Id, out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Equal(0, harness.KnownFolders.SetCallCount);
        Assert.Empty(harness.Refresh.Calls);
    }

    [Fact]
    public void SwitchTo_成功后同步lnk并更新两个currentDesktopId()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem item = harness.SeedLibraryItem("App.lnk", harness.Dir.Combine("app.exe"));
        DesktopDefinition desktop = harness.Service.Create("工作", [item.Id]);

        bool ok = harness.Service.SwitchTo(desktop.Id, out string? error);

        Assert.True(ok);
        Assert.Null(error);

        // 5.3 第 2 步：同步后目录 .lnk 与清单一致。
        Assert.True(File.Exists(Path.Combine(desktop.Path, "App.lnk")));

        // 5.3 第 3 步：改桌面路径；第 4 步：刷新 Shell（不重启 explorer）。
        Assert.Equal(desktop.Path, harness.KnownFolders.LastSetPath);
        Assert.Contains("NotifyAssociationsChanged", harness.Refresh.Calls);

        // 5.3 第 5 步：两个 currentDesktopId 都被更新。
        Assert.Equal(desktop.Id, harness.Settings.Current.CurrentDesktopId);
        DesktopCatalogDocument document = harness.Store
            .Load<DesktopCatalogDocument>(RepositoryLayout.GetDesktopsFilePath(harness.Root)).Value;
        Assert.Equal(desktop.Id, document.CurrentDesktopId);
    }

    [Fact]
    public void SwitchTo_第三步失败_回滚且不更新currentDesktopId()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作");
        harness.KnownFolders.FailNextSet = true;

        bool ok = harness.Service.SwitchTo(desktop.Id, out string? error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Null(harness.Settings.Current.CurrentDesktopId);
    }

    [Fact]
    public void SwitchTo_第四步刷新失败_回滚桌面路径()
    {
        using var harness = new Harness(new TempDirectory());
        DesktopDefinition desktop = harness.Service.Create("工作");
        harness.Refresh.ThrowOnNotify = true;

        bool ok = harness.Service.SwitchTo(desktop.Id, out string? error);

        Assert.False(ok);
        Assert.NotNull(error);

        // 5.3 第 6 步：把桌面路径改回切换前的值。
        Assert.Equal(2, harness.KnownFolders.SetCallCount);
        Assert.Equal(harness.KnownFolders.GetDesktopPath(), harness.KnownFolders.LastSetPath);
        Assert.Null(harness.Settings.Current.CurrentDesktopId);
    }

    [Fact]
    public void SwitchTo_普通文件永不被同步删除()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem item = harness.SeedLibraryItem("App.lnk", harness.Dir.Combine("app.exe"));
        DesktopDefinition desktop = harness.Service.Create("工作", [item.Id]);

        // 桌面目录里既有清单外的 .lnk，也有用户自己放的普通文件。
        string target = harness.Dir.Combine("other.exe");
        File.WriteAllText(target, "payload");
        LnkFixture.Create(desktop.Path, "Stray.lnk", target);
        string regularFile = Path.Combine(desktop.Path, "笔记.txt");
        File.WriteAllText(regularFile, "keep me");

        bool ok = harness.Service.SwitchTo(desktop.Id, out _);

        Assert.True(ok);
        Assert.True(File.Exists(Path.Combine(desktop.Path, "App.lnk")));
        Assert.False(File.Exists(Path.Combine(desktop.Path, "Stray.lnk")));

        // 5.3 关键约束：普通文件永远不被自动删除。
        Assert.True(File.Exists(regularFile));
        Assert.Equal("keep me", File.ReadAllText(regularFile));
    }

    [Fact]
    public void SetShortcutIds_写清单并落盘()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem first = harness.SeedLibraryItem("A.lnk", harness.Dir.Combine("a.exe"));
        LibraryItem second = harness.SeedLibraryItem("B.lnk", harness.Dir.Combine("b.exe"));
        DesktopDefinition desktop = harness.Service.Create("工作");

        harness.Service.SetShortcutIds(desktop.Id, [first.Id, second.Id]);

        DesktopDefinition reloaded = harness.Service.GetDesktops().Single(d => d.Id == desktop.Id);
        Assert.Equal([first.Id, second.Id], reloaded.ShortcutIds);
    }

    [Fact]
    public void AddShortcuts_幂等且当前桌面立即同步()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem first = harness.SeedLibraryItem("App.lnk", harness.Dir.Combine("app.exe"));
        LibraryItem second = harness.SeedLibraryItem("Other.lnk", harness.Dir.Combine("other.exe"));
        DesktopDefinition desktop = harness.Service.Create("工作");
        harness.Settings.Save(harness.Settings.Current with { CurrentDesktopId = desktop.Id });

        // ADR-18 §3：冻结签名为批量 AddShortcuts(string, IReadOnlyCollection<string>)。
        harness.Service.AddShortcuts(desktop.Id, [first.Id]);
        harness.Service.AddShortcuts(desktop.Id, [first.Id, second.Id, first.Id]);

        DesktopDefinition reloaded = harness.Service.GetDesktops().Single(d => d.Id == desktop.Id);
        Assert.Equal([first.Id, second.Id], reloaded.ShortcutIds);

        // 2.3 治理流：变更归属后若当前桌面受影响则立即同步一次。
        Assert.True(File.Exists(Path.Combine(desktop.Path, "App.lnk")));
        Assert.True(File.Exists(Path.Combine(desktop.Path, "Other.lnk")));
    }

    [Fact]
    public void GetDesktops_desktopsjson缺失_返回空列表()
    {
        using var harness = new Harness(new TempDirectory());

        Assert.Empty(harness.Service.GetDesktops());
    }

    [Fact]
    public void Files桌面_快捷方式只写根目录_归档进子目录()
    {
        using var harness = new Harness(new TempDirectory());
        LibraryItem item = harness.SeedLibraryItem("App.lnk", harness.Dir.Combine("app.exe"));

        var filesDesktop = new DesktopDefinition
        {
            Id = "d-0002",
            DisplayName = RepositoryLayout.FilesDesktopDisplayName,
            FolderName = RepositoryLayout.FilesDirectoryName,
            Path = RepositoryLayout.GetFilesDirectory(harness.Root),
            Kind = DesktopKind.Files,
            ShortcutIds = [item.Id]
        };

        harness.Store.Save(
            RepositoryLayout.GetDesktopsFilePath(harness.Root),
            new DesktopCatalogDocument { Desktops = [filesDesktop] });

        bool ok = harness.Service.SwitchTo(filesDesktop.Id, out _);

        // 7.4：快捷方式同步只写 files 根目录。
        Assert.True(ok);
        Assert.True(File.Exists(Path.Combine(filesDesktop.Path, "App.lnk")));

        // 归档目录不受同步影响。
        string archive = Path.Combine(filesDesktop.Path, "工作桌面");
        Directory.CreateDirectory(archive);
        File.WriteAllText(Path.Combine(archive, "笔记.txt"), "note");

        harness.Service.SwitchTo(filesDesktop.Id, out _);

        Assert.True(File.Exists(Path.Combine(archive, "笔记.txt")));
        Assert.False(File.Exists(Path.Combine(archive, "App.lnk")));
    }
}
