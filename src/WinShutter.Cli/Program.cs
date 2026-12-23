using AttnSoft.WinShutter.Core;
using AttnSoft.WinShutter.Core.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace AttnSoft.WinShutter.Cli;

/// <summary>薄壳：argv → CaptureOptions → Core → 结果 JSON 写 stdout。日志一律 stderr（或 --log-file）。</summary>
internal static class Program
{
    private static int Main(string[] argv)
    {
        // 重定向后 .NET 写控制台用的是系统 ANSI 码页，机器侧按 UTF-8 解日志就全是乱码。编码没有"只管 stderr"的开关，
        // 所以这里定 UTF-8 并**显式不要 BOM**：BOM 会落在 stdout 开头，把结果 JSON 弄脏。
        // 结果 JSON 本身不受影响——System.Text.Json 默认把非 ASCII 转义成 \uXXXX，输出全是 ASCII。
        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        if (!TryParse(argv, out Args a, out string err))
        {
            Console.Error.WriteLine(err);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        // runId 在这里生成：日志富集与结果 _meta 用同一个号，事后能把"这份结果"和"这次跑的日志"对上。
        string runId = Guid.NewGuid().ToString("N")[..8];
        Log.Logger = ConfigureLog(a, runId);
        try
        {
            CaptureReport r = CaptureEngine.Capture(new CaptureOptions
            {
                Pid = a.Pid,
                DumpPath = a.DumpPath,
                DacPath = a.DacPath,
                Arch = a.Arch,
                Attach = a.Attach,
                Ui = a.Ui,
                Uia = a.Uia,
                Redact = a.Redact,
                RunId = runId,
            });
            Console.WriteLine(CaptureJson.Serialize(r));
            Log.Information("完成 elapsed={Ms}ms 结果已写 stdout（warnings={W}, redacted={R}）",
                r.Meta.ElapsedMs, r.Warnings.Count, r.Meta.Redacted);
            // 位数不匹配：托管那层压根没读，结果只覆盖句柄数与控件树。退出码要区别于"成功"和"别的错"，
            // 不然脚本会把"读不了 x86 目标"当成一次正常采集继续往下走。
            if (!r.ArchitectureMatch && r.TargetPtr != 0)
            {
                Log.Warning("退出码 4：位数不匹配，本发结果不含线程/栈");
                return 4;
            }
            return 0;
        }
        catch (Exception)
        {
            return 1;   // 失败详情引擎已经写进日志了，这里只决定退出码
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private const string Usage =
        "用法: WinShutter --pid <n> [--attach] [--ui] [--uia] [--dac <mscordacwks.dll>] [--redact]\n" +
        "      WinShutter --dump <crash.dmp> [--arch x86|x64]\n" +
        "  日志: --quiet(仅警告+) | --verbose(调试) | --log-json(JSONL) | --log-file <path>\n" +
        "输出: stdout 只有一份结果 JSON；运行日志一律走 stderr（或 --log-file），便于管道消费。\n" +
        "退出码: 0 成功 | 2 参数错 | 1 采集失败 | 4 位数不匹配（结果里没有线程/栈，只有句柄数与控件树）";

    /// <summary>
    /// 日志底座：console 汇全量导 stderr（stdout 只留结果 JSON，与 MCP stdio 同一纪律），可选文件、可选 JSONL。
    /// </summary>
    private static Logger ConfigureLog(Args a, string runId)
    {
        LogEventLevel min = a.Verbosity switch
        {
            Level.Error => LogEventLevel.Error,
            Level.Warn => LogEventLevel.Warning,
            Level.Info => LogEventLevel.Information,
            _ => LogEventLevel.Debug,
        };
        LoggerConfiguration cfg = new LoggerConfiguration()
            .MinimumLevel.Is(min)
            .Enrich.WithProperty("run", runId);

        // stdout 是结果 JSON 的地盘，日志一律自写 stderr，绝不进 stdout。
        cfg = cfg.WriteTo.Sink(new StderrSink(a.LogJson), min);

        if (a.LogFile is not null)
        {
            const string tpl = "[{Timestamp:HH:mm:ss.fff} {Level:u3}] [{run}] {Message:lj}{NewLine}{Exception}";
            if (a.LogJson)
                cfg = cfg.WriteTo.File(new CompactJsonFormatter(), a.LogFile, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14);
            else
                cfg = cfg.WriteTo.File(a.LogFile, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, outputTemplate: tpl);
        }
        return cfg.CreateLogger();
    }

    private static bool TryParse(string[] argv, out Args a, out string err)
    {
        a = new Args();
        err = "";
        for (int i = 0; i < argv.Length; i++)
        {
            switch (argv[i])
            {
                case "--pid" when i + 1 < argv.Length:
                    if (!int.TryParse(argv[++i], out a.Pid)) { err = "--pid 需要整数"; return false; }
                    break;
                case "--dump" when i + 1 < argv.Length: a.DumpPath = argv[++i]; break;
                case "--dac" when i + 1 < argv.Length: a.DacPath = argv[++i]; break;
                case "--arch" when i + 1 < argv.Length: a.Arch = argv[++i].ToLowerInvariant(); break;
                case "--attach": a.Attach = true; break;
                case "--ui": a.Ui = true; break;
                case "--uia": a.Uia = true; break;
                case "--redact": a.Redact = true; break;
                case "--log-json": a.LogJson = true; break;
                case "--log-file" when i + 1 < argv.Length: a.LogFile = argv[++i]; break;
                case "--quiet": a.Verbosity = Level.Warn; break;
                case "--verbose": a.Verbosity = Level.Debug; break;
                default: err = $"无法识别的参数: {argv[i]}"; return false;
            }
        }

        if (a.DumpPath is null && a.Pid <= 0) { err = "必须给 --pid 或 --dump"; return false; }
        if (a.DumpPath is not null && a.Pid > 0) { err = "--pid 与 --dump 二选一"; return false; }
        return true;
    }

    private sealed class Args
    {
        public int Pid;
        public string? DumpPath;
        public string? DacPath;
        public string? Arch;
        public bool Attach;
        public bool Ui;
        public bool Uia;
        public bool Redact;     // 抹 Text/Name 等自由文本 PII（结果与日志一起脱敏）
        public bool LogJson;    // 运行日志走 JSONL（一行一事件），否则人类可读文本
        public string? LogFile; // 运行日志同时写文件（默认只 stderr）
        public Level Verbosity = Level.Info;   // Error<Warn<Info<Debug
    }

    private enum Level { Error = 0, Warn = 1, Info = 2, Debug = 3 }
}
