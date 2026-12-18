using System.Globalization;
using System.Windows.Data;
using Wpf.Ui.Controls;

namespace SmartDesktop.App.Converters;

/// <summary>
/// 布尔值 → WPF-UI 按钮外观：<see langword="true"/> 用 <see cref="ControlAppearance.Danger"/>，
/// 否则用 <see cref="ControlAppearance.Primary"/>。
/// </summary>
/// <remarks>
/// 用于「确认 / 危险确认」这类同一个按钮两种语义的场景（6.5：危险动作必须让用户看得出来）。
/// 用转换器而不是内联 Style + DataTrigger，避免依赖 WPF-UI 默认样式键的 StaticResource 解析时机。
/// </remarks>
public sealed class BoolToAppearanceConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is true ? ControlAppearance.Danger : ControlAppearance.Primary;
    }

    /// <inheritdoc/>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException("BoolToAppearanceConverter 只支持单向绑定。");
    }
}
