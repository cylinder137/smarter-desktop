using System.IO;
using System.IO.Pipes;
using System.Text;

namespace SmartDesktop.App.Services;

/// <summary>
/// 单实例守卫：命名互斥体 + 命名管道转发激活参数（DESIGN.md 2.2）。
/// </summary>
/// <remarks>
/// <para>
/// 第二个实例拿不到互斥体时，把自己的启动参数通过管道发给已有实例，然后直接退出；
/// 已有实例收到后唤起主窗口。
/// </para>
/// <para>
/// 只用 BCL（<see cref="Mutex"/> / <see cref="NamedPipeServerStream"/>），不涉及 P/Invoke。
/// </para>
/// </remarks>
public sealed class SingleInstance : IDisposable
{
    /// <summary>互斥体名（当前登录会话内唯一）。</summary>
    public const string MutexName = @"Local\SmartDesktop.SingleInstance";

    /// <summary>激活参数转发用的管道名。</summary>
    public const string PipeName = "SmartDesktop.SingleInstance.Activation";

    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();
    private Task? _listenTask;
    private bool _disposed;

    private SingleInstance(Mutex mutex)
    {
        _mutex = mutex;
    }

    /// <summary>尝试成为唯一实例。</summary>
    /// <param name="instance">成功时返回守卫实例，调用方负责 <see cref="Dispose"/>。</param>
    /// <returns>是否为当前进程赢得了唯一实例身份。</returns>
    public static bool TryAcquire(out SingleInstance? instance)
    {
        instance = null;

        var mutex = new Mutex(initiallyOwned: false, MutexName);

        bool owned;
        try
        {
            owned = mutex.WaitOne(TimeSpan.Zero, exitContext: false);
        }
        catch (AbandonedMutexException)
        {
            // 上一个实例异常退出留下了互斥体：视为我们接管。
            owned = true;
        }

        if (!owned)
        {
            mutex.Dispose();
            return false;
        }

        instance = new SingleInstance(mutex);
        return true;
    }

    /// <summary>启动监听循环，接收后续实例转发来的参数。</summary>
    /// <param name="onActivated">收到参数时的回调；实现方需自行切回 UI 线程。</param>
    public void StartListening(Action<string[]> onActivated)
    {
        ArgumentNullException.ThrowIfNull(onActivated);

        _listenTask = Task.Run(() => ListenLoopAsync(onActivated, _cts.Token));
    }

    /// <summary>把参数转发给已有实例。</summary>
    /// <param name="args">本实例的启动参数。</param>
    /// <param name="timeout">连接超时。</param>
    /// <returns>是否成功送达。</returns>
    public static bool TryForward(string[] args, TimeSpan timeout)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect((int)timeout.TotalMilliseconds);

            string payload = string.Join('\n', args ?? []);
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            client.Write(bytes, 0, bytes.Length);
            client.Flush();
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>当前是否已有常驻实例持有互斥体。</summary>
    /// <returns>有存活实例时返回 <see langword="true"/>。</returns>
    /// <remarks>
    /// 供 <c>--exit</c> 使用：没有常驻实例时直接幂等成功，不必白等管道连接超时。
    /// 互斥体句柄存在但无人持有（上一个进程异常退出留下的）时尝试零等待获取 —— 拿得到就说明没有存活实例。
    /// </remarks>
    public static bool IsRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(MutexName, out Mutex? existing))
            {
                return false;
            }

            using (existing)
            {
                try
                {
                    bool owned = existing.WaitOne(TimeSpan.Zero, exitContext: false);
                    if (owned)
                    {
                        existing.ReleaseMutex();
                        return false;
                    }

                    return true;
                }
                catch (AbandonedMutexException)
                {
                    // 被遗弃的互斥体：WaitOne 已把所有权给了本线程，说明没有存活实例。
                    existing.ReleaseMutex();
                    return false;
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            // 别的会话 / 权限占着同名互斥体：保守当作"有实例在跑"，让调用方走转发流程。
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>等待常驻实例释放互斥体（即进程已退出）。</summary>
    /// <param name="timeout">最长等待时间。</param>
    /// <returns>在超时前确认没有存活实例时返回 <see langword="true"/>。</returns>
    /// <remarks>
    /// 卸载前必须确认进程真的退了：安装器删文件时进程还占着句柄会留下半删除状态。
    /// </remarks>
    public static bool WaitForRelease(TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow + timeout;

        while (true)
        {
            if (!IsRunning())
            {
                return true;
            }

            if (DateTime.UtcNow >= deadline)
            {
                return false;
            }

            Thread.Sleep(TimeSpan.FromMilliseconds(100));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _cts.Cancel();

        try
        {
            _listenTask?.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException)
        {
            // 监听循环随取消令牌结束，忽略退出期异常。
        }

        _cts.Dispose();

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // 未持有互斥体时释放会抛异常，忽略即可。
        }

        _mutex.Dispose();
    }

    private async Task ListenLoopAsync(Action<string[]> onActivated, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.In,
                    maxNumberOfServerInstances: 1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);

                using var reader = new StreamReader(server, Encoding.UTF8);
                string payload = await reader.ReadToEndAsync(ct).ConfigureAwait(false);

                string[] args = payload
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                onActivated(args);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 管道被占用或瞬时断开：稍等后重试，避免监听循环退出。
                try
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
