namespace AttnSoft.WinShutter.Core;

/// <summary>两发快照之差，与一个会话内的快照环。
///
/// <b>CLI 的 <c>--watch</c> 与 MCP 的 <c>diff</c> 共用这一份实现</b>——两个前端交出去的
/// <see cref="DiffReport"/> 才逐字段同构（本仓库的硬判据），否则迟早漂出两套差法。
///
/// 配对键（<c>DiffReport</c> 的说明里也写着）：编辑器按 <c>Hwnd</c>，表按
/// <see cref="TableInfo.Fingerprint"/>＋第一个 <see cref="TableOwner.Hwnd"/>，窗体按 类型＋站点名＋标题。
/// 这三个都是<b>身份</b>，不是位置：所以界面重排不会被当成增删，而同名同形状的两张表本来就分不开
/// （<c>Fingerprint</c> 是 schema 键，这条退化在 2026-12-25 就已认账）。
///
/// ⚠ 两发之间目标本来就在变（线程数实测 5→9、分层 JIT 会让同一个 Ip 解出不同帧文本），
/// 所以这份差<b>不能当回归判据</b>，只给人看趋势；正因如此它一个字段都不进 <c>CaptureReport</c>，
/// 自己是一份独立的文档。</summary>
public static class SnapshotDiff
{
    private const string NoValuesNote =
        "这一对里至少有一发没开值层（editors／tables 整根缺席）：编辑器值／表行数／窗体增删／值层计数这几档都没比";

    /// <summary>会话里最多留几发。环只防"把整发结果一直攥在内存里"，不构成时间序列存储。</summary>
    public const int MaxRing = 10;

    public static DiffReport Compare(CaptureReport prev, CaptureReport cur)
    {
        DiffReport d = new()
        {
            ProcessName = cur.ProcessName,
            Prev = new DiffSide { RunId = prev.Meta.RunId, ElapsedMs = prev.Meta.ElapsedMs },
            Cur = new DiffSide { RunId = cur.Meta.RunId, ElapsedMs = cur.Meta.ElapsedMs },
        };
        // 同一 host 里先后采两个不同目标（或活进程与 dump）时，两发根本不是同一个进程——照算出来的差值没有意义。
        // CLI 的 --watch 只盯一个 pid，这条只在 MCP host 或直接调 Core 时咬得住；仍然照落后面的档，但必须当场标出来。
        if (prev.ProcessId != cur.ProcessId || !string.Equals(prev.ProcessName, cur.ProcessName, StringComparison.Ordinal))
            Cut(d, $"两发不是同一个进程（pid {prev.ProcessId} → {cur.ProcessId}，{prev.ProcessName} → {cur.ProcessName}）：下面的差值不能当同一目标的趋势读");
        DiffEditors(d, prev, cur);
        DiffTables(d, prev, cur);
        DiffForms(d, prev, cur);
        DiffCounters(d, prev, cur);
        return d;
    }

    /// <summary>编辑器的值。没句柄的那些配不上对，只能报两侧的条数——绝不能按出现顺序硬凑，
    /// 那是把两个不同控件的差当成一个控件的差。</summary>
    private static void DiffEditors(DiffReport d, CaptureReport prev, CaptureReport cur)
    {
        if (prev.Editors is null || cur.Editors is null)
        {
            Cut(d, NoValuesNote);
            return;
        }
        Dictionary<int, EditorInfo> a = [], b = [];
        int aNoHwnd = 0, bNoHwnd = 0;
        foreach (EditorInfo e in prev.Editors) { if (e.Hwnd == 0) aNoHwnd++; else a[e.Hwnd] = e; }
        foreach (EditorInfo e in cur.Editors) { if (e.Hwnd == 0) bNoHwnd++; else b[e.Hwnd] = e; }
        if (aNoHwnd != bNoHwnd) Add(d, d.Counters, "Counters", "editorsNoHandle", aNoHwnd, bNoHwnd, "没原生句柄的编辑器数（配不上对，只比条数）");

        foreach ((int hwnd, EditorInfo eb) in b)
        {
            if (!a.TryGetValue(hwnd, out EditorInfo? ea))
            {
                AddLine(d, d.Added, "Added", $"编辑器 + hwnd={hwnd} {Label(eb)}");
                continue;
            }
            string va = ValueText(ea), vb = ValueText(eb);
            if (va != vb) AddChange(d, d.EditorValues, "EditorValues", hwnd.ToString(), Label(eb), va, vb);
        }
        foreach ((int hwnd, EditorInfo ea) in a)
            if (!b.ContainsKey(hwnd)) AddLine(d, d.Removed, "Removed", $"编辑器 - hwnd={hwnd} {Label(ea)}");
    }

