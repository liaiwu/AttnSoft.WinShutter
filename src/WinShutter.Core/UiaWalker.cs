using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows.Automation;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// UIA 控件树：真名来自 AutomationId（WinForms/DevExpress 填的就是控件 Name），Name 是界面上的显示标签，
/// 另外能看到 Win32 路线完全看不到的菜单项与表格列头。慢 Win32 一个数量级，所以是显式开关。
/// </summary>
internal static class UiaWalker
{
    /// <summary>最近一个还没退出的 UIA 遍历 worker（D38）。超时返回后它可能仍在节点边界之间收手；
    /// MCP host 的互斥闸据此决定要不要继续关着——闸的生命周期跟 worker 走，不跟主线程那层 try/finally 走。
    /// 正常收完/异常/取消退出都在 worker 的 finally 里清槽；同一进程不叠第二发：槽里还有活 worker 就直接拒。</summary>
    private static Thread? _activeWorker;

    /// <summary>当前仍在跑的 UIA worker；null＝没有。host 只看它：活的就继续关闸，退了就放。</summary>
    public static Thread? ActiveWorker => Volatile.Read(ref _activeWorker);

    /// <summary>UIA 客户端要求 STA 线程；另加超时上限——目标 UI 线程不响应时 UIA 调用会阻塞，
    /// 而"界面卡死"正是最需要它的场合，不能让它把整个取证拖没。</summary>
    public static void Resolve(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            Trace.Warn(r.Warnings, Trace.Uia, "UIA 树未采集：UI Automation 需要活进程，dump 模式拿不到。");
            return;
        }

        Stopwatch sw = Stopwatch.StartNew();
        // 结果只在遍历完全结束后通过一次引用赋值发布：超时后 worker 仍在跑，不能让它继续改我们正在序列化的树/计数。
        WalkResult? result = null;
        // 每**采完一个顶层窗口**换一次引用（子树建好之后不再改，所以只拷一层列表，拷出去的那份可以随便序列化）。
        // 超时那一路拿它当结果：整棵树"不完整"，但报出来的每一根窗口都是完整的——比把整次采集作废有用得多，
        // 因为"目标 UI 线程卡死"恰恰是只看一两个窗口就能定病灶的场合。
        WalkResult?[] slot = new WalkResult?[1];
        // 停止标志：主线程 Join 超时之后就发出去。**它只在节点边界生效**——在途的那一次跨进程请求、
        // 以及卡死的 provider 都拦不住（托管包装 System.Windows.Automation 不暴露连接/事务超时，调研见 findings〈三条采集路〉）。
        // 但仍然值得发：不发，worker 会一路走到 MaxNodes=5000 才停，实测单价 46~74 ms/节点 ⇒ 放弃之后还要再压目标几分钟；
        // 发了，最多把手上那一次走完就收手。MCP host 是长活进程，这里不收手就会跟下一发叠在一起压目标。
        CancellationTokenSource stop = new();
        CancellationToken tok = stop.Token;

