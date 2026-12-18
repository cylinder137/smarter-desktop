namespace SmartDesktop.App.Ports;

/// <summary>
/// 打开路径端口：设置页「打开日志目录」、链接库「定位」等动作。
/// </summary>
/// <remarks>
/// ViewModel 不做 IO（8.8）；真实现用 <see cref="System.Diagnostics.Process"/> 交给 Shell 打开，
/// 不涉及 P/Invoke。
/// </remarks>
public interface IShellLauncher
{
    /// <summary>用系统默认方式打开一个文件或文件夹。</summary>
    /// <param name="path">文件或文件夹路径。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否已成功交给系统打开。</returns>
    bool TryOpen(string path, out string? error);
}
