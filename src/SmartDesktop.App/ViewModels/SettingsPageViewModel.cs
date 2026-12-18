using System.Collections.ObjectModel;
using System.IO;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.App.Services;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 设置页（DESIGN.md 6.4）：通用 / 桌面仓库 / 悬浮球 / 外观 / 高级 五组。
/// </summary>
/// <remarks>
/// <para>
/// 每次改动立即落盘（3.5：每次变更后立即落盘，不依赖退出时保存）。
/// 落盘统一走 <c>ISettingsStore</c>，不直接写文件。
/// </para>
/// <para>
/// 6.4 中有三项在 <c>AppSettings</c> 里还没有对应字段（主题、界面语言、开机后延迟出现秒数；
/// ADR-013 已定但 A 轨尚未落到模型），另有"启动时自动切换到上次桌面"同样缺字段。
/// 这些项在界面上保留位置并说明原因，不做假开关（ADR-014 提案）。
/// </para>
/// </remarks>
public sealed class SettingsPageViewModel : ViewModelBase
{
    private readonly IAppServices _services;
    private bool _autoStartEnabled;
    private int _ballPositionIndex;
    private int _offsetX;
    private int _offsetY;
    private bool _autoHideOnIdle;
    private int _idleHideSeconds;
    private int _themeIndex;
    private int _legacyShortcutCount;

    /// <summary>构造设置页。</summary>
    /// <param name="services">依赖集合。</param>
    public SettingsPageViewModel(IAppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _services = services;

        ChangeRootCommand = new RelayCommand(ChangeRoot);
        RestoreOriginalDesktopCommand = new RelayCommand(RestoreOriginalDesktop);
        CleanupLegacyCommand = new RelayCommand(CleanupLegacy);
        OpenLogFolderCommand = new RelayCommand(OpenLogFolder);
        CheckUpdateCommand = new RelayCommand(CheckUpdate);
        AboutCommand = new RelayCommand(ShowAbout);

        Reload();
    }

    /// <summary>设置被保存后触发，供悬浮球等订阅者刷新。</summary>
    public event Action? SettingsChanged;

    /// <summary>开机自启（5.1）。</summary>
    public bool AutoStartEnabled
    {
        get => _autoStartEnabled;
        set
        {
            if (!SetProperty(ref _autoStartEnabled, value))
            {
                return;
            }

            try
            {
                if (value)
                {
                    _services.Startup.Enable();
                }
                else
                {
                    _services.Startup.Disable();
                }
            }
            catch (Exception ex)
            {
                _services.Dialogs.ShowError("没能改开机自启", ex.Message);
            }

            Persist(s => s with { AutoStartEnabled = value });
        }
    }

    /// <summary>仓库根目录。</summary>
    public string RootPath => string.IsNullOrWhiteSpace(_services.Settings.Current.RootPath)
        ? "（还没设置）"
        : _services.Settings.Current.RootPath;

    /// <summary>旧桌面文件夹里残留的快捷方式数量（6.4）。</summary>
    public int LegacyShortcutCount
    {
        get => _legacyShortcutCount;
        private set
        {
            if (SetProperty(ref _legacyShortcutCount, value))
            {
                OnPropertyChanged(nameof(LegacyShortcutText));
            }
        }
    }

    /// <summary>残留数量文案。</summary>
    public string LegacyShortcutText => LegacyShortcutCount == 0
        ? "旧桌面文件夹里没有残留图标。"
        : $"旧桌面文件夹里还有 {LegacyShortcutCount} 个残留图标。";

    /// <summary>悬浮球停靠角序号（0 右下 / 1 左下 / 2 右上 / 3 左上）。</summary>
    public int BallPositionIndex
    {
        get => _ballPositionIndex;
        set
        {
            if (SetProperty(ref _ballPositionIndex, value))
            {
                Persist(s => s with { FloatingBall = s.FloatingBall with { Position = (FloatingBallPosition)Math.Clamp(value, 0, 3) } });
            }
        }
    }