        Thread? worker = null;
        worker = new Thread(() =>
        {
            UiaStats st = new();
            List<UiANode> roots = [];
            void Publish() => Volatile.Write(ref slot[0], new WalkResult([.. roots], st.Clone(), null));
            try
            {
                try
                {
                    Walk(o.Pid, o.UiaTrimOffscreen, roots, st, tok, Publish);
                    // Walk 里那些循环是"看到标志就退出"，不会抛——所以从循环退出来的那一路必须在这里补一次检查：
                    // 不补就既没有下面那句日志，还会把**半棵树**当完整结果发布出去（2026-12-25 慢 provider 实测：
                    // 60 s 超时后 worker 确实停了手，但日志里一点痕迹都没有）。
                    tok.ThrowIfCancellationRequested();
                    result = new WalkResult(roots, st, null);
                }
                catch (OperationCanceledException)
                {
                    // 主线程已经放弃这棵树并记了 unread：这里**不发布结果**，只把"走了多少"写进日志留证。
                    // ⚠ 必须 Information 起：MCP host 的日志下限就是 Information，写 Debug 等于这条机制
                    //   在唯一需要它的场合（host 长活、worker 还在压目标）一点痕迹都不留。
                    Trace.Info(Trace.Uia, "UIA 遍历在节点边界收到停止标志：已走 {N} 个节点、属性失败 {E} 个、已采完顶层窗口 {W} 个，用时 {Ms} ms 后收手",
                        st.Nodes, st.Errors, Volatile.Read(ref slot[0])?.Roots.Count ?? 0, sw.ElapsedMilliseconds);
                }
                catch (Exception e)
                {
                    result = new WalkResult([], st, e);
                }
            }
            finally
            {
                // D38：不管收完、取消还是异常退出，都在这里清槽——host 的闸跟着这把槽走，清掉（=worker 真退）才放行下一发。
                Interlocked.CompareExchange(ref _activeWorker, null, worker);
            }
        })
        { IsBackground = true };
        try
        {
            // 同一进程不叠第二发 UIA 遍历（D38）：槽里还有活 worker（上一发超时后没收手）就拒，不排队、不叠。
            // 上一发已死但槽还没来得及清（差一个指令的窗口）就帮它清掉再抢。
            while (true)
            {
                Thread? prev = Interlocked.CompareExchange(ref _activeWorker, worker, null);
                if (prev is null) break;
                if (prev.IsAlive)
                    throw new InvalidOperationException(
                        "上一发的 UIA 遍历仍在收手（超时返回后 worker 还没退出）：同一进程不叠第二发 UIA 遍历。" +
                        "等它收手后再采就行——实测最狠的慢 provider 形状（每次 `WM_GETOBJECT` 睡 10 分钟）下 worker 也在" +
                        "约 120 s 自己退出；**超过约 2 分钟还卡着**才去重启前端进程。");
                Interlocked.CompareExchange(ref _activeWorker, null, prev);
            }
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        catch
        {
            Interlocked.CompareExchange(ref _activeWorker, null, worker);
            throw;
        }
        bool finished = worker.Join(EngineLimits.UiaTimeoutMs);

        if (!finished)
        {
            stop.Cancel();
            WalkResult? part = Volatile.Read(ref slot[0]);
            if (part is null || part.Roots.Count == 0)
            {
                Trace.Warn(r.Warnings, Trace.Uia, $"采集 UIA 树超时（>{EngineLimits.UiaTimeoutMs / 1000} s，目标 UI 线程可能没在响应），本次 UIA 树未输出；" +
                               "线程/栈与 Win32 结果不受影响。已发停止标志，worker 会在下一个节点边界收手" +
                               "（**在途的那一次请求要等它自己回**：实测最狠的慢 provider 形状下 worker 约 120 s 才收手，" +
                               "这期间新的 UIA 请求会被拒而不排队——**不用重启前端**，超过约 2 分钟仍不放行再考虑。）");
                Trace.Unread(r, Trace.Uia, "uia.ui");
                return;
            }
            // 一个顶层窗口都没有采完 ⇒ 没有任何"完整"的东西可报，退化成上一段那种整次作废。
            // 采完过就不作废：报出的每一根窗口都是走完的，缺的是整棵树的广度，不是某个窗口的深度。
            UiaStats pst = part.Stats;
            r.UiA = part.Roots;
            int notWalked = Math.Max(0, pst.WindowsSeen - part.Roots.Count);
            Trace.Warn(r.Warnings, Trace.Uia, $"采集 UIA 树超时（>{EngineLimits.UiaTimeoutMs / 1000} s，目标 UI 线程可能没在响应）：" +
                           $"只输出**已采完的 {part.Roots.Count} 个顶层窗口**（顶层窗口共 {pst.WindowsSeen} 个，还有 {notWalked} 个没走到）——" +
                           "这棵树不完整，**没走到的那些窗口里没有控件，不等于界面上没有那些控件**。" +
                           $"已走 {pst.Nodes} 个节点、属性读取失败 {pst.Errors} 次；用时 {sw.ElapsedMilliseconds} ms。" +
                           "线程/栈与 Win32 结果不受影响。已发停止标志，worker 会在下一个节点边界收手" +
                           "（**在途的那一次请求要等它自己回**：实测最狠的慢 provider 形状下 worker 约 120 s 才收手，" +
                           "这期间新的 UIA 请求会被拒而不排队——**不用重启前端**，超过约 2 分钟仍不放行再考虑。）" +
                           // 部分树上"节点少"有两个来源（没走到的窗口 ＋ 裁掉的子树），两句得出在一处，
                           // 否则使用者会把一个来源的账归到另一个头上。
                           TrimTail(o, pst.TrimmedSubtrees, pst.OffscreenTopWindows));
            Trace.Unread(r, Trace.Uia, "uia.ui.partialWindows");
            LogTimings(pst, sw.ElapsedMilliseconds);
            return;
        }
        // Join 返回后 worker 已结束，交接的结果可见。
        WalkResult res = result!;
        if (res.Error is not null)
        {
            Trace.Warn(r.Warnings, Trace.Uia, $"采集 UIA 树失败（不影响取栈）: {res.Error.GetType().Name}: {res.Error.Message}");
            Trace.Unread(r, Trace.Uia, "uia.ui");
            return;
        }

        UiaStats st = res.Stats;
        r.UiA = res.Roots;
        Trace.Warn(r.Warnings, Trace.Uia, $"UIA 树：节点 {st.Nodes} 个、真名 AutomationId {st.RealId} 个、数字型 id {st.NumericId} 个" +
                       "（WinForms 拿 HWND 顶上去的，不是真名，已按全数字判出来并标 IsRealName=false）、" +
                       $"带 Name {st.WithName} 个、屏外 {st.Offscreen} 个、属性读取失败 {st.Errors} 次；用时 {sw.ElapsedMilliseconds} ms。" +
                       (st.Nodes >= EngineLimits.MaxNodes ? $" 已达节点上限 {EngineLimits.MaxNodes}，树不完整。" : "") +
                       TrimTail(o, st.TrimmedSubtrees, st.OffscreenTopWindows));
        LogTimings(st, sw.ElapsedMilliseconds);
    }

