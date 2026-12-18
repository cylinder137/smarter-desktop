using SmartDesktop.App.Composition;
using SmartDesktop.App.Tests.Fakes;
using SmartDesktop.App.ViewModels;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 依赖加载与单实例参数（DESIGN.md 2.2 / ADR-11 / 9.2）。
/// </summary>
public sealed class AppServicesLoaderTests
{
    [Fact]
    public void ReadOption_ReturnsValueOfOption()
    {
        string? value = AppServicesLoader.ReadOption(["--tray", "--services", @"C:\fakes.dll"], "--services");

        Assert.Equal(@"C:\fakes.dll", value);
    }

    [Fact]
    public void ReadOption_MissingOption_ReturnsNull()
    {
        Assert.Null(AppServicesLoader.ReadOption(["--tray"], "--services"));
    }

    [Fact]
    public void HasFlag_IsCaseInsensitive()
    {
        Assert.True(AppServicesLoader.HasFlag(["--Tray"], "--tray"));
        Assert.False(AppServicesLoader.HasFlag(["--services", "x"], "--tray"));
    }

    [Fact]
    public void Load_FromServicesAssembly_UsesFakeProvider()
    {
        string assemblyPath = typeof(FakeAppServicesProvider).Assembly.Location;

        IAppServices services = AppServicesLoader.Load(["--services", assemblyPath]);

        Assert.NotNull(services.Desktops);
        Assert.NotNull(services.Dialogs);
        Assert.NotNull(services.Windows);
    }

    [Fact]
    public void Load_WithoutProvider_ThrowsUserFacingError()
    {
        // 组合根就绪后本用例不再适用（那时没有 --services 也能装配成功）。
        if (Type.GetType("SmartDesktop.Core.Composition.CoreServiceProvider, SmartDesktop.Core") is not null)
        {
            return;
        }

        // 组合根尚未就绪、也没给 --services：应给出面向用户的说明，而不是崩溃。
        AppServicesUnavailableException ex = Assert.Throws<AppServicesUnavailableException>(
            () => AppServicesLoader.Load([]));

        Assert.Contains("程序还没准备好", ex.Message);
    }

    [Fact]
    public void FakeProvider_ProducesFullyWiredServices()
    {
        IAppServices services = new FakeAppServicesProvider().Create();

        Assert.IsType<FakeDesktopService>(services.Desktops);
        Assert.IsType<FakeDialogService>(services.Dialogs);
        Assert.IsType<FakeWindowStyleService>(services.WindowStyles);
    }
}

/// <summary>
/// 通用对话框视图模型（DESIGN.md 8.6：弹窗走对话框服务抽象）。
/// </summary>
public sealed class DialogViewModelTests
{
    [Fact]
    public void Input_InvalidValue_BlocksAcceptAndShowsError()
    {
        var vm = new DialogViewModel("标题", "提示")
        {
            IsInput = true,
            Validate = _ => "名字不能为空。"
        };

        vm.AcceptCommand.Execute(null);

        Assert.False(vm.IsAccepted);
        Assert.Equal("名字不能为空。", vm.ValidationError);
    }

    [Fact]
    public void Input_ValidValue_AcceptsAndCloses()
    {
        var vm = new DialogViewModel("标题", "提示")
        {
            IsInput = true,
            Validate = _ => null
        };

        bool closed = false;
        vm.RequestClose += () => closed = true;
        vm.InputText = "工作桌面";
        vm.AcceptCommand.Execute(null);

        Assert.True(vm.IsAccepted);
        Assert.True(closed);
        Assert.Equal("工作桌面", vm.InputText);
    }

    [Fact]
    public void ChooseDesktop_WithoutSelection_BlocksAccept()
    {
        var vm = new DialogViewModel("标题", "提示") { IsChooseDesktop = true };
        vm.DesktopOptions.Add(new DesktopOptionViewModel("d-1", "工作桌面"));

        vm.AcceptCommand.Execute(null);

        Assert.False(vm.IsAccepted);
        Assert.Equal("先选一套桌面。", vm.ValidationError);
    }

    [Fact]
    public void PickLinks_ReturnsSelectedIds()
    {
        var vm = new DialogViewModel("标题", "提示") { IsPickLinks = true };
        vm.NormalLinks.Add(new LinkPickerItemViewModel("a", "Chrome", @"C:\chrome.exe", false, false, true));
        vm.NormalLinks.Add(new LinkPickerItemViewModel("b", "Steam", @"C:\steam.exe", false, false, false));
        vm.CommonLinks.Add(new LinkPickerItemViewModel("c", "通用", @"C:\common.exe", true, false, false));

        IReadOnlyList<string> selected = vm.GetSelectedLinkIds();

        Assert.Equal(["a"], selected);
    }

    [Fact]
    public void Cancel_DoesNotAccept()
    {
        var vm = new DialogViewModel("标题", "提示");

        bool closed = false;
        vm.RequestClose += () => closed = true;
        vm.CancelCommand.Execute(null);

        Assert.False(vm.IsAccepted);
        Assert.True(closed);
    }
}
