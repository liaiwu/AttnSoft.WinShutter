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
        // 固定 LF，别让同一份采集在不同机器设置下换行不同（两发比对对换行敏感）
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Serialize(CaptureReport report) => JsonSerializer.Serialize(report, Options);

    /// <summary>候选目标枚举的结果，走同一份序列化配置（同一套"缺席＝读不到"与 LF 约定）。</summary>
    public static string SerializeTargets(TargetReport report) => JsonSerializer.Serialize(report, Options);
}