    /// <summary>第三分支（<paramref name="offscreenRoots"/>＝自身报屏外的<b>顶层窗口</b>个数）：这些是多半被最小化或整扇藏起来的窗口。
    /// 它们<b>不参与裁剪</b>（见 <see cref="Build"/> 的 <c>!topWindow</c>），但必须点名——否则"整棵子树照原样报出来"
    /// 跟"这一发开关什么都没做"看起来一模一样。这段是进结果 JSON 的契约文本（<c>Warnings</c>）：改它要连带靶头 ⑱、
    /// 两份 README 与 findings〈三条采集路〉一起改。</summary>
    private static string OffscreenRootsTail(int offscreenRoots) => offscreenRoots == 0 ? "" :
        $" 另有 {offscreenRoots} 个**顶层窗口自身**报屏外（多半被最小化或整扇藏起来）：**那几棵整棵没裁**，按原样采出" +
        "（窗口**里面**其余屏外节点照旧裁）。不裁是故意的——让窗口根参与裁剪，整棵树会在根上被裁光，" +
        "剩下那 1 个节点跟「那扇窗没有控件」分不开。⇒ 目标处在这个状态时这一刀**省不下时间**；" +
        "这一发里那些窗口的每个节点都带 IsOffscreen=true，那才是「整扇不在屏上」的读法。";

