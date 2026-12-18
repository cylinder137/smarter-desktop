using System.Text.Json;
using System.Text.Json.Serialization;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Tests.Models;

/// <summary>
/// 契约面 v2 的模型测试（ADR-18 §4 / §6 / §7、ADR-13、ADR-14、ADR-15、ADR-19）。
/// </summary>
public sealed class ContractSurfaceV2ModelTests
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    [Fact]
    public void AppSettings_新增字段默认值与文档一致()
    {
        var settings = new AppSettings();

        Assert.Equal(AppTheme.System, settings.Theme);
        Assert.Equal("zh-CN", settings.UiLanguage);
        Assert.Equal(0, settings.StartupDelaySeconds);
        Assert.Null(settings.SystemDefaultDesktopPath);
        Assert.False(settings.RestoreLastDesktopOnStartup);
        Assert.Null(settings.FloatingBall.Placement);
    }

    [Fact]
    public void AppSettings_新增字段往返序列化()
    {
        var settings = new AppSettings
        {
            RootPath = @"D:\SmartDesktop",
            Theme = AppTheme.Dark,
            UiLanguage = "zh-CN",
            StartupDelaySeconds = 5,
            SystemDefaultDesktopPath = @"C:\Users\Tester\Desktop",
            RestoreLastDesktopOnStartup = true,
            FloatingBall = new FloatingBallSettings
            {
                Placement = new FloatingBallPlacement { MonitorId = @"\\.\DISPLAY1", XPercent = 0.75, YPercent = 0.5 },
            },
        };

        string json = JsonSerializer.Serialize(settings, Options);

        Assert.Contains("\"theme\": \"Dark\"", json);
        Assert.Contains("\"uiLanguage\": \"zh-CN\"", json);
        Assert.Contains("\"startupDelaySeconds\": 5", json);
        Assert.Contains("\"restoreLastDesktopOnStartup\": true", json);
        Assert.Contains("\"systemDefaultDesktopPath\"", json);

        AppSettings? restored = JsonSerializer.Deserialize<AppSettings>(json, Options);
        Assert.NotNull(restored);
        Assert.Equal(AppTheme.Dark, restored!.Theme);
        Assert.Equal(5, restored.StartupDelaySeconds);
        Assert.Equal(@"C:\Users\Tester\Desktop", restored.SystemDefaultDesktopPath);
        Assert.True(restored.RestoreLastDesktopOnStartup);
        Assert.Equal(0.75, restored.FloatingBall.Placement?.XPercent);
        Assert.Equal(@"\\.\DISPLAY1", restored.FloatingBall.Placement?.MonitorId);
    }

    [Fact]
    public void AppSettings_旧数据缺新字段时按默认值读取()
    {
        const string legacy = """{ "schemaVersion": 1, "rootPath": "D:\\SmartDesktop" }""";

        AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(legacy, Options);

        Assert.NotNull(settings);
        Assert.Equal(AppTheme.System, settings!.Theme);
        Assert.Equal("zh-CN", settings.UiLanguage);
        Assert.Equal(0, settings.StartupDelaySeconds);
        Assert.Null(settings.SystemDefaultDesktopPath);
        Assert.False(settings.RestoreLastDesktopOnStartup);
    }

    [Fact]
    public void LibraryItem_isCommon_默认为false且往返()
    {
        var item = new LibraryItem { Id = "abc", DisplayName = "示例", FileName = "demo.lnk" };
        Assert.False(item.IsCommon);

        string json = JsonSerializer.Serialize(item, Options);
        Assert.Contains("\"isCommon\": false", json);

        LibraryItem? restored = JsonSerializer.Deserialize<LibraryItem>(json, Options);
        Assert.NotNull(restored);
        Assert.False(restored!.IsCommon);

        LibraryItem common = item with { IsCommon = true };
        string commonJson = JsonSerializer.Serialize(common, Options);
        Assert.Contains("\"isCommon\": true", commonJson);
        Assert.True(JsonSerializer.Deserialize<LibraryItem>(commonJson, Options)!.IsCommon);
    }

    [Fact]
    public void LibraryItem_旧数据缺isCommon时按false读取()
    {
        const string legacy = """{ "id": "abc", "displayName": "示例", "fileName": "demo.lnk" }""";

        LibraryItem? item = JsonSerializer.Deserialize<LibraryItem>(legacy, Options);

        Assert.NotNull(item);
        Assert.False(item!.IsCommon);
    }

    [Fact]
    public void AppTheme_序列化为枚举名()
    {
        Assert.Contains("\"Light\"", JsonSerializer.Serialize(AppTheme.Light, Options));
        Assert.Contains("\"System\"", JsonSerializer.Serialize(AppTheme.System, Options));
        Assert.Contains("\"Dark\"", JsonSerializer.Serialize(AppTheme.Dark, Options));
    }

    [Fact]
    public void LibraryReconcileReport_往返()
    {
        var report = new LibraryReconcileReport
        {
            MissingItemIds = ["m1", "m2"],
            OrphanFileNames = ["x.lnk"],
            CheckedCount = 3,
        };

        string json = JsonSerializer.Serialize(report, Options);
        Assert.Contains("\"missingItemIds\"", json);
        Assert.Contains("\"orphanFileNames\"", json);
        Assert.Contains("\"checkedCount\": 3", json);

        LibraryReconcileReport? restored = JsonSerializer.Deserialize<LibraryReconcileReport>(json, Options);
        Assert.NotNull(restored);
        Assert.Equal(2, restored!.MissingItemIds.Count);
        Assert.Equal("x.lnk", restored.OrphanFileNames[0]);
        Assert.Equal(3, restored.CheckedCount);
    }

    [Fact]
    public void ElevationOperation_targetDirectory_可选且往返()
    {
        var operation = new ElevationOperation
        {
            Op = ElevationOperationKinds.MoveToFile,
            SourcePath = @"C:\Users\Public\Desktop\a.txt",
        };
        Assert.Null(operation.TargetDirectory);

        string json = JsonSerializer.Serialize(operation, Options);
        Assert.Contains("\"targetDirectory\": null", json);

        ElevationOperation withTarget = operation with { TargetDirectory = @"D:\SmartDesktop\files" };
        string targetJson = JsonSerializer.Serialize(withTarget, Options);

        ElevationOperation? restored = JsonSerializer.Deserialize<ElevationOperation>(targetJson, Options);
        Assert.Equal(@"D:\SmartDesktop\files", restored!.TargetDirectory);
    }

    [Fact]
    public void ElevationOperationKinds_常量取值符合文档()
    {
        Assert.Equal("moveToLibrary", ElevationOperationKinds.MoveToLibrary);
        Assert.Equal("moveToFile", ElevationOperationKinds.MoveToFile);
        Assert.Equal("restoreToPublicDesktop", ElevationOperationKinds.RestoreToPublicDesktop);
    }

    [Fact]
    public void FloatingBallPlacement_往返()
    {
        var placement = new FloatingBallPlacement { MonitorId = "DISPLAY1", XPercent = 0.25, YPercent = 0.75 };

        string json = JsonSerializer.Serialize(placement, Options);
        Assert.Contains("\"monitorId\": \"DISPLAY1\"", json);
        Assert.Contains("\"xPercent\": 0.25", json);
        Assert.Contains("\"yPercent\": 0.75", json);

        FloatingBallPlacement? restored = JsonSerializer.Deserialize<FloatingBallPlacement>(json, Options);
        Assert.Equal("DISPLAY1", restored!.MonitorId);
        Assert.Equal(0.75, restored.YPercent);
    }
}
