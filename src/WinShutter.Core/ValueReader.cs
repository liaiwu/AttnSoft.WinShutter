using Microsoft.Diagnostics.Runtime;
using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 值层：从托管堆上读**编辑器控件的值**与**网格背后的数据表**。只读，不碰目标状态。
///
/// 为什么值只能这么读（两条都是实测得出的，不是设计偏好）：
/// - 编辑器的值不走窗口文本（DevExpress 基本不响应 WM_GETTEXT），UIA 的 ValuePattern 给的是**显示文本**
///   （日期格实测回读带 12:00，托管值是 00:00），所以读值以托管的 fEditValue 为准。
/// - 网格单元格的值**不在**任何编辑器里：未进编辑态就没有编辑器实例，值只在数据源那张 DataTable 的行里。
///   归属必须由网格自己的 DataSource 字段指认——同一进程里常同时躺着多张表，靠"堆上按行数猜"必错。
///
/// 一次堆枚举同时捞三样：编辑器、网格（连同它的数据源地址）、DataRow（按 _table 归组）。
/// 归组不要求表先被扫到，所以不需要旧探针那两趟堆。
/// </summary>
internal static class ValueReader
{
    private const string WinFormsControl = "System.Windows.Forms.Control";

    /// <summary>认这两类网格：DevExpress 的（现网目标的形状，4.8/net8 实测从 dataSource 字段直达数据源）
    /// 与 WinForms 自带的 DataGridView（本仓库靶子的形状，net10 实测中间多一层 DataConnection 包装）。</summary>
    private static readonly string[] GridBases =
    [
        "DevExpress.XtraGrid.GridControl",
        "System.Windows.Forms.DataGridView",
    ];

