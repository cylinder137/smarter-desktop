using System.IO;
using SmartDesktop.App.Composition;
using SmartDesktop.App.Ports;
using SmartDesktop.App.Ports.Models;
using SmartDesktop.Core.Contracts;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests.Fakes;

/// <summary>
/// E 轨测试用的假实现集合（DESIGN.md 9.1 / 9.2：假实现只放测试项目，不得进入 Core）。
/// </summary>
/// <remarks>
/// 全部是内存实现，不碰磁盘、不改系统状态；契约与端口的形状与真实现一致，
/// 因此视图模型测试覆盖的是"界面与交互"，不是 Core 的算法。
/// </remarks>
public sealed class FakeSettingsStore : ISettingsStore
{
    public AppSettings Current { get; private set; } = new();

    public int SaveCount { get; private set; }

    public void Save(AppSettings settings)
    {
        Current = settings;
        SaveCount++;
    }
}

public sealed class FakeKnownFolderService : IKnownFolderService
{
    public string DesktopPath { get; set; } = @"C:\Users\Test\Desktop";

    public string PublicDesktopPath { get; set; } = @"C:\Users\Public\Desktop";

    public string? SetError { get; set; }

    public string? LastSetPath { get; private set; }

    public string GetDesktopPath() => DesktopPath;

    public string GetPublicDesktopPath() => PublicDesktopPath;

    public bool TrySetDesktopPath(string path, out string? error)
    {
        if (SetError is not null)
        {
            error = SetError;
            return false;
        }

        LastSetPath = path;
        DesktopPath = path;
        error = null;
        return true;
    }
}

public sealed class FakeShellRefreshService : IShellRefreshService
{
    public int PathChangedCount { get; private set; }

    public int AssociationsChangedCount { get; private set; }

    public int ForceRefreshCount { get; private set; }

    public void NotifyPathChanged(string path) => PathChangedCount++;

    public void NotifyAssociationsChanged() => AssociationsChangedCount++;

    public bool ForceRefresh()
    {
        ForceRefreshCount++;
        return true;
    }
}

public sealed class FakeShortcutParser : IShortcutParser
{
    public ShortcutInfo Parse(string lnkPath) => new()
    {
        TargetPath = lnkPath + ".target",
        IsFolder = false
    };

    public string? NormalizeTarget(ShortcutInfo info, string lnkPath) => info.TargetPath?.ToLowerInvariant();

    public Reachability Check(ShortcutInfo info, string lnkPath) => Reachability.Reachable(info.TargetPath);
}

public sealed class FakeShortcutScanner : IShortcutScanner
{
    public List<ShortcutHit> Hits { get; } = [];

