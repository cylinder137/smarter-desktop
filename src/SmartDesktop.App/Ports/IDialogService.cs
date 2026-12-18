using SmartDesktop.App.Ports.Models;

namespace SmartDesktop.App.Ports;

/// <summary>
/// MVVM 对话框服务抽象（DESIGN.md 8.6：弹窗一律走对话框服务，便于自动化测试与后续换壳）。
/// </summary>
/// <remarks>
/// 全部方法在 UI 线程调用；实现方负责模态窗口与返回值。
/// ViewModel 只依赖本接口，不直接接触任何 WPF 窗口类型。
/// </remarks>
public interface IDialogService
{
    /// <summary>提示信息。</summary>
    /// <param name="title">标题。</param>
    /// <param name="message">正文（面向用户的文案）。</param>
    void ShowInfo(string title, string message);

    /// <summary>提示警告。</summary>
    /// <param name="title">标题。</param>
    /// <param name="message">正文（面向用户的文案）。</param>
    void ShowWarning(string title, string message);

    /// <summary>提示错误。</summary>
    /// <param name="title">标题。</param>
    /// <param name="message">正文（面向用户的文案）。</param>
    void ShowError(string title, string message);

    /// <summary>二次确认。</summary>
    /// <param name="request">确认请求（标题、正文、按钮文案、是否危险操作）。</param>
    /// <returns>用户是否确认。</returns>
    bool Confirm(ConfirmRequest request);

    /// <summary>单行文本输入。</summary>
    /// <param name="request">输入请求（标题、提示、默认值、校验函数）。</param>
    /// <returns>用户输入的文本；取消时为 <see langword="null"/>。</returns>
    string? Input(InputRequest request);

    /// <summary>从若干【桌面】中选择一个。</summary>
    /// <param name="request">选择请求。</param>
    /// <returns>选中的桌面 id；取消时为 <see langword="null"/>。</returns>
    string? ChooseDesktop(ChooseDesktopRequest request);

    /// <summary>勾选链接库条目（6.2 编辑链接面板）。</summary>
    /// <param name="request">勾选请求。</param>
    /// <returns>勾选后的条目 id 列表；取消时为 <see langword="null"/>。</returns>
    IReadOnlyList<string>? PickLinks(LinkPickerRequest request);

    /// <summary>展示一份多行报告（更新链接库报告、迁移结果等）。</summary>
    /// <param name="request">报告请求。</param>
    void ShowReport(ReportRequest request);
}
