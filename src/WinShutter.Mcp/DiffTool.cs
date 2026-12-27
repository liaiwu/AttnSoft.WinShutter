using System.Text.Json;
using AttnSoft.WinShutter.Core;
using ModelContextProtocol.Protocol;

namespace AttnSoft.WinShutter.Mcp;

/// <summary><c>diff</c> 工具：把本 host 会话里已有的两发快照比一比。
/// 差是 Core 的 <see cref="SnapshotDiff"/> 算的——与 CLI 的 <c>--watch</c> 同一份实现，
/// 所以两个前端交出去的 <see cref="DiffReport"/> 逐字段同构。</summary>
internal static class DiffTool
{
    public const string Name = "diff";

    private static readonly HashSet<string> AllowedArgs = new(["prev", "cur"], StringComparer.Ordinal);

    internal static readonly Tool Definition = new()
    {
        Name = Name,
        Title = "比两发快照",
        Description =
            "比 host 会话里已经采过的两发 capture，返回一份 diff JSON（不是再采一次，不打扰目标）。\n"
            + "不给参数＝比最近两发。给 prev/cur 就按它们的 runId 指定，runId 在每份结果的 _meta.RunId 里（**PascalCase**，按 camel 去取会取到空）；\n"
            + "会话的环只留最近 " + SnapshotDiff.MaxRing + " 发，被挤出的比不了，这时会把现在有哪几发摊出来。\n"
            + "比的是身份与计数：编辑器按 HWND 配对报值变，表按 fingerprint＋第一个归属句柄报行数变，窗体按 类型＋站点名＋标题报增删，"
            + "另有 GDI/USER 句柄、窗体数、编辑器数、表数、节点数这些计数的增减。\n"
            + "**不比几何**（矩形随窗口移动就变），也**不是回归判据**——目标在动的时候线程数、栈文本本来就会飘。\n"
            + "两发里有一发没开 values 时，编辑器与表那两档会明说没比，不会当成\"没变化\"。",
        InputSchema = CaptureTool.ParseSchema(SchemaJson),
        Annotations = new ToolAnnotations
        {
            ReadOnlyHint = true,
            DestructiveHint = false,
            // 比的是会话里已有的两发，重复调同一对 runId 结果相同
            IdempotentHint = true,
            OpenWorldHint = false,
        },
    };

    private const string SchemaJson = """
    {
      "type": "object",
      "properties": {
        "prev": { "type": "string", "description": "基准那发的 runId（在结果的 _meta.RunId 里，PascalCase）。省略＝cur 的前一发。" },
        "cur":  { "type": "string", "description": "对比那发的 runId。省略＝最近一发。" }
      },
      "additionalProperties": false
    }
    """;

    public static bool Handles(string? toolName) => toolName == Name;

    public static CallToolResult Run(IDictionary<string, JsonElement>? args)
    {
        // 参数不对要给 isError 而不是把异常抛出去：这条链上没有人接，抛出去就是崩 host。
        string? prevId, curId;
        try
        {
            foreach (string k in args?.Keys ?? [])
                if (!AllowedArgs.Contains(k)) return CaptureTool.Fail($"未知参数: {k}");
            prevId = ReadString(args, "prev"); curId = ReadString(args, "cur");
        }
        catch (ArgumentException e) { return CaptureTool.Fail(e.Message); }

        CaptureReport? cur = CaptureTool.Ring.At(curId);
        if (cur is null)
            return CaptureTool.Fail(
                $"会话里没有 runId={curId ?? "(最近一发)"} 的快照。现在环里有 {CaptureTool.Ring.Count} 发：" +
                string.Join(", ", CaptureTool.Ring.RunIds()) +
                "（先 capture 一次或两次，再来比）" + RingNote());

        CaptureReport? prev = prevId is null ? CaptureTool.Ring.Before(cur) : CaptureTool.Ring.At(prevId);
        if (prev is null)
            return CaptureTool.Fail(
                $"凑不齐两发：{(prevId is null ? "runId=" + cur.Meta.RunId + " 前面没有别的发了" : "会话里没有 runId=" + prevId + " 的快照")}。" +
                "现在环里有：" + string.Join(", ", CaptureTool.Ring.RunIds()) + RingNote());
        if (ReferenceEquals(prev, cur))
            return CaptureTool.Fail($"prev 与 cur 是同一发（runId={cur.Meta.RunId}）：要报一份有意义的差，给两个不同的 runId，或只给其中一个");
        // 同一 host 里可以先后采不同 pid（甚至活进程与 dump），跨进程的差没有意义——这里直接拒，别返回一份看着正常的空差
        if (prev.ProcessId != cur.ProcessId || !string.Equals(prev.ProcessName, cur.ProcessName, StringComparison.Ordinal))
            return CaptureTool.Fail(
                $"这两发不是同一个进程（prev pid={prev.ProcessId} «{prev.ProcessName}» → cur pid={cur.ProcessId} «{cur.ProcessName}»）：" +
                "diff 只比同一目标的两发，换一对同一目标的 runId 再试");

        DiffReport d = SnapshotDiff.Compare(prev, cur);
        Trace.Info(Trace.Mcp, "diff run={P}→{C}：值变 {V} 条、行数变 {R} 条、计数变 {N} 条、增 {A} 减 {D}",
            prev.Meta.RunId, cur.Meta.RunId, d.EditorValues.Count, d.TableRowCounts.Count, d.Counters.Count,
            d.Added.Count, d.Removed.Count);
        return CaptureTool.Ok(CaptureJson.SerializeDiff(d));
    }

    /// <summary>环满过之后被挤出的发数——报错里要给出来，"你要的那发早被挤掉了"才有下文。</summary>
    private static string RingNote() =>
        $"（环只留最近 {SnapshotDiff.MaxRing} 发" +
        (CaptureTool.Ring.Dropped > 0 ? $"，本会话已挤出 {CaptureTool.Ring.Dropped} 发" : "") +
        "，更早的比不了）";

    private static string? ReadString(IDictionary<string, JsonElement>? args, string key)
    {
        if (args is null || !args.TryGetValue(key, out JsonElement v) || v.ValueKind == JsonValueKind.Null) return null;
        if (v.ValueKind != JsonValueKind.String) throw new ArgumentException($"参数 {key} 需要字符串，收到 {v.GetRawText()}");
        string s = v.GetString()!;
        return s.Length == 0 ? null : s;
    }
}
