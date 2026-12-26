using System.Diagnostics;
using Microsoft.Diagnostics.Runtime;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 反查引用链：给一个类型名子串，回答"这些对象到底被谁挂住"——从每个 GC 根往下走，撞到目标就把整条链交出来。
///
/// 走法照抄 microsoft/clrmd 的 <c>GCRoot.cs</c>（<c>dotnet-dump</c> 的 <c>gcroot</c> 命令就是它）：
/// <c>heap.EnumerateRoots()</c> 逐根深度优先，靠 <c>ClrObject.ContainsPointers</c> 剪枝，撞到目标地址即成链。
/// **它交出来的链只有地址**，所以下面补了一跳：对链上相邻两级用 <c>EnumerateReferencesWithFields</c> 反推是哪条边
/// （字段名或数组元素）——只有那一跳才是能拿去改代码的信息。
///
/// 两件事必须让使用者看见：
/// 1. **扫完所有根都没到 ≠ 没有引用**。它只说明"从这次枚举到的根到不了"，对象可能是等着回收的垃圾；
///    所以每条目标都带 <c>rootsSwept</c>：只有 <c>true</c> 时"没到"这句话才成立。
/// 2. 上游明写**根的顺序跨次运行不保证一致**，一个对象有多条根时"取前几条"就不是稳定集合。
///    这里已把目标按（本体→嵌套→编译器生成、地址）、链按（跳数、文本）排序，但被截掉的那部分跨发可能换成别的链，<c>notes</c> 里如实说着。
/// </summary>
internal static class ReferrerFinder
{
    public static void Collect(ClrRuntime rt, CaptureOptions o, CaptureReport r)
    {
        string filter = (o.ReferrersOf ?? "").Trim();
        ReferrerReport rep = new() { TypeFilter = filter };
        r.Referrers = rep;
        Stopwatch sw = Stopwatch.StartNew();
        ClrHeap heap = rt.Heap;

        // ---- 1) 收目标：按类型名子串；**先对象本体、再嵌套类型、最后编译器生成的嵌套类型**，同档内按地址升序
        //      （子串匹配会把 Outer+Nested、Outer+<>c 一起算进来：现网用窗体类名筛，9 个匹配里窗体本体只 2 个，
        //       其余是 +ViewContentCollection 与 +<>c。截断只有 MaxReferrerTargets 个名额，按地址排就会让名额
        //       全被嵌套类型吃掉、本体反而没追——读出来就成了"窗体被扣住"，实际那是静态单例。堆枚举顺序也不
        //       保证，所以一律排完再截，两发才可比对。）
        List<(ClrObject Obj, string Type, int Rank)> found = [];
        foreach (ClrObject obj in heap.EnumerateObjects())
        {
            string? tn = obj.Type?.Name;
            if (tn is null || !tn.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            found.Add((obj, tn, NestRank(tn)));
        }
        rep.TargetsSeen = found.Count;
        rep.NestedSeen = found.Count(x => x.Rank > 0);
        rep.CompilerGeneratedSeen = found.Count(x => x.Rank == 2);
        found.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Obj.Address.CompareTo(b.Obj.Address));
        if (found.Count > EngineLimits.MaxReferrerTargets)
        {
            string m = $"类型名 \"{filter}\" 匹配到 {found.Count} 个对象（其中嵌套类型 {rep.NestedSeen} 个、编译器生成的 {rep.CompilerGeneratedSeen} 个），" +
                       $"只追前 {EngineLimits.MaxReferrerTargets} 个——先按 对象本体 → 嵌套 → 编译器生成 排，同档内按地址升序取；" +
                       "所以本体一定先追，被截掉的多半是嵌套类型";
            Trace.Warn(rep.Truncated, Trace.Referrer, m);
            found = found.GetRange(0, EngineLimits.MaxReferrerTargets);
        }

        List<ReferrerTarget> targets = [.. found.Select(t =>
        {
            // 数组不报 Size：ClrMD 4.2 的 ClrObject.Size 对引用数组实测给的是类型静态大小（6 元素的 Nest[] 报 24，
            // 不随长度变）。写 0 或 24 都是假数据，按四态让字段缺席。普通对象照报。
            long? size = null;
            if (!t.Obj.IsArray) { try { size = (long)t.Obj.Size; } catch { } }
            return new ReferrerTarget
            {
                Address = $"0x{t.Obj.Address:x}",
                Type = t.Type,
                Size = size,
                IsNested = t.Rank > 0,
                IsCompilerGenerated = t.Rank == 2,
            };
        })];
        Dictionary<ulong, ReferrerTarget> byAddr = [];
        // 用三参 Zip 而不是单参那个：单参返回元组的 Zip 要 net6+，net48 那一档编不过；三参这版从 .NET Framework 4 就有，
        // 元组靠 4.7.2 起内置的 ValueTuple，两档同一份写法。
        foreach ((ClrObject t, ReferrerTarget tr) in found.Select(x => x.Obj).Zip(targets, (o, r) => (o, r))) byAddr[t.Address] = tr;
        rep.Targets = targets;
        if (found.Count == 0)
        {
            rep.Notes.Add("这个类型名子串在堆上一个对象都没匹配到——**不等于没有这类对象**，也可能是名字写法不对或那一层已被回收");
            rep.ElapsedMs = sw.ElapsedMilliseconds;
            Trace.Warn(Trace.Referrer, "反查引用链：类型名 \"{Filter}\" 没匹配到任何对象", filter);
            return;
        }

        // ---- 2) 逐根走链 ----
        GCRoot gc = new(heap, found.Select(t => t.Obj.Address));
        bool timedOut = false, pathCapHit = false, aborted = false, allTargetsFull = false;
        int hopCutCount = 0;
        try
        {
            foreach ((ClrRoot root, GCRoot.ChainLink path) in gc.EnumerateRootPaths())
            {
                // 超时必须在每次枚举前判：没有根能到的目标不会走到"加链"那一步，
                // 只在加链后判等于给"没根的对象"不设时限——全堆根走完才回来。
                if (sw.ElapsedMilliseconds > EngineLimits.ReferrerTimeoutMs) { timedOut = true; break; }
                rep.PathsEnumerated++;
                // 实测 ClrMD 4.2：ChainLink 链的**头就是根直接持有的那个对象本身**（＝root.Object；强句柄/栈根/静态根都一样）。
                // 所以 addrs[0] 对应"根 → 这个对象"那一跳（上游给不出根侧的字段名），addrs[1..] 才是对象之间的边；
                // 把 addrs[0] 也当一跳，每条链开头就会多一条 from==to 的"自己指自己"假边＋假 edgeNote。
                List<ulong> addrs = [];
                bool hopCut = false;
                for (GCRoot.ChainLink? link = path; link is not null; link = link.Next)
                {
                    addrs.Add(link.Object);
                    if (addrs.Count - 1 > EngineLimits.MaxReferrerChainHops) { hopCut = true; break; }
                }
                if (addrs.Count == 0) continue;
                if (hopCut) { hopCutCount++; continue; }   // 超过跳数上限的链不报、但不归到"每条目标链数上限"上
                ulong lastAddr = addrs[addrs.Count - 1];
                if (!byAddr.TryGetValue(lastAddr, out ReferrerTarget? tr)) continue;

                if (tr.Paths.Count >= EngineLimits.MaxReferrerPathsPerTarget)
                {
                    pathCapHit = true;
                    // 每个目标都取够就收工——上游会继续枚举根，没必要为"还有没有别的链"把整堆走完。
                    // 注意这时**没有走完全部根**：rootsSwept 必须为 false（变量 allTargetsFull 负责），不能只说成"截断"。
                    if (targets.All(t => t.Paths.Count >= EngineLimits.MaxReferrerPathsPerTarget)) { allTargetsFull = true; break; }
                    continue;
                }
                tr.Paths.Add(BuildPath(heap, root, addrs));
                rep.PathsReported++;
            }
        }
        catch (Exception e)
        {
            aborted = true;   // 中途抛异常＝没有走完所有根，rootsSwept 不能是 true
            string m = $"反查引用链中途失败（{e.GetType().Name}: {e.Message}），已经报出的 {rep.PathsReported} 条照报，但**这不等于查完了**";
            rep.Notes.Add(m);
            Trace.Error(r.Warnings, Trace.Referrer, m);
            Trace.Unread(r, Trace.Referrer, "referrers");
        }

        // ---- 3) 收尾：把每条目标的"没到"这件事按四态说清楚 ----
        // rootsSwept 的字面意思是"所有 GC 根都走完了"：超时、抛异常、每个目标取满提前 break 三种都不算走完。
        bool sweptAll = !timedOut && !aborted && !allTargetsFull;
        rep.RootsSwept = sweptAll;
        foreach (ReferrerTarget tr in targets)
            tr.RootsSwept = sweptAll;
        if (timedOut)
        {
            string m = $"反查引用链超时（>{EngineLimits.ReferrerTimeoutMs / 1000} s）：枚举到 {rep.PathsEnumerated} 条、只报了 {rep.PathsReported} 条；**没报出来的对象不能当成没有根**";
            rep.Truncated.Add(m);
            Trace.Warn(r.Warnings, Trace.Referrer, m);
            Trace.Unread(r, Trace.Referrer, "referrers");
        }
        if (allTargetsFull)
            rep.Notes.Add($"每个目标都已取到 {EngineLimits.MaxReferrerPathsPerTarget} 条链，枚举提前停止、没有走完全部 GC 根——" +
                          "每个目标都有链，rootsSwept=false 在这里只表示没扫完（不能拿它反推别的对象没根）");
        if (pathCapHit)
        {
            string m = $"每条目标最多报 {EngineLimits.MaxReferrerPathsPerTarget} 条链（枚举到 {rep.PathsEnumerated} 条、报出 {rep.PathsReported} 条）；一个对象有多条根时，根顺序跨次运行不保证一致，所以被截掉的那部分下次可能换成别的链";
            Trace.Warn(rep.Truncated, Trace.Referrer, m);
        }
        if (hopCutCount > 0)
        {
            string m = $"{hopCutCount} 条链超过 {EngineLimits.MaxReferrerChainHops} 跳，未报出（长链多是绕静态/缓存容器的远路，不代表没有更近的根，但这条没验到）";
            rep.Truncated.Add(m);
            Trace.Warn(r.Warnings, Trace.Referrer, m);
        }
        rep.Notes.Add("链上 edge 是父对象指向子对象的那条边（字段名或数组元素偏移）；edge 缺席＝这条边没认出来，原因在 edgeNote");
        rep.Notes.Add("hops[0].from 是根直接持有的那个对象（根类型见 rootType）；\"根 → 它\"这一跳上游给不出字段名，不算在 hops 里");
        rep.Notes.Add("DFS 找到的不保证是最短链，所以下面按跳数少的排在前面——看链先从第一条看");
        rep.Notes.Add("类型名带 \"+\" 的是嵌套类型（isNested=true），带 \"<>\" 的是编译器生成的（isCompilerGenerated=true，" +
                      "如 lambda 的静态单例 Outer+<>c、闭包 Outer+<>c__DisplayClass1；这一档也计入 nestedSeen）——" +
                      "这类目标被指着不等于它外层那个窗体/控件被扣住；要看本体就只认 isNested=false 的目标。" +
                      "⚠ 判据是\"名字里有没有这两个串\"，所以类型实参里带了嵌套类型的容器（List<Outer+Nest>）也会被标成嵌套——" +
                      "它本来也不是本体，排在后面正合适，但别说它是 Outer 的嵌套类");

        // 先按跳数（短链才是能拿去改代码的那条）、再按文本：两发才可比对
        foreach (ReferrerTarget tr in targets)
            tr.Paths.Sort((x, y) => x.Hops.Count != y.Hops.Count ? x.Hops.Count.CompareTo(y.Hops.Count)
                                                                 : string.CompareOrdinal(Shape(x), Shape(y)));

        rep.ElapsedMs = sw.ElapsedMilliseconds;
        int withRoot = targets.Count(t => t.Paths.Count > 0);
        Trace.Info(Trace.Referrer, "反查引用链 类型={Filter} 匹配={Seen} 追了={Traced} 枚举链={Enum} 报出链={Rep} 有根的对象={WithRoot} 用时={Ms}ms",
            filter, rep.TargetsSeen, targets.Count, rep.PathsEnumerated, rep.PathsReported, withRoot, rep.ElapsedMs);
    }

