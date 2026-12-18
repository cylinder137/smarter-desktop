using System.Windows.Input;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 异步命令：执行期间自动禁用自身，避免重复点击（8.6：长耗时操作不卡 UI）。
/// </summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;
    private bool _isRunning;

    /// <summary>构造异步命令。</summary>
    /// <param name="execute">异步执行逻辑。</param>
    /// <param name="canExecute">可执行判断。</param>
    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);

        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>构造无参异步命令。</summary>
    /// <param name="execute">异步执行逻辑。</param>
    /// <param name="canExecute">可执行判断。</param>
    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <summary>是否正在执行。</summary>
    public bool IsRunning => _isRunning;

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke(parameter) ?? true);

    /// <inheritdoc/>
    public async void Execute(object? parameter) => await ExecuteAsync(parameter).ConfigureAwait(true);

    /// <summary>执行命令并等待完成（供测试与需要等待的场景使用）。</summary>
    /// <param name="parameter">命令参数。</param>
    /// <returns>异步任务。</returns>
    public async Task ExecuteAsync(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isRunning = true;
        RaiseCanExecuteChanged();

        try
        {
            await _execute(parameter).ConfigureAwait(true);
        }
        finally
        {
            _isRunning = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>通知绑定系统重新评估 <see cref="CanExecute"/>。</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
