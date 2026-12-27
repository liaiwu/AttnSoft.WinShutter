using System.Text.Json;
using AttnSoft.WinShutter.Core;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Serilog.Context;

namespace AttnSoft.WinShutter.Mcp;

/// <summary>capture 工具：把 Core 的采集能力接成一个 MCP 工具。
/// 结果就是 <see cref="CaptureJson.Serialize"/> 那份字符串——与 CLI 的 stdout **逐字节同构**，
/// 这样同一份读法（含 _meta 四态）两个前端共用，不会各出一套形状。</summary>
internal static class CaptureTool
{
    public const string Name = "capture";

    private static readonly HashSet<string> AllowedArgs =
        new(["pid", "name", "dump", "arch", "dac", "attach", "ui", "uia", "trimOffscreen", "values", "referrers"], StringComparer.Ordinal);

    /// <summary>工具共用的说明走 server instructions，不塞进工具描述里复述。</summary>
    public static readonly string ServerInstructions =
        "winshutter 有三个工具：`targets` 先发现（列出可采进程，不挂起任何进程），`capture` 采一份快照，`diff` 比会话里已有的两发（不再打扰目标）。\n"
        + "只读取证运行中的 .NET 桌面进程：托管线程与调用栈、锁数与当前异常、GDI/USER 句柄数（含峰值）、"
        + "Win32 窗口树、UIA 控件树。它不是调试器——不下断点、不单步、不写目标内存。\n"
        + "读结果时先分辨\"真没有\"和\"没读到\"：_meta.unread 是这次没取的能力，_meta.notApplicable 是当前模式给不了"
        + "（dump 没有窗口树、没有句柄数），字段里的空串是\"取到了，确实是空\"。\n"
        + "快照会挂起目标几百毫秒，动生产进程前先取得现场同意。\n"
        + "一个 host 一次只接一发 capture：上一发没回来就直接拒（不排队），慢的是 UIA，等它或先不带 uia。\n"
        + "UIA 超时返回后若 worker 还在收手，闸跟着 worker 走：它退出前新 capture 也直接拒（不排队）。"
        + "实测最狠的慢 provider 形状下约 120 s 自动放闸，**不用重启 host**；超过约 2 分钟仍在拒才重启。\n"
        + "要看变化就连续 capture 几发再调 `diff`（默认比最近两发，也可按 _meta.runId 指定）；host 只留最近 " + SnapshotDiff.MaxRing + " 发，更早的比不了。\n"
        + "本工具抓到什么就报什么，不做任何掩码：结果里就是界面上的真实业务数据，写进文件、工单或对话外传之前由使用者自己摘。";

    private static readonly Tool Definition = new()
    {
        Name = Name,
        Title = "采一份进程快照",
        Description =
            "对目标进程采一份快照，返回单个 JSON（SchemaVersion 守契约，_meta 报这次读到了什么）。\n"
            + "目标用 pid 或 name 给；离线崩溃转储用 dump 给，三者互斥；dump 的位数一般由工具自己从文件头读，arch 可省。"
            + "⚠ 但那份头记的是**造 dump 那一侧**的视角：64 位写手给 32 位进程造的 dump 头里写 x64，这种读不动"
            + "（arch 与 dac 都救不回来），要用 `dotnet run tools\\make-dump.cs -a x86` 重造。"
            + "name 按进程名找活目标（可不带 .exe，大小写不敏感），同名多实例时先按是否 .NET 进程、再按有无可见主窗过滤，仍不唯一则报错要求改用 pid。\n"
            + "ui=Win32 窗口树（快、零打扰，含祖先链算出的真可见性）；uia=UIA 控件树（慢一个数量级，"
            + "多给控件真名 AutomationId、界面文字、菜单项与表格列头，节点带 NativeHwnd）。默认都不开。\n"
            + "attach=true 用不挂起模式：不打扰目标，但绝大多数线程栈会是空的，只适合看\"卡死瞬间主线程在干什么\"。\n"
            + "values=true 走值层：editors 给每个编辑器的值（带读取状态，别把「没读到」当「空」），tables 给网格背后的数据表（行列都是数据源那一层）；"
            + "值与界面节点的配对键是 HWND。\n"
            + "referrers=<类型名子串> 反查引用链：报出这类对象被谁挂住（根类型 + 每一跳的字段/数组元素），判「关不掉、放不走」用它，代价比值层高。\n"
            + "位数与目标不匹配时不抛错也不伪装成完整结果：正常返回但 ArchitectureMatch=false、只有句柄数与控件树、"
            + "Warnings 说明原因、_meta.unread 含 clr.threads。dac 取不到、进程不存在这类才直接报错。",
        InputSchema = ParseSchema(InputSchemaJson),
        Annotations = new ToolAnnotations
        {
            ReadOnlyHint = true,
            DestructiveHint = false,
            // 两次快照本来就该不一样（线程数随时刻浮动），不是幂等
            IdempotentHint = false,
            OpenWorldHint = true,
        },
    };

