using Microsoft.Diagnostics.Runtime;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 通用数据源解析：给一个控件对象，回答「它的行集合到底在哪、以什么形状在」——
/// 网格、列表框、组合框共用同一条链，因为 DevExpress 在 4.8 活进程上实测都收敛到
/// <c>DevExpress.Data.DataControllerBase.listSource</c>（IList），跟控件类型无关。
///
/// 为什么不写死一条路：同一个字段在不同现场装的东西不一样——DataTable、DataView（**带 RowFilter，
/// 界面只是子集**）、DataSet＋DataMember、BindingList、自定义对象列表都见过。
/// 按序尝试、命中即停，并把**走过的路径**与**没走通的原因**一起交出去：
/// 本仓库的硬纪律是"绝不让没读到伪装成空"，所以下面每一个 Kind 都是一种可区分的结局。
/// 字段名一律走 <see cref="ClrLayout"/> 的候选名数组并回显 <c>_meta.values.fields</c>——
/// 2026.x 源码树的名字与 4.8 实测一致，但那只证明了这一个版本，不能当唯一档写死。
/// </summary>
internal static class DataSourceResolver
{
    /// <summary>一次解析的结果。Table 是可复用现有表读法的 DataTable（解析不到就是 default）。</summary>
    internal readonly struct Resolution
    {
        public readonly ClrObject Table;
        /// <summary>结局：dataTable／dataView／dataSetTable／listSource／lazyList／nullListSource／
        /// typeSource／objectList／unresolved</summary>
        public readonly string Kind;
        /// <summary>走过的路径，例：<c>dataSource→table</c>、<c>dataController→listSource</c></summary>
        public readonly string Via;
        /// <summary>需要使用者知道的事：RowFilter 在场、DataMember 没命中表、WeakReference 解包……</summary>
        public readonly string? Note;

        public Resolution(ClrObject table, string kind, string via, string? note = null)
        { Table = table; Kind = kind; Via = via; Note = note; }

        public bool HasTable => !Table.IsNull && Table.Type?.Name == "System.Data.DataTable";
        public bool Ok => HasTable || Kind is "listSource" or "objectList";
    }

