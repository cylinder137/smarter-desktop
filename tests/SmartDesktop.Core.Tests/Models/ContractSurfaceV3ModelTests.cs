using System.Text.Json;
using System.Text.Json.Serialization;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests.Models;

/// <summary>
/// 契约面 v3 的模型测试（ADR-022 ~ ADR-027：跨用户枚举、外部桌面、备份清单、提权 op）。
/// </summary>
public sealed class ContractSurfaceV3ModelTests
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    [Fact]
    public void UserDesktopPath_往返()
    {
        var value = new UserDesktopPath
        {
            UserName = "tester",
            DesktopPath = @"C:\Users\tester\Desktop",
            Exists = true,
            HasShortcut = true,
            Accessible = true,
        };

        string json = JsonSerializer.Serialize(value, Options);
        Assert.Contains("\"userName\": \"tester\"", json);
        Assert.Contains("\"desktopPath\"", json);
        Assert.Contains("\"exists\": true", json);
        Assert.Contains("\"hasShortcut\": true", json);
        Assert.Contains("\"accessible\": true", json);

        UserDesktopPath? restored = JsonSerializer.Deserialize<UserDesktopPath>(json, Options);
        Assert.Equal("tester", restored!.UserName);
        Assert.Equal(@"C:\Users\tester\Desktop", restored.DesktopPath);
        Assert.True(restored.Exists);
        Assert.True(restored.HasShortcut);
        Assert.True(restored.Accessible);
    }

    [Fact]
    public void UserDesktopPath_无权限或缺失时桌面为空且不可访问()
    {
        var value = new UserDesktopPath
        {
            UserName = "other",
            DesktopPath = null,
            Exists = false,
            HasShortcut = false,
            Accessible = false,
        };

        string json = JsonSerializer.Serialize(value, Options);
        Assert.Contains("\"desktopPath\": null", json);
        Assert.Contains("\"exists\": false", json);
        Assert.Contains("\"accessible\": false", json);

        UserDesktopPath? restored = JsonSerializer.Deserialize<UserDesktopPath>(json, Options);
        Assert.Null(restored!.DesktopPath);
        Assert.False(restored.Exists);
        Assert.False(restored.HasShortcut);
        Assert.False(restored.Accessible);
    }

    [Fact]
    public void BackupManifest_与条目往返()
    {
        var manifest = new BackupManifest
        {
            CompletedAt = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc),
            ScanRoots = [@"C:\Users\tester\Desktop"],
            Entries =
            [
                new BackupManifestEntry
                {
                    SourcePath = @"C:\Users\other\Desktop\工具.lnk",
                    LinkFileName = "工具.lnk",
                    Size = 1234,
                    WrittenAt = new DateTime(2026, 12, 18, 7, 0, 0, DateTimeKind.Utc),
                    Sha256 = "0123456789abcdef",
                },
            ],
        };

        string json = JsonSerializer.Serialize(manifest, Options);
        Assert.Contains("\"schemaVersion\"", json);
        Assert.Contains("\"completedAt\"", json);
        Assert.Contains("\"scanRoots\"", json);
        Assert.Contains("\"entries\"", json);
        Assert.Contains("\"sourcePath\"", json);
        Assert.Contains("\"linkFileName\"", json);
        Assert.Contains("\"size\": 1234", json);
        Assert.Contains("\"writtenAt\"", json);
        Assert.Contains("\"sha256\"", json);

        BackupManifest? restored = JsonSerializer.Deserialize<BackupManifest>(json, Options);
        Assert.NotNull(restored);
        Assert.Equal(manifest.CompletedAt, restored!.CompletedAt);
        Assert.Single(restored.ScanRoots);
        BackupManifestEntry entry = Assert.Single(restored.Entries);
        Assert.Equal("工具.lnk", entry.LinkFileName);
        Assert.Equal(1234, entry.Size);
        Assert.Equal(new DateTime(2026, 12, 18, 7, 0, 0, DateTimeKind.Utc), entry.WrittenAt);
        Assert.Equal("0123456789abcdef", entry.Sha256);
    }

    [Fact]
    public void BackupManifestValidation_往返()
    {
        var validation = new BackupManifestValidation
        {
            IsValid = false,
            CheckedCount = 2,
            MissingEntries = [new BackupManifestEntry { SourcePath = @"C:\a.lnk" }],
            HashMismatchEntries = [new BackupManifestEntry { SourcePath = @"C:\b.lnk" }],
            Reason = "有 2 个条目的备份副本对不上，暂时不能删除。",
        };

        string json = JsonSerializer.Serialize(validation, Options);
        Assert.Contains("\"isValid\": false", json);
        Assert.Contains("\"checkedCount\": 2", json);
        Assert.Contains("\"missingEntries\"", json);
        Assert.Contains("\"hashMismatchEntries\"", json);

        BackupManifestValidation? restored = JsonSerializer.Deserialize<BackupManifestValidation>(json, Options);
        Assert.NotNull(restored);
        Assert.False(restored!.IsValid);
        Assert.Equal(2, restored.CheckedCount);
        Assert.Single(restored.MissingEntries);
        Assert.Single(restored.HashMismatchEntries);
        Assert.NotNull(restored.Reason);
    }

    [Fact]
    public void DesktopDefinition_Owner往返且旧数据缺字段按空读取()
    {
        var definition = new DesktopDefinition
        {
            Id = "d-0001",
            DisplayName = "tester 的桌面",
            FolderName = "tester",
            Path = @"C:\Users\tester\Desktop",
            Kind = DesktopKind.External,
            Owner = "tester",
        };

        string json = JsonSerializer.Serialize(definition, Options);
        Assert.Contains("\"kind\": \"External\"", json);
        Assert.Contains("\"owner\": \"tester\"", json);

        DesktopDefinition? restored = JsonSerializer.Deserialize<DesktopDefinition>(json, Options);
        Assert.Equal(DesktopKind.External, restored!.Kind);
        Assert.Equal("tester", restored.Owner);

        const string legacy = """{ "id": "d-0001", "displayName": "默认桌面", "folderName": "默认桌面", "path": "D:\\x", "kind": "Normal" }""";
        DesktopDefinition? old = JsonSerializer.Deserialize<DesktopDefinition>(legacy, Options);
        Assert.NotNull(old);
        Assert.Null(old!.Owner);
        Assert.Equal(DesktopKind.Normal, old.Kind);
    }

    [Fact]
    public void AppSettings_新增两字段往返且旧数据缺字段按默认读取()
    {
        var settings = new AppSettings
        {
            CrossUserConsentShown = true,
            AutoMaintainOnStartup = true,
        };

        string json = JsonSerializer.Serialize(settings, Options);
        Assert.Contains("\"crossUserConsentShown\": true", json);
        Assert.Contains("\"autoMaintainOnStartup\": true", json);

        AppSettings? restored = JsonSerializer.Deserialize<AppSettings>(json, Options);
        Assert.True(restored!.CrossUserConsentShown);
        Assert.True(restored.AutoMaintainOnStartup);

        const string legacy = """{ "schemaVersion": 1, "rootPath": "D:\\SmartDesktop" }""";
        AppSettings? old = JsonSerializer.Deserialize<AppSettings>(legacy, Options);
        Assert.NotNull(old);
        Assert.False(old!.CrossUserConsentShown);
        Assert.False(old.AutoMaintainOnStartup);
    }

    [Fact]
    public void ElevationOperation_新增三字段往返()
    {
        var operation = new ElevationOperation
        {
            Op = ElevationOperationKinds.DeleteFromUserDesktop,
            SourcePath = @"C:\Users\other\Desktop\a.lnk",
            Owner = "other",
            BackupEntrySha256 = "abcdef",
            BackupSourcePath = @"C:\Users\other\Desktop\a.lnk",
        };

        string json = JsonSerializer.Serialize(operation, Options);
        Assert.Contains("\"owner\": \"other\"", json);
        Assert.Contains("\"backupEntrySha256\": \"abcdef\"", json);
        Assert.Contains("\"backupSourcePath\"", json);

        ElevationOperation? restored = JsonSerializer.Deserialize<ElevationOperation>(json, Options);
        Assert.Equal("other", restored!.Owner);
        Assert.Equal("abcdef", restored.BackupEntrySha256);
        Assert.Equal(@"C:\Users\other\Desktop\a.lnk", restored.BackupSourcePath);
    }

    [Fact]
    public void ElevationOperation_旧数据缺新字段按空读取()
    {
        const string legacy = """{ "op": "moveToLibrary", "sourcePath": "C:\\a.lnk" }""";

        ElevationOperation? operation = JsonSerializer.Deserialize<ElevationOperation>(legacy, Options);

        Assert.NotNull(operation);
        Assert.Null(operation!.Owner);
        Assert.Null(operation.BackupEntrySha256);
        Assert.Null(operation.BackupSourcePath);
    }

    [Fact]
    public void ElevationOperationKinds_新增三个常量取值符合文档()
    {
        Assert.Equal("writeToUserDesktop", ElevationOperationKinds.WriteToUserDesktop);
        Assert.Equal("deleteFromUserDesktop", ElevationOperationKinds.DeleteFromUserDesktop);
        Assert.Equal("backupUserDesktops", ElevationOperationKinds.BackupUserDesktops);
    }

    [Fact]
    public void DesktopKind_外部桌面序列化后为External()
    {
        Assert.Contains("\"External\"", JsonSerializer.Serialize(DesktopKind.External, Options));
    }
}
