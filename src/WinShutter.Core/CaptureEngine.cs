using System.Diagnostics;
using Microsoft.Diagnostics.Runtime;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 只读取证引擎：对 .NET Framework / CoreCLR 进程（或 dump）抓一份快照——托管线程栈、GDI/USER 句柄、Win32 窗口树、UIA 控件树。
/// ClrMD 不是调试 API——本引擎不下断点、不单步、不修改目标状态。
/// 边界：不解析参数、不写 stdout、不配置日志 sink，这些归前端（Cli / Mcp）。引擎只用 Serilog 静态门面记日志。
/// </summary>
public static class CaptureEngine
{
    /// <summary>仍活着的 UIA 遍历 worker（D38：超时返回后它可能还在节点边界之间收手）。null 或已退出＝没有。
    /// 前端（MCP host）的互斥闸据此决定要不要继续关着——闸的生命周期跟 worker 走，Core 自己不做前端闸；
    /// 同时 Core 内的 <see cref="UiaWalker"/> 会拒绝在旧 worker 未退时再起第二发（直接调 Core 的人也不会叠）。</summary>
    public static Thread? ActiveUiaWorker => UiaWalker.ActiveWorker;

    /// <summary>采一次。返回的 <see cref="CaptureReport"/> 已补好 <c>_meta</c>（覆盖率、用时）并按需脱敏；
    /// 位数不匹配不抛异常——返回只含句柄数与控件树的报告（Warnings 与 _meta.unread 自述）；
    /// dac 取不到、进程不存在这类才抛异常，由前端决定退出码或 MCP 错误。</summary>
    public static CaptureReport Capture(CaptureOptions o)
    {
        if (o.Pid < 0) throw new ArgumentException("Pid 必须为正整数");
        // 这里的 ! 不是敷衍：4.8 的引用程序集没给 IsNullOrWhiteSpace/IsNullOrEmpty 标 NotNullWhen，
        // 那一档的流程分析证不出"非空"，不加就多出两条只有 net48 会报的 CS8602/CS8603。
        string? procName = string.IsNullOrWhiteSpace(o.ProcessName) ? null : o.ProcessName!.Trim();
        int sources = (o.Pid > 0 ? 1 : 0) + (procName is not null ? 1 : 0) + (o.DumpPath is not null ? 1 : 0);
        if (sources == 0) throw new ArgumentException("必须给 Pid、ProcessName 或 DumpPath 之一");
        if (sources > 1) throw new ArgumentException("Pid、ProcessName、DumpPath 三选一，不能同时给");
        if (o.Arch is not null && o.Arch is not ("x86" or "x64"))
            throw new ArgumentException($"Arch 只能是 x86 或 x64，收到 {o.Arch}");

        string runId = string.IsNullOrEmpty(o.RunId) ? Guid.NewGuid().ToString("N").Substring(0, 8) : o.RunId;
        Trace.Info(Trace.Core, "WinShutter {Mode} 启动 run={RunId} 工具={Tool}",
            o.DumpPath is not null ? "dump" : o.Attach ? "attach" : "snapshot", runId,
            Environment.Is64BitProcess ? "x64" : "x86");

        DataTarget? dt = null;
        Stopwatch swAll = Stopwatch.StartNew();
        // dac 加载失败那句必须带上"目标是哪个构建"——D39 只认与目标同构建的 dac，不给这个数，hint 等于让人猜。
        // r 声明在 try 里面、catch 够不着，所以只把这一小段运行时身份提前接出来，不为一句报错去挪整个报告对象。
        string? targetRuntime = null;
        try
        {
            if (procName is not null) ResolveProcessName(procName, o);

            CaptureReport r = new()
            {
                Mode = o.DumpPath is not null ? "dump" : o.Attach ? "attach" : "snapshot",
                ProcessId = o.DumpPath is null ? o.Pid : 0,
                ProcessName = ResolveName(o),
                ToolIs64 = Environment.Is64BitProcess,
                TargetPtr = o.DumpPath is null ? Win32Ui.ResolveTargetPtr(o) : 0,
                Meta = new CaptureMeta { RunId = runId, Dac = o.DacPath ?? "auto" },
            };

            // 建 DataTarget 分两处：dump 要先开文件才读得出位数，所以它在位数闸**之前**；活目标在闸之后。
            // 两处之间用"dt 还是不是 null"接力——比再判一次 o.DumpPath 更实在：那条路走过必然有值，没值就是活目标那一路。
            if (o.DumpPath is not null)
            {
                // dump 读不了是操作者可修正的错（路径写错／文件不是 minidump／没权限）：给一句话，别把 ClrMD 的
                // 堆栈连本机源码路径甩出去（那是用户看见的第一眼，也是错误信息里最没用的部分）。
                if (!System.IO.File.Exists(o.DumpPath))
                    throw new TargetLookupException($"dump 文件不存在：{o.DumpPath}（--dump 要一个 minidump 文件的完整路径）");
                try { dt = DataTarget.LoadDump(o.DumpPath); }
                catch (Exception e)
                {
                    throw new TargetLookupException(
                        $"读不了这份 dump（不是合法的 minidump、文件不完整，或没有读权限）：{e.GetType().Name}: {e.Message}");
                }

                // dump 的位数写在文件自己的 minidump 头（SystemInfo 流）里，ClrMD 直接给得出（2026-12-27 实测）
                // ⇒ 绝大多数情况下 `--arch` 可以省。这一步走在位数闸**之前**：不然拿 32 位产物读 64 位 dump 会一路
                //   走到 dac 才炸，报出来是 "Could not find matching DAC"——看着像缺 dac，其实是拿错产物。
                // ⚠ **但 WoW64 的 dump 头里写的是宿主架构，不是进程架构**（本机实测：32 位 powershell 的 dump
                //   读出来是 x64）。这种头会骗人，所以两者都给且不一致时**信 `--arch`**——调用方明确说出来时，
                //   他知道的比头多；只把这一次冲突如实记一句，不静默。
                int fromFile = DumpTargetPtr(dt);
                int claimed = o.Arch switch { "x86" => 4, "x64" => 8, _ => 0 };
                if (claimed != 0)
                {
                    if (fromFile != 0 && claimed != fromFile)
                        Trace.Warn(r.Warnings, Trace.Core,
                            $"按你给的 `--arch {o.Arch}` 走，不是按 dump 头：那份 dump 的头里写的是 {(fromFile == 8 ? "x64" : "x86")}" +
                            "。⚠ 这只纠正本工具自己的位数闸与窗口树那层的位数口径——**dac 也是照 dump 头去校验的**，" +
                            "所以如果这份 dump 是 64 位写手给 32 位进程造的（头里因此记成宿主架构），下面加载 dac 仍会报 " +
                            "0x80131c30；那没救，得用同位数的写手重造（`dotnet run tools\\make-dump.cs -a x86 -- …`）。");
                    r.TargetPtr = claimed;
                }
                else r.TargetPtr = fromFile;
            }

            Trace.Info(Trace.Core, "目标 {Name} pid={Pid} 位数 工具={Tool}/目标={Target} 匹配={Match}",
                r.ProcessName, r.ProcessId, r.ToolBitness, r.TargetBitness, r.ArchitectureMatch?.ToString() ?? "unknown");

            // 位数这道闸对活目标走在建 DataTarget 之前（不匹配时 ClrMD 连读都起不来，裸抛等于把整发采集打死），
            // 对 dump 则只能走在 LoadDump 之后（位数得先从文件头读出来）。两边判据同一个：位数不同就只跳托管那层，
            // 句柄数与两棵控件树照常交付（dump 侧那两样本就拿不到，见下面的 notApplicable）。
            if (r.ArchitectureMatch == false)
            {
                CollectUiParts(o, r);
                string m = $"位数不匹配：目标 {r.TargetBitness}、本工具 {r.ToolBitness}。ClrMD 要同位数才读得了托管层 → " +
                           $"用 dotnet publish -r win-{(r.TargetPtr == 8 ? "x64" : "x86")} --self-contained 出一份对应位数的产物再起一个。" +
                           // dump 特有的那一句：位数是从头里读的，而 32 位进程的 dump 头记的是宿主架构——
                           // 少了这句，拿 x86 产物来读会被指到"x64 产物"那条完全相反的路上去。
                           (o.DumpPath is not null
                                ? "⚠ 这是 dump：位数取自文件头，而**文件头记的是造这份 dump 的那一侧的视角**——" +
                                  "64 位写手给 32 位进程造的 dump，头里就是 x64。所以先确认产物位数没选错；" +
                                  "若这份 dump 其实来自 32 位进程，那它读不了（dac 也照头校验），只能用同位数的写手重造：" +
                                  "`dotnet run tools\\make-dump.cs -a x86 -- <pid> <out.dmp>`。"
                                : "") +
                           "本次只跳过了线程/栈与值层，句柄数与控件树照常输出。";
                Trace.Warn(r.Warnings, Trace.Core, m);
                Trace.Unread(r, Trace.Core, "clr.threads");
                if (o.Values) Trace.Unread(r, Trace.Core, "values.editors", "values.tables");   // 值层也属托管那层，一起跳过就一起认
                if (!string.IsNullOrWhiteSpace(o.ReferrersOf)) Trace.Unread(r, Trace.Core, "referrers");   // 同理：没跑就得说没跑
                return Finalize(r, o, swAll);
            }
            if (o.DumpPath is not null && r.TargetPtr == 0)
            {
                string m = "这份 dump 的头里读不出架构（没有标准 minidump 的 SystemInfo 流？）——只能由 `--arch x86|x64` 告诉本工具按哪份位数走。";
                Trace.Warn(r.Warnings, Trace.Core, m);
            }

            if (dt is null)
            {
                dt = o.Attach
                    ? DataTarget.AttachToProcess(o.Pid, suspend: false)
                    : DataTarget.CreateSnapshotAndAttach(o.Pid);
            }

            CollectUiParts(o, r);

            if (dt.ClrVersions.Length == 0)
            {
                string m = "进程内未发现 CLR 运行时：可能不是托管进程，或目标刚启动、运行时尚未加载。";
                Trace.Warn(r.Warnings, Trace.Core, m);
                Trace.Unread(r, Trace.Core, "clr.threads");   // 四态：线程/栈这次没读到
                if (o.Values) Trace.Unread(r, Trace.Core, "values.editors", "values.tables");
                if (!string.IsNullOrWhiteSpace(o.ReferrersOf)) Trace.Unread(r, Trace.Core, "referrers");
                return Finalize(r, o, swAll);
            }

            foreach (ClrInfo c in dt.ClrVersions)
                r.Runtimes.Add(new RuntimeInfo { Version = c.Version.ToString(), Flavor = c.Flavor.ToString() });
            // 全列而不是只列 [0]：一个进程里可能同时有 4.x 与 Core 两档（SSR），dac 失败时报清是哪几档要匹配
            targetRuntime = string.Join(" / ", dt.ClrVersions.Select(c => $"{c.Flavor} {c.Version}"));

            ClrInfo first = dt.ClrVersions[0];
            r.Meta.Flavor = first.Flavor.ToString();
            // 读取档：快照/线程这层不读私有字段，真正的 Framework/Core 分档在值层（网格/编辑器子路径）；
            // 这里先如实记 Flavor 与"本次未用到字段档"，值层落地时把选中的 profile 填进来。
            r.Meta.ReadProfile = first.Flavor == ClrFlavor.Desktop ? "Framework" : "Core";
            Trace.Info(Trace.Core, "runtime {Flavor} {Ver} → 读取档 {Profile}（dac={Dac}）",
                first.Flavor, first.Version, r.Meta.ReadProfile, o.DacPath ?? "auto");

            // dump 是离线静态快照：--attach 只对活进程有意义，混着给时不能把"没停住目标"这类警告打出去（Mode 已是 dump）。
            bool attachLive = o.Attach && o.DumpPath is null;
            using ClrRuntime rt = o.DacPath is null
                ? first.CreateRuntime()
                : first.CreateRuntime(o.DacPath);   // 内网离线时手工指定 dac，避开符号服务器

            bool lockCountUnknown = false;
            foreach (ClrThread th in rt.Threads)
            {
                // ClrMD 会把「未启动/已死」的 ClrThread 记录也枚举出来，判据就是 OSThreadId==0
                // （见 ClrThread.cs:73 `IsAlive => OSThreadId != 0 && …`）。不跳过的话输出里会
                // 混进一排 tid 0、零帧的假线程，看起来像"线程拿不到栈"，实际是压根不是活线程。
                if (!th.IsAlive)
                {
                    r.DeadThreadRecords++;
                    continue;
                }

                ThreadInfo ti = new()
                {
                    OsThreadId = th.OSThreadId,
                    ManagedThreadId = th.ManagedThreadId,
                    IsGcThread = th.IsGc,
                    IsFinalizer = th.IsFinalizer,
                    Address = $"0x{th.Address:x16}",
                    StackBase = $"0x{th.StackBase:x16}",
                    StackLimit = $"0x{th.StackLimit:x16}",
                };

                // ClrMD 的 LockCount 是 uint，取不出真值时给 unchecked((uint)-1)（CoreCLR 上实测如此，连正持有
                // monitor 的线程也是这个值）。原样输出的 4294967295 会被读成"这线程持有 42 亿把锁"，正是"没读到
                // 伪装成真值"——按四态处理：字段缺席，并在 _meta 记一笔未读。
                uint locks = th.LockCount;
                if (locks == uint.MaxValue) lockCountUnknown = true;
                else ti.LockCount = (int)locks;

                if (th.CurrentException is ClrException ex)
                    ti.CurrentException = $"{ex.Type?.Name ?? "(无类型信息)"}  HRESULT=0x{ex.HResult:x8}";

                try
                {
                    foreach (ClrStackFrame f in th.EnumerateStackTrace())
                        // 少数帧的 ToString() 返回 null（实测第三方控件/InlinedCallFrame 会），
                        // 不兜底就会在 JSON 里整个丢掉 Text，下游按 Text 取值的代码直接崩。
                        ti.Stack.Add(new FrameInfo
                        {
                            Ip = $"0x{f.InstructionPointer:x16}",
                            Text = f.ToString() ?? "(帧无文本，按 Ip 定位)",
                        });
                }
                catch (Exception e)
                {
                    ti.StackError = $"{e.GetType().Name}: {e.Message}";
                }

                r.Threads.Add(ti);
            }

            if (lockCountUnknown)
            {
                string m = "部分线程的 LockCount 取不出（ClrMD 给了 -1 哨兵），这些线程的输出里没有 LockCount 字段，别当成 0。" +
                           (attachLive ? " 另注意：attach 模式没停住目标，即使取到锁计数也高度不一致。" : "");
                Trace.Warn(r.Warnings, Trace.Core, m);
                Trace.Unread(r, Trace.Core, "clr.lockCount");
            }

            Trace.Warn(r.Warnings, Trace.Core, $"活线程 {r.Threads.Count} 个、{r.Threads.Sum(t => t.Stack.Count)} 帧；" +
                           $"另有 {r.DeadThreadRecords} 条未启动/已死线程记录已跳过；" +
                           "栈按 ClrMD 报告顺序（栈顶在前），未过滤 runtime 内部帧。");
            Trace.Info(Trace.Core, "线程 活={Live} 帧={Frames} 已死记录跳过={Dead}",
                r.Threads.Count, r.Threads.Sum(t => t.Stack.Count), r.DeadThreadRecords);

            // 值层跟线程用同一份快照，所以不额外挂起目标；放在线程之后是因为它只读堆、不动栈。
            if (o.Values)
            {
                if (attachLive)
                {
                    string m = "attach 模式没停住目标：值层读到的编辑器值与表格行可能前后不是同一刻，别拿来做逐格对账。";
                    Trace.Warn(r.Warnings, Trace.Core, m);
                }
                Stopwatch s = Stopwatch.StartNew();
                ValueReader.Collect(rt, o, r);
                if (r.Meta.Values is not null) r.Meta.Values.ElapsedMs = s.ElapsedMilliseconds;
            }

            // 反查引用链要把所有 GC 根都走一遍，比值层还重，所以放最后，且只在显式给了类型名子串时才跑。
            if (!string.IsNullOrWhiteSpace(o.ReferrersOf))
            {
                if (attachLive)
                {
                    string m = "attach 模式没停住目标：引用链的边可能在走的过程中被改写过，认不出来的边会带 edgeNote，" +
                               "别把「这条边没认出来」读成「这里没有引用」。";
                    Trace.Warn(r.Warnings, Trace.Core, m);
                }
                ReferrerFinder.Collect(rt, o, r);
            }
            return Finalize(r, o, swAll);
        }
        catch (TargetLookupException e)
        {
            // 目标定位失败是操作者可修正的（改名/改 pid），只给一句话；不记 Fatal、不甩堆栈与本机路径。
            Trace.Error(Trace.Core, "WinShutter 失败: {Message}", e.Message);
            throw;
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 5)   // ERROR_ACCESS_DENIED
        {
            // 目标以更高完整性级别运行（管理员）。这是换台 shell 就能解决的事，不是崩溃：
            // 堆栈里既没有原因也没有出路，而且会把开发机绝对路径带到使用者机器上。
            Trace.Error(Trace.Core, "打开目标进程被拒（Win32 错误 5＝拒绝访问）：目标多半以管理员身份运行，而本工具不是 → " +
                      "用管理员身份再起一个；先用 --list 看目标位数，x86 目标要 win-x86 那份产物。");
            throw;
        }
        catch (Exception e)
        {
            Trace.Fatal(Trace.Core, e, "WinShutter 失败: {Type}", e.GetType().Name);
            // ClrMD 那句原文是 "Failure loading DAC: CreateDacInstance failed 0x…"（本机 dll 里核过），含 DAC ⇒ 这条判定真会走到。
            // D39：只认同构建 dac，刻意不开 ignoreMismatch——硬读不匹配的 dac 会**静默读错**，比读不到更坏。
            // 所以这句话必须给出目标的确切构建号（要的就是那一个）、该找哪个文件名、以及怎么把手上的 dac 递进来。
            if (e.Message.Contains("dac", StringComparison.OrdinalIgnoreCase))
                Trace.Warn(Trace.Core,
                    $"dac 加载失败：ClrMD 只能用**与目标同构建**的 dac（本工具不开 ignoreMismatch：不匹配的 dac 会静默读错，比读不到更坏）。" +
                    $"目标这份运行时是 {(targetRuntime ?? "没认出来（失败发生在枚举运行时之前，只能按下面的路径自己找）")}——要的就是这个构建的 dac。" +
                    @"Framework 4.x 的文件叫 mscordacwks.dll，本机在 C:\Windows\Microsoft.NET\Framework64\v4.0.30319\（x86 目标用 Framework\ 目录那份）；" +
                    "modern .NET 叫 mscordaccore.dll（按构建分文件的那份在 dotnet 目录下，形如 mscordaccore_amd64_amd64_<版本>.dll）。" +
                    "手上有了就用 `--dac <路径>` 指过来；不给 --dac 时 ClrMD 自己上微软公共符号服务器找，内网机器到不了那条。" +
                    "⚠ 若这份 dump 来自 32 位进程、却是**用 64 位写手造的**，头里记的是宿主架构，于是它按 x64 去找 dac：" +
                    "这种情况 `--arch` 和 `--dac` 都救不回来（dac 也照头里的架构校验，硬指 x86 那份会报 0x80131c30），" +
                    "只能用同位数的写手重造：`dotnet run tools\\make-dump.cs -a x86 -- <pid> <out.dmp>`。");
            throw;
        }
        finally
        {
            dt?.Dispose();
        }
    }