    public static Resolution Resolve(ClrLayout lay, ClrObject control)
    {
        // 1) 控件明面上的 dataSource（DevExpress 与 WinForms 的网格/列表控件同名不同类）
        string via = "";
        ClrObject src = default;
        if (lay.Find(ClrLayout.Slot.GridSource, control.Type) is ClrInstanceField dsF)
        {
            string dsName = dsF.Name ?? "数据源字段";   // ClrMD 的 Name 可空，进契约前先兜住
            try { src = dsF.ReadObject(control.Address, false); }
            catch (Exception e) { return new(default, "unresolved", dsName, $"{dsName} 读不出:{e.GetType().Name}"); }
            via = dsName;
        }

        // WeakReference：属性 getter 会替调用方解包，按字段读不会——不解包就会把"引用对象"当数据源。
        if (!src.IsNull && src.Type?.Name == "System.WeakReference")
        {
            ClrObject t = lay.Find(ClrLayout.Slot.WeakTarget, src.Type) is ClrInstanceField wtF
                ? SafeObject(wtF, src) : default;
            if (t.IsNull) return new(default, "unresolved", via + "→_target", "dataSource 是 WeakReference 且已断或读不出");
            src = t;
            via += "→_target";
        }

        string dataMember = lay.ReadString(lay.Find(ClrLayout.Slot.DataMember, control.Type), control) ?? "";

        // 1.5) 数据源藏在包装对象里的形状（WinForms 的 DataGridView 在 modern .NET 就是这样：
        //      control → dataConnection → dataSource，4.8/net10 都实测过这条）
        if (src.IsNull && lay.Find(ClrLayout.Slot.GridWrap, control.Type) is ClrInstanceField wrapF)
        {
            ClrObject wrap = SafeObject(wrapF, control);
            string wrapName = wrapF.Name ?? "包装字段";
            if (!wrap.IsNull && lay.Find(ClrLayout.Slot.GridSource, wrap.Type) is ClrInstanceField innerF)
            {
                src = SafeObject(innerF, wrap);
                via = wrapName + "→" + (innerF.Name ?? "数据源字段");
            }
            else if (!wrap.IsNull)
                return new(default, "unresolved", wrapName,
                    $"{wrap.Type?.Name ?? "(类型读不出)"} 里没有数据源字段（真实字段：{ClrLayout.FieldNames(wrap.Type, 20)}）");
        }

        // 2) 直接就是数据形状
        Resolution direct = Classify(lay, src, via, dataMember);
        if (direct.Kind != "unresolved") return direct;

        // 3) 控件上没有数据源，退到控制器的 listSource——这是 DevExpress 各类控件的公共落点
        foreach (ClrLayout.Slot wrap in new[] { ClrLayout.Slot.DataController })
        {
            if (lay.Find(wrap, control.Type) is not ClrInstanceField ctlF) continue;
            string ctlName = ctlF.Name ?? "控制器字段";
            ClrObject ctl = SafeObject(ctlF, control);
            if (ctl.IsNull) { return new(default, "unresolved", ctlName, $"{ctlName} 为空（视图还没建起来）"); }
            via = ctlName;
            if (lay.Find(ClrLayout.Slot.ListSource, ctl.Type) is not ClrInstanceField lsF)
                return new(default, "unresolved", via, $"{ctl.Type?.Name ?? "(类型读不出)"} 的基类链上没有 listSource 这一档（布局没见过，别当没有行）");
            ClrObject ls = SafeObject(lsF, ctl);
            via += "→" + lsF.Name;
            if (ls.IsNull)
            {
                // 雷 A：BindingContext 缺失时 DX 把 listSource 直接置 null，而界面上行是照常有地——
                // 尤其 dump 与"句柄未创建的活控件"必然这样。绝不能报"表空"。
                ClrObject cm = SafeFirst(ctl, lay, ClrLayout.Slot.CurrencyManager);
                string why = cm.IsNull ? "且 currencyManager 也为空＝BindingContext 缺失（dump 或控件未创建句柄时必然），不代表没有行"
                                       : "currencyManager 在场却没有行集合，可能是真没数据";
                return new(default, "nullListSource", via, why);
            }
            Resolution r = Classify(lay, ls, via, dataMember);
            if (r.Kind != "unresolved") return r;

            // 4) DX 自己的两种懒包装：list/array 初值是 null，靠随机访问才物化
            string tn = ls.Type?.Name ?? "";
            if (tn.EndsWith("ListIEnumerable", StringComparison.Ordinal) || tn.EndsWith("ListIDictionary", StringComparison.Ordinal))
            {
                ClrObject inner = SafeFirst(ls, lay, ClrLayout.Slot.LazyList, ClrLayout.Slot.LazyArray);
                string note = inner.IsNull
                    ? "包装列表还没被随机访问过（懒物化没触发），堆上没有物化行集——这不是空表"
                    : "包装列表已物化";
                return new(default, "lazyList", via + "→" + tn, note);
            }
            // 5) 自定义对象列表：有行，但"列"不在堆上现成躺着，得按 fieldName 反查 T 的字段（本档不做）
            int cnt = CountOf(lay, ls);
            string listNote = cnt >= 0
                ? $"行集合类型 {tn}；这一档不读对象列表的字段值，只报形状与条数（读到 {cnt} 条）"
                : $"行集合类型 {tn}；这一档不读对象列表的字段值，条数也读不出（不是 0 行）";
            return new(default, "objectList", via + "→" + tn, listNote);
        }
        return new(default, "unresolved",
            via.Length == 0 ? "(没有数据源字段，也没有控制器字段)" : direct.Via + "；也没有控制器字段可退",
            direct.Note);
    }

