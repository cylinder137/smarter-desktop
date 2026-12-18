namespace SmartDesktop.App.Ports;

/// <summary>
/// 主窗口 / 向导窗口的显示控制端口。
/// </summary>
/// <remarks>
/// 悬浮球与设置页需要"打开主窗口""重新初始化"等动作，但 ViewModel 不允许直接操作窗口（8.6）；
/// 真实现位于 <c>App/Services/WindowHost.cs</c>。
/// </remarks>
public interface IWindowHost
{
    /// <summary>显示并激活主程序窗口。</summary>
    void ShowMainWindow();

    /// <summary>以模态方式打开初始化向导。</summary>
    /// <param name="allowCancel">是否允许用户中途退出向导。</param>
    /// <returns>向导是否完整走完。</returns>
    bool ShowWizard(bool allowCancel);

    /// <summary>请求退出程序。</summary>
    void RequestShutdown();
}