    /// <summary>表的行数。键尾带第一个指向者的句柄：现场的结果表八成没有表名，
    /// 只剩「几行几列＋挂在哪个控件上」能认。</summary>
    private static void DiffTables(DiffReport d, CaptureReport prev, CaptureReport cur)
    {
        if (prev.Tables is null || cur.Tables is null)
        {
            Cut(d, NoValuesNote);
            return;
        }
        // Fingerprint 是 schema 键：表名、列名与第一个归属句柄都一样的表本来就分不开，字典后写覆盖前写。
        // 撞车是真的信息损失，必须写进 Truncated——不能让人以为"这几张表比过了"。
        Dictionary<string, TableInfo> a = [], b = [];
        int collide = 0;
        foreach (TableInfo t in prev.Tables) { string k = TableKey(t); if (a.ContainsKey(k)) collide++; a[k] = t; }
        foreach (TableInfo t in cur.Tables) { string k = TableKey(t); if (b.ContainsKey(k)) collide++; b[k] = t; }
        if (collide > 0)
            Cut(d, $"表身份键撞车 {collide} 处（表名、列名与第一个归属句柄都相同）：同名同形状的表分不开，每个键只比了最后一条");

        foreach ((string key, TableInfo tb) in b)
        {
            if (!a.TryGetValue(key, out TableInfo? ta))
            {
                AddLine(d, d.Added, "Added", $"表 + {TableLabel(tb)} 行数 {tb.RowCount}");
                continue;
            }
            if (ta.RowCount != tb.RowCount) AddChange(d, d.TableRowCounts, "TableRowCounts", key, TableLabel(tb), ta.RowCount.ToString(), tb.RowCount.ToString());
        }
        foreach ((string key, TableInfo ta) in a)
            if (!b.ContainsKey(key)) AddLine(d, d.Removed, "Removed", $"表 - {TableLabel(ta)} 行数 {ta.RowCount}");
    }

    /// <summary>顶层窗体的增删，身份键见 <see cref="FormKey"/>（类型＋站点名＋标题）。</summary>
    private static void DiffForms(DiffReport d, CaptureReport prev, CaptureReport cur)
    {
        ValuesMeta? va = prev.Meta.Values, vb = cur.Meta.Values;
        if (va is null || vb is null) return;
        HashSet<string> a = [.. va.Forms.Select(FormKey)];
        HashSet<string> b = [.. vb.Forms.Select(FormKey)];
        foreach (string k in vb.Forms.Where(f => !a.Contains(FormKey(f))).Select(FormKey)) AddLine(d, d.Added, "Added", "窗体 + " + k);
        foreach (string k in va.Forms.Where(f => !b.Contains(FormKey(f))).Select(FormKey)) AddLine(d, d.Removed, "Removed", "窗体 - " + k);
    }

