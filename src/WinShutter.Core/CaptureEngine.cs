using System.Diagnostics;
using Microsoft.Diagnostics.Runtime;
using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 只读取证引擎：对 .NET Framework / CoreCLR 进程（或 dump）抓一份快照——托管线程栈、GDI/USER 句柄、Win32 窗口树、UIA 控件树。
/// ClrMD 不是调试 API——本引擎不下断点、不单步、不修改目标状态。
/// 边界：不解析参数、不写 stdout、不配置日志 sink，这些归前端（Cli / Mcp）。引擎只用 Serilog 静态门面记日志。
/// </summary>
public static class CaptureEngine
{
    /// <summary>采一次。返回的 <see cref="CaptureReport"/> 已补好 <c>_meta</c>（覆盖率、用时）并按需脱敏；
    /// 位数不匹配不抛异常——返回只含句柄数与控件树的报告（Warnings 与 _meta.unread 自述）；
    /// dac 取不到、进程不存在这类才抛异常，由前端决定退出码或 MCP 错误。</summary>
    public static CaptureReport Capture(CaptureOptions o)
    {
        if (o.Pid < 0) throw new ArgumentException("Pid 必须为正整数");
        string? procName = string.IsNullOrWhiteSpace(o.ProcessName) ? null : o.ProcessName.Trim();
        int sources = (o.Pid > 0 ? 1 : 0) + (procName is not null ? 1 : 0) + (o.DumpPath is not null ? 1 : 0);
        if (sources == 0) throw new ArgumentException("必须给 Pid、ProcessName 或 DumpPath 之一");
        if (sources > 1) throw new ArgumentException("Pid、ProcessName、DumpPath 三选一，不能同时给");
        if (o.Arch is not null && o.Arch is not ("x86" or "x64"))
            throw new ArgumentException($"Arch 只能是 x86 或 x64，收到 {o.Arch}");

        string runId = string.IsNullOrEmpty(o.RunId) ? Guid.NewGuid().ToString("N")[..8] : o.RunId;
        Log.Information("WinShutter {Mode} 启动 run={RunId} 工具={Tool}",
            o.DumpPath is not null ? "dump" : o.Attach ? "attach" : "snapshot", runId,
            Environment.Is64BitProcess ? "x64" : "x86");

        DataTarget? dt = null;
        Stopwatch swAll = Stopwatch.StartNew();
        try
        {
            if (procName is not null) ResolveProcessName(procName, o);

            CaptureReport r = new()
            {
                Mode = o.DumpPath is not null ? "dump" : o.Attach ? "attach" : "snapshot",
                ProcessId = o.DumpPath is null ? o.Pid : 0,
                ProcessName = ResolveName(o),
                ToolIs64 = Environment.Is64BitProcess,
                TargetPtr = Win32Ui.ResolveTargetPtr(o),
                Meta = new CaptureMeta { RunId = runId, Redacted = o.Redact, Dac = o.DacPath ?? "auto" },
            };
            Log.Information("目标 {Name} pid={Pid} 位数 工具={Tool}/目标={Target} 匹配={Match}",
                r.ProcessName, r.ProcessId, r.ToolBitness, r.TargetBitness, r.ArchitectureMatch?.ToString() ?? "unknown");

            // 位数这道闸在建 DataTarget 之前判：不匹配时 ClrMD 连读都起不来（抛 Mismatched architecture），
            // 让它裸抛等于把整发采集打死。句柄数与两棵控件树走的是系统级 API、与位数无关，所以只跳过托管那层。
            if (r.ArchitectureMatch == false)
            {
                CollectUiParts(o, r);
                string m = $"位数不匹配：目标 {r.TargetBitness}、本工具 {r.ToolBitness}。ClrMD 要同位数才读得了托管层 → " +
                           $"用 dotnet publish -r win-{(r.TargetPtr == 8 ? "x64" : "x86")} --self-contained 出一份对应位数的产物再起一个。" +
                           "本次只跳过了线程/栈与值层，句柄数与控件树照常输出。";
                Log.Warning(m);
                r.Warnings.Add(m);
                r.Meta.Unread.Add("clr.threads");
                if (o.Values) r.Meta.Unread.AddRange(["values.editors", "values.tables"]);   // 值层也属托管那层，一起跳过就一起认
                return Finalize(r, o, swAll);
            }
            if (o.DumpPath is not null && r.TargetPtr == 0)
            {
                string m = "未能确定目标位数：dump 场景请用 --arch 指定，否则 ClrMD 可能加载错 dac。";
                Log.Warning(m);
                r.Warnings.Add(m);
            }

            dt = o.DumpPath is not null
                ? DataTarget.LoadDump(o.DumpPath)
                : o.Attach
                    ? DataTarget.AttachToProcess(o.Pid, suspend: false)
                    : DataTarget.CreateSnapshotAndAttach(o.Pid);

            CollectUiParts(o, r);

            if (dt.ClrVersions.Length == 0)
            {
                string m = "进程内未发现 CLR 运行时：可能不是托管进程，或目标刚启动、运行时尚未加载。";
                Log.Warning(m);
                r.Warnings.Add(m);
                r.Meta.Unread.Add("clr.threads");   // 四态：线程/栈这次没读到
                if (o.Values) r.Meta.Unread.AddRange(["values.editors", "values.tables"]);
                return Finalize(r, o, swAll);
            }

            foreach (ClrInfo c in dt.ClrVersions)
                r.Runtimes.Add(new RuntimeInfo { Version = c.Version.ToString(), Flavor = c.Flavor.ToString() });

            ClrInfo first = dt.ClrVersions[0];
            r.Meta.Flavor = first.Flavor.ToString();
            // 读取档：快照/线程这层不读私有字段，真正的 Framework/Core 分档在值层（网格/编辑器子路径）；
            // 这里先如实记 Flavor 与"本次未用到字段档"，值层落地时把选中的 profile 填进来。
            r.Meta.ReadProfile = first.Flavor == ClrFlavor.Desktop ? "Framework" : "Core";
            Log.Information("runtime {Flavor} {Ver} → 读取档 {Profile}（dac={Dac}）",
                first.Flavor, first.Version, r.Meta.ReadProfile, o.DacPath ?? "auto");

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
                           (o.Attach ? " 另注意：attach 模式没停住目标，即使取到锁计数也高度不一致。" : "");
                Log.Warning(m);
                r.Warnings.Add(m);
                r.Meta.Unread.Add("clr.lockCount");
            }

            r.Warnings.Add($"活线程 {r.Threads.Count} 个、{r.Threads.Sum(t => t.Stack.Count)} 帧；" +
                           $"另有 {r.DeadThreadRecords} 条未启动/已死线程记录已跳过；" +
                           "栈按 ClrMD 报告顺序（栈顶在前），未过滤 runtime 内部帧。");
            Log.Information("线程 活={Live} 帧={Frames} 已死记录跳过={Dead}",
                r.Threads.Count, r.Threads.Sum(t => t.Stack.Count), r.DeadThreadRecords);

            // 值层跟线程用同一份快照，所以不额外挂起目标；放在线程之后是因为它只读堆、不动栈。
            if (o.Values)
            {
                if (o.Attach)
                {
                    string m = "attach 模式没停住目标：值层读到的编辑器值与表格行可能前后不是同一刻，别拿来做逐格对账。";
                    Log.Warning(m);
                    r.Warnings.Add(m);
                }
                Stopwatch s = Stopwatch.StartNew();
                ValueReader.Collect(rt, o, r);
                if (r.Meta.Values is not null) r.Meta.Values.ElapsedMs = s.ElapsedMilliseconds;
            }
            return Finalize(r, o, swAll);
        }
        catch (TargetLookupException e)
        {
            // 目标定位失败是操作者可修正的（改名/改 pid），只给一句话；不记 Fatal、不甩堆栈与本机路径。
            Log.Error("WinShutter 失败: {Message}", e.Message);
            throw;
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 5)   // ERROR_ACCESS_DENIED
        {
            // 目标以更高完整性级别运行（管理员）。这是换台 shell 就能解决的事，不是崩溃：
            // 堆栈里既没有原因也没有出路，而且会把开发机绝对路径带到使用者机器上。
            Log.Error("打开目标进程被拒（Win32 错误 5＝拒绝访问）：目标多半以管理员身份运行，而本工具不是 → " +
                      "用管理员身份再起一个；先用 --list 看目标位数，x86 目标要 win-x86 那份产物。");
            throw;
        }
        catch (Exception e)
        {
            Log.Fatal(e, "WinShutter 失败: {Type}", e.GetType().Name);
            if (e.Message.Contains("dac", StringComparison.OrdinalIgnoreCase))
                Log.Warning(
                    "ClrMD 需要与目标版本匹配的 dac。Framework 4.x 本机通常有 " +
                    @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscordacwks.dll（x86 目标用 Framework\ 目录下的那份）；" +
                    "内网机器无外网时可预置该文件——ClrMD 默认会去微软公共符号服务器找 dac。");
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

    /// <summary>收尾统一入口：补 _meta 的覆盖率与 notApplicable、按 Redact 脱敏。日志与写 stdout 由前端做。</summary>
    private static CaptureReport Finalize(CaptureReport r, CaptureOptions o, Stopwatch swAll)
    {
        swAll.Stop();
        r.Meta.ElapsedMs = swAll.ElapsedMilliseconds;

        if (o.Ui && r.Ui is not null) r.Meta.UiNodes = r.Ui.Sum(n => 1 + CountUi(n));
        if (o.Uia && r.UiA is not null)
        {
            r.Meta.UiaNodes = r.UiA.Sum(n => 1 + CountUia(n));
            r.Meta.Walker = "ControlView";   // 见 UiaWalker 里 TreeWalker.ControlViewWalker
        }
        if (r.Mode == "dump")   // 四态：dump 下这些能力给不了，明标而非留空混淆
            r.Meta.NotApplicable.AddRange(["win32.ui", "uia.ui", "gdi.handle"]);

        if (o.Redact) RedactInPlace(r);
        return r;
    }

    private static int CountUi(UiNode n) => n.Children.Sum(c => 1 + CountUi(c));
    private static int CountUia(UiANode n) => n.Children.Sum(c => 1 + CountUia(c));

    /// <summary>
    /// 脱敏：抹自由文本 PII——UiNode.Text（窗口文本＝业务数据/账号/用户名/最近文件绝对路径的高发地）
    /// 与 UiANode.Name（显示标签，可能带业务值），留结构、真名（AutomationId）、句柄、矩形。保留长度提示够判读。
    /// Path 是从 Text/Name 拼出来的，必须一并重建，否则自由文本会从 Path 原样漏出去。
    /// 值层是这类数据最大的一处：编辑器值与表格单元格全抹，列名/表名/字段名/HWND 留着（那是结构，也是配对的钥匙）。
    /// </summary>
    private static void RedactInPlace(CaptureReport r)
    {
        if (r.Ui is not null) RedactUi(r.Ui, "", "");
        if (r.UiA is not null) RedactUia(r.UiA, "", "");
        if (r.Editors is not null)
            foreach (EditorInfo e in r.Editors)
                if (e.Value is string v) e.Value = Mask(v);
        if (r.Tables is not null)
            foreach (TableInfo t in r.Tables)
                for (int i = 0; i < t.Rows.Count; i++)
                    t.Rows[i] = [.. t.Rows[i].Select(c => c is string cell && !IsMarker(cell) ? Mask(cell) : c)];
    }
    private static string Mask(string s) => s.Length == 0 ? "" : $"«redacted:{s.Length}»";

    /// <summary>«不会解»／«没读到» 是工具自述的记号，不是业务数据——抹掉它等于把"这一格没取到"的证据一起销毁，
    /// 使用者就再分不清"脱敏后的值"和"没读到的值"。所以这两个串原样保留。</summary>
    private static bool IsMarker(string s) => s is "«不会解»" or "«没读到»";

    private static void RedactUi(List<UiNode> nodes, string oldParent, string newParent)
    {
        foreach (UiNode n in nodes)
        {
            string oldPath = n.Path;
            string oldSeg = oldParent.Length == 0 ? oldPath : oldPath[(oldParent.Length + 1)..];
            string oldText = n.Text;
            string newSeg = oldSeg;
            if (oldText.Length > 0)   // 有文本时段就是文本本身，文本抹了段跟着抹
            {
                n.Text = Mask(oldText);
                newSeg = n.Text;
            }
            n.Path = NodePath.Join(newParent, newSeg);
            RedactUi(n.Children, oldPath, n.Path);
        }
    }

    private static void RedactUia(List<UiANode> nodes, string oldParent, string newParent)
    {
        foreach (UiANode n in nodes)
        {
            string oldPath = n.Path;
            string oldSeg = oldParent.Length == 0 ? oldPath : oldPath[(oldParent.Length + 1)..];
            string oldName = n.Name;
            string newSeg = oldSeg;
            if (oldName.Length > 0)
            {
                n.Name = Mask(oldName);
                // 真名（AutomationId）在 Path 里占的是 id，不受 Name 影响；只有靠 Name 拼段的节点要跟着抹
                if (!n.IsRealName) newSeg = n.Name;
            }
            n.Path = NodePath.Join(newParent, newSeg);
            RedactUia(n.Children, oldPath, n.Path);
        }
    }

    /// <summary>按进程名解析到 pid 并回填 <see cref="CaptureOptions.Pid"/>。目标必须在改名/改 pid 前可确定：
    /// 0 个找不到；同名多个先按是否加载了 .NET 运行时过滤（coreclr/clr/mscorwks/mscoree），过滤后仍不唯一就拒绝——
    /// 猜错了就是读错进程，让对方用 pid 指定。</summary>
    private static void ResolveProcessName(string procName, CaptureOptions o)
    {
        string name = procName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? procName[..^4] : procName;
        Process[] ps = Process.GetProcessesByName(name);
        try
        {
            if (ps.Length == 0)
                throw new TargetLookupException($"未找到名为 '{name}' 的进程");
            if (ps.Length == 1)
            {
                o.Pid = ps[0].Id;
                Log.Information("按进程名 {Name} 解析到 pid={Pid}", name, o.Pid);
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
                Log.Information("同名进程 {Total} 个，按 .NET 运行时过滤后唯一：{Name} → pid={Pid}", ps.Length, name, o.Pid);
                return;
            }

            string allPids = string.Join(", ", ps.Select(p => p.Id));
            if (managed.Count == 0)
                throw new TargetLookupException(unknown.Count > 0
                    ? $"找到 {ps.Length} 个名为 '{name}' 的进程（pid: {allPids}），没有确认的 .NET 进程，其中 {unknown.Count} 个无法读取模块（权限不足或已退出）；同名多实例不猜，请改用 pid 指定"
                    : $"找到 {ps.Length} 个名为 '{name}' 的进程（pid: {allPids}），均未发现 .NET 运行时（coreclr.dll/clr.dll/mscorwks.dll/mscoree.dll）；同名多实例不猜，如确要采非托管进程请改用 pid 指定");

            string managedPids = string.Join(", ", managed.Select(p => p.Id));
            string unknownNote = unknown.Count > 0 ? $"；另有 {unknown.Count} 个无法读取模块" : "";
            throw new TargetLookupException(
                $"找到 {managed.Count} 个名为 '{name}' 的 .NET 进程（pid: {managedPids}{unknownNote}；同名共 {ps.Length} 个），同名多实例不猜，请改用 pid 指定");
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
