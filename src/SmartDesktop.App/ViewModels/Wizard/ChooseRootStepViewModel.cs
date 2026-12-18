using System.Collections.ObjectModel;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.ViewModels.Wizard;

/// <summary>
/// 步骤 1：选择仓库根目录（DESIGN.md 4.2）。
/// </summary>
/// <remarks>
/// 目录选择器默认推荐非系统盘的大容量可写卷；通过校验后创建目录结构与初始 JSON，
/// 并在这一刻捕获 <c>originalDesktopPath</c>（3.4）。
/// </remarks>
public sealed class ChooseRootStepViewModel : WizardStepViewModel
{
    private readonly List<RootCandidate> _loaded = [];
    private RootCandidate? _selectedCandidate;
    private string _rootPath = string.Empty;

    /// <summary>构造步骤 1。</summary>
    /// <param name="services">依赖集合。</param>
    /// <param name="context">向导上下文。</param>
    public ChooseRootStepViewModel(IAppServices services, WizardContext context)
        : base(services, context)
    {
        BrowseCommand = new RelayCommand(Browse);
    }

    /// <inheritdoc/>
    public override string Title => "选择仓库位置";

    /// <inheritdoc/>
    public override string Description =>
        "桌面图标和大文件以后都放在这里。挑一个空间大的非系统盘（比如 D 盘、E 盘）。";

    /// <summary>推荐的候选目录。</summary>
    public ObservableCollection<RootCandidate> Candidates { get; } = [];

    /// <summary>选中的候选。</summary>
    public RootCandidate? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (SetProperty(ref _selectedCandidate, value) && value is not null)
            {
                RootPath = value.Path;
            }
        }
    }

    /// <summary>仓库根目录（可手动改）。</summary>
    public string RootPath
    {
        get => _rootPath;
        set => SetProperty(ref _rootPath, value);
    }

    /// <summary>【浏览…】。</summary>
    public RelayCommand BrowseCommand { get; }

    /// <inheritdoc/>
    public override Task LoadAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在看看哪些盘空间大…"));

        _loaded.Clear();
        _loaded.AddRange(Services.FileSystem.GetRootCandidates());

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public override void ApplyLoaded()
    {
        Candidates.Clear();
        foreach (RootCandidate candidate in _loaded)
        {
            Candidates.Add(candidate);
        }

        string current = TryReadCurrentRootPath() ?? string.Empty;
        RootPath = !string.IsNullOrWhiteSpace(current)
            ? current
            : Candidates.FirstOrDefault(c => c.IsRecommended)?.Path ?? Candidates.FirstOrDefault()?.Path ?? string.Empty;

        _selectedCandidate = Candidates.FirstOrDefault(c => string.Equals(c.Path, RootPath, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(SelectedCandidate));
    }

    /// <inheritdoc/>
    public override Task<StepOutcome> CommitAsync(IProgress<ProgressInfo> progress, CancellationToken ct)
    {
        progress.Report(new ProgressInfo("正在检查这个位置…"));

        string? error = Services.FileSystem.ValidateRoot(RootPath);
        if (error is not null)
        {
            return Task.FromResult(StepOutcome.Fail(error));
        }

        // 未初始化时读不到设置：此时本地状态指针为空，不存在"另一个仓库"可冲突，
        // 冲突判定交给 RepositoryInitializer（它自己会读本地状态指针，ADR-14）。
        AppSettings? existing = TryReadSettings();

        if (existing is not null
            && RepositoryLayout.IsInitialized(RootPath)
            && !string.Equals(RootPath, existing.RootPath, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(StepOutcome.Fail("这个文件夹已经是另一个仓库了，换一个位置。"));
        }

        Context.PreviousRootPath = existing?.RootPath ?? string.Empty;
        Context.PreviousCurrentDesktopId = existing?.CurrentDesktopId;

        progress.Report(new ProgressInfo("正在建目录…"));

        if (!Services.Repository.TryInitialize(RootPath, out string? initError))
        {
            return Task.FromResult(StepOutcome.Fail(initError ?? "没能建好仓库文件夹。"));
        }

        // 4.2：此刻捕获原始桌面路径，之后所有"恢复默认桌面"都以它为准。
        // 仓库建好后设置才可解析（延迟解析：失败不缓存，此刻重新解析即可成功）。
        AppSettings settings;
        try
        {
            settings = Services.Settings.Current;
        }
        catch (AppServicesUnavailableException ex)
        {
            return Task.FromResult(StepOutcome.Fail(ex.Message));
        }

        string originalDesktop = string.IsNullOrWhiteSpace(settings.OriginalDesktopPath)
            ? Services.KnownFolders.GetDesktopPath()
            : settings.OriginalDesktopPath;

        Services.Settings.Save(settings with
        {
            RootPath = RootPath,
            OriginalDesktopPath = originalDesktop
        });

        Context.RootPath = RootPath;
        Context.OriginalDesktopPath = originalDesktop;

        MarkCommitted();
        RollbackNote = "这一步只是建了文件夹并记下了位置，没有搬动任何东西。";

        return Task.FromResult(StepOutcome.Ok());
    }

    /// <summary>读取当前设置；未初始化（仓库根未知）时返回 <see langword="null"/>。</summary>
    /// <returns>当前设置；取不到时为 <see langword="null"/>。</returns>
    /// <remarks>
    /// 初始化向导的第 1 步正是<strong>要建仓库</strong>，而设置存放在仓库里，
    /// 因此本步不能假定设置可读（ADR-17：取不到时不静默降级，这里显式区分"还没有"与"读到了"）。
    /// </remarks>
    private AppSettings? TryReadSettings()
    {
        try
        {
            return Services.Settings.Current;
        }
        catch (AppServicesUnavailableException)
        {
            return null;
        }
    }

    /// <summary>读取当前仓库根目录；未初始化时返回 <see langword="null"/>。</summary>
    /// <returns>当前仓库根目录；取不到时为 <see langword="null"/>。</returns>
    private string? TryReadCurrentRootPath() => TryReadSettings()?.RootPath;

    /// <inheritdoc/>
    public override Task<string?> RollbackAsync(CancellationToken ct)
    {
        IsCommitted = false;
        return Task.FromResult<string?>(RollbackNote);
    }

    private void Browse()
    {
        string? picked = Services.FolderPicker.PickFolder("选择仓库位置", RootPath);
        if (!string.IsNullOrWhiteSpace(picked))
        {
            RootPath = picked;
        }
    }
}