    /// <summary>悬浮球水平偏移（像素）。</summary>
    public int OffsetX
    {
        get => _offsetX;
        set
        {
            if (SetProperty(ref _offsetX, Math.Max(0, value)))
            {
                Persist(s => s with { FloatingBall = s.FloatingBall with { OffsetX = Math.Max(0, value) } });
            }
        }
    }

    /// <summary>悬浮球垂直偏移（像素）。</summary>
    public int OffsetY
    {
        get => _offsetY;
        set
        {
            if (SetProperty(ref _offsetY, Math.Max(0, value)))
            {
                Persist(s => s with { FloatingBall = s.FloatingBall with { OffsetY = Math.Max(0, value) } });
            }
        }
    }

    /// <summary>空闲时自动隐藏悬浮球。</summary>
    public bool AutoHideOnIdle
    {
        get => _autoHideOnIdle;
        set
        {
            if (SetProperty(ref _autoHideOnIdle, value))
            {
                Persist(s => s with { FloatingBall = s.FloatingBall with { AutoHideOnIdle = value } });
            }
        }
    }

    /// <summary>空闲多少秒后隐藏。</summary>
    public int IdleHideSeconds
    {
        get => _idleHideSeconds;
        set
        {
            int clamped = Math.Max(1, value);
            if (SetProperty(ref _idleHideSeconds, clamped))
            {
                Persist(s => s with { FloatingBall = s.FloatingBall with { IdleHideSeconds = clamped } });
            }
        }
    }

    /// <summary>主题序号（0 跟随系统 / 1 浅色 / 2 深色）；本次运行内生效。</summary>
    public int ThemeIndex
    {
        get => _themeIndex;
        set
        {
            if (SetProperty(ref _themeIndex, value))
            {
                ThemeManager.Apply((AppTheme)Math.Clamp(value, 0, 2));
            }
        }
    }

    /// <summary>界面语言（当前仅简体中文）。</summary>
    public string LanguageText => "简体中文";

    /// <summary>尚未落盘的设置项说明（6.4 中缺字段的项）。</summary>
    public string PendingFieldsNote =>
        "下面这些设置项还没有保存位置（设置文件里还没有对应字段），所以现在只是显示，不能改：" + Environment.NewLine +
        "· 启动时自动切换到上次桌面" + Environment.NewLine +
        "· 开机后延迟出现悬浮球的秒数" + Environment.NewLine +
        "· 主题与界面语言（主题本次运行内有效）";

