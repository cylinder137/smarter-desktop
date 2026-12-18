namespace SmartDesktop.Core.Migration;

/// <summary>
/// 迁入目标路径的同名冲突处理（DESIGN.md 4.3 / 7.6）。
/// </summary>
/// <remarks>
/// 规则：<c>报告.txt</c> → <c>报告 (2).txt</c> → <c>报告 (3).txt</c>；目录同理但无扩展名。
/// 冲突判定同时覆盖<strong>磁盘上已存在的项</strong>与<strong>本次计划中已分配的目标名</strong>，
/// 因此同一批里两个源目录各有一个 <c>报告.txt</c> 时，后者会拿到 <c>报告 (2).txt</c>，不会互相覆盖。
/// </remarks>
internal sealed class TargetPathResolver
{
    private readonly string _targetDirectory;
    private readonly HashSet<string> _reserved = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>构造目标路径解析器。</summary>
    /// <param name="targetDirectory">迁入目标目录（<c>&lt;root&gt;\files</c>）。</param>
    /// <exception cref="ArgumentException"><paramref name="targetDirectory"/> 为空。</exception>
    internal TargetPathResolver(string targetDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);
        _targetDirectory = Path.GetFullPath(targetDirectory);
    }

    /// <summary>为一项分配不冲突的目标路径。</summary>
    /// <param name="name">源项名称（文件名或目录名，含扩展名）。</param>
    /// <returns>目标目录下的绝对路径，保证本次解析器生命周期内不重复。</returns>
    internal string Resolve(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        string candidate = Path.Combine(_targetDirectory, name);
        if (!IsTaken(candidate))
        {
            _reserved.Add(candidate);
            return candidate;
        }

        string stem = Path.GetFileNameWithoutExtension(name);
        string extension = Path.GetExtension(name);

        // 4.3：同名冲突时加序号后缀 (2)、(3)……
        for (int n = 2; n < int.MaxValue; n++)
        {
            candidate = Path.Combine(_targetDirectory, $"{stem} ({n}){extension}");
            if (!IsTaken(candidate))
            {
                _reserved.Add(candidate);
                return candidate;
            }
        }

        throw new InvalidOperationException($"无法为「{name}」分配不冲突的目标名。");
    }

    /// <summary>把一个已确定的目标路径登记为占用（供归档等外部已分配路径的场景使用）。</summary>
    /// <param name="path">已占用的目标路径。</param>
    internal void Reserve(string path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            _reserved.Add(Path.GetFullPath(path));
        }
    }

    private bool IsTaken(string candidate) =>
        _reserved.Contains(candidate) || File.Exists(candidate) || Directory.Exists(candidate);
}
