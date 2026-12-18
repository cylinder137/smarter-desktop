using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests;

/// <summary>
/// <see cref="SettingsStore"/> 测试（DESIGN.md 3.4 / 3.5）。
/// </summary>
public sealed class SettingsStoreTests
{
    [Fact]
    public void Constructor_MissingFile_ExposesDefaultsAndStatus()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(new JsonStore(), dir.Combine("settings.json"));

        Assert.Equal(JsonLoadStatus.Missing, store.LoadStatus);
        Assert.Equal(string.Empty, store.Current.RootPath);
        Assert.True(store.Current.AutoStartEnabled);
    }

    [Fact]
    public void Constructor_LoadsExistingSettings()
    {
        using var dir = new TempDirectory();
        string path = dir.WriteAllText(
            "settings.json",
            """
            {
              "schemaVersion": 1,
              "rootPath": "D:\\SmartDesktop",
              "currentDesktopId": "d-0002",
              "originalDesktopPath": "C:\\Users\\Administrator\\Desktop",
              "autoStartEnabled": false,
              "fallbackToOriginalDesktop": true,
              "floatingBall": { "position": "TopLeft", "offsetX": 8, "offsetY": 12, "autoHideOnIdle": true, "idleHideSeconds": 45 },
              "legacyCleanupPrompted": true,
              "oneDriveConflictWarned": true
            }
            """);

        var store = new SettingsStore(new JsonStore(), path);

        Assert.Equal(JsonLoadStatus.Loaded, store.LoadStatus);
        Assert.Equal(@"D:\SmartDesktop", store.Current.RootPath);
        Assert.Equal("d-0002", store.Current.CurrentDesktopId);
        Assert.False(store.Current.AutoStartEnabled);
        Assert.Equal(FloatingBallPosition.TopLeft, store.Current.FloatingBall.Position);
        Assert.Equal(45, store.Current.FloatingBall.IdleHideSeconds);
        Assert.True(store.Current.LegacyCleanupPrompted);
    }

    [Fact]
    public void Save_PersistsImmediatelyAndUpdatesCurrent()
    {
        using var dir = new TempDirectory();
        string path = dir.Combine("settings.json");
        var store = new SettingsStore(new JsonStore(), path);

        store.Save(store.Current with { RootPath = @"E:\Repo", AutoStartEnabled = false });

        Assert.True(File.Exists(path));
        Assert.Equal(@"E:\Repo", store.Current.RootPath);
        Assert.False(store.Current.AutoStartEnabled);

        var reloaded = new SettingsStore(new JsonStore(), path);
        Assert.Equal(@"E:\Repo", reloaded.Current.RootPath);
        Assert.False(reloaded.Current.AutoStartEnabled);
    }

    [Fact]
    public void Current_ReturnsSnapshotNotSharedInstance()
    {
        using var dir = new TempDirectory();
        var store = new SettingsStore(new JsonStore(), dir.Combine("settings.json"));

        AppSettings first = store.Current;
        AppSettings second = store.Current;

        Assert.NotSame(first, second);
        Assert.NotSame(first.FloatingBall, second.FloatingBall);
    }

    [Fact]
    public void Constructor_CorruptFile_ExposesCorruptedStatus()
    {
        using var dir = new TempDirectory();
        string path = dir.WriteAllText("settings.json", "{ 坏掉的文件");

        var store = new SettingsStore(new JsonStore(), path);

        Assert.Equal(JsonLoadStatus.Corrupted, store.LoadStatus);
        Assert.Equal(string.Empty, store.Current.RootPath);
    }
}
