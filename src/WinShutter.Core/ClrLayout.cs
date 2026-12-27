using System.Globalization;
using Microsoft.Diagnostics.Runtime;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 托管私有字段的「读取档」：每个逻辑槽位留一串候选名，命中哪个记哪个，并回显到 <c>_meta.values.fields</c>。
/// 为什么必须带候选名而不是写死一个：同一条链在 .NET Framework 与 modern .NET 上名字不同
/// （4.8 是 parent/columnCollection/values/newRecord，Core 起整条带下划线），
/// 而 DataGridView 在 modern .NET 还把 DataSource 挪进了 DataConnection 包装对象（net10 实测）。
/// <b>取错字段名是静默失败</b>——整批数据丢掉、不报错、结果看着像"这进程里没有这些东西"，
/// 判错档比读不到更危险，所以命中情况必须让使用者看见。
/// 候选名一律先用 <c>test/FieldProbe</c> 从活进程元数据打出来再登记，不凭记忆猜。
/// </summary>
internal sealed class ClrLayout
{
    /// <summary>兜底用的域：只在类型自己问不出域时拿它读静态字段（多域进程拿它当"就当一个域"是错的，见 <see cref="StaticKey"/>）。</summary>
    private readonly ClrAppDomain? _domain;
    /// <summary>静态 key 号码的缓存按「槽位＋域」两维存，且缓存里带着当初是从哪个域读的：
    /// 静态字段按 AppDomain 各存一份，只按槽位缓存会让第二个域的控件复用第一个域的号码。</summary>
    private readonly Dictionary<Slot, (int? Key, string Domain)> _staticKeys = [];

    /// <summary>静态字段得靠 <see cref="ClrAppDomain"/> 读（ClrMD 的 <c>ClrStaticField.Read</c> 要它）——属性袋按 key
    /// 对号要从目标自己的静态 key 字段取号码，所以构造时把运行时带进来；不传时那一档(按 key 对号)按没认出来处理。</summary>
    public ClrLayout(ClrRuntime? rt = null)
    {
        _domain = rt?.AppDomains.FirstOrDefault();
    }

    public enum Slot
    {
        CtlSite, SiteName, CtlText, CtlHandleDirect, CtlHandleWrap, HandleInWrap,
        EditValue,
        GridSource, GridWrap, DataMember, DataController, MainView, OwnItems, OwnCount, ListSource, CurrencyManager,
        WeakTarget, DataViewTable, DataViewSort, DataViewFilter, DataSetTables, LazyList, LazyArray, ListSize,
        CtlParent, CtlName,
        TableName, TableColumns, ColList, ListItems, ColName, ColStorage, StorageValues,
        RowTable, RowRecord, BitsMap, BitsData,
        TreeNodeOwner, TreeNodeParent, TreeNodeText, TreeViewRoot,
        // ↓ 属性袋（Control 的 PropertyStore）与 EditValue 绑定，2026-12-26 接通（Todo read-binding-member）
        CtlBag, BagValues, BagDictEntries, BagObjEntries,
        BindingCollControl, BindingPropName, BindingMemberInfo, BindToObject,
        MemberField, MemberPath,
        // ↓ 属性袋按 key 对号（D40）：袋里的 Key 号码来自 Control 的静态 key 字段（两档不同名），
        //   条目数组两档形状也不同（modern Dictionary<int,Value>._entries / 4.8 objEntries）
        BagDictCount, BagDictEntryHash, BagDictEntryKey, BagDictEntryValue, BagObjKey, BagObjValue, BagValueObject,
        BagNameKey,
    }

