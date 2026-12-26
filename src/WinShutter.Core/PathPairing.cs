using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 回溯键：给值层读到的每个控件配一条<b>走得回去</b>的 UIA 路径与它自己的 AutomationId。
///
/// 为什么不用托管那条名字链定位：托管段名是站点名/类型名，UIA 里没有这个东西。而 <c>AutomationId</c>
/// 是 WinForms 把 <c>Control.Name</c> 投影过去的，现网实测比托管侧读 Name 字段还可靠——两档的 Name 都不在
/// 明面字段上（<c>fields.ctlname</c> 在 net10 与 4.8 都是 <c>(未命中)</c>），UIA 照样给得出 id。
///
/// <b>两条路拿键</b>（现网实测两条都得有）：① 跟着 UIA 树走（便宜）；② 树里没有的，按
/// <see cref="AutomationElement.FromHandle(nint)"/> 逐个补——实测有一发 25 条控件的窗口**句柄有效却不在树里**，
/// 因为窗体被未激活的停靠页/tab 挡住（Win32 侧 <c>真可见=false</c>），而 ControlView 不枚举不可见子树。
/// 只走①就会报出"配到 0 条"，看着像工具坏了。三个数一起看：
/// <see cref="PathCheckInfo.Anchored"/>／<see cref="PathCheckInfo.NotInUia"/>／<see cref="PathCheckInfo.ViaHandle"/>。
///
/// 段的取法（唯一性优先，宁可带序号也不给一条指不准的路径）：有<b>真名</b> AutomationId 用它；同父撞了加 <c>[i]</c>；
/// 没有真名用 <c>Name#ControlType[i]</c>，序号问不到就标 <c>[?]</c>。
/// ⚠ <b>纯数字的 AutomationId 不算真名</b>（WinForms 拿 HWND 顶上去的，与 UiaWalker 的 IsRealName 同一条判据）——
///   HWND 每次启动都变，写进回溯键就是"当场能用、跨启动全废"，而这正是回溯唯一的用途。实测现网 63 个这种 id，
///   不判就会补出 <c>…/面板名/919888/68524/控件真名</c> 这种半截能用、半截是雷的路径。
///
/// ⚠ 预算用完（<see cref="PathCheckInfo.HandleTimeout"/>）就停，剩下的明说没补。这套"worker 可能还在跑"的毛病
///   与 UIA 树那条是同一个已知缺陷，一并记在 <c>uia-perf-attribution</c>，别当成两处新问题。
/// </summary>
internal static class PathPairing
{
    private const int MaxSamples = 5;
    /// <summary>按句柄补键的总预算：UIA 跨进程调用在目标 UI 不响应时会阻塞，不能让它把整发采集拖没。</summary>
    private const int HandleBudgetMs = 8_000;
    /// <summary>往上爬到进程根窗口的最大层数（现网实测宿主窗体在深度 9 上下，留一倍余量）。</summary>
    private const int MaxClimb = 24;

