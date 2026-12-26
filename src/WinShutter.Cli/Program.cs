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
        // 结果 JSON 里的中文是**原样 UTF-8**（CaptureJson 用 UnsafeRelaxedJsonEscaping，2026-12-24 起不再转义成
        // \uXXXX），所以消费方必须按 UTF-8 解这份 stdout；这里定编码对它同样必要，不是只管日志。
        Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        if (!TryParse(argv, out Args a, out string err))
        {
            Console.Error.WriteLine(err);
            Console.Error.WriteLine(Usage);
            return 2;
        }

        // 显式要帮助不是错误，所以走 stdout、退出码 0——`WinShutter --help > usage.txt` 要能用。
        // 「stdout 只放结果 JSON」那条纪律在这里不破：这一发根本不采集，不会有一份结果 JSON 跟它抢。
        if (a.Help)
        {
            Console.Write(Usage + "\n");
            return 0;
        }

        // runId 在这里生成：日志富集与结果 _meta 用同一个号，事后能把"这份结果"和"这次跑的日志"对上。
        string runId = Guid.NewGuid().ToString("N").Substring(0, 8);
        Log.Logger = ConfigureLog(a, runId);
        try
        {
            // 发现模式：只列候选目标，不碰任何进程（不挂起、不读内存），所以放在 Capture 之前独立返回。
            if (a.List)
            {
                Console.Write(CaptureJson.SerializeTargets(TargetScanner.Scan(a.ListAll)) + "\n");
                return 0;
            }

            CaptureReport r = CaptureEngine.Capture(new CaptureOptions
            {
                Pid = a.Pid,
                ProcessName = a.ProcessName,
                DumpPath = a.DumpPath,
                DacPath = a.DacPath,
                Arch = a.Arch,
                Attach = a.Attach,
                Ui = a.Ui,
                Uia = a.Uia,
                Values = a.Values,
                ReferrersOf = a.ReferrersOf,
                RunId = runId,
            });
            // 显式 LF 收尾：与 CaptureJson 的固定 LF 一致，别让 Console.WriteLine 在末尾再混进 CRLF。
            Console.Write(CaptureJson.Serialize(r) + "\n");
            Trace.Info(Trace.Cli, "完成 elapsed={Ms}ms 结果已写 stdout（warnings={W}）",
                r.Meta.ElapsedMs, r.Warnings.Count);
            // 位数不匹配：托管那层压根没读，结果只覆盖句柄数与控件树。退出码要区别于"成功"和"别的错"，
            // 不然脚本会把"读不了 x86 目标"当成一次正常采集继续往下走。
            if (r.ArchitectureMatch == false)
            {
                Trace.Warn(Trace.Cli, "退出码 4：位数不匹配，本发结果不含线程/栈");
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
        "用法: WinShutter (--pid <n> | --name <进程名>) [选项]\n" +
        "      WinShutter --dump <crash.dmp> [--arch x86|x64]\n" +
        "      WinShutter --list [--list-all]   列出候选目标（pid/位数/是否 .NET/窗口标题/工作集），不碰进程\n" +
        "  选项: --attach | --ui | --uia | --values | --referrers <类型名子串> | --dac <mscordacwks.dll>\n" +
        "        --referrers 反查引用链：把该类对象是从哪个 GC 根、经哪些字段挂住的报出来（比值层还重，只追前 5 个目标）\n" +
        "        --values 读编辑器控件的值与网格背后的数据表（值在托管堆上，界面上未进编辑态的格子本来就没有值可读）\n" +
        "        --name 按进程名找活目标（可不带 .exe，大小写不敏感）；同名多实例时先按是否 .NET 进程、再按有无可见主窗过滤，仍不唯一则报错，请改用 --pid\n" +
        "  日志: --quiet(仅警告+) | --verbose(调试) | --log-json(JSONL) | --log-file <path>\n" +
        "  帮助: --help（-h | -? | /?）把本说明写 stdout、退出码 0；参数错时说明写 stderr、退出码 2\n" +
        "输出: stdout 只有一份结果 JSON；运行日志一律走 stderr（或 --log-file），便于管道消费。\n" +
        "口径: 抓到什么就报什么，本工具不做任何掩码；采集结果含真实业务数据，写进文件／工单前自己摘。\n" +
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
        int i = 0;
        // 选项带值时取下一个 argv；缺值返回 null（i 越界后循环自然结束）。
        string? Next() => ++i < argv.Length ? argv[i] : null;
        for (; i < argv.Length; i++)
        {
            switch (argv[i])
            {
                case "--pid":
                {
                    string? v = Next();
                    if (v is null || !int.TryParse(v, out a.Pid) || a.Pid <= 0) { err = "--pid 需要正整数"; return false; }
                    break;
                }
                case "--name":
                {
                    string? v = Next();
                    if (string.IsNullOrWhiteSpace(v)) { err = "--name 需要进程名"; return false; }
                    a.ProcessName = v!.Trim();       // ! 只为 net48：那档没标 NotNullWhen，理由见 CaptureEngine.Capture
                    break;
                }
                case "--dump":
                {
                    string? v = Next();
                    if (v is null) { err = "--dump 缺少参数值"; return false; }
                    a.DumpPath = v;
                    break;
                }
                case "--dac":
                {
                    string? v = Next();
                    if (v is null) { err = "--dac 缺少参数值"; return false; }
                    a.DacPath = v;
                    break;
                }
                case "--arch":
                {
                    string? v = Next();
                    if (v is null) { err = "--arch 缺少参数值"; return false; }
                    string arch = v.ToLowerInvariant();
                    if (arch is not ("x86" or "x64")) { err = $"--arch 只能是 x86 或 x64，收到 {v}"; return false; }
                    a.Arch = arch;
                    break;
                }
                case "--attach": a.Attach = true; break;
                case "--list": a.List = true; break;
                case "--list-all": a.List = true; a.ListAll = true; break;
                case "--ui": a.Ui = true; break;
                case "--uia": a.Uia = true; break;
                case "--values": a.Values = true; break;
                case "--referrers":
                {
                    string? v = Next();
                    if (string.IsNullOrWhiteSpace(v)) { err = "--referrers 需要类型名子串，例 --referrers OrderDialog"; return false; }
                    a.ReferrersOf = v!.Trim();       // 同上：只为 net48
                    break;
                }
                case "--log-json": a.LogJson = true; break;
                case "--log-file":
                {
                    string? v = Next();
                    if (v is null) { err = "--log-file 缺少参数值"; return false; }
                    a.LogFile = v;
                    break;
                }
                case "--quiet": a.Verbosity = Level.Warn; break;
                case "--verbose": a.Verbosity = Level.Debug; break;
                case "--help":
                case "-h":
                case "-?":
                case "/?": a.Help = true; break;
                default: err = $"无法识别的参数: {argv[i]}"; return false;
            }
        }

        // --help 抢在「必须给目标」这类校验前面：只想看用法的人不该先挨一句参数错。
        // 循环里已经撞上的解析错仍然先返回——`--arch foo --help` 报错比给用法有用。
        if (a.Help) return true;

        if (a.List)
        {
            // 发现模式跟这些选项毫无关系。必须报错而不是忽略——参数收了又不做事，调用方就会以为它生效了：
            // 参数收了、什么也没做，调用方以为生效了就把结果外发了。
            if (a.Pid > 0 || a.ProcessName is not null || a.DumpPath is not null)
            { err = "--list 不接受目标参数——它就是用来找目标的"; return false; }
            if (a.Ui || a.Uia || a.Values || a.Attach || a.DacPath is not null || a.Arch is not null || a.ReferrersOf is not null)
            { err = "--list 不接受 --ui/--uia/--values/--referrers/--attach/--dac/--arch（那是采集时的开关）"; return false; }
            return true;
        }

        bool hasPid = a.Pid > 0, hasName = a.ProcessName is not null, hasDump = a.DumpPath is not null;
        if (!hasPid && !hasName && !hasDump) { err = "必须给 --pid、--name 或 --dump"; return false; }
        if ((hasPid ? 1 : 0) + (hasName ? 1 : 0) + (hasDump ? 1 : 0) > 1)
        {
            err = "--pid、--name、--dump 三选一";
            return false;
        }
        return true;
    }

    private sealed class Args
    {
        public int Pid;
        public string? ProcessName;
        public string? DumpPath;
        public string? DacPath;
        public string? Arch;
        public bool Attach;
        public bool Ui;
        public bool Uia;
        public bool Help;       // 只看用法：写 stdout、退出码 0，不采集
        public bool List;       // 发现模式：只列候选目标，不采集
        public bool ListAll;    // 连"无窗且非 .NET"的系统噪声一起列
        public bool Values;     // 值层：读编辑器控件的值与网格背后的数据表（多扫一遍托管堆）
        public string? ReferrersOf;   // 反查引用链：按类型名子串，报"这些对象被谁挂住"（要把所有 GC 根走一遍）
        public bool LogJson;    // 运行日志走 JSONL（一行一事件），否则人类可读文本
        public string? LogFile; // 运行日志同时写文件（默认只 stderr）
        public Level Verbosity = Level.Info;   // Error<Warn<Info<Debug
    }

    private enum Level { Error = 0, Warn = 1, Info = 2, Debug = 3 }
}