    private static readonly Dictionary<Slot, string[]> Names = new()
    {
        // Control 的站点（设计期创建的控件才有）：modern .NET 的 Control.Name 收在 PropertyStore 里、
        // 不是明面字段（net10 实测只看到 <Properties>k__BackingField）；D40 起从属性袋按 key 对号补读
        // （见 BagNameKey / PropertyBagString）。
        [Slot.CtlSite] = ["site", "_site"],
        [Slot.SiteName] = ["name", "_name", "nameValue"],
        // 窗体/控件的存文字段，用来给"句柄已销毁的窗体"补回标题（系统侧 GetWindowText 没句柄就没得读）。
        // 两档实测不同，别当成对称的一档（2026-12-24 两发现网 + 靶各验过）：
        //   4.8＝Control 链上裸名 text，**兑现**——关了、没句柄的窗体也能报出它最后一次设的标题；
        //   net10＝Control 链上 _text，字段**在但值是空壳**（Find 命中、ReadString 回 null）；D40 实测过它的
        //          PropertyStore 属性袋里也**没有**标题条目（见 StaticKeyNames 旁注），所以 modern 侧关掉的窗体
        //          报不出标题是事实，不是没解对 key。这一档留着不删：命中回显 ctltext=["_text"] 正是
        //          "字段对、值不兑现"的自证。
        [Slot.CtlText] = ["text", "_text"],
        // WinForms 句柄三代：① Control.windowHandle 直接是 IntPtr（老式）
        // ② window 是包装对象，里面是裸 nint handle（4.8 / Core 3.1–7）
        // ③ _window 是包装对象，里面是 CsWin32 的 HWND 结构体（Core 8+，内含单个 nint）
        [Slot.CtlHandleDirect] = ["windowHandle"],
        [Slot.CtlHandleWrap] = ["window", "_window"],
        [Slot.HandleInWrap] = ["_hwnd", "handle", "_handle", "windowHandle", "<HWND>k__BackingField"],
        // DevExpress BaseEdit 的存值字段（DX 源码里 getter 就是 return fEditValue，无间接层）
        [Slot.EditValue] = ["fEditValue"],
        // 没有 FieldName 这一档：那是自家控件库一个编辑器基类接口的明面属性，不是数据绑定的来源（界面上用
        // DataBindings 绑的它多半空着），报出去会被误读成"这控件绑的是这一列"。2026-12-24 撤档。
        // 真要拿列名，去解 DataBindings 里 PropertyName=="EditValue" 那条的 BindingMemberInfo.BindingField。
        [Slot.GridSource] = ["dataSource", "_dataSource", "dataSourceValue", "<DataSource>k__BackingField"],
        [Slot.GridWrap] = ["<DataConnection>k__BackingField", "dataConnection", "_dataConnection"],
        // ↓ 通用数据源这几档在 .NET Framework 4.8 活进程上钉过（runtime=Desktop 4.8.10008.0）：
        // CurrencyDataController 的基类链上确实有 listSource:IList；BaseGridController 上有 dataSource/dataMember；
        // 视图上有 dataController。列表框（ListBox/ComboBox 家族）的适配器同基类，字段叫 dataAdapter。
        // 这只证明了一个版本——上线别处仍要看 _meta.values.fields 有没有 (未命中)。
        [Slot.DataMember] = ["dataMember", "_dataMember"],
        [Slot.DataController] = ["dataController", "dataAdapter"],
        // GridControl 自己没有 dataController——那字段声明在 BaseView 上（DevExpress 25.2 程序集元数据钉名：
        // GridControl.mainView:BaseView、defaultView:BaseView；BaseView.dataController:BaseGridController）。
        // 所以网格的控制器回退必须经这一跳，否则 dataSource 为空/异形的网格（服务端模式、嵌套明细）根本走不通。
        [Slot.MainView] = ["mainView", "defaultView"],
        // 控件自有的条目集合：不绑数据源时行就躺在这一档（下拉框手工 Add 的项、ListView 的项、TreeList 的节点）。
        // 两档 BCL 名字不同：ComboBox/ListBox＝_itemsCollection(现代)／itemsCollection(4.8)，
        // ListView＝_listViewItems:List<T>(现代)／listItemsArray:ArrayList(4.8)，DX TreeList＝nodes:TreeListNodes；
        // items 是 DX 列表框手工加项那一条（ListBoxItemCollection:CollectionBase，本体叫 list/innerList）。
        // 名单先由程序集元数据钉，net10 靶已在活进程上命中（fields.ownitems）；4.8 那档与 DX TreeList 仍待现网回显。
        [Slot.OwnItems] = ["_itemsCollection", "itemsCollection", "_listViewItems", "listItemsArray", "nodes", "items"],
        // 控件自带的条数字段，**优先于自有集合本体**：net10 的 ListView 条数在 _itemCount 上，而集合字段
        // _listViewItems 实测是空的——按它数会报成 0 条，那是假空；4.8 同名档叫 itemCount。
        // ⚠ 刻意**不收** ListBox 的 _itemsCount：靶实测 4 条的 ListBox 那里读回 0（net10，未查证它到底是哪一档计数）。
        //   收进来就是拿一个"看着像条数"的字段名造出一个假 0——字段名对、语义不对，比读不到更坏。
        [Slot.OwnCount] = ["_itemCount", "itemCount"],
        [Slot.ListSource] = ["listSource", "_listSource"],
        [Slot.CurrencyManager] = ["currencyManager", "_currencyManager", "<CurrencyManager>k__BackingField"],
        // GridControl.dataSource 允许是 WeakReference：属性 getter 会解包，按字段读不会
        [Slot.WeakTarget] = ["_target", "target"],
        // 行集合常是 DataView 包着 DataTable；rowFilter 在场就说明界面上只是过滤后的子集
        [Slot.DataViewTable] = ["table", "_table"],
        [Slot.DataViewSort] = ["sort", "_sort"],
        [Slot.DataViewFilter] = ["rowFilter", "_rowFilter"],
        // DataSet 里的表集合：4.8 叫 tables，net10 实测叫 _tableCollection（FieldProbe 钉的）
        [Slot.DataSetTables] = ["_tableCollection", "tableCollection", "tables", "_tables"],
        // DX 的 ListIEnumerable／ListIDictionary：本体懒物化，null 不等于空表
        [Slot.LazyList] = ["list", "_list"],
        [Slot.LazyArray] = ["array", "_array"],
        // 计数字段。**count 是 2026-12-27 补的**：4.8 的 `ListBox+ItemArray` 长这样
        //   { int count; Entry[] entries; int version; }，计数在 count，而 entries 是**容量**数组。
        //   原来只收 _size/size，这一步落空后就按 entries 数组长度报，于是未绑定的原生列表框被多报
        //   （4.8 常驻靶 ⑤ 实测：真 30 条报成 256）。排在最后，是为了不惊动已有 _size/size 的那些档。
        [Slot.ListSize] = ["_size", "size", "count"],
        // 父子链：4.8 是 parent，net10 是 _parent（两边都在活进程上实测过）。注意 WinForms 的 IsDisposed
        // 没有明面字段——它埋在 Control 的 state/BitVector32 里，位值随版本变，所以本工具不读它，
        // 只报「顶层窗体 + 有没有句柄 + 在不在界面树里」这三件站得住的事。
        [Slot.CtlParent] = ["_parent", "parent"],
        // 控件自己的 Name（界面路径的段名用）。⚠ **nameValue 这条假设已被现网推翻**：2026-12-25 现网 4.8 活进程
        // 实测 `fields.ctlname=["(未命中)"]`，net10 靶同样未命中——**两档都没有明面的 Name 字段**（.NET Framework
        // 也把 Name 收在属性袋里，不是我以为的裸字段）。没解袋前 path 的段名只能靠 站点名 或类型名；
        // 真名要拿 UIA 的 AutomationId（实测可用：现网一个 ListView 的 id 就是它的控件名）。
        // 候选名留着不删（fields.ctlname 两档都 (未命中) 是自证）；真名由 D40 从属性袋按 key 对号读（BagNameKey），
        // 读到了 path 就出 Name 段。
        [Slot.CtlName] = ["nameValue", "_name"],
        [Slot.TableName] = ["tableName", "_tableName"],
        [Slot.TableColumns] = ["columnCollection", "_columnCollection"],
        // 集合本体（CollectionOf 与计数共用的下降档）：_innerList＝modern .NET 的 ComboBox.ObjectCollection 本体
        // （靶 comboLong 305 条就是从它数出来的），nodesCore＝DX TreeListNodes 的本体（靶 treeOwn 2 条）；
        // 4.8 那两档走的是同名的不带下划线形状（innerList／entries），现网回显才算验过。
        [Slot.ColList] = ["_list", "columns", "_columns", "list", "innerList", "_innerList", "nodesCore"],
        // _entries/entries＝两档 ItemArray 的本体（ListBox 的条目实际落在这里；元素是 Entry 结构体，只数不读值）
        [Slot.ListItems] = ["_items", "items", "array", "_entries", "entries"],
        [Slot.ColName] = ["_columnName", "columnName"],
        [Slot.ColStorage] = ["_storage", "storage"],
        [Slot.StorageValues] = ["values", "_values"],
        [Slot.RowTable] = ["_table", "table"],
        // 4.8 的 DataRow 没有 _record（那是 DataRowBuilder 上的名字），值分 newRecord/oldRecord/tempRecord 三槽
        [Slot.RowRecord] = ["newRecord", "_newRecord", "_record"],
        // 值类型列的空值不占数组元素，记在这张位图上；位图本体 net10 是 _array:Byte[]，4.8 是 m_array:Int32[]
        [Slot.BitsMap] = ["_dbNullBits", "dbNullBits"],
        [Slot.BitsData] = ["_array", "m_array"],
        // ↓ 原生 System.Windows.Forms.TreeView 的节点档（TreeNode 不是 Control，是 Component，所以只能像
        //   DataRow 那样在堆上枚举、按"这是哪棵树的节点"归组）。⚠ **四档都只在 net10 靶上钉过**
        //   （2026-12-25 FieldProbe：<c>_treeView</c>/<c>_parent</c>/<c>_text</c>/<c>_root</c>），
        //   **4.8 那一档一次都没钉过**——候选名按两档的命名习惯各留一个，命中回显 fields 是唯一的判据，
        //   对不上就是 ["(未命中)"]，不许看着像就当它读到了（同 _itemsCount 那次的教训）。
        [Slot.TreeNodeOwner] = ["treeView", "_treeView"],
        [Slot.TreeNodeParent] = ["parent", "_parent"],
        [Slot.TreeNodeText] = ["text", "_text"],
        // 每棵原生树的**内部虚拟根**：modern .NET 在 TreeView 上直接给它留了字段（2026-12-25 FieldProbe 实测
        // `_root:System.Windows.Forms.TreeNode`，同场的 `TreeNodeCollection._owner` 也指着同一个对象）。
        // 为什么非得认出来：它是**普通 TreeNode**（不是派生类，按类型名筛不掉），却既占节点数、
        // 又让"parent==null 才算顶层"这条判据在现代档整发失效——真顶层节点的 parent 指着它。
        // ⚠ 4.8 那一档没验过：对不上就报 (未命中)，此时按 parent==0 数顶层（4.8 本来就该这么数）。
        [Slot.TreeViewRoot] = ["_root", "root"],
        // ---- 属性袋 ----
        // Control 把 Name／DataBindings／Text 这类东西收在这个袋里（modern 明面字段上没有，2026-12-25 实测
        // fields.ctlname 两档都 (未命中) 就是它）。载体本身两档不同名也不同形：modern 是 auto-property 的
        // 后备字段（引用），4.8 是裸的 propertyStore。
        [Slot.CtlBag] = ["<Properties>k__BackingField", "propertyStore", "properties"],
        // 袋里"装着键值对的那个数组"：modern 走 _values(Dictionary)→_entries，4.8 的 objEntries 本身就是数组
        [Slot.BagValues] = ["_values"],
        [Slot.BagDictEntries] = ["_entries", "entries"],
        [Slot.BagObjEntries] = ["objEntries"],
        // 绑定集合回认归属用的那一位：modern 与 4.8 都叫 _control／control，指回它自己的控件
        [Slot.BindingCollControl] = ["_control", "control"],
        // Binding 上"绑的是控件的哪个属性"与"数据源的哪一列"：modern 是属性后备字段，4.8 是裸名；
        // 4.8 的 BindingMemberInfo 还多一层——它挂在 bindToObject.dataMember 上，不在 Binding 本体上。
        [Slot.BindingPropName] = ["<PropertyName>k__BackingField", "propertyName"],
        [Slot.BindingMemberInfo] = ["<BindingMemberInfo>k__BackingField", "bindingMemberInfo"],
        [Slot.BindToObject] = ["bindToObject"],
        // BindingMemberInfo：BindingField＝列名，BindingPath＝原始路径的表那一段（DataSet 时常是 "Table"）
        [Slot.MemberField] = ["_dataField", "dataField"],
        [Slot.MemberPath] = ["_dataList", "dataList"],
        // ---- 属性袋按 key 对号（D40）：BagNameKey 是 Control 上的 static readonly int，
        //      不在实例字段表里，候选名在 StaticKeyNames；下面几档是袋里条目数组自己的字段名 ----
        [Slot.BagDictCount] = ["_count"],
        [Slot.BagDictEntryHash] = ["hashCode"],
        [Slot.BagDictEntryKey] = ["key"],
        [Slot.BagDictEntryValue] = ["value"],
        [Slot.BagObjKey] = ["Key"],
        [Slot.BagObjValue] = ["Value1"],
        [Slot.BagValueObject] = ["_object"],
    };