    public static void Annotate(CaptureReport r)
    {
        ValuesMeta? vm = r.Meta.Values;
        if (vm is null || r.UiA is null) return;   // 值层没开或 UIA 没跑：由调用方记 unread，这里不编

        Dictionary<int, (string Path, string? Id, int Depth)> byTree = [];
        int uiaNodes = 0, ambiguous = 0;
        foreach (UiANode root in r.UiA)
            Walk(root, RootSegment(root), RealId(root.AutomationId), ref uiaNodes, ref ambiguous, byTree);

        List<(int Hwnd, Action<string?, string?> Set, string Who)> missed = [];
        int anchored = 0, noHandle = 0;
        if (r.Editors is not null)
            foreach (EditorInfo e in r.Editors)
                Take(e.Hwnd, byTree, "edit " + e.Type, ref anchored, ref noHandle, missed,
                    (p, id) => { e.UiaPath = p; e.AutomationId = id; });
        foreach (UnresolvedInfo u in vm.Unresolved)
            Take(u.Hwnd, byTree, "unresolved " + u.Type, ref anchored, ref noHandle, missed,
                (p, id) => { u.UiaPath = p; u.AutomationId = id; });
        // 树也要能走回去：回溯键这一档对 TreeView 与对未解析控件是同一件事（将来要点开哪个节点都得先定位到这棵树）
        foreach (TreeViewInfo t in vm.TreeViews)
            Take(t.Hwnd, byTree, "treeview " + t.Type, ref anchored, ref noHandle, missed,
                (p, id) => { t.UiaPath = p; t.AutomationId = id; });

        int viaHandle = 0, handleFailed = 0;
        bool timeout = false;
        if (missed.Count > 0)
        {
            // UIA 客户端对线程模型有要求，且预算只挡得住"调用之间"——单次卡住得靠线程兜。
            // **worker 不碰报告对象**：Set/计数都先攒在它自己的批次结果里，Join 成功后才由主线程一次应用；
            // Join 超时就不读它的结果（否则主线程序列化与 worker 回写 EditorInfo/UnresolvedInfo 并发，
            // 和 UiaWalker 早先那个数据竞争同一类毛病）。
            BatchResult? batch = null;
            // 主线程一旦不等了（Join 超时）就把这个标志发出去，worker 在**下一次 FromHandle 之前**收手。
            // 与 UiaWalker 那条同一个毛病：拦不住正在途的那一次调用，但能止住"主线程早放弃了、worker 还挨个问下去"。
            int gaveUp = 0;
            Thread worker = new(() =>
            {
                try
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    List<(Action<string?, string?> Set, string Path, string? Id)> ok = [];
                    int failed = 0;
                    bool cut = false;
                    foreach ((int hwnd, Action<string?, string?> set, string _) in missed)
                    {
                        if (cut || Volatile.Read(ref gaveUp) != 0 || sw.ElapsedMilliseconds > HandleBudgetMs) { cut = true; break; }
                        (string? path, string? id) = FromHandle(hwnd, r.ProcessId);
                        if (path is null) { failed++; continue; }
                        ok.Add((set, path, id));
                    }
                    batch = new BatchResult(ok, failed, cut);
                }
                catch (Exception e)
                {
                    Trace.Debug(Trace.Path, "按句柄补回溯键的批次异常：{Err}", e.GetType().Name);
                    batch = new BatchResult([], 0, true);
                }
            })
            { IsBackground = true, Name = "WinShutter.PathByHandle" };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            if (!worker.Join(HandleBudgetMs + 2_000))
            {
                timeout = true;
                Volatile.Write(ref gaveUp, 1);      // 主线程不等了，叫 worker 别再往下问（在途那次仍要等它自己回）
                Trace.Warn(Trace.Path, "按句柄补回溯键的线程 {Ms} ms 还没收尾（目标 UI 大概没响应）：已补的照常可用，剩下的按没补算；已发停止标志，worker 到下一次调用前收手",
                    HandleBudgetMs + 2_000);
            }
            else if (batch is not null)
            {
                timeout = batch.Cut;
                handleFailed = batch.Failed;
                foreach ((Action<string?, string?> set, string path, string? id) in batch.Ok)
                {
                    set(path, id);
                    viaHandle++;
                }
            }
        }

        // 唯一性是"每进程每界面"的性质，不是契约性质——数出来给人看，别看都不看就当它唯一
        List<(string Path, string? Id, string Who)> got = [];
        if (r.Editors is not null)
            foreach (EditorInfo e in r.Editors)
                if (e.UiaPath is not null) got.Add((e.UiaPath, e.AutomationId, "edit " + e.Type));
        foreach (UnresolvedInfo u in vm.Unresolved)
            if (u.UiaPath is not null) got.Add((u.UiaPath, u.AutomationId, "unresolved " + u.Type));
        foreach (TreeViewInfo t in vm.TreeViews)
            if (t.UiaPath is not null) got.Add((t.UiaPath, t.AutomationId, "treeview " + t.Type));
        int dupPath = got.Count(g => got.Count(x => x.Path == g.Path) > 1);
        int dupId = got.Count(g => g.Id is not null && got.Count(x => x.Id == g.Id) > 1);

        List<string> notes = [];
        foreach ((string p, string? id, string who) in got)
            if (got.Count(x => x.Path == p) > 1 && notes.Count < MaxSamples)
                notes.Add($"{who} 的 uiaPath 有 {got.Count(x => x.Path == p)} 家共用：{p}（id={id ?? "(空)"}）");
        if (missed.Count > 0 && notes.Count < MaxSamples)
            notes.Add($"树里配不到 {missed.Count} 条 → 按句柄补上 {viaHandle}、问不到 provider {handleFailed}" +
                      (timeout ? "、预算用完未补完" : "") +
                      "（这些句柄有效但不在 ControlView 树里：多半是处在未激活的停靠页/tab 等不可见位置，UIA 树只枚举可见子树）");