    private const string InputSchemaJson = """
    {
      "type": "object",
      "properties": {
        "pid":   { "type": "integer", "description": "活目标进程 pid。与 name、dump 三选一。" },
        "name":  { "type": "string",  "description": "活目标进程名（可不带 .exe，大小写不敏感）。与 pid、dump 三选一；同名多实例先按是否 .NET 进程、再按有无可见主窗过滤，仍不唯一则报错并要求改用 pid。" },
        "dump":  { "type": "string",  "description": "离线崩溃转储路径。与 pid、name 三选一；此模式下窗口树与句柄数给不了。" },
        "arch":  { "type": "string", "enum": [ "x86", "x64" ], "description": "仅 dump 用，一般**可省**：位数本工具自己从 dump 的头读（minidump 的 SystemInfo 流）。⚠ 那条流记的是**造这份 dump 的那一侧**的视角——64 位写手给 32 位进程造的 dump 头里写 x64；给了 arch 会以它为准并在结果里记一句不一致，但**救不动加载 dac 那一步**（dac 也照头校验），那种 dump 只能用同位数写手重造。活目标不要给。" },
        "dac":   { "type": "string",  "description": "手工指定 mscordacwks.dll，用于内网离线场景，避开公共符号服务器。" },
        "attach":  { "type": "boolean", "description": "true=不挂起附加（栈可能不全），false=默认的一致性快照。" },
        "ui":    { "type": "boolean", "description": "采 Win32 窗口树。" },
        "uia":   { "type": "boolean", "description": "采 UIA 控件树。" },
        "trimOffscreen": { "type": "boolean", "description": "只对 uia=true 生效：**自身屏外**的节点照报、不下探其子树（其余节点照旧）。**默认关**；默认档与不开时逐字节同。开了树会少一整批节点，Path 的 #序号与 ChildCount 跟着变，屏外的列头/菜单项不再在树里——裁了几棵每次写进 Warnings，被裁节点带 ChildrenTrimmed=true（那下面有几个节点给不出：没去走正是省掉的开销）。⚠ IsOffscreen 实测不可信（正常显示的状态栏也报屏外），可能误裁看得见的子树。" },
        "values":{ "type": "boolean", "description": "值层：读编辑器控件的值（托管侧存值字段，不是 UIA 显示文本）与网格背后的数据表（行×列，按网格自己的数据源认归属）。要扫一遍托管堆，跟线程共用同一份快照，不额外挂起目标。" },
        "referrers": { "type": "string", "description": "反查引用链：给**类型名子串**（大小写不敏感，如 OrderDialog），把这些对象是从哪个 GC 根、经哪些字段/数组元素挂住的一路报出来——判\"关不掉/放不走\"就靠它。要把所有 GC 根走一遍，比值层还重，只追前 5 个目标；结果里 rootsSwept=false 时**不能把「没报出来」读成「没有引用」**。" }
      },
      "additionalProperties": false
    }
    """;

    public static McpServerHandlers CreateHandlers() => new()
    {
        ListToolsHandler = (request, cancellationToken) =>
            new ValueTask<ListToolsResult>(new ListToolsResult { Tools = [Definition, TargetsTool.Definition, DiffTool.Definition] }),

        CallToolHandler = (request, cancellationToken) =>
            new ValueTask<CallToolResult>(Dispatch(request?.Params)),
    };

    private static CallToolResult Dispatch(CallToolRequestParams? request)
    {
        if (request is null) return Fail("缺少请求");
        if (TargetsTool.Handles(request.Name)) return TargetsTool.Run(request.Arguments);
        if (DiffTool.Handles(request.Name)) return DiffTool.Run(request.Arguments);
        return Run(request);
    }

