using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows.Automation;
using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// UIA 控件树：真名来自 AutomationId（WinForms/DevExpress 填的就是控件 Name），Name 是界面上的显示标签，
/// 另外能看到 Win32 路线完全看不到的菜单项与表格列头。慢 Win32 一个数量级，所以是显式开关。
/// </summary>
internal static class UiaWalker
{
    /// <summary>UIA 客户端要求 STA 线程；另加超时上限——目标 UI 线程不响应时 UIA 调用会阻塞，
    /// 而"界面卡死"正是最需要它的场合，不能让它把整个取证拖没。</summary>
    public static void Resolve(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            r.Warnings.Add("UIA 树未采集：UI Automation 需要活进程，dump 模式拿不到。");
            return;
        }

        Stopwatch sw = Stopwatch.StartNew();
        // 结果只在遍历完全结束后通过一次引用赋值发布：超时后 worker 仍在跑，不能让它继续改我们正在序列化的树/计数。
        WalkResult? result = null;
        // 停止标志：主线程 Join 超时之后就发出去。**它只在节点边界生效**——在途的那一次跨进程请求、
        // 以及卡死的 provider 都拦不住（托管包装 System.Windows.Automation 不暴露连接/事务超时，调研见 findings〈三条采集路〉）。
        // 但仍然值得发：不发，worker 会一路走到 MaxNodes=5000 才停，实测单价 46~74 ms/节点 ⇒ 放弃之后还要再压目标几分钟；
        // 发了，最多把手上那一次走完就收手。MCP host 是长活进程，这里不收手就会跟下一发叠在一起压目标。
        CancellationTokenSource stop = new();
        CancellationToken tok = stop.Token;

        Thread worker = new(() =>
        {
            UiaStats st = new();
            try
            {
                List<UiANode> roots = [];
                Walk(o.Pid, roots, st, tok);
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
                Log.Information("UIA 遍历在节点边界收到停止标志：已走 {N} 个节点、属性失败 {E} 次，用时 {Ms} ms 后收手",
                    st.Nodes, st.Errors, sw.ElapsedMilliseconds);
            }
            catch (Exception e)
            {
                result = new WalkResult([], st, e);
            }
        })
        { IsBackground = true };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        bool finished = worker.Join(EngineLimits.UiaTimeoutMs);

        if (!finished)
        {
            stop.Cancel();
            r.Warnings.Add($"采集 UIA 树超时（>{EngineLimits.UiaTimeoutMs / 1000} s，目标 UI 线程可能没在响应），本次 UIA 树未输出；" +
                           "线程/栈与 Win32 结果不受影响。已发停止标志，worker 会在下一个节点边界收手" +
                           "（**在途的那一次请求要等它自己回**，provider 卡死时仍然拦不住）。");
            r.Meta.Unread.Add("uia.ui");
            return;
        }
        // Join 返回后 worker 已结束，交接的结果可见。
        WalkResult res = result!;
        if (res.Error is not null)
        {
            r.Warnings.Add($"采集 UIA 树失败（不影响取栈）: {res.Error.GetType().Name}: {res.Error.Message}");
            r.Meta.Unread.Add("uia.ui");
            return;
        }

        UiaStats st = res.Stats;
        r.UiA = res.Roots;
        r.Warnings.Add($"UIA 树：节点 {st.Nodes} 个、真名 AutomationId {st.RealId} 个、数字型 id {st.NumericId} 个" +
                       "（WinForms 拿 HWND 顶上去的，不是真名，已按全数字判出来并标 IsRealName=false）、" +
                       $"带 Name {st.WithName} 个、屏外 {st.Offscreen} 个、属性读取失败 {st.Errors} 次；用时 {sw.ElapsedMilliseconds} ms。" +
                       (st.Nodes >= EngineLimits.MaxNodes ? $" 已达节点上限 {EngineLimits.MaxNodes}，树不完整。" : ""));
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

    private static void Walk(int pid, List<UiANode> roots, UiaStats st, CancellationToken tok)
    {
        CacheRequest cr = NewRequest();
        // 顶层窗口这一发 FindAll 用同一份请求：托管的 FindAll 没有 cache 形参，但会取**线程当前**推上去的那一份。
        // 只取本进程的顶层窗口再往下走。顺着根窗口的兄弟链走会把别的进程的窗口也遍历进来（实测混进过系统设置类窗口）。
        using (cr.Activate())
        {
            var wins = AutomationElement.RootElement.FindAll(
                TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
            foreach (AutomationElement w in wins)
            {
                tok.ThrowIfCancellationRequested();
                if (st.Nodes >= EngineLimits.MaxNodes) break;
                roots.Add(Build(w, "", roots.Count, 0, st, tok, cr));
            }
        }
    }

    private static UiANode Build(AutomationElement e, string parentPath, int ordinal, int depth, UiaStats st,
                                 CancellationToken tok, CacheRequest cr)
    {
        // 停止标志只在**节点边界**判：这是这张网里唯一还能收手的地方（在途请求与卡死的 provider 拦不住）
        tok.ThrowIfCancellationRequested();
        st.Nodes++;
        string id = "", name = "", controlType = "?", rect = "";
        bool offscreen = false;
        int hwnd = 0;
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

        bool real = id.Length > 0 && !id.All(char.IsDigit);
        if (real) st.RealId++;
        else if (id.Length > 0) st.NumericId++;
        if (name.Length > 0) st.WithName++;
        if (offscreen) st.Offscreen++;

        string rawSeg = real ? id : name.Length > 0 ? name : $"{controlType}#{ordinal}";
        string path = NodePath.Join(parentPath, NodePath.Seg(rawSeg));

        List<UiANode> kids = [];
        if (st.Nodes < EngineLimits.MaxNodes)
        {
            // 带 request 的重载是关键：导航这一发把子元素的六项一起带回来，读属性就不再跨进程（FlaUI 的 UIA2 路线同一做法）
            AutomationElement? child = Safe(() => TreeWalker.ControlViewWalker.GetFirstChild(e, cr), st);
            while (child is not null && st.Nodes < EngineLimits.MaxNodes && !tok.IsCancellationRequested)
            {
                kids.Add(Build(child, path, kids.Count, depth + 1, st, tok, cr));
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
            Children = kids,
        };
    }

    private static T? Safe<T>(Func<T> f, UiaStats st) where T : class
    {
        try { return f(); } catch { st.Errors++; return null; }
    }

    private sealed record WalkResult(List<UiANode> Roots, UiaStats Stats, Exception? Error);

    private sealed class UiaStats
    {
        public int Nodes, RealId, NumericId, WithName, Offscreen, Errors;
    }
}
