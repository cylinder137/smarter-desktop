using System.Text;
using System.Text.Json.Nodes;
using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// <see cref="JsonStore"/> 的读写、原子性、异常路径与并发测试（DESIGN.md 3.5 / 第 10 章）。
/// </summary>
public sealed class JsonStoreTests
{
    private static readonly DateTime SampleTime = new(2026, 12, 18, 8, 0, 0, DateTimeKind.Utc);

    private static LinkLibraryDocument CreateDocument(string marker = "c:\\program files\\google\\chrome\\application\\chrome.exe") => new()
    {
        UpdatedAt = SampleTime,
        Items =
        [
            new LibraryItem
            {
                Id = LinkId.FromNormalizedTarget(marker),
                DisplayName = "Google Chrome",
                FileName = "Google Chrome.lnk",
                TargetPath = @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                NormalizedTarget = marker,
                Arguments = "--incognito",
                WorkingDirectory = @"C:\Program Files\Google\Chrome\Application",
                Description = "浏览器",
                IsFolder = false,
                IconPath = null,
                Removed = false,
                IsBroken = false,
                AddedAt = new DateTime(2026, 12, 18, 7, 50, 0, DateTimeKind.Utc),
                LastSeenAt = SampleTime,
                SourcePaths =
                [
                    @"C:\Users\Public\Desktop\Google Chrome.lnk",
                    @"D:\SmartDesktop\默认桌面\Google Chrome.lnk"
                ]
            }
        ]
    };

    [Fact]
    public void Save_ThenLoad_PreservesAllFields()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        store.Save(path, CreateDocument());
        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
        Assert.True(result.HasData);
        Assert.Equal(SchemaVersions.Current, result.Value.SchemaVersion);
        Assert.Equal(SampleTime, result.Value.UpdatedAt);

