using System.Text.Json;
using System.Text.Json.Serialization;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 结果 JSON 的唯一序列化入口——Cli 与 Mcp 必须都走它，否则两个前端会各自漂出一套契约。
/// 这里只产字符串，不碰 stdout（stdout 归前端）。
/// </summary>
public static class CaptureJson
{
    public const int SchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize(CaptureReport report) => JsonSerializer.Serialize(report, Options);
}