    /// <summary>host 内互斥：一次只接一发 capture。<b>闸的生命周期跟 UIA worker 走（D38）</b>：
    /// 0＝空闲；1＝这一发 capture 正在跑；2＝capture 已返回（多半是超时拿了部分结果），但它的 UIA worker
    /// 还在收手——这时新发直接拒，不排队，直到 worker 真退出才放闸。宁可 provider 卡死时让 host 一直拒到重启，
    /// 也不叠第二发遍历压同一个 UI 线程。</summary>
    private static int inFlight;

    /// <summary>本 host 会话里的快照环，供 <c>diff</c> 用。不常驻是刻意的（一个目标一个 host、
    /// 位数跟目标一致），所以环就是"这几发"，不是时间序列存储——上限 <see cref="SnapshotDiff.MaxRing"/> 发。</summary>
    internal static readonly SnapshotDiff.Ring Ring = new();

    private static CallToolResult Run(CallToolRequestParams? request)
    {
        // host 是长活进程，而一发 UIA 能跑几十秒；更糟的是"放弃"不等于"停下"——worker 到下一个节点边界才收手。
        // 两发叠在同一个目标上会把界面压得更死，也让"这份结果是哪个时刻的"说不清，所以直接拒，不排队。
        // （targets 那条不挂起任何进程，走另一个分支，不受这道闸管。）
        if (Interlocked.CompareExchange(ref inFlight, 1, 0) != 0)
        {
            bool draining = Volatile.Read(ref inFlight) == 2;
            Trace.Warn(Trace.Mcp, draining
                ? "上一发的 UIA worker 仍在收手，这一发 capture 直接拒绝（闸跟 worker 走，D38）"
                : "上一发 capture 还没结束，这一发直接拒绝（host 内互斥）");
            return Fail(draining
                ? "上一发 capture 已超时返回，但它的 UIA 遍历 worker 还在收手（未退出）：本 host 在它退出前不接受新发 capture，不排队。" +
                  "等它收手后再试就行：实测最狠的慢 provider 形状（每次 `WM_GETOBJECT` 睡 10 分钟）下 worker 约 120 s 自己退出、闸自动放开，" +
                  "**不用重启 host**；超过约 2 分钟还在拒才重启。"
                : "上一发 capture 还在跑：本 host 一次只接一发，不排队。等它返回再发，或者先别带 uia——" +
                  "UIA 慢的时候两发叠在同一个目标上会把界面压死，结果也对不上是哪个时刻的。");
        }
        // 每次采集一个 run：既进结果 _meta 也进这次调用的每一行日志，事后能把"这份结果"和"这段日志"对上。
        string runId = Guid.NewGuid().ToString("N")[..8];
        using IDisposable? scope = LogContext.PushProperty("run", runId);
        try
        {
            if (request?.Name != Name) return Fail($"未知工具: {request?.Name ?? "(none)"}");

            // schema 声明了 additionalProperties=false，这里必须照着拒收，别静默吞掉拼错的参数名
            // （比如把 values 拼成 vaues，静默忽略就等于把"没读值层"当成"读了是空"）。
            if (request.Arguments is not null)
                foreach (string k in request.Arguments.Keys)
                    if (!AllowedArgs.Contains(k)) throw new ArgumentException($"未知参数: {k}");
            // 与 CLI 同一纪律：只在一种目标形态下有意义的开关，在另一形态下收了不做事就得报错，不静默忽略。
            bool hasDumpArg = !string.IsNullOrEmpty(ReadString(request.Arguments, "dump"));
            if (ReadString(request.Arguments, "arch") is not null && !hasDumpArg)
                throw new ArgumentException("arch 只在 dump 下有意义（活目标的位数由工具自己问系统）");
            if (ReadBool(request.Arguments, "attach") && hasDumpArg)
                throw new ArgumentException("attach 只对活进程有意义：dump 是离线静态快照，没有挂起一说");

            CaptureReport r = CaptureEngine.Capture(new CaptureOptions
            {
                Pid = ReadInt(request.Arguments, "pid"),
                ProcessName = ReadString(request.Arguments, "name"),
                DumpPath = ReadString(request.Arguments, "dump"),
                Arch = ReadString(request.Arguments, "arch")?.ToLowerInvariant(),
                DacPath = ReadString(request.Arguments, "dac"),
                Attach = ReadBool(request.Arguments, "attach"),
                Ui = ReadBool(request.Arguments, "ui"),
                Uia = ReadBool(request.Arguments, "uia"),
                UiaTrimOffscreen = ReadBool(request.Arguments, "trimOffscreen"),
                Values = ReadBool(request.Arguments, "values"),
                ReferrersOf = ReadString(request.Arguments, "referrers"),
                RunId = runId,
            });
            Ring.Push(r);   // 会话里的环只留最近几发，供 diff 用（位数与目标一致这件事在这里天然成立）
            Trace.Info(Trace.Mcp, "完成 elapsed={Ms}ms 结果已随 tools/call 返回（warnings={W}）",
                r.Meta.ElapsedMs, r.Warnings.Count);
            return Ok(CaptureJson.Serialize(r));
        }
        catch (ArgumentException e)
        {
            return Fail(e.Message);   // 参数错：改了就能通，别混成"读不到"
        }
        catch (Exception e)
        {
            string m = $"{e.GetType().Name}: {e.Message}";
            if (m.Contains("Mismatched architecture", StringComparison.OrdinalIgnoreCase))
                m += " → 本 host 的位数与目标不一致：换与目标同位数的产物再起一个 host（x86 目标起 win-x86 那份）。";
            return Fail(m);
        }
        finally
        {
            ReleaseOrHoldForWorker();
        }
    }

