using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace SmartDesktop.App.Services;

/// <summary>
/// 界面主题（DESIGN.md 6.4 外观组）。
/// </summary>
/// <remarks>
/// <c>AppSettings</c> 尚未建模主题字段（ADR-013 已定但 A 轨未落到模型），
/// 因此当前主题只在本次运行内生效；字段补齐后改为落盘（ADR-014 提案）。
/// </remarks>
public enum AppTheme
{
    /// <summary>跟随系统。</summary>
    System,

    /// <summary>浅色。</summary>
    Light,

    /// <summary>深色。</summary>
    Dark
}

/// <summary>
/// 主题切换：替换 <see cref="Application.Resources"/> 中的主题字典。
/// </summary>
/// <remarks>
/// 只做资源字典替换，不含业务逻辑；系统主题通过注册表读取（BCL，不涉及 P/Invoke）。
/// </remarks>
public static class ThemeManager
{
    /// <summary>浅色主题字典的相对 URI。</summary>
    public const string LightDictionary = "Resources/Theme.Light.xaml";

    /// <summary>深色主题字典的相对 URI。</summary>
    public const string DarkDictionary = "Resources/Theme.Dark.xaml";

    /// <summary>应用主题。</summary>
    /// <param name="theme">目标主题。</param>
    public static void Apply(AppTheme theme)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        AppTheme effective = theme == AppTheme.System ? DetectSystemTheme() : theme;
        string uri = effective == AppTheme.Dark ? DarkDictionary : LightDictionary;

        var dictionary = new ResourceDictionary { Source = new Uri(uri, UriKind.Relative) };

        ResourceDictionary? existing = app.Resources.MergedDictionaries
            .FirstOrDefault(d => d.Source?.OriginalString is LightDictionary or DarkDictionary);

        if (existing is null)
        {
            app.Resources.MergedDictionaries.Add(dictionary);
            return;
        }

        int index = app.Resources.MergedDictionaries.IndexOf(existing);
        app.Resources.MergedDictionaries[index] = dictionary;
    }

    /// <summary>读取系统当前主题。</summary>
    /// <returns>系统主题；读取失败时按浅色处理。</returns>
    public static AppTheme DetectSystemTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");

            object? value = key?.GetValue("AppsUseLightTheme");
            if (value is int intValue)
            {
                return intValue == 0 ? AppTheme.Dark : AppTheme.Light;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // 读不到就按浅色处理，不影响主流程。
        }

        return AppTheme.Light;
    }
}