    /// <summary>各处计数。<b>一侧缺席、另一侧有数</b>也算变化并写进差：那说明这一发多读到了什么
    /// （或少读了），正是使用者最该看见的覆盖率漂移。</summary>
    private static void DiffCounters(DiffReport d, CaptureReport prev, CaptureReport cur)
    {
        Add(d, d.Counters, "Counters", "threads", prev.Threads.Count, cur.Threads.Count, "活线程数（本来就会随时刻浮动，别当回归判据）");
        Add(d, d.Counters, "Counters", "deadThreadRecords", prev.DeadThreadRecords, cur.DeadThreadRecords, "未启动/已死线程记录数");
        Add(d, d.Counters, "Counters", "gdiObjects", prev.GdiObjects, cur.GdiObjects, "GDI 句柄数");
        Add(d, d.Counters, "Counters", "userObjects", prev.UserObjects, cur.UserObjects, "USER 句柄数");
        Add(d, d.Counters, "Counters", "gdiObjectsPeak", prev.GdiObjectsPeak, cur.GdiObjectsPeak, "GDI 句柄峰值");
        Add(d, d.Counters, "Counters", "userObjectsPeak", prev.UserObjectsPeak, cur.UserObjectsPeak, "USER 句柄峰值");
        Add(d, d.Counters, "Counters", "uiNodes", prev.Meta.UiNodes, cur.Meta.UiNodes, "Win32 窗口树节点数");
        Add(d, d.Counters, "Counters", "uiaNodes", prev.Meta.UiaNodes, cur.Meta.UiaNodes, "UIA 节点数");

        ValuesMeta? va = prev.Meta.Values, vb = cur.Meta.Values;
        if (va is null || vb is null) return;
        Add(d, d.Counters, "Counters", "forms", va.Forms.Count, vb.Forms.Count, "顶层窗体数");
        Add(d, d.Counters, "Counters", "closedButAliveTopForms", va.ClosedButAliveTopForms, vb.ClosedButAliveTopForms, "关掉的/没显示过的顶层窗体数");
        Add(d, d.Counters, "Counters", "editors", va.Editors, vb.Editors, "报出的编辑器数");
        Add(d, d.Counters, "Counters", "editorValuesSeen", va.EditorValuesSeen, vb.EditorValuesSeen, "识别到的编辑器总数");
        Add(d, d.Counters, "Counters", "editorValuesRead", va.EditorValuesRead, vb.EditorValuesRead, "读到值的编辑器数");
        Add(d, d.Counters, "Counters", "tables", va.Tables, vb.Tables, "报出的表数");
        Add(d, d.Counters, "Counters", "tablesSeen", va.TablesSeen, vb.TablesSeen, "堆上的表总数");
        Add(d, d.Counters, "Counters", "rowsSeen", va.RowsSeen, vb.RowsSeen, "堆上的行总数");
        Add(d, d.Counters, "Counters", "gridsFound", va.GridsFound, vb.GridsFound, "数据控件数");
        Add(d, d.Counters, "Counters", "gridsUnresolved", va.GridsUnresolved, vb.GridsUnresolved, "没解析出行集合的数据控件数");
        Add(d, d.Counters, "Counters", "bindingBagsUnread", va.BindingBagsUnread, vb.BindingBagsUnread, "属性袋没解出来的编辑器数");
        Add(d, d.Counters, "Counters", "treeViewsFound", va.TreeViewsFound, vb.TreeViewsFound, "原生树棵数");
        Add(d, d.Counters, "Counters", "treeNodesSeen", va.TreeNodesSeen, vb.TreeNodesSeen, "堆上的 TreeNode 实例数");

        // 回溯覆盖那三个数：实测中途把目标主窗最小化那一拍，差里只看得见 uiaNodes 142→87，
        // 「1 条改走 FromHandle 才把回溯键补回来」完全隐形，而它正是本节注释所说的「覆盖率漂移最该看见」那一类。
        // pathCheck 只在同时开了 --values 与 --uia 时才有：任一侧没开就报成 (缺席)，**不拿 0 冒充「这一发配上过 0 条」**
        // （Add 对两侧都是 null 的情况本来就不落条目，所以没开的那两发在这里一条都不出）。
        Add(d, d.Counters, "Counters", "anchored", va.PathCheck?.Anchored, vb.PathCheck?.Anchored, "跟着 UIA 树配到回溯键的条数");
        Add(d, d.Counters, "Counters", "viaHandle", va.PathCheck?.ViaHandle, vb.PathCheck?.ViaHandle, "UIA 树里没有、改用 FromHandle 补上的条数");
        Add(d, d.Counters, "Counters", "notInUia", va.PathCheck?.NotInUia, vb.PathCheck?.NotInUia, "有原生句柄却不在 UIA 树里的条数");
    }

    private static string TableKey(TableInfo t)
    {
        int ownerHwnd = t.Owners.Count > 0 ? t.Owners[0].Hwnd : 0;
        return $"{t.Fingerprint ?? "(无键)"}@{ownerHwnd}";
    }

    private static string TableLabel(TableInfo t) =>
        (string.IsNullOrEmpty(t.Name) ? "(无表名)" : t.Name) + " " + t.ColumnCount + " 列";

    /// <summary>窗体身份：类型＋站点名＋**标题**。标题必须在键里——现网同一个窗体类常同时开几份且都没有站点，
    /// 只按类型配会把"又关了一个"整个吞掉（变化靶实测：加了个关掉的 Form，计数那档报了 forms 1→2，
    /// 增删那一档却一条没有，就是因为键只有类型）。<br/>
    /// ⚠ 代价：中途改标题会被读成"一个消失、一个新出现"。改标题比"同名同类还同时开好几份"少见，
    /// 这个取舍按后者优先。</summary>
    private static string FormKey(FormInfo f) =>
        f.Type + (string.IsNullOrEmpty(f.SiteName) ? "" : "[" + f.SiteName + "]") + " " + (f.Text ?? "(无标题)");