    /// <summary>与位数无关的三块：GDI/USER 句柄数、Win32 窗口树、UIA 控件树。位数不匹配时也要单独跑一遍它们。</summary>
    private static void CollectUiParts(CaptureOptions o, CaptureReport r)
    {
        Win32Ui.ResolveGuiResources(o, r);
        if (o.Ui) { Stopwatch s = Stopwatch.StartNew(); Win32Ui.ResolveUi(o, r); r.Meta.UiMs = s.ElapsedMilliseconds; }
        if (o.Uia) { Stopwatch s = Stopwatch.StartNew(); UiaWalker.Resolve(o, r); r.Meta.UiaMs = s.ElapsedMilliseconds; }
    }

    /// <summary>收尾统一入口：补 _meta 的覆盖率与 notApplicable。日志与写 stdout 由前端做。</summary>
    private static CaptureReport Finalize(CaptureReport r, CaptureOptions o, Stopwatch swAll)
    {
        swAll.Stop();
        r.Meta.ElapsedMs = swAll.ElapsedMilliseconds;

        // 回溯键：UIA 与值层都跑完才配（顺序无关，两份结果都齐了才在此合并）。它只算 uiaPath 一条串的覆盖与唯一性，
        // 不拿值层的 path 跟它互校——等长双链已按用户决定不做，理由见 PathCheckInfo。
        if (r.Meta.Values is not null)
        {
            if (r.UiA is not null) PathPairing.Annotate(r);
            else Trace.Unread(r, Trace.Core, "values.pathCheck");   // 没跑 --uia：回溯路径给不出来，明标
        }

        if (o.Ui && r.Ui is not null) r.Meta.UiNodes = r.Ui.Sum(n => 1 + CountUi(n));
        if (o.Uia && r.UiA is not null)
        {
            r.Meta.UiaNodes = r.UiA.Sum(n => 1 + CountUia(n));
            r.Meta.Walker = "ControlView";   // 见 UiaWalker 里 TreeWalker.ControlViewWalker
        }
        if (r.Mode == "dump")   // 四态：dump 下这些能力给不了，明标而非留空混淆
            r.Meta.NotApplicable.AddRange(["win32.ui", "uia.ui", "gdi.handle"]);

        return r;
    }

