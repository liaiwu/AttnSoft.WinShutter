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
        // 中文原样输出，不再转义成 \uXXXX——采集件是给人读的（窗口标题、界面文字、表格单元格）。
        // 代价两条：一是文件必须是 UTF-8 才解得对（两个前端都已把控制台输出定成 UTF-8 无 BOM），
        // 二是 UnsafeRelaxed 连 < > & 都不转义，把结果 JSON 直接嵌进 HTML 会多一面 XSS，那一步自己防。
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>同一套约定，只是压成一行。<b>不另写一份 options</b>（D3：两个前端各配一套 options 迟早漂出
    /// 两种契约）——转义、忽略 null、键名大小写这些必须完全一致。</summary>
    private static readonly JsonSerializerOptions LineOptions = new(Options) { WriteIndented = false };

    /// <param name="indented">false＝一行一份（NDJSON）。<c>--watch</c> 要用：那个模式下 stdout 是
    /// 一条流上好几份文档，按行切才消费得了；缩进版留给"一次一份"的常规用法与 MCP 返回。</param>
    public static string Serialize(CaptureReport report, bool indented = true) =>
        JsonSerializer.Serialize(report, indented ? Options : LineOptions);

    /// <summary>候选目标枚举的结果，走同一份序列化配置（同一套"缺席＝读不到"与 LF 约定）。</summary>
    public static string SerializeTargets(TargetReport report, bool indented = true) =>
        JsonSerializer.Serialize(report, indented ? Options : LineOptions);

    /// <summary>两发之差。<b>两前端共用这一个出口</b>：CLI 的 <c>--watch</c> 与 MCP 的 <c>diff</c> 出来必须同形。</summary>
    public static string SerializeDiff(DiffReport diff, bool indented = true) =>
        JsonSerializer.Serialize(diff, indented ? Options : LineOptions);
}
