using System.Globalization;
using System.Windows.Data;

namespace SmartDesktop.App.Converters;

/// <summary>
/// 布尔取反转换器：用于"当前桌面"的【切换】按钮禁用（当前桌面不需要再切）。
/// </summary>
/// <remarks>
/// 只做值转换，不含业务判断；与 <c>BooleanToVisibilityConverter</c> 搭配使用。
/// </remarks>
public sealed class InverseBooleanConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool flag ? !flag : false;

    /// <inheritdoc/>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool flag ? !flag : false;
}