    private static int CountUi(UiNode n) => n.Children.Sum(c => 1 + CountUi(c));
    private static int CountUia(UiANode n) => n.Children.Sum(c => 1 + CountUia(c));

    /// <summary>dump 自己的位数：ClrMD 从 minidump 头的 SystemInfo 流读出来，放在 <c>DataReader.Architecture</c> 上
    /// （本机 x64 的 4.8 dump 实测给 <c>Amd64</c>）。
    /// ⚠ **这条流记的是"造这份 dump 的那一侧"的视角，不是被 dump 进程的视角**：用 64 位写手给 32 位进程造 dump，
    ///   头里就是 x64（本机实测：32 位 powershell 的 dump 读回 x64，且 `--arch x86`、`--dac` 指 x86 那份都救不回来，
    ///   因为 dac 也照这条流校验，报 0x80131c30）。⇒ 调用方显式给了 <c>--arch</c> 时以他为准（能纠正本工具的位数闸），
    ///   但**别把这句话当成读得动的保证**——真要读 32 位进程的 dump，得用 <c>-a x86</c> 的同位数写手重造
    ///   （见 <c>tools/make-dump.cs</c>）。读不出（非标准 minidump／这档枚举名没见过）返回 0，
    /// 由调用方按 "unknown" 处理——**不要**在这里替它猜一个位数，猜错就是把整发采集带到别的档上去。
    /// 按枚举名字比而不引那个类型：省一个跨两个目标框架的编译期依赖，代价是枚举加了新值时这里不会报错、只会退 0。</summary>
    private static int DumpTargetPtr(DataTarget dt)
    {
        string arch = dt.DataReader.Architecture.ToString();
        return arch switch
        {
            "X86" or "Arm" or "ARM" => 4,
            "Amd64" or "X64" or "Arm64" or "ARM64" => 8,
            _ => 0,
        };
    }