    public IReadOnlyList<ShortcutHit> Scan(IEnumerable<string> roots, CancellationToken ct)
    {
        List<string> rootList = roots.ToList();

        return Hits
            .Where(h => rootList.Count == 0 || rootList.Any(r => h.LnkPath.StartsWith(r, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}

public sealed class FakeLibraryService : ILibraryService
{
    public List<LibraryItem> Items { get; } = [];

    public List<string> LastScanRoots { get; } = [];

    public LinkUpdateReport? NextUpdateReport { get; set; }

    public ReachabilityAudit? NextAudit { get; set; }

    public IReadOnlyList<LibraryItem> GetItems(bool includeRemoved = false) =>
        Items.Where(i => includeRemoved || !i.Removed).ToList();

    public LibraryItem Upsert(LibraryItem item, string lnkSourcePath)
    {
        int index = Items.FindIndex(i => i.Id == item.Id);
        if (index >= 0)
        {
            Items[index] = item;
        }
        else
        {
            Items.Add(item);
        }

        return item;
    }

    public void SetRemoved(string id, bool removed)
    {
        int index = Items.FindIndex(i => i.Id == id);
        if (index >= 0)
        {
            Items[index] = Items[index] with { Removed = removed };
        }
    }

    public LinkUpdateReport UpdateLibrary(IEnumerable<string> scanRoots, CancellationToken ct)
    {
        LastScanRoots.Clear();
        LastScanRoots.AddRange(scanRoots);

        return NextUpdateReport ?? new LinkUpdateReport
        {
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow
        };
    }

    public ReachabilityAudit AuditReachability(CancellationToken ct) =>
        NextAudit ?? new ReachabilityAudit { CheckedAt = DateTime.UtcNow };
}

public sealed class FakeDesktopService : IDesktopService
{
    private readonly List<DesktopDefinition> _desktops = [];
    private readonly ISettingsStore? _settings;
    private int _nextId = 1;

    public FakeDesktopService(ISettingsStore? settings = null)
    {
        _settings = settings;
    }

    public List<DesktopDefinition> Desktops => _desktops;

    public string RootPath { get; set; } = @"D:\SmartDesktop";

    public bool SwitchResult { get; set; } = true;

    public string? SwitchError { get; set; }

    public string? LastSwitchedId { get; private set; }

    public List<(string Id, bool KeepFiles)> Deleted { get; } = [];

    public IReadOnlyList<DesktopDefinition> GetDesktops() => _desktops.ToList();

    public DesktopDefinition Create(string displayName, IEnumerable<string>? initialShortcutIds = null)
    {
        string folder = RepositoryLayout.SanitizeFolderName(displayName, _nextId);

        // ADR-12：目录名必须唯一，冲突追加序号。
        string candidate = folder;
        int suffix = 2;
        while (_desktops.Any(d => string.Equals(d.FolderName, candidate, StringComparison.OrdinalIgnoreCase))
            || RepositoryLayout.IsReservedFolderName(candidate))
        {
            candidate = $"{folder} ({suffix++})";
        }

        var definition = new DesktopDefinition
        {
            Id = $"d-{_nextId++:D4}",
            DisplayName = displayName,
            FolderName = candidate,
            Path = Path.Combine(RootPath, candidate),
            Kind = DesktopKind.Normal,
            ShortcutIds = initialShortcutIds?.ToList() ?? [],
            CreatedAt = DateTime.UtcNow
        };

        _desktops.Add(definition);
        return definition;
    }

    public void Rename(string desktopId, string newDisplayName)
    {
        int index = _desktops.FindIndex(d => d.Id == desktopId);
        if (index >= 0)
        {
            _desktops[index] = _desktops[index] with { DisplayName = newDisplayName };
        }
    }

    public void Delete(string desktopId, bool keepFiles)
    {
        Deleted.Add((desktopId, keepFiles));
        _desktops.RemoveAll(d => d.Id == desktopId);
    }

    public bool SwitchTo(string desktopId, out string? error)
    {
        LastSwitchedId = desktopId;

        if (!SwitchResult)
        {
            error = SwitchError ?? "切换失败";
            return false;
        }

        if (_settings is not null)
        {
            _settings.Save(_settings.Current with { CurrentDesktopId = desktopId });
        }

        error = null;
        return true;
    }

    public void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        int index = _desktops.FindIndex(d => d.Id == desktopId);
        if (index >= 0)
        {
            _desktops[index] = _desktops[index] with { ShortcutIds = shortcutIds.ToList() };
        }
    }

    public void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        int index = _desktops.FindIndex(d => d.Id == desktopId);
        if (index < 0)
        {
            return;
        }

        List<string> merged = _desktops[index].ShortcutIds.ToList();
        foreach (string id in shortcutIds)
        {
            if (!merged.Contains(id, StringComparer.Ordinal))
            {
                merged.Add(id);
            }
        }

        _desktops[index] = _desktops[index] with { ShortcutIds = merged };
    }
}

public sealed class FakeFileMigrationService : IFileMigrationService
{
    public List<MigrationPlanItem> PlannedItems { get; } = [];

    public List<MigrationPlan> ExecutedPlans { get; } = [];

    public string TargetDirectory { get; set; } = @"D:\SmartDesktop\files";

    public bool FailAll { get; set; }

    public MigrationPlan Plan(IReadOnlyList<string> sourceRoots) => new()
    {
        CreatedAt = DateTime.UtcNow,
        TargetDirectory = TargetDirectory,
        SourceRoots = sourceRoots.ToList(),
        Items = PlannedItems.Select(i => i with { }).ToList()
    };

    public MigrationResult Execute(MigrationPlan plan, bool useRecycleBin)
    {
        ExecutedPlans.Add(plan);

        List<MigrationResultItem> items = plan.Items
            .Where(i => i.Selected)
            .Select(i => new MigrationResultItem
            {
                SourcePath = i.SourcePath,
                TargetPath = FailAll ? null : i.PlannedTargetPath,
                Status = FailAll ? MigrationStatus.Failed : MigrationStatus.Moved,
                Error = FailAll ? "文件正被占用" : null,
                MovedBytes = i.SizeBytes
            })
            .ToList();

        return new MigrationResult
        {
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow,
            Items = items
        };
    }
}

public sealed class FakeStartupService : IStartupService
{
    public bool Enabled { get; private set; }

    public int EnableCount { get; private set; }

    public int DisableCount { get; private set; }

    public bool IsEnabled() => Enabled;

    public void Enable()
    {
        Enabled = true;
        EnableCount++;
    }

    public void Disable()
    {
        Enabled = false;
        DisableCount++;
    }
}

public sealed class FakeHealthService : IHealthService
{
    public HealthReport Report { get; set; } = new()
    {
        CheckedAt = DateTime.UtcNow,
        IsInitialized = true,
        IsRootVolumeReady = true,
        IsCurrentDesktopAvailable = true
    };

    public bool RestoreResult { get; set; } = true;

    public string? RestoreError { get; set; }

    public int RestoreCount { get; private set; }

    public HealthReport Check() => Report;

    public bool TryRestoreOriginalDesktop(out string? error)
    {
        RestoreCount++;
        error = RestoreResult ? null : RestoreError ?? "恢复失败";
        return RestoreResult;
    }
}

public sealed class FakeElevationService : IElevationService
{
    public ElevationResult? NextResult { get; set; }

    /// <summary>与 payload 写盘器联动：自动按最后一次 payload 的操作生成逐项结果。</summary>
    public FakeElevationPayloadWriter? PayloadWriter { get; set; }

    public bool AutoSucceed { get; set; } = true;

    public bool IsCancelled { get; set; }

    public string? LastPayloadPath { get; private set; }

    public Task<ElevationResult> RunElevatedAsync(string payloadPath, CancellationToken ct)
    {
        LastPayloadPath = payloadPath;

        if (NextResult is not null)
        {
            return Task.FromResult(NextResult);
        }

        if (IsCancelled)
        {
            return Task.FromResult(new ElevationResult
            {
                PayloadPath = payloadPath,
                IsCancelled = true
            });
        }

        List<ElevationOperation> operations = PayloadWriter?.LastOperations.ToList() ?? [];

        var results = operations
            .Select(o => new ElevationOperationResult { Operation = o, IsSuccess = AutoSucceed })
            .ToList();

        return Task.FromResult(new ElevationResult
        {
            PayloadPath = payloadPath,
            IsSuccess = AutoSucceed,
            ExitCode = 0,
            Operations = results
        });
    }
}

public sealed class FakeWindowStyleService : IWindowStyleService
{
    public nint? LastHandle { get; private set; }

    public bool Result { get; set; } = true;

    public bool TryApplyFloatingBallStyles(nint windowHandle, out string? error)
    {
        LastHandle = windowHandle;
        error = Result ? null : "端口未接通";
        return Result;
    }
}

public sealed class FakeDesktopLinkEditor : IDesktopLinkEditor
{
    private readonly FakeDesktopService _desktops;

    public FakeDesktopLinkEditor(FakeDesktopService desktops)
    {
        _desktops = desktops;
    }

    public void SetShortcutIds(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        int index = _desktops.Desktops.FindIndex(d => d.Id == desktopId);
        if (index >= 0)
        {
            _desktops.Desktops[index] = _desktops.Desktops[index] with { ShortcutIds = shortcutIds.ToList() };
        }
    }

    public void AddShortcuts(string desktopId, IReadOnlyCollection<string> shortcutIds)
    {
        int index = _desktops.Desktops.FindIndex(d => d.Id == desktopId);
        if (index < 0)
        {
            return;
        }

        List<string> merged = _desktops.Desktops[index].ShortcutIds
            .Concat(shortcutIds)
            .Distinct()
            .ToList();

        _desktops.Desktops[index] = _desktops.Desktops[index] with { ShortcutIds = merged };
    }
}

public sealed class FakeLibraryItemEditor : ILibraryItemEditor
{
    private readonly FakeLibraryService _library;
    private readonly HashSet<string> _common = [];

    public FakeLibraryItemEditor(FakeLibraryService library)
    {
        _library = library;
    }

    public LibraryReconcileReport NextReconcileReport { get; set; } = new();

    public int ReconcileCount { get; private set; }

    public void Rename(string itemId, string newDisplayName)
    {
        int index = _library.Items.FindIndex(i => i.Id == itemId);
        if (index >= 0)
        {
            _library.Items[index] = _library.Items[index] with { DisplayName = newDisplayName };
        }
    }

    public IReadOnlySet<string> GetCommonItemIds() => _common;

    public bool TrySetCommon(string itemId, bool isCommon, out string? error)
    {
        if (isCommon)
        {
            _common.Add(itemId);
        }
        else
        {
            _common.Remove(itemId);
        }

        error = null;
        return true;
    }

    public bool TryCreateShortcut(string targetPath, string displayName, out string? error)
    {
        string id = LinkId.FromNormalizedTarget(targetPath.ToLowerInvariant());

        _library.Items.Add(new LibraryItem
        {
            Id = id,
            DisplayName = displayName,
            FileName = displayName + ".lnk",
            TargetPath = targetPath,
            NormalizedTarget = targetPath.ToLowerInvariant(),
            AddedAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            SourcePaths = []
        });

        error = null;
        return true;
    }

    public LibraryReconcileReport Reconcile()
    {
        ReconcileCount++;
        return NextReconcileReport;
    }
}

public sealed class FakeFileSystemProbe : IFileSystemProbe
{
    public List<RootCandidate> Candidates { get; } = [];

    public string? ValidationError { get; set; }

    public IReadOnlyList<RootCandidate> GetRootCandidates() => Candidates;

    public string? ValidateRoot(string path) => ValidationError;
}

public sealed class FakeShellLauncher : IShellLauncher
{
    public List<string> Opened { get; } = [];

    public bool Result { get; set; } = true;

    public bool TryOpen(string path, out string? error)
    {
        Opened.Add(path);
        error = Result ? null : "打不开";
        return Result;
    }
}

public sealed class FakeFolderPicker : IFolderPicker
{
    public string? NextResult { get; set; }

    public string? PickFolder(string title, string? initialDirectory) => NextResult;
}

public sealed class FakeElevationPayloadWriter : IElevationPayloadWriter
{
    public List<ElevationOperation> LastOperations { get; } = [];

    public int CleanupCount { get; private set; }

    public string? WritePayload(IReadOnlyList<ElevationOperation> operations)
    {
        LastOperations.Clear();
        LastOperations.AddRange(operations);
        return operations.Count == 0 ? null : @"C:\temp\payload.json";
    }

    public void Cleanup(string? payloadPath) => CleanupCount++;
}

public sealed class FakeWindowHost : IWindowHost
{
    public int ShowMainWindowCount { get; private set; }

    public int ShowWizardCount { get; private set; }

    public bool WizardResult { get; set; } = true;

    public int ShutdownCount { get; private set; }

    public void ShowMainWindow() => ShowMainWindowCount++;

    public bool ShowWizard(bool allowCancel)
    {
        ShowWizardCount++;
        return WizardResult;
    }

    public void RequestShutdown() => ShutdownCount++;
}

public sealed class FakeDialogService : IDialogService
{
    public List<(string Title, string Message)> Infos { get; } = [];

    public List<(string Title, string Message)> Warnings { get; } = [];

    public List<(string Title, string Message)> Errors { get; } = [];

    public List<ConfirmRequest> Confirms { get; } = [];

    public Queue<bool> ConfirmAnswers { get; } = new();

    public List<InputRequest> Inputs { get; } = [];

    public Queue<string?> InputAnswers { get; } = new();

    public List<ChooseDesktopRequest> DesktopRequests { get; } = [];

    public Queue<string?> DesktopAnswers { get; } = new();

    public List<LinkPickerRequest> LinkRequests { get; } = [];

    public Queue<IReadOnlyList<string>?> LinkAnswers { get; } = new();

    public List<ReportRequest> Reports { get; } = [];

    public void ShowInfo(string title, string message) => Infos.Add((title, message));

    public void ShowWarning(string title, string message) => Warnings.Add((title, message));

    public void ShowError(string title, string message) => Errors.Add((title, message));

    public bool Confirm(ConfirmRequest request)
    {
        Confirms.Add(request);
        return ConfirmAnswers.Count > 0 ? ConfirmAnswers.Dequeue() : true;
    }

    public string? Input(InputRequest request)
    {
        Inputs.Add(request);

        if (InputAnswers.Count > 0)
        {
            string? answer = InputAnswers.Dequeue();
            return request.Validate is not null && answer is not null && request.Validate(answer) is not null ? null : answer;
        }

        return null;
    }

    public string? ChooseDesktop(ChooseDesktopRequest request)
    {
        DesktopRequests.Add(request);
        return DesktopAnswers.Count > 0 ? DesktopAnswers.Dequeue() : request.Options.FirstOrDefault().Id;
    }

    public IReadOnlyList<string>? PickLinks(LinkPickerRequest request)
    {
        LinkRequests.Add(request);
        return LinkAnswers.Count > 0 ? LinkAnswers.Dequeue() : null;
    }

    public void ShowReport(ReportRequest request) => Reports.Add(request);
}

/// <summary>
/// 把上面的假实现装配成 <see cref="IAppServices"/>，供视图模型测试与开发期 <c>--services</c> 使用。
/// </summary>
public sealed class FakeBundle
{
    public FakeBundle()
    {
        Desktops = new FakeDesktopService(Settings);
        DesktopLinks = new FakeDesktopLinkEditor(Desktops);
        LibraryItems = new FakeLibraryItemEditor(Library);
        Elevation.PayloadWriter = ElevationPayloads;

        Services = new AppServices(
            KnownFolders,
            ShellRefresh,
            ShortcutParser,
            ShortcutScanner,
            Library,
            Desktops,
            FileMigration,
            Startup,
            Health,
            Elevation,
            Settings,
            WindowStyles,
            DesktopLinks,
            LibraryItems,
            Repository,
            FileSystem,
            Shell,
            FolderPicker,
            Dialogs,
            ElevationPayloads,
            Windows);
    }

    public FakeSettingsStore Settings { get; } = new();

    public FakeKnownFolderService KnownFolders { get; } = new();

    public FakeShellRefreshService ShellRefresh { get; } = new();

    public FakeShortcutParser ShortcutParser { get; } = new();

    public FakeShortcutScanner ShortcutScanner { get; } = new();

    public FakeLibraryService Library { get; } = new();

    public FakeDesktopService Desktops { get; }

    public FakeFileMigrationService FileMigration { get; } = new();

    public FakeStartupService Startup { get; } = new();

    public FakeHealthService Health { get; } = new();

    public FakeElevationService Elevation { get; } = new();

    public FakeWindowStyleService WindowStyles { get; } = new();

    public FakeDesktopLinkEditor DesktopLinks { get; }

    public FakeLibraryItemEditor LibraryItems { get; }

    public FakeRepositoryInitializer Repository { get; } = new();

    public FakeFileSystemProbe FileSystem { get; } = new();

    public FakeShellLauncher Shell { get; } = new();

    public FakeFolderPicker FolderPicker { get; } = new();

    public FakeDialogService Dialogs { get; } = new();

    public FakeElevationPayloadWriter ElevationPayloads { get; } = new();

    public FakeWindowHost Windows { get; } = new();

    public IAppServices Services { get; }
}

public sealed class FakeRepositoryInitializer : IRepositoryInitializer
{
    public bool Result { get; set; } = true;

    public string? Error { get; set; }

    public string? LastRootPath { get; private set; }

    /// <summary>初始化成功后触发；用于模拟"仓库建好后本地状态指针才有 rootPath"（ADR-14）。</summary>
    public event Action? Initialized;

    public bool TryInitialize(string rootPath, out string? error)
    {
        LastRootPath = rootPath;

        if (!Result)
        {
            error = Error ?? "初始化失败";
            return false;
        }

        Initialized?.Invoke();

        error = null;
        return true;
    }
}

/// <summary>
/// 开发期依赖提供者：<c>SmartDesktop.App.exe --services &lt;本程序集&gt;</c> 时被加载。
/// </summary>
/// <remarks>
/// 环境变量 <c>SMARTDESKTOP_FAKE_NOT_INITIALIZED=1</c> 时把健康检查置为"未初始化"，
/// 用于手动验证"启动即走向导"这条路径（4.x）。仅供开发期手工验证，不影响单测。
/// </remarks>
public sealed class FakeAppServicesProvider : IAppServicesProvider
{
    /// <summary>未初始化开关的环境变量名。</summary>
    public const string NotInitializedVariable = "SMARTDESKTOP_FAKE_NOT_INITIALIZED";

    /// <inheritdoc/>
    public IAppServices Create()
    {
        var bundle = new FakeBundle();

        if (Environment.GetEnvironmentVariable(NotInitializedVariable) == "1")
        {
            bundle.Health.Report = bundle.Health.Report with
            {
                IsInitialized = false,
                IsRootVolumeReady = false,
                IsCurrentDesktopAvailable = false,
                Issues = [new HealthIssue { Code = HealthIssueCode.NotInitialized, Message = "还没初始化" }]
            };
        }

        return bundle.Services;
    }
}
