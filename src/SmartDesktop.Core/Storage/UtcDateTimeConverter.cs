using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartDesktop.Core.Storage;

/// <summary>
/// 统一的时间戳读写：落盘一律 UTC（<c>2026-12-18T08:00:00Z</c>），读取时把任何形式归一到 UTC。
/// </summary>
/// <remarks>
/// DESIGN.md 3.2 / 3.3 / 3.4 的示例时间戳均带 <c>Z</c>；
/// 若直接用默认转换器，<see cref="DateTimeKind.Unspecified"/> 会写出无时区后缀的时间，
/// 跨机器读回后含义漂移，因此统一收敛到 UTC。
/// </remarks>
internal sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    /// <inheritdoc/>
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"期望字符串形式的时间戳，实际为 {reader.TokenType}。");
        }

        DateTime value = reader.GetDateTime();
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        DateTime utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        writer.WriteStringValue(utc);
    }
}