    private static string Label(EditorInfo e) =>
        e.Type + (e.SiteName is null ? "" : " " + e.SiteName) + (e.Path is null ? "" : " " + e.Path);

    /// <summary>值变了要说成什么样：真值给文本，其余三态给状态名——把「没读到」渲染成空串就等于
    /// 让它在差里消失，那正是本仓库反复栽的那一类。</summary>
    private static string ValueText(EditorInfo e) =>
        e.ValueState == "value" ? e.Value ?? "" : "«" + e.ValueState + "»";

    /// <summary>带<b>身份键</b>的那一档（编辑器值、表行数）。刻意与下面的计数档不同名：
    /// 两者参数形状相近，同名会让重载解析挑走计数那个，键与标签就地错位。超上限写进 <c>truncated</c>，不静默丢。</summary>
    private static void AddChange(DiffReport d, List<DiffEntry> into, string field, string key, string label, string? p, string? c)
    {
        if (into.Count >= EngineLimits.MaxDiffEntries) { Cut(d, CapNote(field)); return; }
        into.Add(new DiffEntry { Key = key, Label = label, Prev = p, Cur = c });
    }

    private static void Add(DiffReport d, List<DiffEntry> into, string field, string label, object? p, object? c, string what)
    {
        if (Equals(p, c)) return;
        if (into.Count >= EngineLimits.MaxDiffEntries) { Cut(d, CapNote(field)); return; }
        into.Add(new DiffEntry { Key = label, Label = what, Prev = Text(p), Cur = Text(c) });
    }

    /// <summary>增删清单那两档（<c>added</c>／<c>removed</c>）同样的封顶与留痕。</summary>
    private static void AddLine(DiffReport d, List<string> into, string field, string line)
    {
        if (into.Count >= EngineLimits.MaxDiffEntries) { Cut(d, CapNote(field)); return; }
        into.Add(line);
    }

    private static string CapNote(string field) =>
        $"diff.{field} 超过上限 {EngineLimits.MaxDiffEntries} 条，超出的没列出——别读成没有变化";

    private static string? Text(object? v) => v is null ? "(缺席)" : v.ToString();

    /// <summary>某一档被截过就写一句——超上限的差不能静默丢掉，否则"没报出来"会被读成"没变化"。</summary>
    private static void Cut(DiffReport d, string what)
    {
        if (!d.Truncated.Contains(what)) d.Truncated.Add(what);
    }

    /// <summary>会话内的快照环。<b>状态归前端</b>（CLI 一份、MCP host 一份），Core 只提供这个类型——
    /// 与 D1「Core 不解析参数、不写 stdout」同一条边界。</summary>
    public sealed class Ring
    {
        // 每一发都在锁里进出：MCP host 是长活进程，diff 与 capture 可能落在不同线程上，
        // 而 List 不是线程安全的——这里省锁，等于给"读一半写一半"留门。
        private readonly object _gate = new();
        private readonly List<CaptureReport> _items = [];
        /// <summary>被挤出环的发数。不为 0 时"比更早的发"这句话就不成立了，要如实说。</summary>
        public int Dropped { get; private set; }

        public int Count { get { lock (_gate) return _items.Count; } }

        public void Push(CaptureReport r)
        {
            lock (_gate)
            {
                _items.Add(r);
                while (_items.Count > MaxRing) { _items.RemoveAt(0); Dropped++; }
            }
        }

        /// <summary>按 runId 找；<paramref name="runId"/> 为空时取"最近一发"（0）或"上一发"（1）。</summary>
        public CaptureReport? At(string? runId, int fromEnd = 0)
        {
            lock (_gate)
            {
                if (runId is not null) return _items.Find(x => x.Meta.RunId == runId);
                int i = _items.Count - 1 - fromEnd;
                return i < 0 ? null : _items[i];
            }
        }

        /// <summary>紧挨着 <paramref name="r"/> 之前那一发——它就是默认的基准。</summary>
        public CaptureReport? Before(CaptureReport r)
        {
            lock (_gate)
            {
                int i = _items.IndexOf(r);
                return i <= 0 ? null : _items[i - 1];
            }
        }

        /// <summary>环里现有的 runId，给报错用——"你要的那发早被挤掉了"必须能接着说"现在有哪几发"。</summary>
        public List<string> RunIds() { lock (_gate) return [.. _items.Select(x => x.Meta.RunId)]; }
    }
}
