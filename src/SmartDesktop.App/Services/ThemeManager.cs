using System.IO;
using Microsoft.Win32;
using SmartDesktop.Core.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SmartDesktop.App.Services;

/// <summary>
/// 主题切换（DESIGN.md 6.4 外观组、8.2 / ADR-21）。
/// </summary>
/// <remarks>
/// 主题体系由 WPF-UI 提供：<see cref="ApplicationThemeManager"/> 负责替换主题资源，
/// 既有的自定义画刷键名通过 <c>Resources/ThemeBridge.xaml</c> 以 DynamicResource 跟随切换，
/// 因此本类不再维护自己的浅色 / 深色字典。
/// 主题枚举统一用 <see cref="SmartDesktop.Core.Models.AppTheme"/>（A2 已落地，App 层不再自定义）。
/// 系统主题仍走注册表读取（BCL，不涉及 P/Invoke）。
/// </remarks>
public static class ThemeManager
{
    /// <summary>应用主题。</summary>
    /// <param name="theme">目标主题。</param>
    public static void Apply(AppTheme theme)
    {
        ApplicationTheme target = theme switch
        {
            AppTheme.Light => ApplicationTheme.Light,
            AppTheme.Dark => ApplicationTheme.Dark,
            _ => DetectSystemTheme() == AppTheme.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light
        };

        // 背景效果（Mica / Acrylic）由各窗口自行声明（WindowBackdropType），这里只切主题与强调色。
        ApplicationThemeManager.Apply(target, WindowBackdropType.None, true);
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
