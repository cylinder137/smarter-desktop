using System.Diagnostics;
using SmartDesktop.App.Ports;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IShellLauncher"/> 的真实实现：交给系统 Shell 打开路径。
/// </summary>
/// <remarks>
/// 不涉及 P/Invoke；<c>UseShellExecute = true</c> 由 Shell 决定用哪个程序打开。
/// </remarks>
public sealed class ShellLauncherService : IShellLauncher
{
    /// <inheritdoc/>
    public bool TryOpen(string path, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "没有可打开的位置。";
            return false;
        }

        try
        {
            var info = new ProcessStartInfo(path)
            {
                UseShellExecute = true
            };

            Process.Start(info);
            return true;
        }
        catch (Exception ex)
        {
            error = $"打不开这个位置：{ex.Message}";
            return false;
        }
    }
}