    /// <summary>属性袋 key 号码来源：控件的 static readonly int key 字段。两档不同名：modern .NET 叫
    /// <c>s_namePropertyProperty</c>，4.8 叫 <c>PropName</c>（都已 MetaProbe 钉过）。号码**从目标进程自己的静态字段读**，
    /// 不写死——<c>PropertyStore.CreateKey()</c> 是计数器自增（D33／D40）。
    /// ⚠ <b>Text 没有这种 key</b>（D40 实测）：两档的 <c>Control</c>／<c>Form</c> 都没有 text 的静态 key 字段，
    /// modern 关闭窗体的属性袋里也只有 Name／Size 等条目、没有任何字符串标题条目——关窗标题因此**进不了**这条路，
    /// 4.8 仍靠 <c>text</c> 字段、modern 关窗后拿不到（别把"袋里没这条"编成候选名）。</summary>
    private static readonly Dictionary<Slot, string[]> StaticKeyNames = new()
    {
        [Slot.BagNameKey] = ["s_namePropertyProperty", "PropName"],
    };

    private readonly Dictionary<string, ClrInstanceField?> _fields = [];
    private readonly Dictionary<string, bool> _derives = [];
    private readonly HashSet<string> _warned = [];
    private readonly HashSet<Slot> _looked = [];

    /// 2026-12-27：属性袋已按需解（DataBindings → `EditValueBindingOf`；Control.Name → `PropertyBagString` 按 key 对号）。
    /// 关窗标题不在其中：modern 的袋里没有文本条目、两档 Control/Form 也没有 text 的 static key 字段 ⇒ modern 关窗标题
    /// 只能缺席；4.8 由 `text` 字段兑现。

    private readonly Dictionary<string, SortedSet<string>> _hit = new(StringComparer.Ordinal);

    /// <summary>槽位 → 这次命中的**全部**字段名（去重、按 Ordinal 排序）。用数组而不是单个名字，是因为同一槽位
    /// 在不同类型上可以各命中一档：一个进程里同时有 DevExpress 网格（直读 <c>dataSource</c>）与 WinForms 的
    /// <c>DataGridView</c>（<c>&lt;DataSource&gt;k__BackingField</c>）时，只留一个就把"到底按哪条档读的"说假了。
    /// 找过但一次都没命中的槽位是 <c>["(未命中)"]</c>；**这次没用上的槽位不写**，免得"没用到"被读成"档对不上"。</summary>
    public Dictionary<string, List<string>> Hit
        => _hit.ToDictionary(kv => kv.Key, kv => kv.Value.ToList(), StringComparer.Ordinal);

    private void AddHit(string key, string name)
    {
        if (!_hit.TryGetValue(key, out SortedSet<string>? set)) _hit[key] = set = new(StringComparer.Ordinal);
        set.Add(name);
    }

    /// <summary>采集结束时调一次：把"找过、一次都没命中"的槽位显式标出来。必须放在所有 Find 之后
    /// （建表阶段才查的那几档也要算进来）。</summary>
    public void MarkMisses()
    {
        foreach (Slot s in _looked)
            if (!_hit.ContainsKey(Key(s))) AddHit(Key(s), "(未命中)");
    }

    private static string Key(Slot s) => s.ToString().ToLowerInvariant();

    /// <summary>
    /// 把"集合对象"展开成元素：数组直取；否则顺 ColList（ArrayList 的 _list、List&lt;T&gt; 的 _columns…）
    /// 与 ListItems（_items）逐层往下，最多三层。DataColumnCollection、DataTableCollection、List&lt;T&gt;、
    /// ArrayList 都走这一条，不必每种集合开一个特例。
    /// </summary>
    public List<ClrObject> CollectionOf(ClrObject coll)
    {
        List<ClrObject> outList = [];
        Collect(coll, outList, 0, EngineLimits.MaxColumns);
        return outList;
    }

    /// <summary>带自己上限的那一档：给"数条数"用的。计数不能再借列上限（300）——借了就会把 305 条报成 300 条，
    /// 那是凭空造数；这里到顶就停，由调用方按「≥上限」说，而不是把上限当成条数。</summary>
    public List<ClrObject> CollectionOf(ClrObject coll, int cap)
    {
        List<ClrObject> outList = [];
        Collect(coll, outList, 0, cap);
        return outList;
    }

    private void Collect(ClrObject o, List<ClrObject> into, int depth, int cap)
    {
        if (o.IsNull || o.Type is null || depth > 3 || into.Count >= cap) return;
        if (o.IsArray)
        {
            ClrArray arr = o.AsArray();
            for (int i = 0; i < arr.Length && into.Count < cap; i++)
            {
                ClrObject e = arr.GetObjectValue(i);
                if (!e.IsNull) into.Add(e);
            }
            return;
        }
        foreach (Slot slot in new[] { Slot.ColList, Slot.ListItems })
        {
            if (Find(slot, o.Type) is not ClrInstanceField f) continue;
            ClrObject inner;
            try { inner = f.ReadObject(o.Address, false); } catch { continue; }
            if (inner.IsNull) continue;
            int before = into.Count;
            Collect(inner, into, depth + 1, cap);
            if (into.Count > before) return;
        }
    }

