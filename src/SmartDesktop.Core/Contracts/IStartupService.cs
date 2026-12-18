namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 开机自启契约。
/// </summary>
/// <remarks>
/// 对应 DESIGN.md 5.1：在
/// <c>%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup</c> 下维护
/// <c>SmartDesktop.lnk</c>，自启参数为 <c>--tray</c>。
/// 运行时以程序设置为准，安装器选项只是镜像。
/// </remarks>
public interface IStartupService
{
    /// <summary>当前是否已启用开机自启。</summary>
    /// <returns>自启快捷方式是否存在且有效。</returns>
    bool IsEnabled();

    /// <summary>启用开机自启。</summary>
    void Enable();

    /// <summary>关闭开机自启。</summary>
    void Disable();
}
