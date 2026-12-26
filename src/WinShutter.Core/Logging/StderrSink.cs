using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace AttnSoft.WinShutter.Core.Logging;

/// <summary>把日志写 stderr 的 sink——stdout 只留给结果 JSON / MCP 帧（照 stdio 传输通道的纪律：不许被日志污染）。
/// 自带文本/JSONL 两种渲染，不依赖 Serilog.Sinks.Console 的 stderr 参数（版本签名不稳）。
/// 放 Core 是因为两个前端都要同一份 stdout 纪律；配置哪个 sink、什么级别仍是前端的决定。</summary>
public sealed class StderrSink(bool json) : ILogEventSink
{
    private static readonly CompactJsonFormatter JsonFormatter = new();

    public void Emit(LogEvent e)
    {
        if (json)
        {
            var sw = new System.IO.StringWriter();   // 限定 System.IO：TFM 带 -windows 后 System.IO 不在隐式 using
            JsonFormatter.Format(e, sw);
            Console.Error.Write(sw.ToString());
            return;
        }
        string Run(string key) => e.Properties.TryGetValue(key, out LogEventPropertyValue? p) ? p.ToString().Trim('"') : "-";
        string sub = Run("sub");   // Core 的自述都带（Trace）；前端自己写的与 Serilog 内部的没有，退 "-"
        // 级别手动转 3 字母：内插里 {e.Level:u3} 会走 Enum.TryFormat（枚举不认 u3）抛异常。
        string lv = e.Level switch
        {
            LogEventLevel.Verbose => "VRB", LogEventLevel.Debug => "DBG", LogEventLevel.Information => "INF",
            LogEventLevel.Warning => "WRN", LogEventLevel.Error => "ERR", LogEventLevel.Fatal => "FTL",
            _ => e.Level.ToString(),
        };
        string line = $"[{e.Timestamp.LocalDateTime:HH:mm:ss.fff} {lv}] [{Run("run")}] [{sub}] {e.RenderMessage()}";
        Console.Error.WriteLine(e.Exception is null ? line : line + Environment.NewLine + e.Exception);
    }
}