    /// <summary>沿基类链按候选名找实例字段（先派生后基类）。命中即记档；找不到返回 null。</summary>
    public ClrInstanceField? Find(Slot slot, ClrType? t)
    {
        if (t is null) return null;
        _looked.Add(slot);
        string key = (t.Name ?? "?") + "|" + slot;
        if (_fields.TryGetValue(key, out ClrInstanceField? cached)) return cached;

        ClrInstanceField? hit = null;
        for (ClrType? b = t; b is not null && hit is null; b = b.BaseType)
        {
            List<ClrInstanceField> fs;
            try { fs = [.. b.Fields]; } catch { continue; }   // 个别类型元数据读不出，跳过这一层
            foreach (string n in Names[slot])
                if (fs.FirstOrDefault(f => f.Name == n) is ClrInstanceField h) { hit = h; break; }
        }
        _fields[key] = hit;
        if (hit is not null) AddHit(Key(slot), hit.Name ?? "?");
        return hit;
    }

    /// <summary>同 <see cref="Find"/>，但**只接受声明类型那一层**的命中——基类链照走，中间层一律不算。
    ///
    /// 为什么要有这一份（2026-12-26 现场实证）：派生类可以自己再声明一个<b>同名字段</b>，把基类那个遮掉。
    /// 现网那棵树就在 TreeView 的派生类里有一个私有 <c>root</c>，指向它自己的顶层节点，
    /// 而 <c>System.Windows.Forms.TreeView</c> 在 4.8 里的隐藏根<b>也叫</c> <c>root</c>（modern 叫 <c>_root</c>）——
    /// "先派生后基类、命中即返回"于是拿到的是应用的 root，后果三处全静默：真顶层被当内部虚拟根扣掉
    /// （<c>treeNodesInternal</c> 多 1）、顶层数成"真顶层的孩子"那一层、文本里少了最上面那条。
    /// 字段名回显照样显示"命中"，因为确实命中了一个同名字段——**这就是"字段名对≠语义对"的又一个现场**。
    /// 树那四个槽位（root／owner／parent／text）都走这一份，锁定 BCL 声明层。</summary>
    public ClrInstanceField? FindDeclaredOn(Slot slot, ClrType? t, string declaringTypeFull)
    {
        if (t is null) return null;
        _looked.Add(slot);
        string key = (t.Name ?? "?") + "|" + slot + "@" + declaringTypeFull;
        if (_fields.TryGetValue(key, out ClrInstanceField? cached)) return cached;

        ClrInstanceField? hit = null;
        for (ClrType? b = t; b is not null; b = b.BaseType)
        {
            if (b.Name != declaringTypeFull) continue;
            List<ClrInstanceField> fs;
            try { fs = [.. b.Fields]; } catch { break; }   // 声明层读不出就当没认出来，绝不退去拿派生层的同名字段
            foreach (string n in Names[slot])
                if (fs.FirstOrDefault(f => f.Name == n) is ClrInstanceField h) { hit = h; break; }
            break;
        }
        _fields[key] = hit;
        if (hit is not null) AddHit(Key(slot), hit.Name ?? "?");
        return hit;
    }

    /// <summary>某类型（含基类链）的真实实例字段名——字段找不到时用它把现场摊出来，一次看清，不靠猜第二轮。</summary>
    public static string FieldNames(ClrType? t, int cap = 40)
    {
        if (t is null) return "(类型读不出)";
        List<string> all = [];
        for (ClrType? b = t; b is not null; b = b.BaseType)
        {
            try { foreach (ClrInstanceField f in b.Fields) all.Add($"{f.Name}:{f.Type?.Name ?? "?"}"); }
            catch { break; }
            if (all.Count >= cap) break;
        }
        return string.Join(", ", all);
    }

    /// <summary>ADO 这四类的**全名**。判"是不是它（含派生）"只在这里写一次：<c>ValueReader</c> 扫表与扫行、
    /// <see cref="DataSourceResolver"/> 的 <c>HasTable</c> 与 <c>Classify</c> 共六处判点都用它们。
    /// 从前这六处各按**全名相等**比，typed DataSet 的派生表/派生行/派生集/派生视图一律不认。</summary>
    public const string AdoDataTable = "System.Data.DataTable";
    public const string AdoDataRow = "System.Data.DataRow";
    public const string AdoDataSet = "System.Data.DataSet";
    public const string AdoDataView = "System.Data.DataView";

    private readonly Dictionary<string, AdoKinds> _ado = [];

    /// <summary>这个类型（沿基类链）是不是 ADO 那四类之一，四个标记一次算好、按类型名缓存。
    /// 值层整堆扫描对**每个对象**都要问一遍，所以不走四次 <see cref="DerivesFrom"/>——那等于给每个对象拼一次
    /// 缓存 key 的字符串，几十万对象上看得出来。名字对不上就是全 false，**不做"名字含 DataTable 就算"的猜测**
    /// （那是拿一个像的名字造出一张假表，同 <c>_itemsCount</c> 那次的形状）。</summary>
    public AdoKinds AdoOf(ClrType? t)
    {
        if (t?.Name is not string name) return default;
        if (_ado.TryGetValue(name, out AdoKinds k)) return k;
        k = new AdoKinds(DerivesFrom(t, AdoDataTable), DerivesFrom(t, AdoDataRow),
                         DerivesFrom(t, AdoDataSet), DerivesFrom(t, AdoDataView));
        return _ado[name] = k;
    }

    /// <summary>一次问四个，省得调用方各拼各的（表／行／集／视图）。</summary>
    public readonly record struct AdoKinds(bool Table, bool Row, bool Set, bool View);

    /// <summary>是不是从某个基类派生（按基类全名比）。按类型名缓存：堆枚举里同一类型会命中成千上万次。</summary>
    public bool DerivesFrom(ClrType? t, string baseFullName)
    {
        if (t?.Name is not string leaf) return false;
        string key = leaf + "|" + baseFullName;
        if (_derives.TryGetValue(key, out bool v)) return v;

        bool hit = false;
        try { for (ClrType? b = t; b is not null; b = b.BaseType) if (b.Name == baseFullName) { hit = true; break; } }
        catch { }
        return _derives[key] = hit;
    }

    /// <summary>取 Control 的原生窗口句柄，认三代存法。0＝该控件的原生句柄本就未创建（真实状态，不是读不到）；
    /// null＝连候选字段都没认出来（没见过的新 BCL 形状，必须响，不能混进"没有句柄"那一堆）。</summary>
    public ulong? HandleOf(ClrObject ctl)
    {
        ClrType? t = ctl.Type;
        bool sawDirectZero = false;
        if (Find(Slot.CtlHandleDirect, t) is ClrInstanceField direct)
        {
            // 直读到 0 不就地返回：老形状里"没有"可能是这层压根没建句柄，也可能是这条路径不对，
            // 继续往下试包装对象那条（旧实测就是这么落地的，别改成语义更强的早退）。
            try
            {
                ulong dv = (ulong)direct.Read<nint>(ctl.Address, false);
                if (dv != 0) return dv;
                sawDirectZero = true;
            }
            catch { }
        }
        if (Find(Slot.CtlHandleWrap, t) is not ClrInstanceField winF)
            return sawDirectZero ? 0 : null;   // direct 字段存在且值为 0＝确实没建句柄，不是布局不认识
        ClrObject w;
        try { w = winF.ReadObject(ctl.Address, false); } catch { return null; }
        // 包装对象字段在、值为空：句柄本来就没创建（真实状态），按 0 报；不能算成"布局里有没认出的字段"。
        if (w.IsNull || w.Type is null) return 0;

        _looked.Add(Slot.HandleInWrap);
        bool sawCandidate = false;
        string? zeroCandidate = null;
        foreach (string cand in Names[Slot.HandleInWrap])
        {
            ClrInstanceField? hf = FindFieldRaw(w.Type, cand);
            if (hf is null) continue;
            try
            {
                ulong v = (ulong)hf.Read<nint>(w.Address, false);
                if (v != 0) { AddHit("handleinwrap", cand); return v; }   // 键名与 Find 的记法一致（槽位小写）
                sawCandidate = true;   // 字段在、值是 0：原生句柄确实没创建
                zeroCandidate ??= cand;
            }
            catch { }
        }
        if (sawCandidate && zeroCandidate is not null) AddHit("handleinwrap", zeroCandidate);
        if (!sawCandidate && _warned.Add("hwndlayout"))
            Trace.Warn(Trace.Clr, "{WrapType} 的 {Wrap} 包装对象里找不到句柄字段，它的真实字段：{Fields}",
                w.Type.Name, winF.Name, FieldNames(w.Type));
        return sawCandidate ? 0 : null;
    }

