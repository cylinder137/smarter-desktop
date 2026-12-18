namespace SmartDesktop.App.Ports.Models;

/// <summary>
/// 向导步骤 1 的仓库根目录候选（DESIGN.md 4.2）。
/// </summary>
/// <param name="Path">建议的根目录绝对路径，例如 <c>D:\SmartDesktop</c>。</param>
/// <param name="DriveName">所在卷的显示名，例如 <c>D:</c>。</param>
/// <param name="FreeBytes">可用空间（字节）。</param>
/// <param name="IsRecommended">是否为推荐项（非系统盘的大容量可写卷）。</param>
public sealed record RootCandidate(string Path, string DriveName, long FreeBytes, bool IsRecommended)
{
    /// <summary>下拉框里显示的文案。</summary>
    public string DisplayText =>
        $"{(IsRecommended ? "推荐 · " : string.Empty)}{DriveName} 可用 {FreeText} → {Path}";

    /// <summary>可用空间的易读写法。</summary>
    public string FreeText
    {
        get
        {
            double gb = FreeBytes / 1024d / 1024d / 1024d;
            return gb >= 1 ? $"{gb:0.#} GB" : $"{FreeBytes / 1024d / 1024d:0} MB";
        }
    }
}
