namespace SmartDesktop.Core.Contracts;

/// <summary>
/// 仓库初始化契约（DESIGN.md 4.2、ADR-18 §5）。
/// </summary>
/// <remarks>
/// 初始化向导第 1 步通过后调用：创建 <c>links</c>、<c>files</c>、<c>.smartsd</c>
/// 与三份初始 JSON 文件。
/// </remarks>
public interface IRepositoryInitializer
{
    /// <summary>初始化仓库根目录。</summary>
    /// <param name="rootPath">仓库根目录绝对路径。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否成功；失败时不留半成品目录结构。</returns>
    bool TryInitialize(string rootPath, out string? error);
}
