using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SmartDesktop.Core.Models;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// <see cref="IJsonStore"/> 的默认实现：原子写入 + 进程内 / 跨进程串行化 + 损坏恢复。
/// </summary>
/// <remarks>
/// <para>写入流程（DESIGN.md 3.5）：写 <c>&lt;path&gt;.tmp</c> → 落盘 flush →
/// <see cref="File.Replace(string, string, string, bool)"/> 覆盖目标并把旧版本留成 <c>&lt;path&gt;.bak</c>；
/// 目标不存在时用 <see cref="File.Move(string, string)"/>（同卷原子重命名）。</para>
/// <para>读取流程：解析 → 校验 <c>schemaVersion</c> → 必要时走迁移链 → 反序列化；
/// 解析失败时把损坏文件隔离为 <c>&lt;path&gt;.corrupt-&lt;UTC 时间戳&gt;</c>，
/// 再尝试从 <c>.bak</c> 恢复。</para>
/// <para>串行化：进程内用按路径共享的 <see cref="SemaphoreSlim"/>（多个 <see cref="JsonStore"/> 实例之间也互斥），
/// 跨进程用 <c>&lt;path&gt;.lock</c> 以 <see cref="FileShare.None"/> 打开互斥。
/// 锁落在旁路文件而不是目标文件本身，因为 <c>File.Replace</c> 需要替换目标文件，
/// 持有目标文件的句柄会与之冲突。</para>
/// <para>写保护：默认开启 <see cref="JsonStoreOptions.PreventSchemaDowngrade"/>，
/// 目标文件已是更高 schema 版本时 <see cref="Save{T}(string, T)"/> 会拒绝覆盖并抛异常，
/// 避免旧程序把新程序写的数据降级覆盖（3.5）。</para>
/// </remarks>
public sealed class JsonStore : IJsonStore
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> PathGates =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    private readonly JsonStoreOptions _options;
    private readonly SchemaMigratorChain _migrator;

    /// <summary>构造 JSON 存储。</summary>
    /// <param name="options">行为选项；为 <see langword="null"/> 时使用 <see cref="JsonStoreOptions.Default"/>。</param>
    /// <param name="migrator">schema 迁移链；为 <see langword="null"/> 时使用空链（只接受当前版本）。</param>
    public JsonStore(JsonStoreOptions? options = null, SchemaMigratorChain? migrator = null)
    {
        _options = options ?? JsonStoreOptions.Default;
        _migrator = migrator ?? SchemaMigratorChain.Empty;
    }

    /// <inheritdoc/>
    public JsonLoadResult<T> Load<T>(string path)
        where T : class, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fullPath = Path.GetFullPath(path);
        SemaphoreSlim gate = GetGate(fullPath);
        gate.Wait();
        try
        {
            using FileStream lockStream = AcquireFileLock(fullPath);

            byte[]? bytes = TryReadAllBytes(fullPath);
            if (bytes is null)
            {
                return new JsonLoadResult<T>(new T(), JsonLoadStatus.Missing);
            }

            if (TryDeserialize<T>(bytes, out T? value, out string? error, out bool unsupportedVersion))
            {
                return new JsonLoadResult<T>(value!, JsonLoadStatus.Loaded);
            }

            if (unsupportedVersion)
            {
                return new JsonLoadResult<T>(new T(), JsonLoadStatus.UnsupportedVersion, null, error);
            }

            string? quarantinePath = TryQuarantine(fullPath);
            byte[]? backupBytes = TryReadAllBytes(fullPath + _options.BackupFileSuffix);
            if (backupBytes is not null && TryDeserialize<T>(backupBytes, out T? recovered, out _, out _))
            {
                return new JsonLoadResult<T>(recovered!, JsonLoadStatus.RecoveredFromBackup, quarantinePath, error);
            }

            return new JsonLoadResult<T>(new T(), JsonLoadStatus.Corrupted, quarantinePath, error);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Save<T>(string path, T document)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);

        string fullPath = Path.GetFullPath(path);
        SemaphoreSlim gate = GetGate(fullPath);
        gate.Wait();
        try
        {
            using FileStream lockStream = AcquireFileLock(fullPath);

            if (document is ISchemaVersioned versioned)
            {
                if (_options.PreventSchemaDowngrade)
                {
                    EnsureNotDowngrade(fullPath);
                }

                versioned.SchemaVersion = _migrator.CurrentVersion;
            }

            byte[] payload = JsonSerialization.SerializeToUtf8(document, _options.WriteIndented);

            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = fullPath + _options.TempFileSuffix;
            try
            {
                using (var temp = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    temp.Write(payload, 0, payload.Length);
                    temp.Flush(flushToDisk: true);
                }

                if (File.Exists(fullPath))
                {
                    File.Replace(tempPath, fullPath, fullPath + _options.BackupFileSuffix, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, fullPath);
                }
            }
            catch
            {
                // 替换失败时目标文件保持原样，旧的 .bak 也仍然可用；只清理临时文件。
                TryDelete(tempPath);
                throw;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public Task<JsonLoadResult<T>> LoadAsync<T>(string path, CancellationToken ct = default)
        where T : class, new() =>
        Task.Run(() => Load<T>(path), ct);

    /// <inheritdoc/>
    public Task SaveAsync<T>(string path, T document, CancellationToken ct = default)
        where T : class =>
        Task.Run(() => Save(path, document), ct);

    /// <summary>
    /// 拒绝把更高 schema 版本的数据用当前版本覆盖（3.5）。
    /// </summary>
    /// <param name="fullPath">目标文件绝对路径。</param>
    /// <exception cref="InvalidOperationException">磁盘上的版本高于当前程序支持的版本。</exception>
    private void EnsureNotDowngrade(string fullPath)
    {
        byte[]? existing = TryReadAllBytes(fullPath);
        if (existing is null)
        {
            return;
        }

        try
        {
            JsonNode? node = JsonNode.Parse(StripUtf8Bom(existing), documentOptions: DocumentOptions);
            if (node is not JsonObject root)
            {
                return;
            }

            int existingVersion = ReadSchemaVersion(root);
            if (existingVersion > _migrator.CurrentVersion)
            {
                throw new InvalidOperationException(
                    $"数据版本（{existingVersion}）比当前程序支持的版本（{_migrator.CurrentVersion}）新，已拒绝覆盖，请升级程序后再试。");
            }
        }
        catch (JsonException)
        {
            // 读不出版本说明文件本身有问题，交给原有的损坏处理流程，不在这里拦截。
        }
        catch (NotSupportedException)
        {
        }
    }

    private static SemaphoreSlim GetGate(string fullPath) =>
        PathGates.GetOrAdd(fullPath, static _ => new SemaphoreSlim(1, 1));

    private static byte[]? TryReadAllBytes(string path)
    {
        try
        {
            return File.ReadAllBytes(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // 清理失败不影响调用方，临时文件残留由后续写入覆盖。
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static ReadOnlySpan<byte> StripUtf8Bom(byte[] bytes) =>
        bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
            ? bytes.AsSpan(3)
            : bytes.AsSpan();

    private static int ReadSchemaVersion(JsonObject root)
    {
        if (!root.TryGetPropertyValue("schemaVersion", out JsonNode? node) || node is null)
        {
            return -1;
        }

        if (node is JsonValue value && value.TryGetValue<int>(out int version))
        {
            return version;
        }

        return -1;
    }

    private bool TryDeserialize<T>(byte[] bytes, out T? value, out string? error, out bool unsupportedVersion)
        where T : class, new()
    {
        value = null;
        error = null;
        unsupportedVersion = false;

        try
        {
            JsonNode? node = JsonNode.Parse(StripUtf8Bom(bytes), documentOptions: DocumentOptions);
            if (node is not JsonObject root)
            {
                error = "JSON 根节点不是对象。";
                return false;
            }

            if (typeof(ISchemaVersioned).IsAssignableFrom(typeof(T)))
            {
                int version = ReadSchemaVersion(root);
                if (version < 0)
                {
                    unsupportedVersion = true;
                    error = "schemaVersion 缺失或不是整数。";
                    return false;
                }

                if (version != _migrator.CurrentVersion)
                {
                    if (!_migrator.TryUpgrade(root, version, out JsonObject? upgraded, out string? migrateError))
                    {
                        unsupportedVersion = true;
                        error = migrateError;
                        return false;
                    }

                    root = upgraded!;
                }
            }

            T? deserialized = root.Deserialize<T>(JsonSerialization.ReadOptions);
            if (deserialized is null)
            {
                error = "反序列化结果为空。";
                return false;
            }

            value = deserialized;
            return true;
        }
        catch (JsonException ex)
        {
            error = $"JSON 解析失败：{ex.Message}";
            return false;
        }
        catch (NotSupportedException ex)
        {
            error = $"不支持的 JSON 结构：{ex.Message}";
            return false;
        }
        catch (InvalidOperationException ex)
        {
            error = $"JSON 结构非法：{ex.Message}";
            return false;
        }
    }

    private string? TryQuarantine(string fullPath)
    {
        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        string target = fullPath + _options.QuarantineFileSuffix + "-" + stamp;

        try
        {
            File.Move(fullPath, target);
            return target;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private FileStream AcquireFileLock(string fullPath)
    {
        string lockPath = fullPath + _options.LockFileSuffix;
        string? directory = Path.GetDirectoryName(lockPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var stopwatch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (stopwatch.Elapsed >= _options.LockTimeout)
                {
                    throw new TimeoutException($"等待文件锁超时（{_options.LockTimeout}）：{lockPath}", ex);
                }

                Thread.Sleep(_options.LockRetryDelay);
            }
        }
    }
}
