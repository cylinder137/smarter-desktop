namespace SmartDesktop.App.Ports;

/// <summary>
/// 文件夹选择端口：向导步骤 1 的目录选择器。
/// </summary>
/// <remarks>
/// 真实现用 WPF 的 <c>Microsoft.Win32.OpenFolderDialog</c>，不引入 WinForms（8.6）。
/// </remarks>
public interface IFolderPicker
{
    /// <summary>弹出文件夹选择对话框。</summary>
    /// <param name="title">对话框标题。</param>
    /// <param name="initialDirectory">初始目录；为 <see langword="null"/> 时由实现方决定。</param>
    /// <returns>用户选定的目录；取消时为 <see langword="null"/>。</returns>
    string? PickFolder(string title, string? initialDirectory);
}
