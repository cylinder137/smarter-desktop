using SmartDesktop.Core.Models;
using SmartDesktop.Core.Storage;

namespace SmartDesktop.Core.Sync;

/// <summary>
/// links.json 的进程内读写门面（任务书 §5）。
/// </summary>
/// <remarks>
/// <para>
/// <see cref="LibraryService"/> 与 <see cref="LibraryItemEditor"/> 是两个实例，若各自维护私有锁，
/// 并发「读-改-写」会互相丢更新。本门面把链接库文档的进程内锁与 <see cref="IJsonStore"/>
/// 原子写收拢到一处，两个实例共用同一份；组合根保证注入的是同一个实例。
/// </para>
/// </remarks>
internal sealed class LibraryLinksStore
{
    private readonly IJsonStore _store;
    private readonly object _sync = new();

    /// <summary>links 目录绝对路径。</summary>
    public string LinksDirectory { get; }

    /// <summary>links.json 绝对路径。</summary>
    public string LinksFilePath { get; }

    public LibraryLinksStore(IJsonStore store, string rootPath)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        _store = store;
        LinksDirectory = RepositoryLayout.GetLinksDirectory(rootPath);
        LinksFilePath = RepositoryLayout.GetLinksFilePath(rootPath);
    }

    /// <summary>在共享锁内读取文档。</summary>
    public LinkLibraryDocument LoadDocument()
    {
        lock (_sync)
        {
            return _store.Load<LinkLibraryDocument>(LinksFilePath).Value;
        }
    }

    /// <summary>在共享锁内执行一次「读-改-写」，返回改动结果。</summary>
    public T Update<T>(Func<LinkLibraryDocument, T> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        lock (_sync)
        {
            LinkLibraryDocument document = _store.Load<LinkLibraryDocument>(LinksFilePath).Value;
            T result = mutate(document);
            _store.Save(LinksFilePath, document with { UpdatedAt = DateTime.UtcNow });
            return result;
        }
    }

    /// <summary>在共享锁内执行一次「读-改-写」。</summary>
    public void Update(Action<LinkLibraryDocument> mutate)
    {
        ArgumentNullException.ThrowIfNull(mutate);

        Update<object?>(document =>
        {
            mutate(document);
            return null;
        });
    }
}