        LibraryItem item = Assert.Single(result.Value.Items);
        Assert.Equal(LinkId.FromNormalizedTarget(@"c:\program files\google\chrome\application\chrome.exe"), item.Id);
        Assert.Equal("Google Chrome", item.DisplayName);
        Assert.Equal("Google Chrome.lnk", item.FileName);
        Assert.Equal(@"C:\Program Files\Google\Chrome\Application\chrome.exe", item.TargetPath);
        Assert.Equal(@"c:\program files\google\chrome\application\chrome.exe", item.NormalizedTarget);
        Assert.Equal("--incognito", item.Arguments);
        Assert.Equal(@"C:\Program Files\Google\Chrome\Application", item.WorkingDirectory);
        Assert.Equal("浏览器", item.Description);
        Assert.False(item.IsFolder);
        Assert.Null(item.IconPath);
        Assert.False(item.Removed);
        Assert.False(item.IsBroken);
        Assert.Equal(new DateTime(2026, 12, 18, 7, 50, 0, DateTimeKind.Utc), item.AddedAt);
        Assert.Equal(SampleTime, item.LastSeenAt);
        Assert.Equal(2, item.SourcePaths.Count);
    }

    [Fact]
    public void Save_WritesUtf8WithoutBomAndLfNewlines()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        store.Save(path, CreateDocument());

        byte[] bytes = File.ReadAllBytes(path);
        bool hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        Assert.False(hasBom, "落盘文件不应包含 UTF-8 BOM");

        string text = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("\r", text);
        Assert.Contains("\n", text);
    }

    [Fact]
    public void Save_StampsCurrentSchemaVersion()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        LinkLibraryDocument document = CreateDocument() with { SchemaVersion = 42 };
        store.Save(path, document);

        Assert.Equal(SchemaVersions.Current, document.SchemaVersion);
        Assert.Contains("\"schemaVersion\": 1", dir.ReadAllText("links.json"));
    }

    [Fact]
    public void Save_CreatesMissingDirectoryAndLeavesNoTempFile()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine(".smartsd", "nested", "links.json");

        store.Save(path, CreateDocument());

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Save_OverExistingFile_KeepsPreviousVersionAsBackup()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        store.Save(path, CreateDocument("first-target"));
        Assert.False(File.Exists(path + ".bak"));

        store.Save(path, CreateDocument("second-target"));

        Assert.True(File.Exists(path + ".bak"));
        Assert.Contains("first-target", File.ReadAllText(path + ".bak"));
        Assert.Contains("second-target", File.ReadAllText(path));
    }

    [Fact]
    public void Load_MissingFile_ReturnsMissingAndDefault()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(dir.Combine("links.json"));

        Assert.Equal(JsonLoadStatus.Missing, result.Status);
        Assert.False(result.HasData);
        Assert.Empty(result.Value.Items);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Load_CorruptFileWithoutBackup_QuarantinesAndReturnsDefault()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", "{ 这不是合法 JSON");

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Corrupted, result.Status);
        Assert.NotNull(result.Error);
        Assert.NotNull(result.QuarantinePath);
        Assert.True(File.Exists(result.QuarantinePath));
        Assert.False(File.Exists(path));
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public void Load_CorruptFile_RecoversFromBackup()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        store.Save(path, CreateDocument("first-target"));
        store.Save(path, CreateDocument("second-target"));
        File.WriteAllText(path, "{ 损坏", new UTF8Encoding(false));

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.RecoveredFromBackup, result.Status);
        Assert.True(result.HasData);
        Assert.NotNull(result.QuarantinePath);
        Assert.Equal("first-target", Assert.Single(result.Value.Items).NormalizedTarget);
    }

    [Fact]
    public void Load_EmptyFile_IsTreatedAsCorrupt()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", string.Empty);

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Corrupted, result.Status);
    }

    [Fact]
    public void Load_NewerSchemaVersion_ReturnsUnsupportedAndKeepsFile()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", """{ "schemaVersion": 99, "items": [] }""");

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.UnsupportedVersion, result.Status);
        Assert.NotNull(result.Error);
        Assert.True(File.Exists(path), "版本不受支持时不应隔离或改写原文件");
    }

    [Fact]
    public void Load_MissingSchemaVersion_ReturnsUnsupported()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", """{ "items": [] }""");

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.UnsupportedVersion, result.Status);
    }

    [Fact]
    public void Load_OlderSchemaVersion_UpgradesThroughMigratorChain()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore(migrator: new SchemaMigratorChain([new RenameDisplayNameMigrator(0, 1)]));
        string path = dir.WriteAllText(
            "links.json",
            """
            {
              "schemaVersion": 0,
              "updatedAt": "2026-12-18T08:00:00Z",
              "items": [ { "id": "abc", "displayName": "旧名称", "fileName": "a.lnk" } ]
            }
            """);

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
        Assert.Equal(SchemaVersions.Current, result.Value.SchemaVersion);
        Assert.Equal("MIGRATED", Assert.Single(result.Value.Items).DisplayName);
    }

    [Fact]
    public void Load_OlderSchemaVersionWithoutMigrator_ReturnsUnsupported()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.WriteAllText("links.json", """{ "schemaVersion": 0, "items": [] }""");

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.UnsupportedVersion, result.Status);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Load_ToleratesBomCommentsAndTrailingCommas()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");
        File.WriteAllText(
            path,
            """
            {
              // 手工编辑留下的注释
              "schemaVersion": 1,
              "items": [],
            }
            """,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
    }

    [Fact]
    public async Task SaveAsync_ConcurrentWrites_KeepFileValid()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        Task[] writes = Enumerable.Range(0, 24)
            .Select(i => store.SaveAsync(path, CreateDocument($"target-{i}")))
            .ToArray();
        await Task.WhenAll(writes);

        JsonLoadResult<LinkLibraryDocument> result = store.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
        Assert.StartsWith("target-", Assert.Single(result.Value.Items).NormalizedTarget);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public async Task Save_ConcurrentWritesFromDistinctStoreInstances_AreSerialized()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("links.json");

        Task[] writes = Enumerable.Range(0, 4)
            .Select(storeIndex => Task.Run(() =>
            {
                var store = new JsonStore();
                for (int i = 0; i < 10; i++)
                {
                    store.Save(path, CreateDocument($"store{storeIndex}-write{i}"));
                }
            }))
            .ToArray();
        await Task.WhenAll(writes);

        var reader = new JsonStore();
        JsonLoadResult<LinkLibraryDocument> result = reader.Load<LinkLibraryDocument>(path);

        Assert.Equal(JsonLoadStatus.Loaded, result.Status);
        Assert.Contains("store", Assert.Single(result.Value.Items).NormalizedTarget);
    }

    [Fact]
    public async Task Load_DuringConcurrentWrites_NeverSeesTornFile()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        string path = dir.Combine("links.json");

        Task writer = Task.Run(() =>
        {
            for (int i = 0; i < 40; i++)
            {
                store.Save(path, CreateDocument($"writer-{i}"));
            }
        });

        Task<JsonLoadStatus[]> reader = Task.Run(() =>
        {
            var statuses = new List<JsonLoadStatus>();
            for (int i = 0; i < 40; i++)
            {
                statuses.Add(store.Load<LinkLibraryDocument>(path).Status);
            }

            return statuses.ToArray();
        });

        await Task.WhenAll(writer, reader);

        JsonLoadStatus[] statuses = await reader;
        Assert.All(statuses, status => Assert.True(
            status is JsonLoadStatus.Loaded or JsonLoadStatus.Missing,
            $"并发读取不应出现损坏状态，实际为 {status}"));
    }

    [Fact]
    public void Save_WhenFileLockIsHeldByAnotherHandle_TimesOut()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore(new JsonStoreOptions
        {
            LockTimeout = TimeSpan.FromMilliseconds(200),
            LockRetryDelay = TimeSpan.FromMilliseconds(10)
        });
        string path = dir.Combine("links.json");

        using (var holder = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<TimeoutException>(() => store.Save(path, CreateDocument()));
        }

        store.Save(path, CreateDocument());
        Assert.Equal(JsonLoadStatus.Loaded, store.Load<LinkLibraryDocument>(path).Status);
    }

    private sealed class RenameDisplayNameMigrator(int fromVersion, int toVersion) : ISchemaMigrator
    {
        public int FromVersion { get; } = fromVersion;

        public int ToVersion { get; } = toVersion;

        public JsonObject Migrate(JsonObject document)
        {
            if (document["items"] is JsonArray items && items.Count > 0 && items[0] is JsonObject first)
            {
                first["displayName"] = "MIGRATED";
            }

            return document;
        }
    }
}
