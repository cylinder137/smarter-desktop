using System.Windows.Input;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 手写 <see cref="ICommand"/>（DESIGN.md 8.6：不引入 MVVM 框架）。
/// </summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    /// <summary>构造命令。</summary>
    /// <param name="execute">执行逻辑。</param>
    /// <param name="canExecute">可执行判断；为 <see langword="null"/> 时恒可执行。</param>
    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);

        _execute = execute;
        _canExecute = canExecute;
    }

    /// <summary>构造无参命令。</summary>
    /// <param name="execute">执行逻辑。</param>
    /// <param name="canExecute">可执行判断。</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    /// <inheritdoc/>
    public void Execute(object? parameter) => _execute(parameter);

    /// <summary>通知绑定系统重新评估 <see cref="CanExecute"/>。</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// 泛型参数命令，省去调用侧的强制类型转换。
/// </summary>
/// <typeparam name="T">命令参数类型。</typeparam>
public sealed class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    /// <summary>构造命令。</summary>
    /// <param name="execute">执行逻辑。</param>
    /// <param name="canExecute">可执行判断。</param>
    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        ArgumentNullException.ThrowIfNull(execute);

        _execute = execute;
        _canExecute = canExecute;
    }

    /// <inheritdoc/>
    public event EventHandler? CanExecuteChanged;

    /// <inheritdoc/>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(Cast(parameter)) ?? true;

    /// <inheritdoc/>
    public void Execute(object? parameter) => _execute(Cast(parameter));

    /// <summary>通知绑定系统重新评估 <see cref="CanExecute"/>。</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

    private static T? Cast(object? parameter) => parameter is T typed ? typed : default;
}
