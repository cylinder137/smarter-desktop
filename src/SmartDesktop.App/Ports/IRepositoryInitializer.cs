namespace SmartDesktop.App.Ports;

/// <summary>
/// 仓库初始化端口：创建目录结构与初始 JSON 文件。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 4.2「通过后创建 links、files、.smartsd 及初始 JSON 文件」。
/// </para>
/// <para>
/// 8.4 冻结的契约里没有任何接口能写 <c>desktops.json</c> / <c>links.json</c>
/// （<c>IJsonStore</c> 属于 <c>Core/Storage</c>，不是对外契约面），
/// 因此 E 轨先定义本端口（ADR-014 提案）。
/// </para>
/// </remarks>
public interface IRepositoryInitializer
{
    /// <summary>初始化仓库根目录。</summary>
    /// <param name="rootPath">仓库根目录绝对路径。</param>
    /// <param name="error">失败时给出面向用户的中文文案，成功时为 <see langword="null"/>。</param>
    /// <returns>是否成功；失败时不留半成品目录结构。</returns>
    bool TryInitialize(string rootPath, out string? error);
}
