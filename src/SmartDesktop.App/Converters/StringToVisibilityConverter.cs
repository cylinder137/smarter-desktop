using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SmartDesktop.App.Converters;

/// <summary>
/// 字符串 → 可见性：非空字符串为 <see cref="Visibility.Visible"/>，空串与 <see langword="null"/> 为
/// <see cref="Visibility.Collapsed"/>。
/// </summary>
/// <remarks>
/// <para>
/// 不能用内置 <c>BooleanToVisibilityConverter</c> 绑定字符串：它对非 <see cref="bool"/> 值一律返回
/// <see cref="Visibility.Collapsed"/>，绑定 <c>string?</c> 时目标元素永远不显示。
/// </para>
/// <para>
/// 用于对话框校验错误文案（<c>DialogViewModel.ValidationError</c>）等"有内容才显示"的文本块。
/// </para>
/// </remarks>
public sealed class StringToVisibilityConverter : IValueConverter
{
    /// <inheritdoc/>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string text && !string.IsNullOrWhiteSpace(text)
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <inheritdoc/>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException("StringToVisibilityConverter 只支持单向绑定。");
}