    /// <summary>把一个"数据源对象"归成可区分的几种形状。</summary>
    private static Resolution Classify(ClrLayout lay, ClrObject src, string via, string dataMember)
    {
        if (src.IsNull) return new(default, "unresolved", via, null);
        string tn = src.Type?.Name ?? "";

        if (tn == "System.Data.DataTable")
            return new(src, "dataTable", via, null);

        if (tn == "System.Data.DataView")
        {
            ClrObject table = SafeFirst(src, lay, ClrLayout.Slot.DataViewTable);
            string sort = lay.ReadString(lay.Find(ClrLayout.Slot.DataViewSort, src.Type), src) ?? "";
            // DataView._rowFilter 是 System.Data.IFilter 对象（不是字符串），非空就说明过滤生效；
            // 字符串形式的表达式在 _delayedRowFilter，本档只报"设了 RowFilter"。
            bool filtered = !SafeFirst(src, lay, ClrLayout.Slot.DataViewFilter).IsNull;
            string note = "行集合是 DataView"
                + (filtered ? "，且设了 RowFilter：DataTable 是全量、界面只是过滤后的子集，两边行数会不一样" : "，未见 RowFilter")
                + (sort.Length > 0 ? $"；Sort=\"{sort}\"" : "");
            return new(table, table.IsNull ? "unresolved" : "dataView", via + "→" + "table", note);
        }

        if (tn == "System.Data.DataSet")
        {
            List<ClrObject> tables = lay.CollectionOf(SafeFirst(src, lay, ClrLayout.Slot.DataSetTables));
            if (tables.Count == 0)
                return new(default, "unresolved", via + "→tables", "DataSet 里一张表都没读到");
            if (dataMember.Length > 0)
            {
                foreach (ClrObject t in tables)
                    if ((lay.ReadString(lay.Find(ClrLayout.Slot.TableName, t.Type), t) ?? "") == dataMember)
                        return new(t, "dataSetTable", via + $"→tables[{dataMember}]", null);
                // 雷：ds.Tables[写错的名字] 返回 null 且不抛异常——"DataMember 写错"与"表本来就空"在源侧长得一样
                string all = string.Join(",", tables.Select(t => lay.ReadString(lay.Find(ClrLayout.Slot.TableName, t.Type), t) ?? "(无名)"));
                return new(default, "unresolved", via + $"→tables[{dataMember}]",
                    $"DataMember=\"{dataMember}\" 在 DataSet 里没有同名表（现有：{all}）——写错名字与空表在源侧无法区分");
            }
            return new(tables[0], "dataSetTable", via + "→tables[0]", "DataMember 为空，按源侧语义取第一张表");
        }

        if (tn == "System.Type" || src.Type?.Name == "System.RuntimeType")
            return new(default, "typeSource", via, "数据源是一个 Type：源侧会现造一个全新的空 List<T>，这是假空表，别当查询结果");

        // 裸 List<T>/数组/其它带计数的列表：有行是事实，但"列"不在这堆上现成躺着——
        // 报形状与条数（objectList），比笼统说"认不出"有用，也比假装读到了强。
        int count = CountOf(lay, src);
        if (count >= 0)
            return new(default, "objectList", via + "→" + tn,
                $"行集合类型 {tn}，读到 {count} 条；这一档不读对象列表的字段值（要按列名反查元素类型的字段）");
        return new(default, "unresolved", via + "→" + tn, "不是 DataTable/DataView/DataSet/Type，也没读出条数");
    }

    private static ClrObject SafeObject(ClrInstanceField f, ClrObject o)
    {
        try { return f.ReadObject(o.Address, false); } catch { return default; }
    }

    /// <summary>按槽位顺序取第一个非空对象字段（用于"同一个东西在不同框架叫不同名字"的场合）。</summary>
    private static ClrObject SafeFirst(ClrObject o, ClrLayout lay, params ClrLayout.Slot[] slots)
    {
        foreach (ClrLayout.Slot s in slots)
            if (lay.Find(s, o.Type) is ClrInstanceField f)
            {
                ClrObject v = SafeObject(f, o);
                if (!v.IsNull) return v;
            }
        return default;
    }

    private static int CountOf(ClrLayout lay, ClrObject list)
    {
        if (list.IsNull) return -1;
        if (list.IsArray) return list.AsArray().Length;
        if (lay.Find(ClrLayout.Slot.ListSize, list.Type) is ClrInstanceField sz)
        {
            try { return sz.Read<int>(list.Address, false); } catch { }
        }
        // List<T>/ArrayList/BindingList 这类本体可能只暴露 _items/_list：认得出集合字段时
        // 元素数就是计数——0 个元素是"确实是空"，不能因为 0 就被当成读不出条数。
        if (lay.Find(ClrLayout.Slot.ColList, list.Type) is not null
            || lay.Find(ClrLayout.Slot.ListItems, list.Type) is not null)
            return lay.CollectionOf(list).Count;
        return -1;   // 读不到条数就是读不到，不给 0
    }
}
