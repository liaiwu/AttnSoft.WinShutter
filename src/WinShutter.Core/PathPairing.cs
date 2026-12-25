using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 回溯键：给值层读到的每个控件配一条<b>走得回去</b>的 UIA 路径与它自己的 AutomationId。
///
/// 为什么不用托管那条名字链定位：托管段名是站点名/类型名，UIA 里没有这个东西。而 <c>AutomationId</c>
/// 是 WinForms 把 <c>Control.Name</c> 投影过去的，靶实测它比托管侧读 Name 字段还可靠——net10 的 Name
/// 埋在 PropertyStore 里读不到，UIA 那边照样给得出 id（<c>comboOwn</c>、<c>listOwn</c> 都是）。
///
/// 段的取法（唯一性优先，宁可带序号也不给一条指不准的路径）：
/// 有 <c>AutomationId</c> 且同父不撞车就用它；撞了用 <c>id[i]</c>；没有用 <c>Name#ControlType[i]</c>。
///
/// <b>够不够用不靠嘴说</b>：<see cref="PathCheckInfo.DuplicatePaths"/> 与 <see cref="PathCheckInfo.DuplicateIds"/>
/// 就是"只靠这一条串能不能唯一指到控件"的实测数；<see cref="PathCheckInfo.NoHandle"/> 是"回溯不了"的条数
/// （dump 与句柄没创建的控件在 UIA 里根本没有节点，这种一律字段缺席，不编路径）。
/// </summary>
internal static class PathPairing
{
    /// <summary>重复样本最多给几条，总数在 PathCheck 里。</summary>
    private const int MaxSamples = 5;

    public static void Annotate(CaptureReport r)
    {
        ValuesMeta? vm = r.Meta.Values;
        if (vm is null || r.UiA is null) return;   // 值层没开或 UIA 没跑：由调用方记 unread，这里不编

        Dictionary<int, (string Path, string? Id, int Seg)> byHwnd = [];
        int uiaNodes = 0, ambiguous = 0;
        foreach (UiANode root in r.UiA)
            Walk(root, RootSegment(root), root.AutomationId, ref uiaNodes, ref ambiguous, byHwnd);

        List<(string Path, string? Id, string Who)> got = [];
        int anchored = 0, noHandle = 0;
        if (r.Editors is not null)
            foreach (EditorInfo e in r.Editors)
                Assign(e.Hwnd, byHwnd, $"edit {e.Type}", ref anchored, ref noHandle, got,
                    (p, id) => { e.UiaPath = p; e.AutomationId = id; });
        foreach (UnresolvedInfo u in vm.Unresolved)
            Assign(u.Hwnd, byHwnd, $"unresolved {u.Type}", ref anchored, ref noHandle, got,
                (p, id) => { u.UiaPath = p; u.AutomationId = id; });

        // "只靠 AutomationId 够不够"＝这两个重复数；不为 0 就不是路径设计问题，是这个键本身在这个进程里不唯一
        int dupPath = got.Count(g => got.Count(x => x.Path == g.Path) > 1);
        int dupId = got.Count(g => g.Id is not null && got.Count(x => x.Id == g.Id) > 1);
        List<string> notes = [];
        foreach ((string p, string? id, string who) in got)
            if (got.Count(x => x.Path == p) > 1 && notes.Count < MaxSamples)
                notes.Add($"{who} 的 uiaPath 有 {got.Count(x => x.Path == p)} 家共用：{p}（id={id ?? "(空)"}）");
        vm.PathCheck = new PathCheckInfo
        {
            UiaNodes = uiaNodes,
            ValueItems = (r.Editors?.Count ?? 0) + vm.Unresolved.Count,
            Anchored = anchored,
            NoHandle = noHandle,
            Ambiguous = ambiguous,
            DuplicatePaths = dupPath,
            DuplicateIds = dupId,
            Notes = notes.Count == 0 ? null : notes,
        };
        Log.Information("回溯键：UIA 节点 {N}，值层条目 {V}（配到 {A}、无句柄回溯不了 {H}），同父撞 id {X} 个；" +
                        "整串重复 {DP} 条、末段 id 重复 {DI} 条",
            uiaNodes, vm.PathCheck.ValueItems, anchored, noHandle, ambiguous, dupPath, dupId);
        if (dupId > 0) Log.Warning("AutomationId 在这个进程里不唯一（{N} 条撞车），按末段找控件会找错——改用整串 uiaPath，或再比一层句柄", dupId);
    }

    /// <summary>顶段：窗体一般有 AutomationId；没有就用带类型的占位，不给空串（空串会让整条路径歧义）。</summary>
    private static string RootSegment(UiANode root) => string.IsNullOrEmpty(root.AutomationId)
        ? $"{root.Name}#{root.ControlType}[0]" : root.AutomationId;

    private static void Walk(UiANode n, string addr, string? ownId, ref int uiaNodes, ref int ambiguous,
        Dictionary<int, (string Path, string? Id, int Seg)> byHwnd)
    {
        uiaNodes++;
        if (n.NativeHwnd != 0)
        {
            int seg = Segments(addr);
            if (!byHwnd.TryGetValue(n.NativeHwnd, out (string Path, string? Id, int Seg) cur) || seg > cur.Seg)
                byHwnd[n.NativeHwnd] = (addr, ownId, seg);   // 同一个 HWND 多个节点：取最深的（那才是控件本体），同深取先走到的
        }

        List<UiANode> kids = n.Children;
        Dictionary<string, int> seen = [];
        foreach (UiANode k in kids)
        {
            string aid = k.AutomationId ?? "";
            string seg;
            if (aid.Length > 0)
            {
                int same = 0;   // 注意要把自己算进去：数到 >1 才是真撞车（早先写成"匹配到就当撞车"，结果每个段都带 [0]）
                foreach (UiANode x in kids) if (x.AutomationId == aid) same++;
                if (same > 1) { ambiguous++; seg = $"{aid}[{Next(seen, aid)}]"; } else seg = aid;
            }
            else
            {
                string key = (k.Name ?? "") + "|" + k.ControlType;
                seg = $"{k.Name}#{k.ControlType}[{Next(seen, key)}]";
            }
            Walk(k, NodePath.Join(addr, NodePath.Seg(seg)), string.IsNullOrEmpty(aid) ? null : aid,
                ref uiaNodes, ref ambiguous, byHwnd);
        }
    }

    private static int Next(Dictionary<string, int> seen, string key)
    {
        int i = seen.GetValueOrDefault(key);
        seen[key] = i + 1;
        return i;
    }

    private static void Assign(int hwnd, Dictionary<int, (string Path, string? Id, int Seg)> byHwnd, string who,
        ref int anchored, ref int noHandle, List<(string Path, string? Id, string Who)> got, Action<string?, string?> set)
    {
        if (hwnd == 0) { noHandle++; return; }
        if (!byHwnd.TryGetValue(hwnd, out (string Path, string? Id, int Seg) hit)) return;
        set(hit.Path, hit.Id);
        anchored++;
        got.Add((hit.Path, hit.Id, who));
    }

    private static int Segments(string path) => path.Split('/', StringSplitOptions.RemoveEmptyEntries).Length;
}