        vm.PathCheck = new PathCheckInfo
        {
            UiaNodes = uiaNodes,
            ValueItems = (r.Editors?.Count ?? 0) + vm.Unresolved.Count + vm.TreeViews.Count,
            Anchored = anchored,
            ViaHandle = viaHandle,
            HandleFailed = handleFailed,
            HandleTimeout = timeout,
            WithKey = anchored + viaHandle,
            NoHandle = noHandle,
            NotInUia = missed.Count,
            Ambiguous = ambiguous,
            DuplicatePaths = dupPath,
            DuplicateIds = dupId,
            Notes = notes.Count == 0 ? null : notes,
        };
        Trace.Info(Trace.Path, "回溯键：UIA 节点 {N}，值层条目 {V} → 有键 {W}（树里配到 {A}、按句柄补 {H}）；" +
                        "没句柄 {NH}、有句柄但不在树里 {M}；整串重复 {DP}、末段 id 重复 {DI}",
            uiaNodes, vm.PathCheck.ValueItems, anchored + viaHandle, anchored, viaHandle,
            noHandle, missed.Count, dupPath, dupId);
        if (anchored == 0 && missed.Count > 0)
            Trace.Warn(Trace.Path, "UIA 树这次一条都没配上：{M} 条控件的窗口句柄有效却不在树里（多半是当前不可见/被隐藏祖先挡住）。" +
                        "回溯键只覆盖采集那一刻可见的界面——要按界面回溯，先把那个窗口切到前台再采", missed.Count);
        if (dupId > 0)
            Trace.Warn(Trace.Path, "AutomationId 在这个进程里不唯一（{N} 条撞车），按末段找控件会找错——改用整串 uiaPath，或再比一层句柄", dupId);
    }

    /// <summary>先按树认领；没句柄／树里没有的分别记数，后者留给第二条路补。</summary>
    private static void Take(int hwnd, Dictionary<int, (string Path, string? Id, int Depth)> byTree, string who,
        ref int anchored, ref int noHandle, List<(int Hwnd, Action<string?, string?> Set, string Who)> missed,
        Action<string?, string?> set)
    {
        if (hwnd == 0) { noHandle++; return; }
        if (byTree.TryGetValue(hwnd, out (string Path, string? Id, int Depth) hit))
        {
            set(hit.Path, hit.Id);
            anchored++;
        }
        else missed.Add((hwnd, set, who));
    }

    /// <summary>一次按句柄补键的批次结果：worker 只写这个对象一次，主线程 Join 成功后才读并应用到报告。</summary>
    private sealed record BatchResult(List<(Action<string?, string?> Set, string Path, string? Id)> Ok, int Failed, bool Cut);

    /// <summary>第二条路：直接按 HWND 问 UIA 要元素，再往上爬到本进程的根窗口，拼出同一种形状的路径。
    /// 问不到就返回 null——**不编路径**。</summary>
    private static (string? Path, string? Id) FromHandle(int hwnd, int pid)
    {
        try
        {
            AutomationElement el = AutomationElement.FromHandle(new IntPtr(hwnd));
            var top = Cur(el);
            string? ownId = RealId(top.Id);
            List<string> segs = [];
            AutomationElement? cur = el;
            for (int hop = 0; hop < MaxClimb && cur is not null; hop++)
            {
                var c = Cur(cur);
                if (c.Pid == 0) break;                       // 属性读不出（元素半路失效）：别再往上爬，也别编一段 #? 进路径
                if (c.Pid != pid && segs.Count > 0) break;   // 爬到进程外：不把桌面那层塞进路径
                string? real = RealId(c.Id);
                string seg;
                if (real is not null) seg = real;
                else
                {
                    // 只有**控件本体那一层**算兄弟序号：每层都问一次 FindAll 实测把预算(8s)打满、25 条只补到 19。
                    // 上层段是给人看上下文的，唯一性靠末段＋整串重复数（pathCheck 里那两个 Duplicate*）兜。
                    seg = hop == 0
                        ? $"{c.Name}#{c.Ct}[{Idx(SiblingIndex(cur, c.Name, c.Ct))}]"
                        : $"{c.Name}#{c.Ct}";
                }
                segs.Add(NodePath.Seg(seg));
                cur = SafeParent(cur);
            }
            if (segs.Count == 0) return (null, null);   // 一个属性都读不出＝没有键，不能报成空串路径
            segs.Reverse();
            return (string.Join("/", segs), ownId);
        }
        catch (Exception e)
        {
            Trace.Debug(Trace.Path, "FromHandle(0x{H:x}) 没拿到 UIA 元素：{Err}", hwnd, e.GetType().Name);
            return (null, null);
        }
    }

    private static AutomationElement? SafeParent(AutomationElement e)
    {
        try { return TreeWalker.ControlViewWalker.GetParent(e); } catch { return null; }
    }

    /// <summary>序号问不到时返回 <c>?</c>（模板会包成 <c>[?]</c>），别打一个看着对的 0。</summary>
    private static string Idx(int i) => i < 0 ? "?" : i.ToString();

    /// <summary>这个元素在兄弟里是第几个"同名同类型"：问得到返回序号，问不到返回 -1（调用方标 [?]）。</summary>
    private static int SiblingIndex(AutomationElement self, string name, string ct)
    {
        AutomationElement? parent = SafeParent(self);
        if (parent is null) return -1;
        try
        {
            var kids = parent.FindAll(TreeScope.Children, Condition.TrueCondition);
            int idx = 0;
            foreach (AutomationElement k in kids)
            {
                if (k.Equals(self)) return idx;
                var kc = Cur(k);
                if (kc.Name == name && kc.Ct == ct) idx++;
            }
        }
        catch { }
        return -1;
    }

    /// <summary>读一次元素的当前属性。元素在爬升途中失效会抛 InvalidOperationException（实测），
    /// 读不到就交空值让调用方按"没有这个键"处理，不编名字。</summary>
    private static (string Id, string Name, string Ct, int Pid) Cur(AutomationElement e)
    {
        try
        {
            var c = e.Current;
            return (c.AutomationId ?? "", c.Name ?? "",
                    c.ControlType?.ProgrammaticName?.Replace("ControlType.", "") ?? "?", c.ProcessId);
        }
        catch { return ("", "", "?", 0); }
    }

    private static string RootSegment(UiANode root) => RealId(root.AutomationId) ?? $"{root.Name}#{root.ControlType}[0]";

    /// <summary>空串与全数字都不是真名（后者是 WinForms 拿 HWND 顶的，跨启动就变）。与 UiaWalker 的判据一致。</summary>
    private static string? RealId(string? id) =>
        string.IsNullOrEmpty(id) || !id.Any(c => !char.IsDigit(c)) ? null : id;

    private static void Walk(UiANode n, string addr, string? ownId, ref int uiaNodes, ref int ambiguous,
        Dictionary<int, (string Path, string? Id, int Depth)> byTree)
    {
        uiaNodes++;
        // 同一个 HWND 常挂着好几个 UIA 节点（宿主窗体、包装 pane、真控件元素）——取**最深**的那个：
        // 取浅的会把控件本体的名字换成它宿主的名字（现网实测按浅的取，控件真名就丢了）
        if (n.NativeHwnd != 0)
        {
            int depth = Segments(addr);
            if (!byTree.TryGetValue(n.NativeHwnd, out (string Path, string? Id, int Depth) cur) || depth > cur.Depth)
                byTree[n.NativeHwnd] = (addr, ownId, depth);
        }

        List<UiANode> kids = n.Children;
        Dictionary<string, int> seen = [];
        foreach (UiANode k in kids)
        {
            string aid = RealId(k.AutomationId) ?? "";
            string seg;
            if (aid.Length > 0)
            {
                int same = 0;   // 把自己数进去：>1 才是真撞车（早先写成"匹配到就算"，结果每段都被贴 [0]）
                foreach (UiANode x in kids) if (x.AutomationId == aid) same++;
                if (same > 1) { ambiguous++; seg = $"{aid}[{Next(seen, aid)}]"; } else seg = aid;
            }
            else
            {
                string key = (k.Name ?? "") + "|" + k.ControlType;
                seg = $"{k.Name}#{k.ControlType}[{Next(seen, key)}]";
            }
            Walk(k, NodePath.Join(addr, NodePath.Seg(seg)), aid.Length == 0 ? null : aid,
                ref uiaNodes, ref ambiguous, byTree);
        }
    }

    private static int Next(Dictionary<string, int> seen, string key)
    {
        int i = seen.GetValueOrDefault(key);
        seen[key] = i + 1;
        return i;
    }

    // 分隔符写成数组形式：Split(char, StringSplitOptions) 是 netcoreapp2.0 才有的重载，4.8 没有；
    // Split(string, ...) 那版更晚。数组这版两档同一份写法，也仍是 0 分配之外的最直白写法。
    private static int Segments(string path) => path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Length;
}