    /// <summary>日志目录。</summary>
    public string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmartDesktop",
        "logs");

    /// <summary>更换仓库根目录（重新走向导）。</summary>
    public RelayCommand ChangeRootCommand { get; }

    /// <summary>恢复系统默认桌面（危险操作）。</summary>
    public RelayCommand RestoreOriginalDesktopCommand { get; }

    /// <summary>清理旧桌面文件夹残留快捷方式。</summary>
    public RelayCommand CleanupLegacyCommand { get; }

    /// <summary>打开日志目录。</summary>
    public RelayCommand OpenLogFolderCommand { get; }

    /// <summary>检查更新（占位）。</summary>
    public RelayCommand CheckUpdateCommand { get; }

    /// <summary>关于。</summary>
    public RelayCommand AboutCommand { get; }

    /// <summary>重新读取设置与统计。</summary>
    public void Reload()
    {
        AppSettings settings = _services.Settings.Current;

        _autoStartEnabled = settings.AutoStartEnabled;
        _ballPositionIndex = (int)settings.FloatingBall.Position;
        _offsetX = settings.FloatingBall.OffsetX;
        _offsetY = settings.FloatingBall.OffsetY;
        _autoHideOnIdle = settings.FloatingBall.AutoHideOnIdle;
        _idleHideSeconds = settings.FloatingBall.IdleHideSeconds;

        OnPropertiesChanged(
            nameof(AutoStartEnabled),
            nameof(RootPath),
            nameof(BallPositionIndex),
            nameof(OffsetX),
            nameof(OffsetY),
            nameof(AutoHideOnIdle),
            nameof(IdleHideSeconds),
            nameof(LanguageText),
            nameof(LogDirectory));

        RefreshLegacyCount();
    }

    private void RefreshLegacyCount()
    {
        string original = _services.Settings.Current.OriginalDesktopPath;

        if (string.IsNullOrWhiteSpace(original) || !Directory.Exists(original))
        {
            LegacyShortcutCount = 0;
            return;
        }

        try
        {
            IReadOnlyList<ShortcutHit> hits = _services.ShortcutScanner.Scan([original], CancellationToken.None);
            LegacyShortcutCount = hits.Count;
        }
        catch (Exception)
        {
            LegacyShortcutCount = 0;
        }
    }

    private void ChangeRoot()
    {
        bool confirmed = _services.Dialogs.Confirm(new ConfirmRequest(
            "更换仓库位置",
            "换位置需要重新走一遍初始化向导。\n\n已经挪走的文件不会被自动搬回来。",
            "重新初始化",
            "取消",
            IsDangerous: true));

        if (!confirmed)
        {
            return;
        }

        _services.Windows.ShowWizard(allowCancel: true);
        Reload();
        SettingsChanged?.Invoke();
    }

    private void RestoreOriginalDesktop()
    {
        bool confirmed = _services.Dialogs.Confirm(new ConfirmRequest(
            "恢复系统默认桌面",
            "这会把桌面换回你最开始用的那个文件夹。\n\n" + Copy.LibraryName + "和已经挪走的文件都不受影响。",
            "恢复默认桌面",
            "取消",
            IsDangerous: true));

        if (!confirmed)
        {
            return;
        }

        bool second = _services.Dialogs.Confirm(new ConfirmRequest(
            "再确认一次",
            "确定现在就把桌面换回去吗？",
            "确定恢复",
            "再想想",
            IsDangerous: true));

        if (!second)
        {
            return;
        }

        if (_services.Health.TryRestoreOriginalDesktop(out string? error))
        {
            _services.Dialogs.ShowInfo("已恢复", "桌面已经换回系统默认位置。");
            SettingsChanged?.Invoke();
        }
        else
        {
            _services.Dialogs.ShowError("没能恢复", error ?? "恢复失败，桌面保持原样。");
        }
    }

    private void CleanupLegacy()
    {
        if (LegacyShortcutCount == 0)
        {
            _services.Dialogs.ShowInfo("没有残留", "旧桌面文件夹里没有残留的图标。");
            return;
        }

        // 6.4 要求"显示数量 + 按钮"；删除动作在 8.4 里没有对应契约（ADR-014 提案），
        // 因此这里只统计、不删文件，不做假按钮。
        _services.Dialogs.ShowInfo(
            "暂时还不能清理",
            $"旧桌面文件夹里有 {LegacyShortcutCount} 个残留图标。\n\n" +
            "删除动作还没有对应的实现（契约里缺一个「清理旧桌面图标」的入口），所以现在只统计、不动文件。\n" +
            "你可以手动到那个文件夹里删掉它们。");
    }

    private void OpenLogFolder()
    {
        Directory.CreateDirectory(LogDirectory);

        if (!_services.Shell.TryOpen(LogDirectory, out string? error))
        {
            _services.Dialogs.ShowError("打不开", error ?? "打不开日志文件夹。");
        }
    }

    private void CheckUpdate()
    {
        _services.Dialogs.ShowInfo("检查更新", "这个版本还没有做自动更新，以后会加上。");
    }

    private void ShowAbout()
    {
        _services.Dialogs.ShowInfo(
            "关于",
            "SmartDesktop\n\n让桌面可以按场景成套切换，文件本体搬离 C 盘。\n目标平台：Windows 10 22H2 及以上 / Windows 11。");
    }

    private void Persist(Func<AppSettings, AppSettings> update)
    {
        try
        {
            AppSettings updated = update(_services.Settings.Current);
            _services.Settings.Save(updated);
            SettingsChanged?.Invoke();
        }
        catch (Exception ex)
        {
            _services.Dialogs.ShowError("没能保存设置", ex.Message);
        }
    }
}
