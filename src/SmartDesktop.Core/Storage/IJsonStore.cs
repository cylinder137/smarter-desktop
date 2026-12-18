namespace SmartDesktop.Core.Storage;

/// <summary>
/// <c>.smartsd</c> 下 JSON 文档的唯一读写入口（DESIGN.md 3.5）。
/// </summary>
/// <remarks>
/// <para>
/// 写入约定：UTF-8 无 BOM、LF 换行、临时文件 + <see cref="File.Replace(string, string, string, bool)"/> 原子替换，
/// 替换时把旧版本留成 <c>.bak</c>。
/// </para>
/// <para>
/// 串行化：进程内按文件路径共享 <see cref="SemaphoreSlim"/>，跨进程用 <c>&lt;path&gt;.lock</c>
/// 以 <see cref="FileShare.None"/> 打开互斥；因此<strong>所有对 <c>.smartsd</c> 的写操作都必须经过本接口</strong>，
/// 不得绕过它直接写文件。
/// </para>
/// <para>
/// 版本迁移：文档实现 <c>ISchemaVersioned</c> 时，读取端按 <c>schemaVersion</c> 走
/// <see cref="ISchemaMigrator"/> 链升级；写入前把版本戳成当前版本。
/// </para>
/// </remarks>
public interface IJsonStore
{
    /// <summary>读取文档。</summary>
    /// <typeparam name="T">文档类型，必须有无参构造。</typeparam>
    /// <param name="path">JSON 文件绝对路径。</param>
    /// <returns>读取结果；文件缺失、损坏、版本不受支持时均不抛异常，而是通过状态表达。</returns>
    JsonLoadResult<T> Load<T>(string path)
        where T : class, new();

    /// <summary>原子写入文档。</summary>
    /// <typeparam name="T">文档类型。</typeparam>
    /// <param name="path">JSON 文件绝对路径；父目录不存在时自动创建。</param>
    /// <param name="document">待写入的文档。</param>
    /// <exception cref="TimeoutException">等待文件锁超时。</exception>
    void Save<T>(string path, T document)
        where T : class;

    /// <summary>读取文档（后台线程执行）。</summary>
    /// <typeparam name="T">文档类型，必须有无参构造。</typeparam>
    /// <param name="path">JSON 文件绝对路径。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>读取结果。</returns>
    Task<JsonLoadResult<T>> LoadAsync<T>(string path, CancellationToken ct = default)
        where T : class, new();

    /// <summary>原子写入文档（后台线程执行）。</summary>
    /// <typeparam name="T">文档类型。</typeparam>
    /// <param name="path">JSON 文件绝对路径。</param>
    /// <param name="document">待写入的文档。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>写入完成的任务。</returns>
    Task SaveAsync<T>(string path, T document, CancellationToken ct = default)
        where T : class;
}