    /// <summary>读字符串字段。<b>null＝没读到</b>（字段不存在，或读抛出）；空串＝真的读到空串。
    /// 这两件事绝不能合并——本仓库的四态纪律就在这类地方漏气（原来返回 ""，
    /// 让"字段读不出"和"这就是个空标题"在 JSON 里长得一模一样）。</summary>
    public string? ReadString(ClrInstanceField? f, ClrObject o)
    {
        if (f is null) return null;
        try { return f.ReadString(o.Address, false); } catch { return null; }
    }

    /// <summary>堆对象 → 可读文本 + 类型名 + 状态。四态在这里分死：value / null / dbnull / unsupported。</summary>
    public (string? Text, string Type, string State, string? Note) ShowValue(ClrObject o)
    {
        if (o.IsNull) return (null, "", "null", null);
        string tn = o.Type?.Name ?? "?";
        if (tn == "System.DBNull") return (null, tn, "dbnull", null);
        if (tn == "System.String") return ((string?)o ?? "", tn, "value", null);

        if (o.IsBoxedValue)
        {
            // 编辑器的值多半是装箱的 DateTime/int/decimal，这些必须自己解出来，不能推给"不支持"
            // 日期这一档不走泛型：契约里日期一律 yyyy-MM-dd HH:mm:ss，"G" 会出成 12/23/2026 07:47:30
            if (tn.EndsWith("DateTime", StringComparison.Ordinal))
            {
                try { return (o.ReadBoxedValue<DateTime>().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), tn, "value", null); } catch { }
            }
            if (tn.EndsWith("Decimal", StringComparison.Ordinal) && TryBoxed<decimal>(o, out string m)) return (m, tn, "value", null);
            if (tn.EndsWith("Double", StringComparison.Ordinal) && TryBoxed<double>(o, out string g)) return (g, tn, "value", null);
            if (tn.EndsWith("Single", StringComparison.Ordinal) && TryBoxed<float>(o, out string f)) return (f, tn, "value", null);
            if (tn.EndsWith("Boolean", StringComparison.Ordinal))
            {
                try { return (o.ReadBoxedValue<bool>().ToString().ToLowerInvariant(), tn, "value", null); } catch { }
            }
            if (tn.EndsWith("Int32", StringComparison.Ordinal) && TryBoxed<int>(o, out string i)) return (i, tn, "value", null);
            if (tn.EndsWith("Int64", StringComparison.Ordinal) && TryBoxed<long>(o, out string l)) return (l, tn, "value", null);
            if (tn.EndsWith("Int16", StringComparison.Ordinal) && TryBoxed<short>(o, out string s)) return (s, tn, "value", null);
            if (tn.EndsWith("Byte", StringComparison.Ordinal) && TryBoxed<byte>(o, out string y)) return (y, tn, "value", null);
            // 装箱枚举（CheckEdit 的值就是）：底层整数读得到，成员名要读枚举元数据，本档不给。
            // 宁可显式说"不会解"并给到底层数，也不把 1 写成某个成员名——那是编造。（这一档本地无 DevExpress 靶，未实测）
            ClrInstanceField? v = o.Type is null ? null : FindFieldRaw(o.Type, "value__");
            if (v is not null)
            {
                try { return (null, tn, "unsupported", $"这一档不解枚举成员名，按底层整数读到 {v.Read<int>(o.Address, false).ToString(CultureInfo.InvariantCulture)}"); }
                catch { }
            }
            return (null, tn, "unsupported", null);
        }
        return (null, tn, "unsupported", null);
    }

    private static bool TryBoxed<T>(ClrObject o, out string text) where T : unmanaged, IFormattable
    {
        try { text = o.ReadBoxedValue<T>().ToString("G", CultureInfo.InvariantCulture); return true; }
        catch { text = ""; return false; }
    }

    /// <summary>网格单元格：storage 的 values 是**按 record 下标的带类型数组**（String[]、int[]、DateTime[]…），
    /// 不是 object[]，所以按元素类型分开读。空值两样：引用类型列直接是 null 元素，值类型列靠 _dbNullBits 位图——
    /// 漏了位图就会把 NULL 报成 0，等于凭空造数。</summary>
    public (string? Text, string State) ReadCell(ClrObject storage, int record)
    {
        if (storage.IsNull || storage.Type is null) return (null, "unread");
        if (IsNullCell(storage, record)) return (null, "dbnull");
        if (Find(Slot.StorageValues, storage.Type) is not ClrInstanceField vf)
            return (null, "unread");   // 这一档连 values 都不认得，交给调用方记进"没读到"，别给空串
        ClrObject va;
        try { va = vf.ReadObject(storage.Address, false); } catch { return (null, "unread"); }
        if (va.IsNull || !va.IsArray) return (null, "unread");
        ClrArray arr = va.AsArray();
        if (record < 0 || record >= arr.Length) return (null, "unread");
        ClrType? et = arr.Type.ComponentType;
        try
        {
            switch (et?.ElementType)
            {
                case ClrElementType.String:
                    ClrObject so = arr.GetObjectValue(record);
                    return so.IsNull ? (null, "null") : ((string?)so ?? "", "value");
                case ClrElementType.Boolean:
                    return (arr.GetValue<bool>(record).ToString().ToLowerInvariant(), "value");
                case ClrElementType.Int8: return (arr.GetValue<sbyte>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.UInt8: return (arr.GetValue<byte>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Int16: return (arr.GetValue<short>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.UInt16: return (arr.GetValue<ushort>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Int32: return (arr.GetValue<int>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.UInt32: return (arr.GetValue<uint>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Int64: return (arr.GetValue<long>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.UInt64: return (arr.GetValue<ulong>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Float: return (arr.GetValue<float>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Double: return (arr.GetValue<double>(record).ToString(CultureInfo.InvariantCulture), "value");
                case ClrElementType.Struct:
                    // decimal 与 DateTime 都是内联结构，ClrElementType 里没有 Decimal 这一档，落到 Struct
                    string ename = et.Name ?? "";
                    if (ename.EndsWith("Decimal", StringComparison.Ordinal))
                        return (arr.GetValue<decimal>(record).ToString(CultureInfo.InvariantCulture), "value");
                    if (ename.EndsWith("DateTime", StringComparison.Ordinal))
                        return (DateTime.FromBinary((long)arr.GetValue<ulong>(record)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), "value");
                    return (null, "unsupported");
                default:
                    ClrObject o2 = arr.GetObjectValue(record);
                    if (o2.IsNull) return (null, "null");
                    return ShowValue(o2) is var sv && sv.State is "value" or "null" or "dbnull"
                        ? (sv.Text, sv.State)
                        : (null, "unsupported");
            }
        }
        catch (Exception e)
        {
            if (_warned.Add("cell:" + et?.ElementType))
                Trace.Debug(Trace.Clr, "单元格按 {Type} 读不出：{Err}", et?.ElementType.ToString() ?? "(无元素类型)", e.GetType().Name);
            return (null, "unread");
        }
    }

    /// <summary>DataStorage._dbNullBits 位图：置位＝这格是 DBNull。位图本体跨框架两种字宽（byte[] / int[]），
    /// 按数组元素类型定，不靠版本猜。</summary>
    private bool IsNullCell(ClrObject storage, int record)
    {
        if (Find(Slot.BitsMap, storage.Type) is not ClrInstanceField bitsF) return false;
        ClrObject bits;
        try { bits = bitsF.ReadObject(storage.Address, false); } catch { return false; }
        if (bits.IsNull || bits.Type is null) return false;
        if (Find(Slot.BitsData, bits.Type) is not ClrInstanceField dataF) return false;
        ClrObject arrObj;
        try { arrObj = dataF.ReadObject(bits.Address, false); } catch { return false; }
        if (arrObj.IsNull || !arrObj.IsArray) return false;
        ClrArray arr = arrObj.AsArray();
        if (arr.Type.ComponentType is not ClrType et) return false;

        int shift = et.ElementType switch
        {
            ClrElementType.Int32 or ClrElementType.UInt32 => 5,   // 32 位一字（4.8）
            ClrElementType.UInt8 or ClrElementType.Int8 => 3,     // 8 位一字（net10）
            _ => -1,
        };
        if (shift < 0) return false;
        int word = record >> shift;
        if (word < 0 || word >= arr.Length) return false;
        try
        {
            int mask = 1 << (record & ((1 << shift) - 1));
            int w = shift == 5 ? arr.GetValue<int>(word) : arr.GetValue<byte>(word);
            return (w & mask) != 0;
        }
        catch { return false; }
    }

    // ============================ 属性袋与 EditValue 绑定（2026-12-26）============================
    //
    // 参照：dotnet/winforms 的 src/System.Windows.Forms/System/Windows/Forms/PropertyStore.cs（modern：
    //   _values:Dictionary<int,Value>，Value 是 16 字节结构，引用类型的本体直接躺在 _object）与
    //   src/System.Private.Windows.Core/src/System/Value.cs；.NET Framework 那侧是 objEntries[]/intEntries[]，
    //   每条 entry 自带 Key(Int16)，对象档在 Value1。本仓库另一侧走的是同一条老路：按候选名沿基类链找字段、
    //   命中回显（CollectionOf / HandleOf），这里没另发明一套。
    //
    // ⚠ **刻意不按 key 号码找**。key 是 "static readonly int s_xxx = PropertyStore.CreateKey()"，
    //   而 CreateKey() 就是 s_currentKey++ ⇒ 号码由**静态字段的声明顺序**决定，跨 BCL 版本一定漂。
    //   改成"按类型找到那个集合，再让它自己的 _control 字段回认归属"：身份由两端互证，不靠任何号码。
    // todo(claude): 袋里的 **Name**（modern 的 s_namePropertyProperty / 4.8 的 PropName）这条没做——
    //   一个袋里可能同时躺着 Name、AccessibleName、缓存的 Text 好几个字符串，按类型分不开，只能按
    //   key→值 对号，而那要先按下标走 Dictionary 的结构数组（Entry[]）。bindings 这一档不需要，
    //   因为 _control 能回认。控件真名目前仍只认 UIA 的 AutomationId（口径没变）。

    private const string EditValueProperty = "EditValue";

    /// <summary>读"这个控件的 EditValue 绑到数据源的哪一列"。<br/>
    /// 返回的三态必须分死：<c>BagRead=false</c> ＝ 袋没解出来（BCL 形状没见过），调用方要记进未读，
    /// <b>绝不能读成"没绑"</b>；<c>BagRead=true</c> 而 Member 为 null ＝ 袋解出来了，这个控件确实没有
    /// EditValue 绑定（手工赋值的编辑器就是这样）。</summary>
    public (string? Member, string? Path, bool BagRead) EditValueBindingOf(ClrObject control)
    {
        if (Find(Slot.CtlBag, control.Type) is not ClrInstanceField bagF) return (null, null, false);
        // 袋本身两档不同形：modern 是引用（class），4.8 是内联结构——地址与"是不是 interior 指针"一起带下去，
        // 后面每一跳都按这个标志读（ClrMD 的 ReadObject 对结构内部要用 interior:true，混了就整条读飞）。
        At? bag;
        try { bag = BagOf(bagF, control); } catch (Exception e) { return Unread("载体读不出 " + e.GetType().Name); }
        if (bag is null) return Unread("载体类型读不出");
        // 引用型载体的字段为 null＝这个控件还没往袋里放过任何属性（懒创建还没触发）⇒ 确实没有绑定，不是"没读到"
        if (!bag.Value.Interior && bag.Value.Addr == 0) return (null, null, true);

        ClrObject entries;
        if (!TryReadEntries(bag.Value, out entries)) return Unread("没认出袋里装键值对的那个数组");
        if (entries.IsNull) return (null, null, true);   // 袋是空的＝没有条目，这是真实状态

        // 集合条目的本体在两档都埋在数组元素里（modern 是 Entry.value._object，4.8 是 ObjectEntry.Value1），
        // 所以这里不按类型逐个解析 Entry，而是直接问那个数组"你引用了哪些对象"。
        ClrObject coll = default;      // ClrObject 本身是结构，别再套一层 Nullable<>：要读它的成员得 .Value，读着读着就错
        bool have = false;
        int scanned = 0;
        try
        {
            foreach (ClrReference cr in entries.EnumerateReferencesWithFields(carefully: true, considerDependantHandles: false))
            {
                if (++scanned > EngineLimits.MaxBagRefs) break;
                ClrObject r = cr.Object;
                if (r.IsNull || r.Type?.Name is not string rn) continue;
                if (!rn.EndsWith("ControlBindingsCollection", StringComparison.Ordinal)) continue;
                if (OwnedBy(r, control)) { coll = r; have = true; break; }
                // 认不上归属就接着找：宁可报"没解出来"，也不能把别的控件的列名报给这个编辑器
            }
        }
        catch (Exception e) { return Unread("扫袋里数组的引用抛了 " + e.GetType().Name); }
        if (!have)
        {
            if (scanned > EngineLimits.MaxBagRefs) return Unread("袋里引用超过 " + EngineLimits.MaxBagRefs + " 个没找到绑定集合");
            return (null, null, true);   // 袋读完了、里面确实没有绑定集合
        }

        // 条目集合在两档挂的位置不同：modern 是 ControlBindingsCollection→_list(List&lt;Binding&gt;)→_items 数组，
        // 4.8 是 Collection&lt;Binding&gt;.items。这正是 <see cref="CollectionOf"/> 存在的理由（往下降一层再走前两步），
        // 所以这里不另开一条——它与"数条数"用的是同一条下降路，两处行为一致才对得上账。
        // 顺带解决容量陷阱：List/_items 是带空位的容量数组，CollectionOf 只收非空元素，不按长度数。
        // 整段兜住异常：这条链上任何一次元数据读失败都不能把整发采集掀翻，只能让"这个控件的袋没解出来"多记一笔
        try
        {
            foreach (ClrObject b in CollectionOf(coll, EngineLimits.MaxBindingsPerControl))
            {
                if (b.Type is null) continue;

                string pn = ReadString(Find(Slot.BindingPropName, b.Type), b) ?? "";
                if (!pn.Equals(EditValueProperty, StringComparison.Ordinal)) continue;

                if (!TryMemberInfoAt(b, out At? mi)) return Unread("这条绑定上没有 BindingMemberInfo 那一档");
                if (mi is null) continue;   // 这一条没有成员信息，接着找下一条
                string field = ReadStringAt(Find(Slot.MemberField, mi.Value.Type), mi.Value.Addr, mi.Value.Interior) ?? "";
                if (field.Length == 0) continue;
                string path = ReadStringAt(Find(Slot.MemberPath, mi.Value.Type), mi.Value.Addr, mi.Value.Interior) ?? "";
                return (field, path, true);
            }
        }
        catch (Exception e) { return Unread("展开绑定集合抛了 " + e.GetType().Name); }
        return (null, null, true);
    }

    /// <summary>袋这一路走不通的统一出口：日志留一句"卡在哪一步"，结果侧只多一个计数。
    /// 没有这句痕迹，"bindingMember 一片缺席"与"这套 BCL 的袋形状没见过"就分不出来了。</summary>
    private (string? Member, string? Path, bool BagRead) Unread(string why)
    {
        if (_warned.Add("bag:" + why)) Trace.Debug(Trace.Clr, "DataBindings 属性袋读到一半走不通：{Why}", why);
        return (null, null, false);
    }

    /// <summary>"到哪读"的三件套：类型、地址、是不是 interior 指针。袋与 BindingMemberInfo 在两档
    /// 都可能是引用，也可能是<b>内联结构</b>——ClrMD 的 <c>ReadStruct</c> 交回来的 <c>ClrValueType</c>
    /// 不派生自 <c>ClrObject</c>，套不进现成的读法，所以把三者绑在一起传，读到哪都带着"该不该加 interior"。</summary>
    private readonly record struct At(ClrType Type, ulong Addr, bool Interior);

    /// <summary>袋载体的地址：<b>引用</b>就读对象，<b>内联结构</b>就取字段地址。</summary>
    private static At? BagOf(ClrInstanceField f, ClrObject owner)
    {
        if (f.Type is not ClrType t) return null;
        return t.IsValueType
            ? new At(t, f.GetAddress(owner.Address), true)
            : new At(t, f.ReadObject(owner.Address, false).Address, false);
    }

    /// <summary>袋里那个"装着键值对的数组"：modern 是 <c>_values(Dictionary)→_entries</c>，
    /// 4.8 是 <c>objEntries</c> 本身。两条路都落到一个数组对象上，后面的读法就只有一套。</summary>
    private bool TryReadEntries(At bag, out ClrObject entries)
    {
        entries = default;
        if (Find(Slot.BagValues, bag.Type) is ClrInstanceField valsF)
        {
            ClrObject dict;
            try { dict = valsF.ReadObject(bag.Addr, bag.Interior); } catch { return false; }
            if (dict.IsNull || dict.Type is null) return true;   // 还没装过东西＝空袋
            if (Find(Slot.BagDictEntries, dict.Type) is not ClrInstanceField entF) return false;
            try { entries = entF.ReadObject(dict.Address, false); } catch { return false; }
            return true;
        }
        if (Find(Slot.BagObjEntries, bag.Type) is ClrInstanceField objF)
        {
            try { entries = objF.ReadObject(bag.Addr, bag.Interior); } catch { return false; }
            return true;
        }
        return false;   // 两档载体名都没认出来＝这套 BCL 的袋形状没见过
    }

    /// <summary>集合是不是<b>这个控件</b>自己的：<c>ControlBindingsCollection._control</c> 指回来的必须就是它。
    /// 这一眼是整条链的定盘星——没有它，"按类型找到的那个集合"完全可能是兄弟控件的。</summary>
    private bool OwnedBy(ClrObject coll, ClrObject control)
    {
        if (Find(Slot.BindingCollControl, coll.Type) is not ClrInstanceField ownF) return false;
        try { return ownF.ReadObject(coll.Address, false).Address == control.Address; }
        catch { return false; }
    }

    /// <summary>BindingMemberInfo 在两档挂的位置不同：modern 直接在 Binding 上，4.8 在 <c>bindToObject.dataMember</c>。
    /// 两档它自己都是内联结构，所以交出来的是地址，不是包装对象。</summary>
    private bool TryMemberInfoAt(ClrObject binding, out At? mi)
    {
        mi = null;
        if (Find(Slot.BindingMemberInfo, binding.Type) is ClrInstanceField miF) return AtOf(miF, binding.Address, ref mi);
        if (Find(Slot.BindToObject, binding.Type) is not ClrInstanceField boF) return false;
        ClrObject bo;
        try { bo = boF.ReadObject(binding.Address, false); } catch { return false; }
        if (bo.IsNull || bo.Type is null) return true;   // 还没建绑定对象＝确实没有成员信息
        if (Find(Slot.DataMember, bo.Type) is not ClrInstanceField dmF) return false;
        return AtOf(dmF, bo.Address, ref mi);
    }

    /// <summary>把"字段里那个可能是内联结构的东西"落成 <see cref="At"/>。读不出类型不是失败，
    /// 是"这一条没有成员信息"——调用方接着找下一条绑定。</summary>
    private static bool AtOf(ClrInstanceField f, ulong ownerAddr, ref At? mi)
    {
        if (f.Type is not ClrType t) return true;
        if (t.IsValueType) { mi = new At(t, f.GetAddress(ownerAddr), true); return true; }
        ClrObject o;
        try { o = f.ReadObject(ownerAddr, false); } catch { return false; }
        if (!o.IsNull && o.Type is not null) mi = new At(o.Type, o.Address, false);
        return true;
    }

    /// <summary>从"内联结构里的字符串字段"读文本（<see cref="ReadString"/> 那一份只吃 ClrObject）。</summary>
    private static string? ReadStringAt(ClrInstanceField? f, ulong addr, bool interior)
    {
        if (f is null) return null;
        try { return f.ReadString(addr, interior); } catch { return null; }
    }

    // ============================ 属性袋按 key 对号（D40：Control.Name；关窗标题不在袋里，见 StaticKeyNames 旁注）============================

    /// <summary>控件的 PropertyStore 属性袋里按 key 取一个字符串属性（<c>Control.Name</c>；关窗标题不走这条——见 StaticKeyNames 旁注）。
    /// 返回三态：<c>BagRead=false</c>＝key 静态字段没认出／袋形状没见过（<b>不能读成"这个属性是空的"</b>）；
    /// <c>BagRead=true</c> 而 <c>Value=null</c>＝袋读得通、里面确实没有这一条（或值不是字符串）。
    /// 只读目标进程自己的 key 号码＋条目数组，不吃写死的号码（见 <see cref="StaticKeyNames"/>）。</summary>
    public (string? Value, bool BagRead) PropertyBagString(ClrObject control, Slot keySlot)
    {
        int? key = StaticKey(keySlot, control.Type);
        if (key is null) return (null, false);
        if (Find(Slot.CtlBag, control.Type) is not ClrInstanceField bagF) return (null, false);
        At? bag;
        try { bag = BagOf(bagF, control); } catch { return (null, false); }
        if (bag is null) return (null, false);
        // 引用型载体为 null＝这个控件还没建过属性袋 ⇒ 确实没有属性，不是"没读到"
        if (!bag.Value.Interior && bag.Value.Addr == 0) return (null, true);
        try
        {
            if (Find(Slot.BagValues, bag.Value.Type) is ClrInstanceField valsF)
                return BagStringModern(bag.Value, valsF, key.Value);
            if (Find(Slot.BagObjEntries, bag.Value.Type) is ClrInstanceField objF)
                return BagStringFramework(bag.Value, objF, key.Value);
        }
        catch (Exception e) { return BagMiss("按 key 取属性抛了 " + e.GetType().Name); }
        return BagMiss("袋的载体既没有 _values 也没有 objEntries");
    }

    private (string? Value, bool BagRead) BagMiss(string why)
    {
        if (_warned.Add("bagkey:" + why)) Trace.Debug(Trace.Clr, "属性袋按 key 取属性走不通：{Why}", why);
        return (null, false);
    }

    /// <summary>目标进程自己的 Control 静态 key 字段读号码；读不到返回 null（并按槽位记一笔未命中）。
    /// ⚠ **域必须跟着这个控件的类型走**（<c>Control</c> 的 <c>Module.AppDomain</c>）：静态字段按 AppDomain 各存一份，
    /// 多域进程（4.8 尤其常见——插件/隔离域各自加载一份 WinForms）里两个域的 key 计数器号码可以不同，
    /// 拿错域的号码去对这个控件自己的袋，最坏撞中另一个字符串属性（<b>静默读错</b>），最好也是把"有 Name"报成"确实没有"。
    /// 类型问不出域时才退到构造时那个兜底域，并且要在日志里说清这一步是猜的。</summary>
    private int? StaticKey(Slot keySlot, ClrType? controlType)
    {
        _looked.Add(keySlot);
        if (!StaticKeyNames.TryGetValue(keySlot, out string[]? names)) return null;
        ClrType? ctl = WalkToBase(controlType, "System.Windows.Forms.Control");
        ClrAppDomain? dom = null;
        if (ctl is not null) { try { dom = ctl.Module?.AppDomain; } catch { } }
        if (dom is null && _domain is not null)
        {
            dom = _domain;
            if (_warned.Add("bagkey:domain-fallback"))
                Trace.Debug(Trace.Clr, "属性袋按 key 取属性：类型自己问不出 AppDomain，退回运行时第一个域读静态字段——多域进程里这个号码可能是错域的");
        }
        string domId = dom is null ? "" : $"{dom.Address}";
        if (_staticKeys.TryGetValue(keySlot, out var got) && got.Domain == domId) return got.Key;
        int? v = null;
        if (ctl is not null && dom is not null)
            foreach (string n in names)
            {
                ClrStaticField? sf = null;
                try { sf = ctl.GetStaticFieldByName(n); } catch { }
                if (sf is null) continue;
                try { v = sf.Read<int>(dom); } catch { v = null; }
                if (v is not null) { AddHit(Key(keySlot), n); break; }
            }
        _staticKeys[keySlot] = (v, domId);
        return v;
    }

    private static ClrType? WalkToBase(ClrType? t, string fullName)
    {
        for (ClrType? b = t; b is not null; b = b.BaseType)
            if (b.Name == fullName) return b;
        return null;
    }

    /// <summary>modern 档：<c>PropertyStore._values:Dictionary&lt;int,Value&gt;</c> → <c>_entries:Entry[]</c>。
    /// 条目 struct 的 <c>key</c> 是 int、<c>value</c> 是内联 <c>System.Value</c>（字符串本体在 <c>_object</c>）；
    /// 删过的条目 <c>hashCode</c> 为负（.NET Core 3+ 的 free-list 记法）跳过；只看 <c>_count</c> 以内的槽。
    /// 任一档字段名对不上就返回 <c>BagRead=false</c>，绝不猜。</summary>
    private (string? Value, bool BagRead) BagStringModern(At bag, ClrInstanceField valsF, int key)
    {
        ClrObject dict;
        try { dict = valsF.ReadObject(bag.Addr, bag.Interior); } catch { return (null, false); }
        if (dict.IsNull || dict.Type is null) return (null, true);
        if (Find(Slot.BagDictEntries, dict.Type) is not ClrInstanceField entF) return BagMiss("Dictionary 上没有 _entries");
        ClrObject arrObj;
        try { arrObj = entF.ReadObject(dict.Address, false); } catch { return BagMiss("Dictionary._entries 读不出"); }
        if (arrObj.IsNull) return (null, true);
        int limit = int.MaxValue;
        if (Find(Slot.BagDictCount, dict.Type) is ClrInstanceField cntF)
        {
            try { limit = cntF.Read<int>(dict.Address, false); } catch { return BagMiss("Dictionary._count 读不出"); }
        }
        ClrArray arr = arrObj.AsArray();
        int n = Math.Min(arr.Length, Math.Max(0, limit));
        for (int i = 0; i < n; i++)
        {
            ClrValueType ent = arr.GetStructValue(i);
            if (!ent.IsValid || ent.Type is null) return BagMiss("Dictionary Entry 类型读不出");
            if (Find(Slot.BagDictEntryHash, ent.Type) is not ClrInstanceField hashF ||
                Find(Slot.BagDictEntryKey, ent.Type) is not ClrInstanceField keyF ||
                Find(Slot.BagDictEntryValue, ent.Type) is not ClrInstanceField valF)
                return BagMiss("Dictionary Entry 字段名对不上");
            uint hash = ent.ReadField<uint>(hashF);
            if ((int)hash < 0) continue;   // 删掉的槽：free-list 标记为负
            if (ent.ReadField<int>(keyF) != key) continue;
            ClrValueType val = ent.ReadValueTypeField(valF);
            if (!val.IsValid || val.Type is null) return BagMiss("Entry.value 读不出");
            if (Find(Slot.BagValueObject, val.Type) is not ClrInstanceField objF) return BagMiss("System.Value 上没有 _object");
            return (BagObjectString(val.ReadObjectField(objF)), true);
        }
        return (null, true);
    }

    /// <summary>4.8 档：<c>Control.propertyStore</c>（内联结构）→ <c>objEntries:ObjectEntry[]</c>，
    /// 每条 <c>Key:Int16</c>＋<c>Value1:Object</c>（字符串本体就在 Value1；未用的槽 Key=0）。</summary>
    private (string? Value, bool BagRead) BagStringFramework(At bag, ClrInstanceField objF, int key)
    {
        if (key is < short.MinValue or > short.MaxValue) return BagMiss("key 号码超出 Int16（4.8 的 Key 是 Int16）");
        ClrObject entries;
        try { entries = objF.ReadObject(bag.Addr, bag.Interior); } catch { return BagMiss("objEntries 读不出"); }
        if (entries.IsNull) return (null, true);
        if (!entries.IsArray) return BagMiss("objEntries 不是数组");
        ClrArray arr = entries.AsArray();
        for (int i = 0; i < arr.Length; i++)
        {
            ClrValueType ent = arr.GetStructValue(i);
            if (!ent.IsValid || ent.Type is null) return BagMiss("ObjectEntry 类型读不出");
            if (Find(Slot.BagObjKey, ent.Type) is not ClrInstanceField keyF ||
                Find(Slot.BagObjValue, ent.Type) is not ClrInstanceField valF)
                return BagMiss("ObjectEntry 字段名对不上");
            if (ent.ReadField<short>(keyF) != (short)key) continue;
            return (BagObjectString(ent.ReadObjectField(valF)), true);
        }
        return (null, true);
    }

    private static string? BagObjectString(ClrObject o) =>
        o.IsNull || o.Type?.Name != "System.String" ? null : (string?)o;

    /// <summary>不走槽位缓存的字段查找，只给"包装对象内部"这类一次性场合用（那些类型分布散，缓存没收益）。</summary>
    private static ClrInstanceField? FindFieldRaw(ClrType t, string name)
    {
        for (ClrType? b = t; b is not null; b = b.BaseType)
        {
            try { foreach (ClrInstanceField f in b.Fields) if (f.Name == name) return f; }
            catch { }
        }
        return null;
    }
}
