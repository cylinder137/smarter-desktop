using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// 统一的序列化选项与落盘编码（DESIGN.md 3.5：UTF-8 无 BOM、LF 换行）。
/// </summary>
internal static class JsonSerialization
{
    private static readonly JsonSerializerOptions IndentedOptions = Create(writeIndented: true);
    private static readonly JsonSerializerOptions CompactOptions = Create(writeIndented: false);

    /// <summary>读取用选项：宽松（允许注释、尾随逗号、大小写不敏感），便于容忍手工编辑。</summary>
    public static JsonSerializerOptions ReadOptions => IndentedOptions;

    /// <summary>按缩进开关取写入选项。</summary>
    /// <param name="writeIndented">是否缩进。</param>
    /// <returns>序列化选项。</returns>
    public static JsonSerializerOptions GetWriteOptions(bool writeIndented) =>
        writeIndented ? IndentedOptions : CompactOptions;

    /// <summary>序列化为 UTF-8 无 BOM、LF 换行的字节数组。</summary>
    /// <typeparam name="T">文档类型。</typeparam>
    /// <param name="value">待序列化对象。</param>
    /// <param name="writeIndented">是否缩进。</param>
    /// <returns>可直接落盘的字节。</returns>
    public static byte[] SerializeToUtf8<T>(T value, bool writeIndented)
    {
        string json = JsonSerializer.Serialize(value, GetWriteOptions(writeIndented));

        // System.Text.Json 的缩进换行取自环境（Windows 下可能是 CRLF），
        // 仓库内统一 LF，因此显式归一化而不是依赖运行环境。
        if (json.Contains('\r'))
        {
            json = json.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
    }

    private static JsonSerializerOptions Create(bool writeIndented)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = writeIndented,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new UtcDateTimeConverter());
        return options;
    }
}