    public static void Collect(ClrRuntime rt, CaptureOptions o, CaptureReport r)
    {
        ClrLayout lay = new();
        ValuesMeta vm = new();
        Dictionary<ulong, string> tables = [];                 // DataTable 地址 → 表名
        Dictionary<ulong, HashSet<int>> records = [];          // DataTable 地址 → 堆上 DataRow 的 record 号
        Dictionary<ulong, List<string>> owners = [];           // DataTable 地址 → 指向它的网格
        Dictionary<ulong, string> vias = [];                   // DataTable 地址 → 解析路径
        Dictionary<ulong, List<string>> srcNotes = [];          // DataTable 地址 → 解析时发现的注意事项
        List<(string Label, ulong Source, string Path, string? Note)> grids = [];
        List<EditorInfo> editors = [];
        ClrType? sampleControl = null;
        bool warnedLayout = false;   // 每种"布局不认识"的事一发只响一次（不能是 static：MCP host 会连着采好几发）

        foreach (ClrObject obj in rt.Heap.EnumerateObjects())
        {
            ClrType? t = obj.Type;
            string? tn = t?.Name;
            if (t is null || tn is null) continue;

            if (lay.DerivesFrom(t, WinFormsControl))
            {
                vm.ControlsScanned++;
                sampleControl ??= t;

                if (GridBases.Any(g => lay.DerivesFrom(t, g)))
                {
                    vm.GridsFound++;
                    // 通用解析，不再假设"DataSource 本身就是 DataTable"：4.8 活进程实测行集合是 DataView 包着表，
                    // 也可能是 DataSet＋DataMember、BindingList，或 DX 的懒物化包装——形状不同、能不能给行也不同，
                    // 每种结局都必须有自己的名字，不能让"没读到"混进"这表没行"。
                    DataSourceResolver.Resolution res = DataSourceResolver.Resolve(lay, obj);
                    string label = SiteLabel(lay, obj, t);
                    if (res.HasTable) grids.Add((label, res.Table.Address, res.Via, res.Note));
                    else
                    {
                        vm.GridsUnresolved++;   // 计数与 GridNotes 条数一致，让人一眼扫过也能看出有几个没解出来
                        string g = $"{tn} 站点名={label} → {res.Kind}（路径 {res.Via}）" + (res.Note is null ? "" : "：" + res.Note);
                        vm.GridNotes.Add(g);
                        Log.Debug(g);
                    }
                }

                ClrInstanceField? evF = lay.Find(ClrLayout.Slot.EditValue, t);
                ClrInstanceField? fldF = lay.Find(ClrLayout.Slot.FieldName, t);
                if (evF is null && fldF is null) continue;   // 不是编辑器、也没带字段名，不值得占输出

                EditorInfo e = new()
                {
                    Type = tn,
                    SiteName = SiteOf(lay, obj, t),
                    FieldName = lay.ReadString(fldF, obj),
                };
                ulong? h = lay.HandleOf(obj);
                if (h is null)
                {
                    vm.EditorsNoHandle++;
                    if (!warnedLayout)
                    {
                        warnedLayout = true;
                        Log.Warning("这套 BCL 布局里没认出 Control 的句柄字段，本发所有 HWND 一律记 0（不影响值，影响跟界面树配对）；" +
                                    "{Type} 的真实字段：{Fields}", tn, ClrLayout.FieldNames(t));
                    }
                }
                else { e.Hwnd = (int)h.Value; if (h.Value == 0) vm.EditorsNoHandle++; }

                // todo(claude): 字段名只认第一档（框架自己存的 FieldName）。第二档数据绑定
                //   （DataBindings 里 PropertyName=="EditValue" 那条的 BindingMemberInfo.BindingField）没做——
                //   Framework 与 Core 都把绑定收在 propertyStore 属性袋里，得先解那个袋子。
                if (evF is null) e.ValueState = "nofield";   // 这类型链上没有值字段（只有字段名）
                else
                {
                    try
                    {
                        (string? Text, string Type, string State, string? Note) sv = lay.ShowValue(evF.ReadObject(obj.Address, false));
                        (e.Value, e.ValueType, e.ValueState, e.ValueNote) = sv;
                        if (sv.State == "value") vm.EditorValuesRead++;
                        else if (sv.State == "unsupported") vm.EditorValuesUnsupported++;
                    }
                    catch (Exception ex)
                    {
                        e.ValueState = "unread";
                        Log.Debug("编辑器 {Type} 的值读不出：{Err}", tn, ex.GetType().Name);
                    }
                }
                editors.Add(e);
                continue;
            }

            if (tn == "System.Data.DataTable")
            {
                vm.TablesSeen++;
                tables[obj.Address] = lay.ReadString(lay.Find(ClrLayout.Slot.TableName, t), obj);
                continue;
            }

            if (tn == "System.Data.DataRow")
            {
                vm.RowsSeen++;
                if (lay.Find(ClrLayout.Slot.RowTable, t) is not ClrInstanceField tf ||
                    lay.Find(ClrLayout.Slot.RowRecord, t) is not ClrInstanceField rf)
                {
                    vm.RowsSkipped++;
                    if (vm.RowsSkipped == 1)
                        Log.Warning("DataRow 的「表」与「record 号」这两档字段名对不上，行全跳过了；它的真实字段：{Fields}",
                            ClrLayout.FieldNames(t));
                    continue;
                }
                ulong ta; int rec;
                try
                {
                    ta = tf.ReadObject(obj.Address, false).Address;
                    rec = rf.Read<int>(obj.Address, false);
                }
                catch { vm.RowsSkipped++; continue; }
                if (ta == 0) continue;
                if (!records.TryGetValue(ta, out HashSet<int>? set)) records[ta] = set = [];
                set.Add(rec);
            }
        }
        editors.Sort((a, b) =>
        {
            int c = a.Hwnd.CompareTo(b.Hwnd);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.SiteName, b.SiteName);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.FieldName, b.FieldName);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.ValueType, b.ValueType);
            return c != 0 ? c : string.CompareOrdinal(a.Value, b.Value);
        });
        // 先排齐再截：截断如果发生在堆枚举里，"留下的是哪一批"就跟着枚举顺序走，
        // 同一进程两发可能各留一半，--watch 的 diff 会凭空多出删增。
        int identified = editors.Count;   // 截断前取数：editorValuesSeen 要报"识别到多少"，不能跟着截
        if (editors.Count > EngineLimits.MaxEditors)
        {
            Cut(vm, $"编辑器识别到 {identified} 个，排序后只报前 {EngineLimits.MaxEditors} 个");
            editors.RemoveRange(EngineLimits.MaxEditors, editors.Count - EngineLimits.MaxEditors);
        }
        vm.EditorValuesSeen = identified;
        r.Editors = editors;

        // 只报**有网格指向**的表：现实里这类"查表源/缓存表"成把存在，全打出来会把结果淹掉。
        // 它们的总数在 _meta.values.tablesSeen，看得见细节不出。
        // 顺序固定下来（按表名、再按地址；网格标签排序），否则堆枚举顺序一变，两发 diff 全成噪音。
        grids.Sort((a, b) =>
        {
            int c = string.CompareOrdinal(a.Label, b.Label);
            if (c != 0) return c;
            c = a.Source.CompareTo(b.Source);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Path, b.Path);
            return c != 0 ? c : string.CompareOrdinal(a.Note, b.Note);
        });
        foreach ((string label, ulong src, string path, string? note) in grids)
        {
            if (!tables.TryGetValue(src, out string? name))
            {
                vm.GridsUnresolved++;
                string g = $"{label} → 解析到的表对象 0x{src:x} 不在本趟扫到的 DataTable 里（堆上表 {tables.Count} 张）";
                vm.GridNotes.Add(g);
                Log.Debug(g);
                continue;
            }
            if (!owners.TryGetValue(src, out List<string>? list)) owners[src] = list = [];
            if (!list.Contains(label)) list.Add(label);
            if (!vias.ContainsKey(src)) vias[src] = path;
            else if (!vias[src].Contains(path, StringComparison.Ordinal)) vias[src] += " | " + path;
            if (note is not null)
            {
                if (!srcNotes.TryGetValue(src, out List<string>? nl)) srcNotes[src] = nl = [];
                if (!nl.Contains(note)) nl.Add(note);
            }
        }
        List<TableInfo> outTables = [];
        foreach ((ulong addr, List<string> gridLabels) in owners
                     .OrderBy(kv => tables[kv.Key], StringComparer.Ordinal)
                     .ThenBy(kv => kv.Key))
        {
            if (outTables.Count >= EngineLimits.MaxTables) { Cut(vm, $"表只报前 {EngineLimits.MaxTables} 张（堆上共 {tables.Count} 张）"); break; }
            gridLabels.Sort(StringComparer.Ordinal);
            outTables.Add(BuildTable(lay, rt, addr, tables[addr], gridLabels,
                                     records.GetValueOrDefault(addr, []), vm,
                                     vias.GetValueOrDefault(addr, "(未知路径)"),
                                     srcNotes.GetValueOrDefault(addr)));
        }
        r.Tables = outTables;

        // MarkMisses 必须在所有 Find（包括建表时的列/存储槽位）之后跑，否则建表阶段的 miss 不会进 fields。
        lay.MarkMisses();
        // 字典/list 顺序按堆枚举走会漂：fields 按槽位名、gridNotes 按文本排死，两发 diff 才稳定。
        vm.Fields = lay.Hit
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        vm.GridNotes.Sort(StringComparer.Ordinal);
        vm.Editors = editors.Count;
        vm.Tables = outTables.Count;
        r.Meta.Values = vm;

        Log.Information("值层 控件={Ctl} 编辑器={Ed}（值 {V} 条、不会解 {U} 条、无句柄 {NoHwnd} 个） 网格={Grid} 表={Tbl}/{TblSeen} 行={Rows}",
            vm.ControlsScanned, vm.Editors, vm.EditorValuesRead, vm.EditorValuesUnsupported,
            vm.EditorsNoHandle, vm.GridsFound, vm.Tables, vm.TablesSeen, vm.RowsSeen);

        if (editors.Count == 0 && vm.GridsFound == 0)
        {
            string m = sampleControl is null
                ? "值层没读到东西：堆上没有 System.Windows.Forms.Control 派生对象——这进程可能不是 WinForms 界面进程。"
                : "值层没读到东西：有 WinForms 控件，但一个编辑器字段（fEditValue）与网格都没认出来——读取档对不上，" +
                  $"先看 {sampleControl.Name} 的真实字段再补候选名：" + ClrLayout.FieldNames(sampleControl);
            Log.Warning(m);
            r.Warnings.Add(m);
            r.Meta.Unread.AddRange(["values.editors", "values.tables"]);
        }
        foreach (string cut in vm.Truncated) r.Warnings.Add("值层已截断：" + cut);
    }

    private static void Cut(ValuesMeta vm, string what)
    {
        if (!vm.Truncated.Contains(what)) vm.Truncated.Add(what);
    }

    /// <summary>网格标签：优先站点名（设计期真名），没有就用类型名——归属这一跳必须能被使用者核对。</summary>
    private static string SiteLabel(ClrLayout lay, ClrObject obj, ClrType? t)
    {
        string s = SiteOf(lay, obj, t);
        return s.Length > 0 ? s : t?.Name ?? "?";
    }

    private static string SiteOf(ClrLayout lay, ClrObject obj, ClrType? t)
    {
        if (lay.Find(ClrLayout.Slot.CtlSite, t) is not ClrInstanceField siteF) return "";
        ClrObject site;
        try { site = siteF.ReadObject(obj.Address, false); } catch { return ""; }
        if (site.IsNull || site.Type is null) return "";
        return lay.ReadString(lay.Find(ClrLayout.Slot.SiteName, site.Type), site);
    }

    /// <summary>一张表：列（名与存储数组的元素类型）+ 行（按 record 升序）+ 这表归属哪个网格。</summary>
    private static TableInfo BuildTable(ClrLayout lay, ClrRuntime rt, ulong addr, string name,
                                        List<string> gridLabels, HashSet<int> recs, ValuesMeta vm,
                                        string path, List<string>? notes)
    {
        TableInfo ti = new()
        {
            Name = name, Grids = gridLabels, RowCount = recs.Count, Via = path,
            Notes = [.. notes ?? []],
        };
        List<ClrObject> storages = [];
        ClrObject tobj = rt.Heap.GetObject(addr);
        foreach (ClrObject col in Columns(lay, tobj))
        {
            if (ti.Columns.Count >= EngineLimits.MaxColumns) { Cut(vm, $"表 \"{name}\" 列只报前 {EngineLimits.MaxColumns}"); break; }
            string colName = lay.ReadString(lay.Find(ClrLayout.Slot.ColName, col.Type), col);
            ClrObject sto = default;
            if (lay.Find(ClrLayout.Slot.ColStorage, col.Type) is ClrInstanceField sf)
            {
                try { sto = sf.ReadObject(col.Address, false); } catch { sto = default; }
            }
            string ctype = "";
            if (!sto.IsNull && sto.Type is not null && lay.Find(ClrLayout.Slot.StorageValues, sto.Type) is ClrInstanceField vf)
            {
                try { ClrObject va = vf.ReadObject(sto.Address, false); ctype = va.IsArray ? va.AsArray().Type.ComponentType?.Name ?? "" : ""; }
                catch { }
            }
            ti.Columns.Add(new ColumnInfo { Name = colName, Type = ctype });
            storages.Add(sto);
            if (sto.IsNull) ti.Unread.Add($"列 {Show(colName)} 没有 storage");
        }

        // 行序按 record 升序固定下来，两发之间才可比对（堆枚举顺序不保证）
        List<int> ordered = [.. recs.OrderBy(x => x)];
        int shown = 0;
        foreach (int record in ordered)
        {
            if (shown >= EngineLimits.MaxRowsPerTable) { Cut(vm, $"表 \"{name}\" 行只报前 {EngineLimits.MaxRowsPerTable}（共 {ordered.Count} 行）"); break; }
            List<string?> row = [];
            for (int c = 0; c < storages.Count; c++)
            {
                (string? text, string state) = storages[c].IsNull ? (null, "unread") : lay.ReadCell(storages[c], record);
                if (state is "unread" or "unsupported")
                {
                    string what = $"列 {Show(ti.Columns[c].Name)} 的 {storages[c].Type?.Name ?? "(无 storage)"} 这一档{Marker(state)}";
                    if (!ti.Unread.Contains(what)) ti.Unread.Add(what);
                }
                row.Add(state switch { "value" => text, "null" or "dbnull" => null, _ => Marker(state) });
            }
            ti.Rows.Add(row);
            shown++;
        }
        ti.ColumnCount = ti.Columns.Count;
        return ti;
    }

    private static string Show(string s) => s.Length == 0 ? "(无名)" : "\"" + s + "\"";

    /// <summary>读不出的单元格的标记：«» 包住，与真值区分；"没读到"与"这一档不会解"两种说法也不同。</summary>
    private static string Marker(string state) => state == "unsupported" ? "«不会解»" : "«没读到»";

    /// <summary>表的列：columnCollection → 集合本体（4.8 是 ArrayList、Core 是 List&lt;DataColumn&gt;）→ _items 数组。</summary>
    private static List<ClrObject> Columns(ClrLayout lay, ClrObject table)
    {
        List<ClrObject> outCols = [];
        if (lay.Find(ClrLayout.Slot.TableColumns, table.Type) is not ClrInstanceField ccF) return outCols;
        ClrObject cc;
        try { cc = ccF.ReadObject(table.Address, false); } catch { return outCols; }
        if (cc.IsNull) return outCols;
        if (lay.Find(ClrLayout.Slot.ColList, cc.Type) is not ClrInstanceField listF) return outCols;
        ClrObject list;
        try { list = listF.ReadObject(cc.Address, false); } catch { return outCols; }
        if (list.IsNull) return outCols;
        if (lay.Find(ClrLayout.Slot.ListItems, list.Type) is not ClrInstanceField itemsF) return outCols;
        ClrObject items;
        try { items = itemsF.ReadObject(list.Address, false); } catch { return outCols; }
        if (items.IsNull || !items.IsArray) return outCols;
        ClrArray arr = items.AsArray();
        for (int i = 0; i < arr.Length; i++)
        {
            ClrObject o = arr.GetObjectValue(i);
            if (!o.IsNull) outCols.Add(o);
        }
        return outCols;
    }
}