    /// <summary>采完/异常后怎么放闸（D38）：没有仍在收手的 UIA worker 就立刻放；有就把闸交给它——
    /// 主线程此时**不放**（置 2），后台等它 <see cref="Thread.Join()"/> 到真退出再放。那个 worker 可能还要
    /// 几十毫秒，也可能要等到在途那次调用自己回来——实测最狠的慢 provider 形状（每次 `WM_GETOBJECT` 睡 10 分钟）
    /// 下是 **约 120 s** 后 worker 自退、闸自动放开，host **不需要重启**（"从此拒收直到重启"是 2026-12-27 之前的写法，
    /// 见 `progress.md`（续 9））。两样都比悄悄放行后两发叠在同一个 UI 线程上安全。</summary>
    private static void ReleaseOrHoldForWorker()
    {
        Thread? w = CaptureEngine.ActiveUiaWorker;
        if (w is null || !w.IsAlive)
        {
            Interlocked.Exchange(ref inFlight, 0);
            return;
        }
        Volatile.Write(ref inFlight, 2);
        new Thread(() =>
        {
            try { w.Join(); } catch { }
            Interlocked.Exchange(ref inFlight, 0);
            Trace.Info(Trace.Mcp, "上一发超时后留下的 UIA worker 已退出：互斥闸放开，下一发 capture 可进");
        })
        { IsBackground = true, Name = "winshutter-uia-drain" }.Start();
        Trace.Warn(Trace.Mcp, "capture 已返回但 UIA worker 仍在收手：闸保持关闭直到它退出（期间新发直接拒绝，不排队）");
    }

    internal static CallToolResult Ok(string json) => new()
    {
        Content = [new TextContentBlock { Text = json }],
    };

    internal static CallToolResult Fail(string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = message }],
    };

    private static int ReadInt(IDictionary<string, JsonElement>? args, string key)
    {
        if (args is null || !args.TryGetValue(key, out JsonElement v) || v.ValueKind == JsonValueKind.Null) return 0;
        if (!v.TryGetInt32(out int n)) throw new ArgumentException($"参数 {key} 需要整数，收到 {v.GetRawText()}");
        return n;
    }

    private static string? ReadString(IDictionary<string, JsonElement>? args, string key)
    {
        if (args is null || !args.TryGetValue(key, out JsonElement v) || v.ValueKind == JsonValueKind.Null) return null;
        if (v.ValueKind != JsonValueKind.String) throw new ArgumentException($"参数 {key} 需要字符串，收到 {v.GetRawText()}");
        string s = v.GetString()!;
        return s.Length == 0 ? null : s;
    }

    private static bool ReadBool(IDictionary<string, JsonElement>? args, string key)
    {
        if (args is null || !args.TryGetValue(key, out JsonElement v) || v.ValueKind == JsonValueKind.Null) return false;
        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ArgumentException($"参数 {key} 需要布尔，收到 {v.GetRawText()}"),
        };
    }

    internal static JsonElement ParseSchema(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