    /// <summary>按进程名解析到 pid 并回填 <see cref="CaptureOptions.Pid"/>。目标必须在改名/改 pid 前可确定：
    /// 0 个找不到；同名多个先按是否加载了 .NET 运行时过滤（coreclr/clr/mscorwks/mscoree），剩多个再按有无可见主窗筛一层，
    /// 两层筛完仍不唯一就拒绝——猜错了就是读错进程，让对方用 pid 指定。</summary>
    private static void ResolveProcessName(string procName, CaptureOptions o)
    {
        string name = procName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? procName.Substring(0, procName.Length - 4) : procName;
        Process[] ps = Process.GetProcessesByName(name);
        try
        {
            if (ps.Length == 0)
                throw new TargetLookupException($"未找到名为 '{name}' 的进程");
            if (ps.Length == 1)
            {
                o.Pid = ps[0].Id;
                Trace.Info(Trace.Target, "按进程名 {Name} 解析到 pid={Pid}", name, o.Pid);
                return;
            }

            // 同名多实例：先按"是不是 .NET 进程"筛一层。隐藏窗口/残留空壳/同名的本机工具都可能是干扰项，
            // 但没加载 CLR 的过程 ClrMD 本来也读不到托管层。无法读模块（权限/已退出）的不当作"不是"，单独计。
            List<Process> managed = [];
            List<Process> unknown = [];
            foreach (Process p in ps)
            {
                switch (ProcessProbe.IsManaged(p))
                {
                    case true: managed.Add(p); break;
                    case null: unknown.Add(p); break;
                }
            }

            if (managed.Count == 1 && unknown.Count == 0)
            {
                o.Pid = managed[0].Id;
                Trace.Info(Trace.Target, "同名进程 {Total} 个，按 .NET 运行时过滤后唯一：{Name} → pid={Pid}", ps.Length, name, o.Pid);
                return;
            }

            // 第二层筛：CLR 那一层筛完还剩多个时，"有没有可见主窗"再筛一层——界面上正在用的那个通常有窗，
            // 干扰项多是残留的空壳/隐藏进程或同名的本机工具。只用系统侧 MainWindowHandle（它自己就是
            // "枚举线程找一个可见顶层窗"），读不到窗只当"没窗"，不当"确认这是废进程"，所以仍要求 unknown 为空。
            List<int> visiblePids = [.. managed.Where(p => { try { return p.MainWindowHandle != IntPtr.Zero; } catch { return false; } }).Select(p => p.Id)];
            if (visiblePids.Count == 1 && unknown.Count == 0)
            {
                o.Pid = visiblePids[0];
                Trace.Info(Trace.Target, "同名进程 {Total} 个，按 .NET 运行时过滤剩 {Managed} 个，再按有无可见主窗筛后唯一：{Name} → pid={Pid}（其余 {NoWindow} 个无可见主窗）",
                    ps.Length, managed.Count, name, o.Pid, managed.Count - 1);
                return;
            }

            string allPids = string.Join(", ", ps.Select(p => p.Id));
            if (managed.Count == 0)
                throw new TargetLookupException(unknown.Count > 0
                    ? $"找到 {ps.Length} 个名为 '{name}' 的进程（pid: {allPids}），没有确认的 .NET 进程，其中 {unknown.Count} 个无法读取模块（权限不足或已退出）；同名多实例不猜，请改用 pid 指定"
                    : $"找到 {ps.Length} 个名为 '{name}' 的进程（pid: {allPids}），均未发现 .NET 运行时（coreclr.dll/clr.dll/mscorwks.dll/mscoree.dll）；同名多实例不猜，如确要采非托管进程请改用 pid 指定");

            string managedPids = string.Join(", ", managed.Select(p => p.Id));
            string unknownNote = unknown.Count > 0 ? $"；另有 {unknown.Count} 个无法读取模块" : "";
            // 把第二层筛的结果摊进报错：筛不出唯一时，"哪几个有窗"就是对方挑 pid 所需的最后一层信息。
            string windowNote = visiblePids.Count == 0 ? "均无可见主窗"
                : $"有可见主窗的 {visiblePids.Count} 个（pid: {string.Join(", ", visiblePids)}）";
            throw new TargetLookupException(
                $"找到 {managed.Count} 个名为 '{name}' 的 .NET 进程（pid: {managedPids}，{windowNote}{unknownNote}；同名共 {ps.Length} 个），同名多实例不猜，请改用 pid 指定");
        }
        finally
        {
            foreach (Process p in ps) p.Dispose();
        }
    }

    /// <summary>进程名：活目标问系统，dump 用文件名。</summary>
    private static string ResolveName(CaptureOptions o)
    {
        // 限定 System.IO.：TFM 换成 -windows（开 UseWPF）后 System.IO 不在隐式 using 里。
        if (o.DumpPath is not null) return System.IO.Path.GetFileNameWithoutExtension(o.DumpPath);
        try
        {
            using Process p = Process.GetProcessById(o.Pid);
            return p.ProcessName;
        }
        catch { return "(unknown)"; }
    }
}
