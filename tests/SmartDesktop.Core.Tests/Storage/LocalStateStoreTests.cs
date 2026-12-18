using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Tests.Storage;

/// <summary>
/// 本地状态指针测试（DESIGN.md 3.4、ADR-14）。
/// </summary>
public sealed class LocalStateStoreTests
{
    [Fact]
    public void Write_然后Read_内容往返()
    {
        using var dir = new TempDirectory();
        var store = new LocalStateStore(dir.Combine("state.json"));

        store.Write(new LocalStateSnapshot
        {
            RootPath = @"D:\SmartDesktop",
            OriginalDesktopPath = @"C:\Users\Tester\Desktop",
            SystemDefaultDesktopPath = @"C:\Users\Tester\Desktop",
            FallbackToOriginalDesktop = true,
            CurrentDesktopId = "d-0001",
        });

        LocalStateSnapshot read = store.Read();

        Assert.Equal(@"D:\SmartDesktop", read.RootPath);
        Assert.Equal(@"C:\Users\Tester\Desktop", read.OriginalDesktopPath);
        Assert.Equal(@"C:\Users\Tester\Desktop", read.SystemDefaultDesktopPath);
        Assert.True(read.FallbackToOriginalDesktop);
        Assert.Equal("d-0001", read.CurrentDesktopId);
        Assert.NotEqual(default, read.UpdatedAt);
    }

    [Fact]
    public void Read_指针缺失时返回空内容且不抛异常()
    {
        using var dir = new TempDirectory();
        var store = new LocalStateStore(dir.Combine("missing.json"));

        LocalStateSnapshot read = store.Read();

        Assert.Equal(string.Empty, read.RootPath);
        Assert.Null(read.CurrentDesktopId);
    }

    [Fact]
    public void FromSettings_镜像五个关键字段()
    {
        var settings = new AppSettings
        {
            RootPath = @"D:\SmartDesktop",
            OriginalDesktopPath = @"C:\Users\Tester\Desktop",
            SystemDefaultDesktopPath = @"C:\Users\Tester\Desktop",
            FallbackToOriginalDesktop = false,
            CurrentDesktopId = "d-0002",
        };

        LocalStateSnapshot snapshot = LocalStateStore.FromSettings(settings);

        Assert.Equal(@"D:\SmartDesktop", snapshot.RootPath);
        Assert.Equal(@"C:\Users\Tester\Desktop", snapshot.OriginalDesktopPath);
        Assert.Equal(@"C:\Users\Tester\Desktop", snapshot.SystemDefaultDesktopPath);
        Assert.False(snapshot.FallbackToOriginalDesktop);
        Assert.Equal("d-0002", snapshot.CurrentDesktopId);
    }

    [Fact]
    public void SettingsStore_保存设置后刷新指针()
    {
        using var dir = new TempDirectory();
        var store = new JsonStore();
        var localState = new LocalStateStore(dir.Combine("state.json"), store);
        var settingsStore = new SettingsStore(store, dir.Combine("settings.json"), localState);

        settingsStore.Save(new AppSettings
        {
            RootPath = @"D:\SmartDesktop",
            OriginalDesktopPath = @"C:\Users\Tester\Desktop",
            SystemDefaultDesktopPath = @"C:\Users\Tester\Desktop",
            CurrentDesktopId = "d-0003",
        });

        LocalStateSnapshot snapshot = localState.Read();

        Assert.Equal(@"D:\SmartDesktop", snapshot.RootPath);
        Assert.Equal(@"C:\Users\Tester\Desktop", snapshot.OriginalDesktopPath);
        Assert.Equal("d-0003", snapshot.CurrentDesktopId);
    }
}
