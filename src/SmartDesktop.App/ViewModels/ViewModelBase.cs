using System.Windows.Input;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// ViewModel 基类：忙碌态、进度、取消令牌与后台执行骨架。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 8.6 / 8.8：长耗时操作在后台线程执行（<see cref="Task.Run(Func{CancellationToken, Task})"/>），
/// UI 用进度条 + 文字展示；ViewModel 自身不做 IO，所有 IO 都经注入的契约 / 端口。
/// </para>
/// <para>
/// <see cref="IProgress{T}"/> 在创建时捕获当前同步上下文，因此回调回到 UI 线程，无需额外 Dispatcher。
/// </para>
/// </remarks>
public abstract class ViewModelBase : ObservableObject
{
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    private double _progressPercent;
    private bool _isProgressIndeterminate;

    /// <summary>是否正在执行长耗时操作。</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
                CancelCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>是否空闲（<see cref="IsBusy"/> 的反义，供绑定用）。</summary>
    public bool IsNotBusy => !_isBusy;

    /// <summary>当前阶段说明（面向用户的文案）。</summary>
    public string StatusMessage
    {
        get => _statusMessage;
        protected set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>进度百分比（0-100）。</summary>
    public double ProgressPercent
    {
        get => _progressPercent;
        private set => SetProperty(ref _progressPercent, value);
    }

    /// <summary>进度是否未知（显示不确定进度条）。</summary>
    public bool IsProgressIndeterminate
    {
        get => _isProgressIndeterminate;
        private set => SetProperty(ref _isProgressIndeterminate, value);
    }

    /// <summary>取消当前长耗时操作。</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>构造基类。</summary>
    protected ViewModelBase()
    {
        CancelCommand = new RelayCommand(Cancel, () => IsBusy);
    }

    /// <summary>
    /// 在后台线程执行一段长耗时操作，并维护忙碌态与进度。
    /// </summary>
    /// <param name="work">后台工作；接收进度上报器与取消令牌。</param>
    /// <param name="startMessage">开始时显示的阶段说明。</param>
    /// <param name="completedMessage">成功完成后的阶段说明；为 <see langword="null"/> 时保留最后一条进度文案。</param>
    /// <returns>操作是否正常完成（被取消或抛异常时为 <see langword="false"/>）。</returns>
    protected async Task<bool> RunLongOperationAsync(
        Func<IProgress<ProgressInfo>, CancellationToken, Task> work,
        string startMessage,
        string? completedMessage = null)
    {
        if (IsBusy)
        {
            return false;
        }

        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        var progress = new Progress<ProgressInfo>(OnProgressReported);

        IsBusy = true;
        IsProgressIndeterminate = true;
        ProgressPercent = 0;
        StatusMessage = startMessage;

        try
        {
            await Task.Run(() => work(progress, token), token).ConfigureAwait(true);

            if (completedMessage is not null)
            {
                StatusMessage = completedMessage;
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "已取消。";
            return false;
        }
        catch (Exception ex)
        {
            StatusMessage = $"出了点问题：{ex.Message}";
            return false;
        }
        finally
        {
            IsProgressIndeterminate = false;
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    /// <summary>请求取消当前长耗时操作。</summary>
    protected void Cancel()
    {
        _cts?.Cancel();
    }

    private void OnProgressReported(ProgressInfo info)
    {
        StatusMessage = info.Message;

        if (info.Percent is { } percent)
        {
            IsProgressIndeterminate = false;
            ProgressPercent = Math.Clamp(percent, 0, 100);
        }
        else
        {
            IsProgressIndeterminate = true;
        }
    }
}
