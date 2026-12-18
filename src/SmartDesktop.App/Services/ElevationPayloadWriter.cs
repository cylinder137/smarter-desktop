using System.IO;
using System.Text;
using System.Text.Json;
using SmartDesktop.App.Ports;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Services;

/// <summary>
/// <see cref="IElevationPayloadWriter"/> 的真实实现：把提权任务写成 payload 文件（DESIGN.md 7.5）。
/// </summary>
/// <remarks>
/// <para>
/// payload 落在 <c>%LOCALAPPDATA%\SmartDesktop\elevation\</c>，与仓库数据分开，
/// 避免把临时文件写进用户的仓库根目录。
/// </para>
/// <para>
/// 编码遵循 3.5：UTF-8 无 BOM、LF 换行。
/// </para>
/// </remarks>
public sealed class ElevationPayloadWriter : IElevationPayloadWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>payload 目录。</summary>
    public static string PayloadDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmartDesktop",
        "elevation");

    /// <inheritdoc/>
    public string? WritePayload(IReadOnlyList<ElevationOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(operations);

        if (operations.Count == 0)
        {
            return null;
        }

        Directory.CreateDirectory(PayloadDirectory);

        string path = Path.Combine(PayloadDirectory, $"payload-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
        var payload = new ElevationPayload { Operations = operations.ToList() };

        string json = JsonSerializer.Serialize(payload, SerializerOptions)
            .Replace("\r\n", "\n", StringComparison.Ordinal);

        File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    /// <inheritdoc/>
    public void Cleanup(string? payloadPath)
    {
        if (string.IsNullOrWhiteSpace(payloadPath))
        {
            return;
        }

        foreach (string candidate in new[] { payloadPath!, payloadPath + ".result" })
        {
            try
            {
                if (File.Exists(candidate))
                {
                    File.Delete(candidate);
                }
            }
            catch (IOException)
            {
                // 清理失败不影响主流程：下次运行会残留一个无害的临时文件。
            }
            catch (UnauthorizedAccessException)
            {
                // 同上。
            }
        }
    }
}
