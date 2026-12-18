using System.Globalization;
using System.Windows;
using SmartDesktop.App.Converters;
using SmartDesktop.App.ViewModels;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 对话框校验错误文案的可见性（DESIGN.md 6.5：校验失败必须让用户看得到原因）。
/// </summary>
/// <remarks>
/// 回归背景：<c>DialogWindow.xaml</c> 曾把内置 <c>BooleanToVisibilityConverter</c> 绑到
/// <c>string?</c> 类型的 <c>ValidationError</c> 上，而该转换器对非 <see cref="bool"/> 值一律返回
/// <see cref="Visibility.Collapsed"/>，导致校验错误文案永远不显示。
/// </remarks>
public sealed class DialogValidationVisibilityTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData("名字不能为空", Visibility.Visible)]
    [InlineData("先选一套桌面。", Visibility.Visible)]
    [InlineData("", Visibility.Collapsed)]
    [InlineData("   ", Visibility.Collapsed)]
    public void StringToVisibility_NonEmptyText_IsVisible(string text, Visibility expected)
    {
        var converter = new StringToVisibilityConverter();

        object result = converter.Convert(text, typeof(Visibility), null, Culture);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void StringToVisibility_Null_IsCollapsed()
    {
        var converter = new StringToVisibilityConverter();

        object result = converter.Convert(null, typeof(Visibility), null, Culture);

        Assert.Equal(Visibility.Collapsed, result);
    }

    [Fact]
    public void StringToVisibility_ConvertBack_Throws()
    {
        var converter = new StringToVisibilityConverter();

        Assert.Throws<NotSupportedException>(
            () => converter.ConvertBack(Visibility.Visible, typeof(string), null, Culture));
    }

    /// <summary>
    /// 证明内置转换器不能用于字符串：这是上面缺陷的根因，锁死它防止回退。
    /// </summary>
    [Fact]
    public void BuiltInBooleanToVisibility_NonEmptyString_IsCollapsed()
    {
        var builtIn = new System.Windows.Controls.BooleanToVisibilityConverter();

        object result = builtIn.Convert("名字不能为空", typeof(Visibility), null, Culture);

        Assert.Equal(Visibility.Collapsed, result);
    }

    [Fact]
    public void Accept_InputValidationFails_SetsErrorAndKeepsDialogOpen()
    {
        var vm = new DialogViewModel("给这套桌面起个名字", "这个名字会显示在桌面列表里。")
        {
            IsInput = true,
            AcceptText = "保存",
            Validate = v => string.IsNullOrWhiteSpace(v) ? "名字不能为空" : null
        };

        bool closed = false;
        vm.RequestClose += () => closed = true;

        vm.InputText = "   ";
        vm.AcceptCommand.Execute(null);

        Assert.Equal("名字不能为空", vm.ValidationError);
        Assert.False(vm.IsAccepted);
        Assert.False(closed);
    }

    [Fact]
    public void Accept_InputValidationPasses_ClosesDialog()
    {
        var vm = new DialogViewModel("给这套桌面起个名字", "这个名字会显示在桌面列表里。")
        {
            IsInput = true,
            Validate = v => string.IsNullOrWhiteSpace(v) ? "名字不能为空" : null
        };

        bool closed = false;
        vm.RequestClose += () => closed = true;

        vm.InputText = "工作桌面";
        vm.AcceptCommand.Execute(null);

        Assert.Null(vm.ValidationError);
        Assert.True(vm.IsAccepted);
        Assert.True(closed);
    }

    [Fact]
    public void Accept_ChooseDesktopWithoutSelection_SetsError()
    {
        var vm = new DialogViewModel("加到哪套桌面", "选一套桌面。")
        {
            IsChooseDesktop = true
        };

        vm.DesktopOptions.Add(new DesktopOptionViewModel("d1", "默认桌面"));
        vm.SelectedDesktopOption = null;

        bool closed = false;
        vm.RequestClose += () => closed = true;

        vm.AcceptCommand.Execute(null);

        Assert.Equal("先选一套桌面。", vm.ValidationError);
        Assert.False(vm.IsAccepted);
        Assert.False(closed);
    }

    [Fact]
    public void TypingAfterError_ClearsValidationError()
    {
        var vm = new DialogViewModel("给这套桌面起个名字", "这个名字会显示在桌面列表里。")
        {
            IsInput = true,
            Validate = v => string.IsNullOrWhiteSpace(v) ? "名字不能为空" : null
        };

        vm.InputText = "   ";
        vm.AcceptCommand.Execute(null);
        Assert.Equal("名字不能为空", vm.ValidationError);

        vm.InputText = "工作桌面";

        Assert.Null(vm.ValidationError);
    }
}