    /// <summary>0＝类型名不含 "+"（对象本体）；1＝嵌套类型；2＝编译器生成的嵌套类型（名字含 "&lt;&gt;"）。
    /// 用 IndexOf 而不是 <c>Contains(char, StringComparison)</c>：Core 还计划加 net48 目标，那档没有这个重载。</summary>
    private static int NestRank(string typeName) =>
        typeName.IndexOf('+') < 0 ? 0
        : typeName.IndexOf("<>", StringComparison.Ordinal) >= 0 ? 2 : 1;

    /// <summary>把一条 GCRoot 链拼成可报的链：addrs[0] 是根直接持有的对象（＝root.Object），addrs[1..] 才是要反推的边。
    /// "根 → addrs[0]"这一跳上游给不出字段名，不占 hops；hops[i] 是 addrs[i] → addrs[i+1]。</summary>
    private static ReferrerPath BuildPath(ClrHeap heap, ClrRoot root, List<ulong> addrs)
    {
        ReferrerPath p = new()
        {
            RootKind = root.RootKind.ToString(),
            IsPinned = root.IsPinned,
            IsInterior = root.IsInterior,
            RootAddress = $"0x{root.Address:x}",
            RootType = root.Object.Type?.Name,
        };
        ulong from = addrs[0];
        string? fromType = root.Object.Type?.Name;
        for (int i = 1; i < addrs.Count; i++)
        {
            ulong to = addrs[i];
            (string? edge, string? note) = EdgeOf(heap, from, to);
            p.Hops.Add(new ReferrerHop { From = $"0x{from:x}", FromType = fromType, To = $"0x{to:x}", Edge = edge, EdgeNote = note });
            from = to;
            fromType = SafeTypeName(heap, to);
        }
        return p;
    }

