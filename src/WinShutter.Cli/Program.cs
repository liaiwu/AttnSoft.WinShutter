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

            // watch 是"一条流上很多份文档"，与常规的一发一图分开走，别在这里混着判断
            if (a.WatchSeconds > 0) return RunWatch(a);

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
                UiaTrimOffscreen = a.UiaTrimOffscreen,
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
        "      WinShutter --dump <crash.dmp> [--arch x86|x64]   位数一般从 dump 自己读，可以不给；\n" +
        "             ⚠ 但那份头记的是**造 dump 那一侧**的视角：64 位写手给 32 位进程造的 dump 头里写 x64，这种读不动\n" +
        "             （--arch 与 --dac 都救不回来，dac 照头校验），只能重造：dotnet run tools\\make-dump.cs -a x86 -- <pid> out.dmp\n" +
        "      WinShutter --list [--list-all]   列出候选目标（pid/位数/是否 .NET/窗口标题/工作集），不碰进程\n" +
        "      WinShutter --pid <n> --watch <秒> [--watch-count <发数>] [采集选项]   持续采样并逐拍报差\n" +
        "  watch: 第一行是一份完整快照，之后每拍两行（一行快照、一行它与上一发之差）；\n" +
        "         **整个 stdout 是 NDJSON（一行一份），要按行切，不能整份当单个 JSON 读**。--watch-count 到数就退，Ctrl+C 随时退。\n" +
        "         差只比身份与计数（编辑器按 HWND、表按 fingerprint＋第一个归属句柄、窗体按 类型＋站点名＋标题），不比几何；线程数与栈文本本来就会飘，别拿它当回归判据。\n" +
        "  选项: --attach | --ui | --uia [--uia-trim-offscreen] | --values | --referrers <类型名子串> | --dac <mscordacwks.dll>\n" +
        "        --uia-trim-offscreen 只对**自身屏外**的那些节点生效：它们自己照报，但不下探其子树（其余节点照旧走）；**默认关**。\n" +
        "        开了树就少一整批节点，Path 的 #序号与 ChildCount 跟着变，屏外的列头/菜单项不再在树里——裁了几棵每次写进 Warnings，\n" +
        "        被裁的那些节点带 ChildrenTrimmed=true（那下面有几个节点给不出：没去走正是省掉的开销）。⚠ IsOffscreen 实测不可信，可能误裁看得见的子树\n" +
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
                case "--uia-trim-offscreen": a.UiaTrimOffscreen = true; break;
                case "--values": a.Values = true; break;
                case "--watch":
                {
                    string? v = Next();
                    if (v is null || !int.TryParse(v, out int sec) || sec < 1) { err = "--watch 需要 ≥1 的秒数，例 --watch 2"; return false; }
                    a.WatchSeconds = sec;
                    break;
                }
                case "--watch-count":
                {
                    string? v = Next();
                    if (v is null || !int.TryParse(v, out int n) || n < 1) { err = "--watch-count 需要 ≥1 的发数（省略就是无限跑，Ctrl+C 退）"; return false; }
                    a.WatchCount = n;
                    break;
                }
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
            if (a.Ui || a.Uia || a.UiaTrimOffscreen || a.Values || a.Attach || a.DacPath is not null || a.Arch is not null || a.ReferrersOf is not null
                || a.WatchSeconds > 0 || a.WatchCount > 0)
            { err = "--list 不接受 --ui/--uia/--uia-trim-offscreen/--values/--referrers/--attach/--dac/--arch/--watch/--watch-count（那是采集时的开关）"; return false; }
            return true;
        }

        bool hasPid = a.Pid > 0, hasName = a.ProcessName is not null, hasDump = a.DumpPath is not null;
        if (!hasPid && !hasName && !hasDump) { err = "必须给 --pid、--name 或 --dump"; return false; }
        if ((hasPid ? 1 : 0) + (hasName ? 1 : 0) + (hasDump ? 1 : 0) > 1)
        {
            err = "--pid、--name、--dump 三选一";
            return false;
        }
        // 「收了参数却不做事」一律报错（与下面 --watch-count 那条同一纪律）：裁的就是 UIA 树，
        // 没开 --uia 时它一句都不生效，调用方却会以为这份少节点的树是默认形状。
        if (a.UiaTrimOffscreen && !a.Uia)
        { err = "--uia-trim-offscreen 只在 --uia 下有意义（它裁的就是 UIA 树的子树）"; return false; }
        if (a.UiaTrimOffscreen && hasDump)
        { err = "--uia-trim-offscreen 用不了：dump 模式没有 UIA 树（UIA 需要活进程）"; return false; }
        // --arch / --attach 都是"只在一种目标形态下有意义"的开关：另一形态下收了不做事＝调用方以为生效了。
        if (a.Arch is not null && !hasDump)
        { err = "--arch 只在 --dump 下有意义（活目标的位数由工具自己问系统）"; return false; }
        if (a.Attach && hasDump)
        { err = "--attach 只对活进程有意义：dump 是离线静态快照，没有挂起一说"; return false; }
        // watch 的三条互斥都按"收了参数却不做事"来判：调用方以为生效了，就会把没有差的一份当差发出去。
        if (a.WatchSeconds == 0 && a.WatchCount > 0)
        { err = "--watch-count 只在 --watch <秒> 下有意义"; return false; }
        if (a.WatchSeconds > 0)
        {
            if (hasDump) { err = "--watch 只能盯活进程：dump 是离线的一份，没有「下一发」可比"; return false; }
            if (a.ReferrersOf is not null)
            { err = "--watch 不接受 --referrers：反查引用链要把所有 GC 根走一遍，比值层高一个量级，不该按秒跑"; return false; }
        }
        return true;
    }

    /// <summary><c>--watch</c>：按秒采，每拍写「一份快照 ＋（从第二拍起）它与上一发之差」，一行一份。
    /// 每发的 runId 由引擎自己给（结果里带着），日志那边只有进程号——watch 模式下别指望日志与某一发同号。
    /// 采不动了就收场：目标还在跑时第一发就失败算这次跑失败（1），跑起来之后目标退了是正常结束（0）。</summary>
    private static int RunWatch(Args a)
    {
        CancellationTokenSource stop = new();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };

        CaptureReport? prev = null;
        for (int tick = 0; !stop.IsCancellationRequested; tick++)
        {
            CaptureReport r;
            try
            {
                // D38 那道闸在 CLI 这一路同样生效（Core 内拒绝叠第二发 UIA 遍历）。慢靶实测：第一发 60 s 超时返回后
                // worker 还在节点边界之间收手，第二拍 2 s 后就被拒，整场 watch 当场终止——而 --watch 的意义正是连续采，
                // 慢 provider 恰恰是最容易撞闸的场合。所以这里先等前一发的 worker 真退出再采下一拍。
                if (!WaitPreviousUiaDrain(tick)) return 1;
                r = CaptureEngine.Capture(new CaptureOptions
                {
                    Pid = a.Pid, ProcessName = a.ProcessName, DacPath = a.DacPath, Arch = a.Arch,
                    Attach = a.Attach, Ui = a.Ui, Uia = a.Uia, UiaTrimOffscreen = a.UiaTrimOffscreen, Values = a.Values, RunId = "",
                });
            }
            catch (InvalidOperationException e) when (e.Message.Contains("UIA 遍历仍在收手"))
            {
                // 等满上限还是没放手（provider 卡死）——这<b>不是</b>"目标退了"，所以不能走下面那个 0：
                // 0 在调用方眼里等于"这一场 watch 正常跑完了"。
                Trace.Error(Trace.Cli, "watch 第 {N} 拍被互斥闸挡下，到此为止：{Message}", tick + 1, e.Message);
                return 1;
            }
            catch (Exception e)
            {
                Trace.Error(Trace.Cli, "watch 第 {N} 拍采不到，到此为止：{Message}", tick + 1, e.Message);
                return tick == 0 ? 1 : 0;
            }

            Console.Write(CaptureJson.Serialize(r, indented: false) + "\n");
            if (prev is not null)
                Console.Write(CaptureJson.SerializeDiff(SnapshotDiff.Compare(prev, r), indented: false) + "\n");
            Trace.Info(Trace.Cli, "watch 第 {N} 拍 run={RunId} 用时 {Ms}ms", tick + 1, r.Meta.RunId, r.Meta.ElapsedMs);
            // --name 只在第一拍解析一次，之后锁定那个 pid：每拍重新按名找，目标中途重启/同名另一个起来时
            // 会把两个进程的数混进同一份差里，而且没人看得出来
            if (a.ProcessName is not null && r.ProcessId > 0)
            {
                a.Pid = r.ProcessId;
                a.ProcessName = null;
                Trace.Info(Trace.Cli, "watch 锁定目标 pid={Pid}（按名解析只做一次）", r.ProcessId);
            }
            prev = r;

            // 位数不匹配时每拍都只有句柄数与控件树，再等下去也拿不到托管那一层——直接以 4 收场
            if (r.ArchitectureMatch == false)
            {
                Trace.Warn(Trace.Cli, "位数不匹配：托管那一层每一拍都会缺，watch 停止（退出码 4）");
                return 4;
            }
            if (a.WatchCount > 0 && tick + 1 >= a.WatchCount) return 0;

            // 用 long：--watch 给到 2147483 以上秒时 int 乘法会溢出成负的，循环就变成不睡、满速狂采
            long ms = (long)a.WatchSeconds * 1000, slept = 0;
            while (slept < ms && !stop.IsCancellationRequested) { Thread.Sleep(100); slept += 100; }
        }
        return 0;
    }

    /// <summary>采下一拍之前，先等前一发的 UIA worker 真收手（D38 那道闸在 CLI 同进程这条路上同样会拒绝叠第二发）。
    /// 慢靶实测两档：`--slow-uia 1500` 时 worker 1.4 s 就收手（等得到，第二拍照采）；`--slow-uia 5000` 时 30 s 都没退
    /// ——那是 worker 自己的自愈点在 ~120 s（实测，见 `progress.md`（续 9）），而 30 s 上限是**有意的**：不让 watch
    /// 陪着它空等两分钟，所以等满就交回调用方按失败收场（退出码 1，<b>不是</b>原来那个"目标退了"的 0）。
    /// ⚠ 这两个数不一致是设计，不是漏：worker 会自愈，watch 只是不等它。没有 worker 在跑时这就是一次空判，
    /// 普通目标的节奏一点不变。</summary>
    private const int DrainWaitMs = 30_000;

    private static bool WaitPreviousUiaDrain(int tick)
    {
        Thread? w = CaptureEngine.ActiveUiaWorker;
        if (w is null || !w.IsAlive) return true;
        Trace.Info(Trace.Cli, "watch 第 {N} 拍前先等上一发的 UIA worker 收手（最多 {S} s）", tick + 1, DrainWaitMs / 1000);
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        while (w.IsAlive && sw.ElapsedMilliseconds < DrainWaitMs) Thread.Sleep(200);
        if (w.IsAlive)
        {
            Trace.Warn(Trace.Cli, "等满 {S} s 上一发的 UIA worker 仍没退出：这一拍不再试" +
                      "（30 s 是本刀的等待上限，比 worker 的自愈时间短——实测最狠的慢 provider 形状约 120 s 才自退，" +
                      "所以**下一拍很可能就放开了**，不必当成 provider 卡死）", DrainWaitMs / 1000);
            return false;
        }
        Trace.Info(Trace.Cli, "worker 已收手（等了 {Ms} ms），继续采第 {N} 拍", sw.ElapsedMilliseconds, tick + 1);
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
        public bool UiaTrimOffscreen;   // --uia-trim-offscreen：屏外节点自身照报、子树不下探（默认关，改了树就少节点）
        public bool Help;       // 只看用法：写 stdout、退出码 0，不采集
        public bool List;       // 发现模式：只列候选目标，不采集
        public bool ListAll;    // 连"无窗且非 .NET"的系统噪声一起列
        public bool Values;     // 值层：读编辑器控件的值与网格背后的数据表（多扫一遍托管堆）
        public int WatchSeconds;   // --watch <秒>：>0 就进持续采样（stdout 变 NDJSON）
        public int WatchCount;     // --watch-count <n>：采够 n 发退；0＝无限，Ctrl+C 收场
        public string? ReferrersOf;   // 反查引用链：按类型名子串，报"这些对象被谁挂住"（要把所有 GC 根走一遍）
        public bool LogJson;    // 运行日志走 JSONL（一行一事件），否则人类可读文本
        public string? LogFile; // 运行日志同时写文件（默认只 stderr）
        public Level Verbosity = Level.Info;   // Error<Warn<Info<Debug
    }

    private enum Level { Error = 0, Warn = 1, Info = 2, Debug = 3 }
}
