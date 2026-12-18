using System.IO;
using System.Windows;
using Microsoft.Win32;
using SmartDesktop.App.Ports;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IFolderPicker"/> 的真实实现：WPF 自带的文件夹选择对话框。
/// </summary>
/// <remarks>
/// 使用 <see cref="OpenFolderDialog"/>（WPF），不引入 WinForms（DESIGN.md 8.6：不混用两套 DPI 模型）。
/// </remarks>
public sealed class FolderPickerService : IFolderPicker
{
    /// <inheritdoc/>
    public string? PickFolder(string title, string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        Window? owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
            ?? Application.Current?.MainWindow;

        bool? result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == true ? dialog.FolderName : null;
    }
}