    /// <summary>父对象 → 子对象这条边到底叫什么。认不出来就明说原因，绝不留空当作"没有字段"。</summary>
    private static (string? Edge, string? Note) EdgeOf(ClrHeap heap, ulong parent, ulong child)
    {
        ClrObject po;
        try { po = heap.GetObject(parent); } catch (Exception e) { return (null, $"父对象读不出（{e.GetType().Name}）"); }
        if (po.IsNull || po.Type is null) return (null, "父对象地址无效或类型读不出");
        List<string> labels = [];
        try
        {
            foreach (ClrReference cf in po.EnumerateReferencesWithFields(carefully: true, considerDependantHandles: true))
            {
                if (cf.Object.Address != child) continue;
                labels.Add(cf.IsField && cf.Field is not null ? $"字段 {cf.Field.Name}"
                           : cf.IsArrayElement ? $"数组元素 +0x{cf.Offset:x}"
                           : cf.IsDependentHandle ? "依赖句柄"
                           : "引用（无字段信息）");
                if (labels.Count >= EngineLimits.MaxReferrerEdgeLabels) break;
            }
        }
        catch (Exception e) { return (null, $"读父对象 {po.Type.Name} 的引用集时失败（{e.GetType().Name}）"); }
        if (labels.Count == 0) return (null, $"扫过父对象 {po.Type.Name} 的全部引用没碰到这个地址（对象可能被并发改写过）");
        return (string.Join(" | ", labels), null);
    }

    private static string? SafeTypeName(ClrHeap heap, ulong addr)
    {
        try { return heap.GetObject(addr).Type?.Name; } catch { return null; }
    }

    /// <summary>把一条链压成可排序、也给人一眼看的文本：根种类｜根地址｜根对象类型｜每跳的边。
    /// 根地址必须进排序键：同一种根（比如两个栈槽）直接持有同一个对象时 hops 全空，不加地址就分不出先后、两发顺序不稳。</summary>
    private static string Shape(ReferrerPath p)
    {
        string hops = string.Join(" -> ", p.Hops.Select(h => h.Edge is null ? "?->" + h.To : h.Edge + "->" + h.To));
        return $"{p.RootKind}|{p.RootAddress}|{p.RootType}|{hops}";
    }
}
