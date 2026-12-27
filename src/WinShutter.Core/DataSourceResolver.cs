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
    /// <summary>绑定中间人：它既不是表也不是列表，控件绑它时不解这一层就只能报成"有 N 条"、看不到表数据。</summary>
    private const string BindingSourceType = "System.Windows.Forms.BindingSource";
    /// <summary>BindingSource 可以套 BindingSource（级联绑定），给个 hops 上限防自引用把解析拖住。</summary>
    private const int MaxBindingSourceHops = 3;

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

        /// <summary>解出来的是不是**一张表——含 typed DataSet 的派生表**。判型口径只有 <see cref="ClrLayout.AdoOf"/> 一处；
        /// 要传 ClrLayout 是因为派生判断得沿基类链走，而那条链的缓存挂在本次采集上。</summary>
        public bool HasTable(ClrLayout lay) => !Table.IsNull && lay.AdoOf(Table.Type).Table;
        /// <summary>todo(claude): 这一档**目前没有调用方**（"要不要出表"用的是 <see cref="HasTable"/>，其余结局走注记）。
        /// 2026-12-25 改派生判断时为了不改语义，只把签名带上 ClrLayout，没有顺手删——要删请单独立项。</summary>
        public bool Ok(ClrLayout lay) => HasTable(lay) || Kind is "listSource" or "objectList";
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

        // 1.6) BindingSource 解包：现场凡是用它绑表的控件，不跳这一层就只会掉进 objectList——
        //      条数报得出、表数据看不见。它的 dataMember 只在控件自己没写 DataMember 时采用（源侧语义也是如此）。
        for (int hop = 0; hop < MaxBindingSourceHops && !src.IsNull && src.Type?.Name == BindingSourceType; hop++)
        {
            ClrObject inner = default; string edge = "";
            if (lay.Find(ClrLayout.Slot.GridSource, src.Type) is ClrInstanceField bsDsF)
            { inner = SafeObject(bsDsF, src); edge = bsDsF.Name ?? "dataSource"; }
            if (inner.IsNull && lay.Find(ClrLayout.Slot.ColList, src.Type) is ClrInstanceField bsInF)
            { inner = SafeObject(bsInF, src); edge = bsInF.Name ?? "_innerList"; }   // 两档 BindingSource 都叫 _innerList
            if (inner.IsNull) break;   // 解不出下一层就交给 Classify 说"没认出来"，不在这里编一条"绑定没建立"
            if (dataMember.Length == 0) dataMember = lay.ReadString(lay.Find(ClrLayout.Slot.DataMember, src.Type), src) ?? "";
            src = inner;
            via += "→BindingSource." + edge;
        }

        // 2) 直接就是数据形状
        Resolution direct = Classify(lay, src, via, dataMember);
        if (direct.Kind != "unresolved") return direct;

        // 3) 控件上没有数据源，退到控制器的 listSource——这是 DevExpress 各类控件的公共落点。
        //    载体按 自己 → 主视图 排：列表框/TreeList 的适配器挂在控件自身（dataAdapter），
        //    而 GridControl 的 dataController 声明在 BaseView 上，必须经 mainView 这一跳才到得了
        //    （DevExpress 25.2 程序集元数据钉名；现网 dataSource 直连时这个洞不暴露，异形源才露）。
        //    失败分两类，不能混：
        //    - **软失败**：载体字段本身为空（视图/适配器还没建）。DX 列表框未绑定时 dataAdapter 可能就是空，
        //      而手工加的项在自有集合里 → 可以先让自有条目说话。
        //    - **硬失败**：控制器在但读不出行（listSource 为空，或控制器类型链上根本没有 listSource 这一档）。
        //      它的原话是"可能有你看不到的行"（BindingContext 缺失／布局没见过），而自有条目报的是"确实 0 条"——
        //      拿后者盖掉前者就是假 0（dump 里的 DX 列表框：dataAdapter 在、listSource 空、items 空）。
        //      所以硬失败必须在自有条目之前直接返回。
        Resolution? softFail = null, hardFail = null;
        foreach ((ClrObject holder, string holderVia) in ControllerCarriers(lay, control))
        {
            if (lay.Find(ClrLayout.Slot.DataController, holder.Type) is not ClrInstanceField ctlF) continue;
            string ctlName = ctlF.Name ?? "控制器字段";
            ClrObject ctl = SafeObject(ctlF, holder);
            if (ctl.IsNull)
            {
                softFail ??= new(default, "unresolved", Join(holderVia, ctlName), $"{ctlName} 为空（视图还没建起来）");
                continue;
            }
            string ctlVia = Join(holderVia, ctlName);
            if (lay.Find(ClrLayout.Slot.ListSource, ctl.Type) is not ClrInstanceField lsF)
            {
                hardFail ??= new(default, "unresolved", ctlVia, $"{ctl.Type?.Name ?? "(类型读不出)"} 的基类链上没有 listSource 这一档（布局没见过，别当没有行）");
                continue;
            }
            ClrObject ls = SafeObject(lsF, ctl);
            ctlVia += "→" + lsF.Name;
            if (ls.IsNull)
            {
                // 雷 A：BindingContext 缺失时 DX 把 listSource 直接置 null，而界面上行是照常有地——
                // 尤其 dump 与"句柄未创建的活控件"必然这样。绝不能报"表空"。
                // ⚠ currencyManager 这一档必须分**三态**。旧写法用 SafeFirst，把"这条类型链上根本没有这个字段"
                //   与"字段在、值确实为空"折成同一个 IsNull，于是 2026-12-25 现网那一发
                //   （fields.currencymanager=["(未命中)"]）被报成"currencyManager 也为空＝BindingContext 缺失"——
                //   那是拿**没读到**当**确认为空**，正是本仓库四态纪律反复踩的那类坑。现在按三态各说各话。
                //   2026-12-27 现场真 4.8 活进程 FieldProbe 钉死：装的那版就声明在控制器类型上、名字正是候选名单第一条
                //   `currencyManager`（旁边是 bindingContext／listSource）⇒ 不必再加候选名。纪律保留：别凭命名习惯猜。
                ClrInstanceField? cmF = lay.Find(ClrLayout.Slot.CurrencyManager, ctl.Type);
                string why = cmF is null
                    ? "控制器在、行集合为空；但 " + (ctl.Type?.Name ?? "(类型读不出)") +
                      " 的基类链上没有 currencyManager 这一档，**这一发没能据此判断 BindingContext**，不代表没有行"
                    : SafeObject(cmF, ctl).IsNull
                        ? "且 currencyManager 也为空＝BindingContext 缺失（dump 或控件未创建句柄时必然），不代表没有行"
                        : "currencyManager 在场却没有行集合，可能是真没数据";
                hardFail ??= new(default, "nullListSource", ctlVia, why);
                continue;
            }
            Resolution r = Classify(lay, ls, ctlVia, dataMember);
            if (r.Kind != "unresolved") return r;

            // 4) DX 自己的两种懒包装：list/array 初值是 null，靠随机访问才物化
            string tn = ls.Type?.Name ?? "";
            if (tn.EndsWith("ListIEnumerable", StringComparison.Ordinal) || tn.EndsWith("ListIDictionary", StringComparison.Ordinal))
            {
                ClrObject inner = SafeFirst(ls, lay, ClrLayout.Slot.LazyList, ClrLayout.Slot.LazyArray);
                string note = inner.IsNull
                    ? "包装列表还没被随机访问过（懒物化没触发），堆上没有物化行集——这不是空表"
                    : "包装列表已物化";
                return new(default, "lazyList", ctlVia + "→" + tn, note);
            }
            // 5) 自定义对象列表：有行，但"列"不在堆上现成躺着，得按 fieldName 反查 T 的字段（本档不做）
            (int cnt, bool exact) = CountOf(lay, ls);
            return new(default, "objectList", ctlVia + "→" + tn,
                $"行集合类型 {tn}；这一档不读对象列表的字段值，只报形状与条数：{CountText(cnt, exact)}");
        }

        // 硬失败先说话：控制器已存在却读不出行时，自有条目"0 条"不能盖过"可能有看不见的行"
        if (hardFail.HasValue) return hardFail.Value;

        // 6) 控件自有的条目集合：下拉框、列表框、ListView、TreeList 不绑数据源时，行就躺在这条链上
        //    （手工 Add 进去的项、TreeList 自建的节点）。这与对象列表同一档：有 N 条是事实，
        //    但"列"不是堆上现成的表；计数与它们共用 CollectionOf 那一条下降路，没开新特例。
        //    **只在控件确实没有数据源（src 为空）时才走**：绑定对象存在却没认出来时（DataMember 写错、
        //    未知数据源），若掉进这一档会把"绑定坏了"报成"自有条目 0 条"，等于把失败原因吞掉。
        if (src.IsNull && lay.Find(ClrLayout.Slot.OwnItems, control.Type) is ClrInstanceField ownF)
        {
            ClrObject own = SafeObject(ownF, control);
            string ownVia = ownF.Name ?? "自有条目集合";
            string what = "控件自有的条目集合（非数据源）";
            // 自带的条数字段排最前（靶 listViewOwn 实测命中 _itemCount，12 条）：ComboBox 走的是集合本体那条，
            // 所以两条都得留着；顺序是"字段 → 集合 → 集合字段为空才算 0 条"。
            if (lay.Find(ClrLayout.Slot.OwnCount, control.Type) is ClrInstanceField cntF)
            {
                try
                {
                    int n = cntF.Read<int>(control.Address, false);
                    return new(default, "objectList", ownVia + "→" + (cntF.Name ?? "条数字段"),
                        $"{what}：按控件自带的 {cntF.Name} 读到 {n} 条");
                }
                catch { }
            }
            if (own.IsNull)
                return new(default, "objectList", ownVia,
                    "控件自有的条目集合（非数据源）字段为空＝界面上确实没有条目：读到 0 条");
            (int ownCnt, bool ownExact) = CountOf(lay, own);
            return new(default, "objectList", ownVia + "→" + (own.Type?.Name ?? "?"),
                $"{what}，类型 {own.Type?.Name ?? "?"}：{CountText(ownCnt, ownExact)}");
        }

        if (softFail.HasValue) return softFail.Value;
        return new(default, "unresolved",
            via.Length == 0 ? "(没有数据源字段，也没有控制器字段)" : direct.Via + (src.IsNull ? "；也没有控制器字段与自有条目集合可退" : "；也没有控制器字段可退"),
            direct.Note);
    }

    /// <summary>控制器可能挂在哪儿：控件自己身上（DX 列表框的 dataAdapter、TreeList 的适配器），
    /// 或者要经主视图一跳（GridControl 的 dataController 声明在 BaseView 上）。顺序固定，两发才可比对。</summary>
    private static List<(ClrObject Obj, string Via)> ControllerCarriers(ClrLayout lay, ClrObject control)
    {
        List<(ClrObject Obj, string Via)> carriers = [(control, "")];
        if (lay.Find(ClrLayout.Slot.MainView, control.Type) is ClrInstanceField mvF)
        {
            ClrObject view = SafeObject(mvF, control);
            // 主视图为空不报"没行"：视图还没建起来时下面那层本来就摸不到，交给后面的自有条目集合或 unresolved 说清楚
            if (!view.IsNull) carriers.Add((view, mvF.Name ?? "mainView"));
        }
        return carriers;
    }

    private static string Join(string a, string b) => a.Length == 0 ? b : a + "→" + b;

    /// <summary>条数怎么说：<b>exact=false 时说「≥N」</b>——N 只是这一档数到的位置，把它当成条数就是凭空造数。
    /// 读不出也不是 0："条数读不出"与"确实是 0 条"对使用者是两回事。</summary>
    private static string CountText(int count, bool exact) => count < 0
        ? "条数读不出（不是 0 行）"
        : exact ? $"读到 {count} 条" : $"读到 ≥{count} 条（数到 {EngineLimits.MaxListElements} 就停了，实际更多）";

    /// <summary>把一个"数据源对象"归成可区分的几种形状。</summary>
    private static Resolution Classify(ClrLayout lay, ClrObject src, string via, string dataMember)
    {
        if (src.IsNull) return new(default, "unresolved", via, null);
        string tn = src.Type?.Name ?? "";
        // ADO 那四类一律**认派生**：typed DataSet 的 `XxxDataTable`／`XxxDataRow`／`Xxx` 本体都从这里过。
        // 判型口径集中在 ClrLayout.AdoOf 一处，别在这里再写一遍全名相等（那正是当初认不出的原因）
        ClrLayout.AdoKinds ado = lay.AdoOf(src.Type);

        if (ado.Table)
            return new(src, "dataTable", via, null);

        if (ado.View)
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

        if (ado.Set)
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
        (int count, bool countExact) = CountOf(lay, src);
        if (count >= 0)
            return new(default, "objectList", via + "→" + tn,
                $"行集合类型 {tn}，{CountText(count, countExact)}；这一档不读对象列表的字段值（要按列名反查元素类型的字段）");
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

    /// <summary>数条数，四步按代价从低到高：①数组长度 ②集合自带的计数字段 ③往集合本体降一层再走①②
    /// （ComboBox.ObjectCollection→_innerList(List&lt;Entry&gt;)._size、ListBox.ObjectCollection→ItemArray 的计数、
    /// TreeListNodes→nodesCore._size、ListView._listViewItems._size）
    /// ④四步都不中才逐个元素数，**数到 MaxListElements 就停并按「≥」报**——旧写法在这里借了列上限（300），
    /// 于是 305 条的下拉框被报成 300 条；列上限管的是列，不该管条数。
    /// ⚠ ②必须走在③之前、且候选名要收全：**降到条目数组后①只会看到容量**（4.8 的 ItemArray.entries 长度＝容量、
    /// 计数在 count），少收一个名字就是把"256 个空位"报成"256 条"。
    /// 0 与读不出是两件事：①②③拿到 0 就是"确实是空"，只有四步全落空才返回 -1。</summary>
    private static (int Count, bool Exact) CountOf(ClrLayout lay, ClrObject list, int depth = 0)
    {
        if (list.IsNull) return (-1, false);
        if (list.IsArray) return (list.AsArray().Length, true);
        if (lay.Find(ClrLayout.Slot.ListSize, list.Type) is ClrInstanceField sz)
        {
            // 计数字段先于本体数组：List&lt;T&gt;._items 是带空位的容量数组，长度会比 _size 大，按它数就多报
            try { return (sz.Read<int>(list.Address, false), true); } catch { }
        }
        if (depth < 2)
            foreach (ClrLayout.Slot slot in new[] { ClrLayout.Slot.ColList, ClrLayout.Slot.ListItems })
            {
                if (lay.Find(slot, list.Type) is not ClrInstanceField f) continue;
                ClrObject inner = SafeObject(f, list);
                if (inner.IsNull) continue;
                (int c, bool ex) = CountOf(lay, inner, depth + 1);
                if (c >= 0) return (c, ex);
            }
        List<ClrObject> elements = lay.CollectionOf(list, EngineLimits.MaxListElements);
        if (elements.Count == 0) return (-1, false);   // 连元素都取不到＝读不出，不给 0
        return (elements.Count, elements.Count < EngineLimits.MaxListElements);
    }
}
