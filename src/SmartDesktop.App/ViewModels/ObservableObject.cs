using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SmartDesktop.App.ViewModels;

/// <summary>
/// 手写 <see cref="INotifyPropertyChanged"/> 基类（DESIGN.md 8.6：不引入 MVVM 框架）。
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>给属性赋值并在值变化时通知绑定。</summary>
    /// <typeparam name="T">属性类型。</typeparam>
    /// <param name="field">后备字段引用。</param>
    /// <param name="value">新值。</param>
    /// <param name="propertyName">属性名；由编译器自动填充。</param>
    /// <returns>值是否发生变化。</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>通知某个属性已变化。</summary>
    /// <param name="propertyName">属性名；由编译器自动填充。</param>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>批量通知多个属性已变化。</summary>
    /// <param name="propertyNames">属性名集合。</param>
    protected void OnPropertiesChanged(params string[] propertyNames)
    {
        foreach (string name in propertyNames)
        {
            OnPropertyChanged(name);
        }
    }
}