    /// <summary>开了屏外子树裁剪时的自述（D36 硬要求：**不许静默少节点**）；没开时是空串，默认档一个字都不多，
    /// 靶上那 143 节点与两前端 317 的同构数因此都不动。
    /// "裁掉了几个节点"这句**给不出真数**：没去导航就数不到那下面有几个，而省掉的恰好就是这一段——
    /// 所以这句话把"不知道"本身写进去，宁可少报一个数，也不报一个造出来的数。
    /// 2026-12-27 起有**三种说法**：一棵没裁且没有屏外顶层窗口／裁了若干棵（可能同时有屏外顶层窗口）／
    /// 一棵没裁但有屏外顶层窗口（那几棵是故意不裁的，见 <see cref="OffscreenRootsTail"/>）。</summary>
    private static string TrimTail(CaptureOptions o, int subtrees, int offscreenRoots)
    {
        if (!o.UiaTrimOffscreen) return "";
        if (subtrees == 0 && offscreenRoots == 0)
            return " **已开屏外子树裁剪**：这一发没有节点命中「自身屏外」，形状与不开裁剪时相同。";
        string cut = subtrees == 0
            // 一棵没裁，但有顶层窗口自身报屏外 ⇒ 那句"没有节点命中自身屏外"就是假话，得换个说法
            ? " **已开屏外子树裁剪**：这一发**窗口内部**没有节点命中「自身屏外」，一棵都没裁。"
            : " **已开屏外子树裁剪**：" + subtrees + " 个节点自身 IsOffscreen=true，其子节点一律没下探——" +
              "那下面本来有几个节点**给不出**（没去导航就数不到，省掉的正是这一段），别读成「那些子树本来就是空的」；" +
              "被裁的那些节点都带 ChildrenTrimmed=true。于是这棵树比不开裁剪时少节点，Path 的 #序号与 ChildCount 跟着变，" +
              "落在被裁子树里的控件只能改走 FromHandle 补回溯键（ViaHandle／NotInUia **可能**升，等式仍闭合；靶上这一发没升，因为值层那些控件都不在被裁子树里）。" +
              "⚠ IsOffscreen 在现网实测不可信（状态栏各格正常显示却全报屏外），这一刀可能连界面上真看得见的子树一起裁了。";
        return cut + OffscreenRootsTail(offscreenRoots);
    }

    /// <summary>把整棵树的耗时拆成 顶层 FindAll／导航／缓存属性读／节点内其余，再加一发**单次往返基线**。
    /// 有了这几段才答得上"慢在属性个数还是慢在元素个数"（现网 46~74 ms/节点、靶 2.4 ms/节点，两个数放一起说明不了任何事）。
    /// 不进契约：一次采集多一个键就要两前端与靶头跟着改，而这几个数只在人查性能时要看。
    /// **级别是 Information（2026-12-27 提级）**：MCP host 的日志下限就是 Information，写 Debug 等于在最需要
    /// 这几个数的场合（现网一发几十秒、要判断慢在哪一段）一点痕迹都不留——与取消收手那句同一个先例。
    /// 代价：默认级别下每发 `--uia` 多一行；`--quiet`（Warn 起）仍然没有它。</summary>
    private static void LogTimings(UiaStats st, long totalMs)
    {
        static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
        double nav = Ms(st.NavTicks), prop = Ms(st.PropTicks), root = Ms(st.RootFindTicks);
        Trace.Info(Trace.Uia, "UIA 计时归因：整棵 {Total} ms ＝ 顶层 FindAll {Root} ms ＋ 导航 {Nav} ms（{Calls} 次，单均 {Per} ms）＋ 缓存属性读 {Prop} ms" +
                  " ＋ 节点内其余 {Other} ms；单次往返基线（读没打包的 IsEnabled）{Rt} ms、对照（读缓存里的 Name）{Ctrl} ms；{N} 个节点，均摊 {PerNode} ms/节点",
                  totalMs, root, nav, st.NavCalls, st.NavCalls > 0 ? nav / st.NavCalls : 0, prop,
                  Math.Max(0, totalMs - root - nav - prop), Ms(st.RoundtripTicks), Ms(st.RtControlTicks), st.Nodes,
                  st.Nodes > 0 ? (double)totalMs / st.Nodes : 0);
    }

