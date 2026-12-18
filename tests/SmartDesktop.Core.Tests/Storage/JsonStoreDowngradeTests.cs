using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Storage;

/// <summary>
/// JsonStore 防降级覆盖测试（DESIGN.md 3.5）。
/// </summary>
public sealed class JsonStoreDowngradeTests
{
    [Fact]
    public void Save_磁盘版本更高时拒绝覆盖()
    {
        using var dir = new TempDirectory();
        string path = dir.WriteAllText("links.json", """{ "schemaVersion": 99, "items": [] }""");

        var store = new JsonStore();
        var document = new LinkLibraryDocument { UpdatedAt = DateTime.UtcNow };

        Assert.Throws<InvalidOperationException>(() => store.Save(path, document));

        Assert.Contains("\"schemaVersion\": 99", File.ReadAllText(path));
    }

    [Fact]
    public void Save_关闭开关后允许覆盖()
    {
        using var dir = new TempDirectory();
        string path = dir.WriteAllText("links.json", """{ "schemaVersion": 99, "items": [] }""");

        var store = new JsonStore(new JsonStoreOptions { PreventSchemaDowngrade = false });
        var document = new LinkLibraryDocument { UpdatedAt = DateTime.UtcNow };

        store.Save(path, document);

        Assert.Contains($"\"schemaVersion\": {SchemaVersions.Current}", File.ReadAllText(path));
    }

    [Fact]
    public void Save_同版本文件正常覆盖()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("links.json");

        var store = new JsonStore();
        store.Save(path, new LinkLibraryDocument { UpdatedAt = DateTime.UtcNow });
        store.Save(path, new LinkLibraryDocument { UpdatedAt = DateTime.UtcNow });

        Assert.Equal(JsonLoadStatus.Loaded, store.Load<LinkLibraryDocument>(path).Status);
    }
}
