using AttnSoft.WinShutter.Core;
using ModelContextProtocol.Protocol;
using Serilog;
using Serilog.Context;

namespace AttnSoft.WinShutter.Mcp;

/// <summary>targets 工具：先发现再点名。只读进程元数据（位数、是否加载 CLR、窗口标题、工作集），
/// 不挂起任何进程、不读内存，所以随时可以调。</summary>
internal static class TargetsTool
{
    public const string Name = "targets";

    private static readonly HashSet<string> AllowedArgs = new(["all", "redact"], StringComparer.Ordinal);

    internal static readonly Tool Definition = new()
    {
        Name = Name,
        Title = "列出可采目标",
        Description =
            "列出这台机器上可能被采的进程：pid、名字、位数、是否加载了 CLR、主窗口标题、工作集。\n"
            + "不知道目标叫什么就从这儿开始；默认只列**有可见主窗或已加载 CLR**的，`all=true` 才连系统噪声一起列。\n"
            + "读不到的项字段直接缺席：位数读不到多半是目标以更高完整性级别运行（管理员），这时 capture 也会拒绝访问，"
            + "别把缺席当成\"不是 .NET\"或\"没有窗口\"。\n"
            + "主窗标题是自由文本（常带业务名/路径/账号），外发前带 redact=true 抹掉，留 pid/名字/位数/是否 .NET/工作集。\n"
            + "不挂起任何进程，可随时调用。",
        InputSchema = CaptureTool.ParseSchema(SchemaJson),
        Annotations = new ToolAnnotations
        {
            ReadOnlyHint = true,
            DestructiveHint = false,
            // 进程集合一直在变，两次调用的结果不保证相同
            IdempotentHint = false,
            OpenWorldHint = true,
        },
    };

    private const string SchemaJson = """
    {
      "type": "object",
      "properties": {
        "all": { "type": "boolean", "description": "true=连无窗且非 .NET 的系统进程一起列；默认只列可能被采的。" },
        "redact": { "type": "boolean", "description": "true=抹掉主窗标题（自由文本），留 pid/名字/位数/是否 .NET/工作集。" }
      },
      "additionalProperties": false
    }
    """;

    public static bool Handles(string? toolName) => toolName == Name;

    public static CallToolResult Run(IDictionary<string, System.Text.Json.JsonElement>? args)
    {
        using IDisposable? scope = LogContext.PushProperty("run", "list");
        foreach (string k in args?.Keys ?? [])
            if (!AllowedArgs.Contains(k)) return Fail($"未知参数: {k}");

        bool all = ReadBool(args, "all", out string? bad);
        if (bad is not null) return Fail(bad);
        bool redact = ReadBool(args, "redact", out bad);
        if (bad is not null) return Fail(bad);

        try
        {
            return Ok(CaptureJson.SerializeTargets(TargetScanner.Scan(all, redact)));
        }
        catch (Exception e)
        {
            Log.Error(e, "targets 失败");
            return Fail($"{e.GetType().Name}: {e.Message}");
        }
    }

    private static bool ReadBool(IDictionary<string, System.Text.Json.JsonElement>? args, string key, out string? error)
    {
        error = null;
        if (args is null || !args.TryGetValue(key, out System.Text.Json.JsonElement v)
            || v.ValueKind == System.Text.Json.JsonValueKind.Null) return false;
        if (v.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False) return v.GetBoolean();
        error = $"参数 {key} 需要布尔，收到 {v.GetRawText()}";
        return false;
    }

    private static CallToolResult Ok(string json) => CaptureTool.Ok(json);
    private static CallToolResult Fail(string message) => CaptureTool.Fail(message);
}