    /// <summary>每次导航顺带取回的属性清单（打包就打包在这一发上：跨进程次数＝导航次数）。</summary>
    private static CacheRequest NewRequest()
    {
        CacheRequest cr = new() { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.Full };
        cr.Add(AutomationElement.AutomationIdProperty);
        cr.Add(AutomationElement.NameProperty);
        cr.Add(AutomationElement.IsOffscreenProperty);
        cr.Add(AutomationElement.ControlTypeProperty);
        cr.Add(AutomationElement.BoundingRectangleProperty);
        cr.Add(AutomationElement.NativeWindowHandleProperty);
        return cr;
    }

    private static void Walk(int pid, bool trimOffscreen, List<UiANode> roots, UiaStats st, CancellationToken tok, Action publish)
    {
        CacheRequest cr = NewRequest();
        // 顶层窗口这一发 FindAll 用同一份请求：托管的 FindAll 没有 cache 形参，但会取**线程当前**推上去的那一份。
        // 只取本进程的顶层窗口再往下走。顺着根窗口的兄弟链走会把别的进程的窗口也遍历进来（实测混进过系统设置类窗口）。
        using (cr.Activate())
        {
            long t0 = Stopwatch.GetTimestamp();
            var wins = AutomationElement.RootElement.FindAll(
                TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
            st.RootFindTicks = Stopwatch.GetTimestamp() - t0;
            st.WindowsSeen = wins.Count;
            foreach (AutomationElement w in wins)
            {
                tok.ThrowIfCancellationRequested();
                if (st.Nodes >= EngineLimits.MaxNodes) break;
                roots.Add(Build(w, "", roots.Count, 0, st, tok, cr, trimOffscreen));
                publish();   // 这一根连同它之前的都齐了：换一次引用，超时那一路才拿得到"每根都完整、只是不全"的树
            }
            // 单次往返基线：一次真跨进程调用值多少钱。没有它，"每节点 X ms"这个数拆不开——
            // 到底是每次导航的往返贵，还是每个元素 provider 那边固定要花时间，两种结论指向完全不同的改法。
            // 放在整树走完**之后**：它不吃超时预算，超时那一发根本走不到这里，不会给已经放弃的目标再加一发。
            // 探针读的是 **IsEnabled——刻意不在 NewRequest() 的打包清单里**，所以这一发必须回 provider 拿。
            // 旧写法读 `GetRuntimeId()`：那是元素身份，UIA 客户端**一定**缓存它，实测在慢靶上读回 0 ms，
            // 于是"单次往返值多少钱"这件事被一个假 0 冒充成了答案（0=白拿）。
            // 紧跟一发**对照**：同一个元素读打包在缓存里的 Name——这一发应当≈0，两个数并排才说明
            // "上面那一发真的出了进程"，而不是"客户端整体就便宜"。（靶 `--slow-uia 900` 上验：探针≥百毫秒量级、对照≈0。）
            if (roots.Count > 0 && !tok.IsCancellationRequested)
            {
                try
                {
                    long t1 = Stopwatch.GetTimestamp();
                    wins[0].GetCurrentPropertyValue(AutomationElement.IsEnabledProperty);
                    long t2 = Stopwatch.GetTimestamp();
                    _ = wins[0].Cached.Name;
                    st.RoundtripTicks = t2 - t1;
                    st.RtControlTicks = Stopwatch.GetTimestamp() - t2;
                }
                catch (Exception e) { Trace.Debug(Trace.Uia, "UIA 往返基线探针失败：{Type}: {Message}", e.GetType().Name, e.Message); }
            }
        }
    }

    private static UiANode Build(AutomationElement e, string parentPath, int ordinal, int depth, UiaStats st,
                                 CancellationToken tok, CacheRequest cr, bool trimOffscreen)
    {
        // 停止标志只在**节点边界**判：这是这张网里唯一还能收手的地方（在途请求与卡死的 provider 拦不住）
        tok.ThrowIfCancellationRequested();
        st.Nodes++;
        string id = "", name = "", controlType = "?", rect = "";
        bool offscreen = false;
        int hwnd = 0;
        long tProp = Stopwatch.GetTimestamp();
        // 属性从**缓存**读：这份元素的六项是上一次 GetFirstChild/GetNextSibling 随导航一起带回来的（见 NewRequest），
        // 所以这里不再产生跨进程调用。`AutomationElementInformation` 的类型与 e.Current 完全同一个，
        // 六项的取法、抛法、默认值都照旧——异常语义不变：前五项同一个 try、只记一次 Errors。
        try
        {
            var c = e.Cached;
            id = c.AutomationId;
            name = c.Name;
            offscreen = c.IsOffscreen;
            controlType = c.ControlType?.ProgrammaticName?.Replace("ControlType.", "") ?? "?";
            rect = c.BoundingRectangle.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            // 元素在遍历过程中失效会抛 InvalidOperationException，不包起来整棵树走到那儿就崩（实测第一发就崩在这）。
            st.Errors++;
            controlType = "(属性读不出:" + ex.GetType().Name + ")";
        }
        // 单独包一层：有些元素读 NativeWindowHandle 会抛，不能让它把上面那几项一起带崩。
        try { hwnd = e.Cached.NativeWindowHandle; } catch { st.Errors++; }
        // 这两段合起来是"读六项属性"的全部成本。打包生效的话它应该贴地板（内存里读一份带回的缓存）；
        // 它要是仍然占大头，说明这份缓存没起作用（provider 忽略了缓存请求），归因见 LogTimings。
        st.PropTicks += Stopwatch.GetTimestamp() - tProp;

        bool real = id.Length > 0 && !id.All(char.IsDigit);
        if (real) st.RealId++;
        else if (id.Length > 0) st.NumericId++;
        if (name.Length > 0) st.WithName++;
        if (offscreen) st.Offscreen++;

        string rawSeg = real ? id : name.Length > 0 ? name : $"{controlType}#{ordinal}";
        string path = NodePath.Join(parentPath, NodePath.Seg(rawSeg));

        List<UiANode> kids = [];
        // 屏外子树裁剪（默认关，见 CaptureOptions.UiaTrimOffscreen）：**节点自身照报**，只是不再往它的子节点导航。
        // 省的是导航那一段（跨进程次数＝导航次数），代价是这棵树少一整批节点——所以被裁的那些必须带
        // ChildrenTrimmed=true，ChildCount=0 与"没去看"绝不能长得一样。
        // ⚠ 判据不可信这条已随开关自述（IsOffscreen 现网实测会把正常显示的状态栏报成屏外），风险由开开关的人担。
        // ⚠ **唯独顶层窗口自身报屏外时那一棵不裁**（2026-12-27 实测逼出来的）：主窗被最小化后 provider 把**窗口根本
        // 自己**也报成屏外，规则就在最顶上生效——整棵子树一个节点都不采（4.8 靶实测 51 → 1），而那 1 个节点跟
        // "那扇窗没有控件"完全分不开，正是本仓库最忌的假空。窗口**里面**的屏外节点（菜单、列头、没展开的页签）照旧裁。
        // 判"顶层"用 depth==0（＝Walk 的 roots 循环直接下发的那一层），不用 ControlType=="Window"：
        // 后者遇到无窗目标、或根不是窗口的形状就判不出来。代价写进 README：目标最小化时这一刀省不下来。
        bool topOffscreenWindow = depth == 0 && offscreen;
        if (topOffscreenWindow) st.OffscreenTopWindows++;
        // **标志不下发**是关键：只豁免根自己不够——最小化时它的每个子节点也各自报屏外，
        // 挨个又都成了裁剪点，回来的就是"根＋一层"的扁平形状，比整棵裁光好不了多少。
        bool trimHere = trimOffscreen && !topOffscreenWindow;
        bool cutSubtree = trimHere && offscreen;
        if (cutSubtree) st.TrimmedSubtrees++;
        else if (st.Nodes < EngineLimits.MaxNodes)
        {
            // 带 request 的重载是关键：导航这一发把子元素的六项一起带回来，读属性就不再跨进程（FlaUI 的 UIA2 路线同一做法）
            AutomationElement? child = Safe(() => TreeWalker.ControlViewWalker.GetFirstChild(e, cr), st);
            while (child is not null && st.Nodes < EngineLimits.MaxNodes && !tok.IsCancellationRequested)
            {
                kids.Add(Build(child, path, kids.Count, depth + 1, st, tok, cr, trimHere));
                AutomationElement cur = child;
                child = Safe(() => TreeWalker.ControlViewWalker.GetNextSibling(cur, cr), st);
            }
        }

        return new UiANode
        {
            Path = path,
            Depth = depth,
            ControlType = controlType,
            AutomationId = id,
            Name = name,
            IsRealName = real,
            IsOffscreen = offscreen,
            NativeHwnd = hwnd,
            Rect = rect,
            ChildCount = kids.Count,
            ChildrenTrimmed = cutSubtree ? true : null,
            Children = kids,
        };
    }

    private static T? Safe<T>(Func<T> f, UiaStats st) where T : class
    {
        // Safe 只包两种 TreeWalker 导航调用，所以这里累加的就是"跨进程导航"那一段的全部时间
        long t = Stopwatch.GetTimestamp();
        try { return f(); } catch { st.Errors++; return null; }
        finally { st.NavTicks += Stopwatch.GetTimestamp() - t; st.NavCalls++; }
    }

    private sealed record WalkResult(List<UiANode> Roots, UiaStats Stats, Exception? Error);

    private sealed class UiaStats
    {
        public int Nodes, RealId, NumericId, WithName, Offscreen, Errors;
        /// <summary>开了裁剪时"自身屏外、子节点没下探"的节点数（＝裁掉的子树<b>棵</b>数）。
        /// 只有棵数：<b>那下面有几个节点给不出</b>——没去导航就数不到，而省掉的正是这一段，
        /// 拿"整棵树少掉的节点数"冒充它就得先不裁再走一遍。这句自述在 <see cref="TrimTail"/>。</summary>
        public int TrimmedSubtrees;
        /// <summary>**顶层窗口**里自身报屏外的个数（＝多半被最小化或整扇藏起来的那些）。
        /// 这一档不参与裁剪（见 <see cref="Build"/> 里那句 <c>!topWindow</c>），但必须在自述里点名——
        /// 不然"整棵子树照原样报出来"跟"这个开关在这发上什么都没做"看起来一模一样。</summary>
        public int OffscreenTopWindows;
        /// <summary>顶层 FindAll 回来几个窗口。超时那一路要说清"几个里还有几个根本没走到"，
        /// 否则"树里没有这个窗口"会被读成"这个进程没有这个窗口"。</summary>
        public int WindowsSeen;
        // 归因用的四段耗时（Stopwatch ticks，只在日志里出，不进契约）
        public long RootFindTicks, NavTicks, PropTicks, RoundtripTicks;
        /// <summary>基线那一发的**对照组**：同一个元素上读一个**已经打包在缓存里**的属性。
        /// 没有它，"基线 3 ms"这句话分不清是"往返真便宜"还是"这一发根本没出进程"——
        /// 上一轮就是拿 <c>GetRuntimeId</c> 量出 0 ms 当往返成本，其实那是客户端必缓存的身份字段。</summary>
        public long RtControlTicks;
        public int NavCalls;

        /// <summary>给"已采完"那一份用的快照：超时后 worker 还在改原对象，主线程只能读拷出来的数。</summary>
        public UiaStats Clone() => new()
        {
            Nodes = Nodes, RealId = RealId, NumericId = NumericId, WithName = WithName,
            Offscreen = Offscreen, Errors = Errors, WindowsSeen = WindowsSeen, NavCalls = NavCalls,
            TrimmedSubtrees = TrimmedSubtrees, OffscreenTopWindows = OffscreenTopWindows,
            RootFindTicks = RootFindTicks, NavTicks = NavTicks, PropTicks = PropTicks, RoundtripTicks = RoundtripTicks,
            RtControlTicks = RtControlTicks,
        };
    }
}
