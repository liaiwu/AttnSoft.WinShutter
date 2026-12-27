using Microsoft.Diagnostics.Runtime;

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
    /// <summary>原生树与它的节点。TreeView 是 Control（在控件那一支里收），<b>TreeNode 不是</b>——它是 Component，
    /// 只能像 <c>DataRow</c> 那样在堆上枚举、按"这是哪棵树的节点"归组（见 <see cref="Collect"/> 末尾那段）。</summary>
    private const string WinFormsTreeView = "System.Windows.Forms.TreeView";
    private const string WinFormsTreeNode = "System.Windows.Forms.TreeNode";

    /// <summary>认这几类**数据承载控件**（键名与计数仍叫 grids，见 CaptureReport 的 _meta.values）：
    /// DevExpress 的网格与列表框、TreeList（现网目标的形状，4.8/net8 实测从 dataSource 字段直达数据源），
    /// 与 WinForms 自带的 DataGridView（本仓库靶子的形状，net10 实测中间多一层 DataConnection 包装）、
    /// ListControl（ComboBox／ListBox／CheckedListBox 的共同基类，条目与数据源各在一档）、ListView（只有自有条目，没有 DataSource）。
    /// 认的是基类全名而不是实例类型名——靶里的假类就是照真 DevExpress 的全名做的。
    /// 走的是同一条 DataSourceResolver，控件类型只决定"从哪一栏进"，不决定解析规则。
    /// 原生 <c>TreeView</c> <b>刻意不在这一栏里</b>：它没有"这里本该带一张表"的语义，塞进来等于假报，
    /// 所以另走 <c>_meta.values.treeViews</c> 一根（见 <see cref="WinFormsTreeView"/> 与 <see cref="WinFormsTreeNode"/>）。</summary>
    private static readonly string[] DataBases =
    [
        "DevExpress.XtraGrid.GridControl",
        "DevExpress.XtraEditors.BaseListBoxControl",
        "DevExpress.XtraTreeList.TreeList",
        "System.Windows.Forms.DataGridView",
        "System.Windows.Forms.ListControl",
        "System.Windows.Forms.ListView",
    ];

    public static void Collect(ClrRuntime rt, CaptureOptions o, CaptureReport r)
    {
        ClrLayout lay = new(rt);
        // dump 里读出的句柄是**当年快照的数值**：不能拿去问今天的系统（会被回收给别人的窗口，安静答一个毫不相干的值）。
        // windowThread 整档闸掉；标题这条同理——只走托管文字段，不碰 Win32Ui.WindowTitle。
        bool live = o.DumpPath is null;
        ValuesMeta vm = new();
        Dictionary<ulong, string> tables = [];                 // DataTable 地址 → 表名
        Dictionary<ulong, HashSet<int>> records = [];          // DataTable 地址 → 堆上 DataRow 的 record 号
        Dictionary<ulong, List<TableOwner>> owners = [];       // DataTable 地址 → 指向它的控件（一个控件一条，各自带归属链）
        Dictionary<ulong, string> vias = [];                   // DataTable 地址 → 解析路径
        Dictionary<ulong, List<string>> srcNotes = [];          // DataTable 地址 → 解析时发现的注意事项
        // 元组里带上网格自己的句柄与所属顶层窗体：现网速查开几次就留几份结果表，光看表分不出谁是谁
        // 元组里 UiPath/Type 是给"解出了表、但那张表不在本趟扫到的 DataTable 里"那种自相矛盾的形状准备的——
        // 它也得进 unresolved 那根，不然判据 len(GridNotes)==len(Unresolved) 就不成立。
        List<(string Label, ulong Source, string Path, string? Note, int GridHwnd, string Owner, string? OwnerTitle, int OwnerHwnd, bool OwnerHasHandle, string Type, string? UiPath)> grids = [];
        Dictionary<string, int> formTypes = new(StringComparer.Ordinal);   // 顶层窗体类型 → 活实例数（泄漏线索，不是结论）
        List<EditorInfo> editors = [];
        // 窗口归属线程（editors[].windowThread）要问的是**哪个句柄**：自己有句柄问自己，没有就问最近一个
        // 有句柄的祖先。这里只把"该问谁"记下来（键是条目引用），真正出进程问系统放在排序之前——
        // tid 也是出网字段，排序键必须覆盖它（D43），排在排序之后就给"其余字段全等、只有线程不同"留下随机截断。
        Dictionary<EditorInfo, ulong> askHwnd = [];
        // 原生 TreeView：这一本收"哪棵树"（地址＋身份），另一本按节点自己的 owner 地址归组，末尾才配对——
        // 与 tables/records 同一套做法：归组不要求树先被扫到，所以仍然只需一趟堆枚举。
        List<(ulong Addr, ulong Root, TreeViewInfo Info)> trees = [];
        Dictionary<ulong, TreeNodes> tnodes = [];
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

                // 顶层窗体清单：是 Form 且 parent 为空 ⇒ 一个窗口。现网"关窗不释放"的病灶就要在这里数得出来。
                // 只报计数与有没有句柄这两件事实——IsDisposed 在 WinForms 里没有明面字段（埋在 state/BitVector32 里，
                // 位值随版本变），所以不写"已释放/未释放"这种读不出来的结论。
                if (lay.DerivesFrom(t, "System.Windows.Forms.Form") && IsTopLevel(lay, obj))
                {
                    string ft = t.Name ?? "?";
                    formTypes[ft] = formTypes.GetValueOrDefault(ft) + 1;
                    // 这里先收齐、末尾排完再截（与编辑器同一套）：截断若发生在堆枚举里（"先到先留 60"），
                    // 留下的是哪 60 个就跟着枚举顺序走，同一进程两发可能各留一半，--watch 的 diff 凭空多出删增。
                    ulong fh = lay.HandleOf(obj) ?? 0;
                    vm.Forms.Add(new FormInfo
                    {
                        Type = ft, SiteName = SiteOf(lay, obj, t), Hwnd = (int)fh,
                        // 标题：活句柄走系统侧（界面上显示的就是它），没句柄退托管存文字段——关了或没显示过的
                        // 窗体也能报出它最后一次设定的标题；判"还在不在/活着没"看 Hwnd，不靠标题缺席。
                        // ⚠ dump 档不碰系统侧（`live`＝false，理由与顺序都写在 TitleOf 上）：dump 里带句柄的窗体
                        // 只剩托管文字段可认，4.8 那档在"句柄建过"的窗体上给不出东西 ⇒ 这一格缺席是预期。
                        Text = TitleOf(lay, obj, fh, live),
                    });
                }

                // 原生 TreeView 单列一根（trees[]）：节点不是表，既不该进 tables[]，也不该塞进 unresolved[]——
                // 那根的每一条都在说"这里本该有一张表"，把树塞进去就是假报。它也不计入 GridsFound，
                // 于是 GridsUnresolved==len(Unresolved)==len(GridNotes) 这条判据不用背一件它不该背的事。
                if (lay.DerivesFrom(t, WinFormsTreeView))
                {
                    vm.TreeViewsFound++;
                    ulong tvh = lay.HandleOf(obj) ?? 0;
                    // 内部虚拟根的地址：认得出它，节点数与顶层数才有正确的扣法（现代档的"parent==null"那条判据
                    // 会把整棵树的顶层数压成 1，见 ClrLayout.Slot.TreeViewRoot）
                    ulong root = 0;
                    if (lay.FindDeclaredOn(ClrLayout.Slot.TreeViewRoot, t, WinFormsTreeView) is ClrInstanceField rootF)
                    {
                        try { root = rootF.ReadObject(obj.Address, false).Address; } catch { root = 0; }
                    }
                    trees.Add((obj.Address, root, new TreeViewInfo
                    {
                        Type = tn, SiteName = SiteOf(lay, obj, t), Hwnd = (int)tvh, Path = PathOf(lay, obj, live),
                    }));
                }

                if (DataBases.Any(g => lay.DerivesFrom(t, g)))
                {
                    vm.GridsFound++;
                    // 通用解析，不再假设"DataSource 本身就是 DataTable"：4.8 活进程实测行集合是 DataView 包着表，
                    // 也可能是 DataSet＋DataMember、BindingList，或 DX 的懒物化包装——形状不同、能不能给行也不同，
                    // 每种结局都必须有自己的名字，不能让"没读到"混进"这表没行"。
                    DataSourceResolver.Resolution res = DataSourceResolver.Resolve(lay, obj);
                    string label = SiteLabel(lay, obj, t);
                    ulong gh = lay.HandleOf(obj) ?? 0;
                    (string owner, string? ownerTitle, int ownerHwnd, bool ownerHasHandle) = OwnerChain(lay, obj, live);
                    if (res.HasTable(lay))
                        grids.Add((label, res.Table.Address, res.Via, res.Note, (int)gh, owner, ownerTitle, ownerHwnd, ownerHasHandle, tn, PathOf(lay, obj, live)));
                    else
                    {
                        // 身份给全：类型、站点名、自己的句柄、界面路径。文本视图最后由这根统一生成——
                        // 以前只有文本行，现网三条注记里有两条逐字节相同，谁也对不上屏幕上哪一个。
                        vm.Unresolved.Add(new UnresolvedInfo
                        {
                            Type = tn, SiteName = SiteOf(lay, obj, t), Hwnd = (int)gh,
                            Path = PathOf(lay, obj, live), Kind = res.Kind, Via = res.Via, Note = res.Note,
                        });
                    }
                }

                // 只认存值字段这一条判据。原先还认"带字段名的控件"（自家控件库一个编辑器基类接口的明面属性 FieldName），
                // 但那一档不是绑定来源：界面上用 DataBindings 绑的它多半空着，读出来会被当成列名误读，2026-12-24 撤档。
                ClrInstanceField? evF = lay.Find(ClrLayout.Slot.EditValue, t);
                if (evF is null) continue;

                EditorInfo e = new()
                {
                    Type = tn,
                    SiteName = SiteOf(lay, obj, t),
                    Path = PathOf(lay, obj, live),   // 界面路径：编辑器也多的是"运行时创建、没站点"的，光靠站点名认不出
                };
                ulong? h = lay.HandleOf(obj);
                if (h is null)
                {
                    vm.EditorsNoHandle++;
                    if (!warnedLayout)
                    {
                        warnedLayout = true;
                        Trace.Warn(Trace.Values, "这套 BCL 布局里没认出 Control 的句柄字段，本发所有 HWND 一律记 0（不影响值，影响跟界面树配对）；" +
                                    "{Type} 的真实字段：{Fields}", tn, ClrLayout.FieldNames(t));
                    }
                }
                else { e.Hwnd = (int)h.Value; if (h.Value == 0) vm.EditorsNoHandle++; }

                // 该问哪个句柄：自己没句柄的控件**没有自己的窗口**，只能问承载它的那个（最近一个有句柄的祖先）。
                // h is null＝这套 BCL 布局里连句柄字段都没认出来，连"问谁"都定不了，一律不问（上面已 warn）。
                if (h is not null)
                {
                    ulong ask = h.Value != 0 ? h.Value : AncestorHandleOf(lay, obj);
                    if (ask != 0) askHwnd[e] = ask;
                }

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
                    Trace.Debug(Trace.Values, "编辑器 {Type} 的值读不出：{Err}", tn, ex.GetType().Name);
                }

                // 「这编辑器绑的是哪一列」：绑定收在 Control 的 PropertyStore 属性袋里，两档都得解那个袋
                //（读法与为什么不能按 key 号码找，见 ClrLayout.EditValueBindingOf）。三态在这里分死：
                // 袋没解出来 → 只进 bindingBagsUnread，这条的 bindingMember 缺席是「没读到」；
                // 袋解开了却没有 EditValue 绑定 → 缺席就是「确实没绑」（手工赋值的编辑器正是这一格）。
                try
                {
                    (string? member, string? path, bool bagRead) = lay.EditValueBindingOf(obj);
                    if (bagRead) { e.BindingMember = member; e.BindingPath = path; }
                    else vm.BindingBagsUnread++;
                }
                catch (Exception ex)
                {
                    // EditValueBindingOf 自己该兜的都兜了；这里是最后一道——属性袋绝不能把整趟值层扫堆掀翻
                    vm.BindingBagsUnread++;
                    Trace.Debug(Trace.Values, "编辑器 {Type} 的绑定列名读不出：{Err}", tn, ex.GetType().Name);
                }

                editors.Add(e);
                continue;
            }

            // ADO 那四类一次问齐（按类型名缓存，见 ClrLayout.AdoOf）。**这两支跟 DataSourceResolver 的判点是同一件事，
            // 必须同批认派生**：只认表而行侧还按全名相等，表会进结果、行归不了组 ⇒ 报出来是一张"确实 0 行"的假空表，
            // 比从前整张看不见更坏（findings〈值层〉那条顺序硬约束）。
            ClrLayout.AdoKinds ado = lay.AdoOf(t);

            if (ado.Table)
            {
                vm.TablesSeen++;
                tables[obj.Address] = lay.ReadString(lay.Find(ClrLayout.Slot.TableName, t), obj) ?? "";
                continue;
            }

            if (ado.Row)
            {
                vm.RowsSeen++;
                if (lay.Find(ClrLayout.Slot.RowTable, t) is not ClrInstanceField tf ||
                    lay.Find(ClrLayout.Slot.RowRecord, t) is not ClrInstanceField rf)
                {
                    vm.RowsSkipped++;
                    if (vm.RowsSkipped == 1)
                        Trace.Warn(Trace.Values, "DataRow 的「表」与「record 号」这两档字段名对不上，行全跳过了；它的真实字段：{Fields}",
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

            // 原生树的节点。TreeNode 不是 Control（是 Component），进不了上面那一支，所以走与 DataRow 完全同一条路：
            // 整堆枚举、按"这是哪棵树的节点"归组。计数与文本都从这里取——Nodes 集合那一层只有顶层，
            // 拿不到"这棵树此刻铺开多少"，而现网要看的就是这个。
            // ⚠ 判据只有 DerivesFrom 一条。这里从前先用 tn.Contains("TreeNode") 预筛一道省代价，2026-12-26 撤掉：
            // 现场一棵业务树的派生节点类，**全名里不带 "TreeNode" 这一串**（命名空间里那个是 TreeView，不算），
            // 于是三千多条真节点一条都没进来；而被看见的恰好是同一棵树下另一批**条数几乎相同**的空文本普通
            // TreeNode（那些是应用自己塞的"显示展开箭头"占位）——两批只差一两条，光看数字发现不了漏了整套。
            // DerivesFrom 本来就有类型级缓存，那点预筛省下的开销不值这个错。
            // 教训见 findings〈界面上的树〉："省代价的预筛不能当判据"；按类型的节点账就是为这个加的。
            if (lay.DerivesFrom(t, WinFormsTreeNode))
            {
                vm.TreeNodesSeen++;
                // 归不进去的节点必须有名字，否则等式 sum(NodesOnHeap) + TreeNodesUnowned == TreeNodesSeen 就背不住
                if (lay.FindDeclaredOn(ClrLayout.Slot.TreeNodeOwner, t, WinFormsTreeNode) is not ClrInstanceField ownF)
                {
                    if (vm.TreeNodesUnowned == 0)
                        Trace.Warn(Trace.Values, "TreeNode 的「属于哪棵树」这一档字段名对不上，节点全按没挂上计；它的真实字段：{Fields}",
                            ClrLayout.FieldNames(t));
                    vm.TreeNodesUnowned++;
                    continue;
                }
                ClrObject ownObj;
                try { ownObj = ownF.ReadObject(obj.Address, false); } catch { ownObj = default; }
                if (ownObj.IsNull) { vm.TreeNodesUnowned++; continue; }   // 手工 new 出来还没 Add 的节点确实如此

                if (!tnodes.TryGetValue(ownObj.Address, out TreeNodes? g)) tnodes[ownObj.Address] = g = new TreeNodes();
                // 每棵树底下还垫着一个内部虚拟根（modern .NET 实测它是**普通 TreeNode**，按类型名筛不掉）。
                // 不在这里剔：虚拟根的地址只能从 TreeView._root 拿到（本轮第一发就是按类型名猜 +CollectionNode，
                // 结果 treeNodesInternal=0、每棵树都多半一个节点、顶层数掉成 1），所以这里一律照实收，
                // 末尾按 root 地址扣进 TreeNodesInternal。
                ulong par = 0;
                if (lay.FindDeclaredOn(ClrLayout.Slot.TreeNodeParent, t, WinFormsTreeNode) is ClrInstanceField parF)
                {
                    try { par = parF.ReadObject(obj.Address, false).Address; }
                    catch { par = ParentUnreadable; }   // 判不了顶层就明说，不猜成顶层也不猜成子节点
                }
                else par = ParentUnreadable;
                g.Nodes.Add((obj.Address, par));
                g.Types[tn] = g.Types.GetValueOrDefault(tn) + 1;   // 按类型记一笔：撞数漏读只有这一格能看出来
                // 文本三态：字段档没有＝读不出（计入 TextUnread）；字段在而值为 null＝这节点确实没有文本，是空串；
                // 有值才取。把前两种折一起，就会拿"没解出来"冒充"界面上是空白"。
                bool txtKnown = false; string txt = "";
                if (lay.FindDeclaredOn(ClrLayout.Slot.TreeNodeText, t, WinFormsTreeNode) is ClrInstanceField txtF)
                {
                    try
                    {
                        ClrObject tv = txtF.ReadObject(obj.Address, false);
                        txt = tv.IsNull ? "" : (string?)tv ?? "";
                        txtKnown = true;
                    }
                    catch { }
                }
                if (txtKnown) g.Texts.Add((obj.Address, txt)); else g.TextUnread++;   // 带地址：末尾要把虚拟根那条剔掉
            }
        }
        // 窗口归属线程这一档：dump 里读出的 Hwnd 是**当年那份快照的数值**，拿它问今天的系统会安静报回一个
        // 毫不相干的 tid，所以整档闸掉并明标 notApplicable，不给"看起来能用"的形状。
        if (r.Mode == "dump") r.Meta.NotApplicable.Add("values.windowThread");
        else FillWindowThreads(r, editors, askHwnd, vm);

        // 排序键必须是**全序**，否则"两发值层逐字节等"这条判据只在键碰巧唯一的地方成立。
        // 现网活进程实测（2026-12-27，真 4.8 进程）：29 条编辑器里 **11 条**在前四个键上全部并列
        // （Hwnd=0＋无站点＋ValueType 空＋Value=null——就是"运行时创建、句柄没建、值为 null、各绑不同列"那一批），
        // 而 `List.Sort` 不稳定，谁在前跟着堆枚举顺序走，GC 一动就漂；两发因此"集合相同、顺序不同"。
        // 更要紧的是编辑器超上限截断时"留下哪一批"也跟着漂。靶上永远看不出来：那 7 条（含 --many 造的 2050 条）
        // 恰好每条值都不同。补齐到 ValueState → Path（收集阶段就填好了）→ Type → BindingMember → BindingPath → ValueNote
        // （覆盖排序时点的**全部**出网字段；只加前几级仍会给"列名同、来源表不同"或"值同、Note 不同"留并列），
        // 剩下真并列的条目所有出网字段逐条全等，换序也看不出来。⚠ 同类排序一律照这条检查：键必须覆盖该时点所有会出网的字段。
        editors.Sort((a, b) =>
        {
            int c = a.Hwnd.CompareTo(b.Hwnd);
            if (c != 0) return c;
            // 同一个句柄必同一个线程，不同句柄可能同线程，所以这一级只在"并列往后走"时咬合；
            // 不进键就给"其余字段全等、只有归属线程不同"那批留下随机截断（D43 那条：键要覆盖全部出网字段）。
            c = a.WindowThread.GetValueOrDefault().CompareTo(b.WindowThread.GetValueOrDefault());
            if (c != 0) return c;
            c = string.CompareOrdinal(a.SiteName, b.SiteName);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.ValueType, b.ValueType);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Value, b.Value);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.ValueState, b.ValueState);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Path, b.Path);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Type, b.Type);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.BindingMember, b.BindingMember);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.BindingPath, b.BindingPath);
            if (c != 0) return c;
            return string.CompareOrdinal(a.ValueNote, b.ValueNote);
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
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Note, b.Note);
            if (c != 0) return c;
            c = a.GridHwnd.CompareTo(b.GridHwnd);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Owner, b.Owner);
            if (c != 0) return c;
            c = a.OwnerHwnd.CompareTo(b.OwnerHwnd);
            if (c != 0) return c;
            c = a.OwnerHasHandle.CompareTo(b.OwnerHasHandle);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.OwnerTitle, b.OwnerTitle);
            if (c != 0) return c;
            return string.CompareOrdinal(a.Type, b.Type);
        });
        foreach ((string label, ulong src, string path, string? note, int gridHwnd, string owner, string? ownerTitle, int ownerHwnd, bool ownerHasHandle, string type, string? uiPath) in grids)
        {
            if (!tables.TryGetValue(src, out string? name))
            {
                vm.Unresolved.Add(new UnresolvedInfo
                {
                    Type = type, SiteName = label == type ? null : label, Hwnd = gridHwnd, Path = uiPath,
                    Kind = "tableNotScanned", Via = path,
                    Note = $"解析到的表对象 0x{src:x} 不在本趟扫到的 DataTable 里（堆上表 {tables.Count} 张）",
                });
                continue;
            }
            // 指向这张表的控件**一个记一条**，各带自己那条归属链。旧口径是整张表只留排序后第一个网格的链，
            // 现网那种"多个网格共用一张表"的情形下，其余网格就再也指不回界面了。
            // 这里刻意不按 Label 去重：一趟堆枚举每个控件只进来一次，两条同名条目就是**货真价实的两个控件**
            // （现网运行时创建的控件既没站点也没句柄，标签与链都可能一样，条数本身就是信息，去重等于把它抹掉）。
            if (!owners.TryGetValue(src, out List<TableOwner>? list)) owners[src] = list = [];
            list.Add(new TableOwner
            {
                Label = label, Hwnd = gridHwnd, Owner = owner,
                OwnerTitle = string.IsNullOrEmpty(ownerTitle) ? null : ownerTitle,
                OwnerHwnd = ownerHwnd, OwnerHasHandle = ownerHasHandle,
            });
            if (!vias.ContainsKey(src)) vias[src] = path;
            else if (!vias[src].Contains(path, StringComparison.Ordinal)) vias[src] += " | " + path;
            if (note is not null)
            {
                if (!srcNotes.TryGetValue(src, out List<string>? nl)) srcNotes[src] = nl = [];
                if (!nl.Contains(note)) nl.Add(note);
            }
        }
        List<TableInfo> outTables = [];
        foreach ((ulong addr, List<TableOwner> refs) in owners
                     .OrderBy(kv => tables[kv.Key], StringComparer.Ordinal)
                     .ThenBy(kv => kv.Key))
        {
            if (outTables.Count >= EngineLimits.MaxTables) { Cut(vm, $"表只报前 {EngineLimits.MaxTables} 张（堆上共 {tables.Count} 张）"); break; }
            refs.Sort((x, y) =>
            {
                int c = string.CompareOrdinal(x.Label, y.Label);
                if (c != 0) return c;
                c = x.Hwnd.CompareTo(y.Hwnd);
                if (c != 0) return c;
                c = string.CompareOrdinal(x.Owner, y.Owner);
                if (c != 0) return c;
                c = string.CompareOrdinal(x.OwnerTitle, y.OwnerTitle);
                if (c != 0) return c;
                c = x.OwnerHwnd.CompareTo(y.OwnerHwnd);
                return c != 0 ? c : x.OwnerHasHandle.CompareTo(y.OwnerHasHandle);
            });
            outTables.Add(BuildTable(lay, rt, addr, tables[addr], refs,
                                     records.GetValueOrDefault(addr, []), vm,
                                     vias.GetValueOrDefault(addr, "(未知路径)"),
                                     srcNotes.GetValueOrDefault(addr)));
        }
        r.Tables = outTables;

        // MarkMisses 必须在所有 Find（包括建表时的列/存储槽位）之后跑，否则建表阶段的 miss 不会进 fields。
        vm.Forms = [.. vm.Forms.OrderBy(f => f.Type, StringComparer.Ordinal).ThenBy(f => f.Hwnd)
                                .ThenBy(f => f.SiteName, StringComparer.Ordinal).ThenBy(f => f.Text, StringComparer.Ordinal)];
        // 无句柄的顶层窗体数：必须在截断**之前**按全量数——截过的话"报出的 60 条里有几个"跟留下的是哪批走，
        // 而这个数要回答的是"堆上到底有几个关掉的窗体还挂着"，与报出几条无关（同一趟先算完，顺序不受排序影响）。
        vm.ClosedButAliveTopForms = vm.Forms.Count(f => f.Hwnd == 0);
        if (vm.Forms.Count > EngineLimits.MaxForms)
        {
            Cut(vm, $"顶层窗体识别到 {vm.Forms.Count} 个，排序后只报前 {EngineLimits.MaxForms} 个");
            vm.Forms.RemoveRange(EngineLimits.MaxForms, vm.Forms.Count - EngineLimits.MaxForms);
        }
        foreach ((string ft, int n) in formTypes.OrderBy(k => k.Key, StringComparer.Ordinal))
            if (n > 1)
            {
                string g = $"堆上同时有 {n} 个 {ft} 顶层窗体实例";
                if (!vm.RepeatedForms.Contains(g)) vm.RepeatedForms.Add(g);
                Trace.Debug(Trace.Values, g + "（关掉后仍被引用，或本来就有多个：只报计数，不下结论）");
            }
        // 未解析这一整块按 界面路径→类型→站点名→句柄→种类→字段链 排死（文本视图从它生成，两根永不漂移）
        vm.Unresolved.Sort((x, y) =>
        {
            int c = string.CompareOrdinal(x.Path, y.Path);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Type, y.Type);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.SiteName, y.SiteName);
            if (c != 0) return c;
            c = x.Hwnd.CompareTo(y.Hwnd);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Kind, y.Kind);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Via, y.Via);
            return c != 0 ? c : string.CompareOrdinal(x.Note, y.Note);
        });
        vm.GridNotes = [.. vm.Unresolved.Select(NoteText)];
        vm.GridsUnresolved = vm.Unresolved.Count;
        foreach (string g in vm.GridNotes) Trace.Debug(Trace.Values, g);

        // 原生树：先把每棵填完（TreeNodesInternal 要按**全部**树累计，等式才与 TreeNodesSeen 同域），
        // 再收齐→排序→再截（与编辑器／窗体同一套纪律：截断跟着堆枚举顺序走，两发就会各留一半）
        List<TreeViewInfo> filled = [];
        int internalAll = 0;
        foreach ((ulong addr, ulong root, TreeViewInfo ti) in trees)
        {
            if (!tnodes.TryGetValue(addr, out TreeNodes? g))
            {
                // "一棵树的节点一个都没归到"有两种成因，长得一样但意思相反，必须分开说
                ti.Note = vm.TreeNodesSeen == 0
                    ? "堆上没有 TreeNode 实例——这棵树是空的，或节点压根没创建（未 Databind／VirtualMode 都长这样）"
                    : $"扫到 {vm.TreeNodesSeen} 个 TreeNode 但没有一个归到这棵树上（owner 为空或字段档对不上，别读成空树）";
                continue;
            }
            // 虚拟根按 TreeView._root 的地址扣（现代档才有；4.8 那档认不出时 root=0，就按 parent==0 数顶层）
            int internalHere = root != 0 ? g.Nodes.Count(n => n.Addr == root) : 0;
            internalAll += internalHere;
            int badParent = g.Nodes.Count(n => n.Parent == ParentUnreadable);
            ti.NodesOnHeap = g.Nodes.Count - internalHere;
            ti.TopLevelNodes = root != 0
                ? g.Nodes.Count(n => n.Parent == root)
                : g.Nodes.Count(n => n.Parent == 0);
            List<string> tn = [];
            if (root == 0 && g.Nodes.Count > 0)
                tn.Add("没认出这棵树的内部虚拟根（TreeViewRoot 那档 (未命中)），topLevelNodes 按 parent==0 数——" +
                       "现代 WinForms 上这样会把顶层数压成 1，读到小的别当结论；Texts 同样剔不掉那一条，" +
                       "虚拟根自己的文本可能混在里面");
            if (badParent > 0) tn.Add($"{badParent} 个节点的 parent 读不出：没算进 topLevelNodes，也没当成子节点");
            if (ti.NodesOnHeap > 0 && ti.TopLevelNodes == 0)
                // ⚠ 这句不要再写"多半是虚拟根那一档换了名"：2026-12-26 现场证伪过（4.8 的 TreeView.root 就叫 root，
                // MetaProbe 在系统程序集里钉到），真因是**归进来的节点与 root 不是同一批**。只报事实，不猜成因。
                tn.Add("一个顶层都没判出来：这批节点里没有一个的 parent 等于 root 那一档读到的地址——" +
                       "root 与 parent 至少有一档不对，或者归进来的压根不是这棵树自己的节点（看 nodeTypes 里都是些什么类）；topLevelNodes 这次不可信");
            if (g.TextUnread > 0) tn.Add($"{g.TextUnread} 个节点的 text 这一档读不出（既没算进 Texts，也没当成空文本）");
            // 按类型的节点账：含内部虚拟根那一条，也含界面上没铺开的——它要说的是"这批对象是谁"，不是"界面上有几个"。
            ti.NodeTypes = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach ((string name, int n) in g.Types) ti.NodeTypes[name] = n;
            // 排序刻意是"空文本排到最后 → Ordinal → 地址"：光按 Ordinal，2026-12-26 现场那一发 3676 条空串
            // 把 200 个名额全占满，界面上明明挂着表名的一整批被截在名额之外（看上去就像"这树的文本都是空"）。
            // 地址兜底是为了确定性——同名节点很多时，两发截到的是同一批。
            List<string> texts = [.. g.Texts.Where(x => x.Addr != root)
                                      .OrderBy(x => x.Text.Length == 0 ? 1 : 0)
                                      .ThenBy(x => x.Text, StringComparer.Ordinal).ThenBy(x => x.Addr)
                                      .Select(x => x.Text)];
            // 空集合＝读了、确实没有（空树就是这样）；字段缺席只留给"text 这一档一个都没认出来"那种——
            // 判据别反过来写：本轮第一发就是拿"读出的条数"当条件，把一棵真空树的 [] 折成了缺席。
            if (texts.Count > 0 || g.TextUnread == 0)
            {
                if (texts.Count > EngineLimits.MaxTreeTexts)
                {
                    string trunc = $"树 \"{ti.SiteName ?? ti.Type}\" 的节点 text 共 {texts.Count} 条，排序后只报前 {EngineLimits.MaxTreeTexts} 条";
                    ti.TextsTruncated = trunc;
                    Cut(vm, trunc);
                    texts.RemoveRange(EngineLimits.MaxTreeTexts, texts.Count - EngineLimits.MaxTreeTexts);
                }
                ti.Texts = texts;
            }
            if (tn.Count > 0) ti.Note = string.Join("；", tn);
            filled.Add(ti);
        }
        vm.TreeNodesInternal = internalAll;   // 按全部树累计，等式才与 TreeNodesSeen 同域（截断只砍报出的那些棵）
        filled.Sort((x, y) =>
        {
            int c = string.CompareOrdinal(x.Path, y.Path);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Type, y.Type);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.SiteName, y.SiteName);
            if (c != 0) return c;
            c = x.Hwnd.CompareTo(y.Hwnd);
            if (c != 0) return c;
            c = x.TopLevelNodes.CompareTo(y.TopLevelNodes);
            if (c != 0) return c;
            c = x.NodesOnHeap.CompareTo(y.NodesOnHeap);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.TextsTruncated, y.TextsTruncated);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Note, y.Note);
            if (c != 0) return c;
            c = string.CompareOrdinal(JoinDict(x.NodeTypes), JoinDict(y.NodeTypes));
            if (c != 0) return c;
            return string.CompareOrdinal(JoinTexts(x.Texts), JoinTexts(y.Texts));
        });
        if (filled.Count > EngineLimits.MaxTreeViews)
        {
            Cut(vm, $"TreeView 扫到 {filled.Count} 棵，排序后只报前 {EngineLimits.MaxTreeViews} 棵（等式里的内部根按全部树算，不受这条影响）");
            filled.RemoveRange(EngineLimits.MaxTreeViews, filled.Count - EngineLimits.MaxTreeViews);
        }
        vm.TreeViews = filled;

        lay.MarkMisses();
        // 字典/list 顺序按堆枚举走会漂：fields 按槽位名、gridNotes 按文本排死，两发 diff 才稳定。
        vm.Fields = lay.Hit
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        // GridNotes 已由 Unresolved 生成并排过序，这里不再单独排（两根同源，见上）
        vm.Editors = editors.Count;
        vm.Tables = outTables.Count;
        r.Meta.Values = vm;

        if (vm.BindingBagsUnread > 0)
            Trace.Warn(r.Warnings, Trace.Values,
                $"{vm.BindingBagsUnread} 个编辑器的 DataBindings 属性袋没解出来（这套 BCL 的袋形状没见过）：这些条目的 bindingMember 缺席是「没读到」，不是「没绑」——" +
                "对一下 _meta.values.fields 里 ctlbag／bindingpropname／bindingmemberinfo 这几档，就知道是哪一层对不上");

        Trace.Info(Trace.Values, "值层 控件={Ctl} 编辑器={Ed}（值 {V} 条、不会解 {U} 条、无句柄 {NoHwnd} 个） 数据控件={Grid} 表={Tbl}/{TblSeen} 行={Rows} " +
                        "树={Tree}棵/{TreeNodes}节点（没归上的 {TreeOrphan}）",
            vm.ControlsScanned, vm.Editors, vm.EditorValuesRead, vm.EditorValuesUnsupported,
            vm.EditorsNoHandle, vm.GridsFound, vm.Tables, vm.TablesSeen, vm.RowsSeen,
            vm.TreeViewsFound, vm.TreeNodesSeen, vm.TreeNodesUnowned);

        if (editors.Count == 0 && vm.GridsFound == 0 && vm.TreeViewsFound == 0)
        {
            string m = sampleControl is null
                ? "值层没读到东西：堆上没有 System.Windows.Forms.Control 派生对象——这进程可能不是 WinForms 界面进程。"
                : "值层没读到东西：有 WinForms 控件，但编辑器、网格与树都没认出来——读取档对不上，" +
                  $"先看 {sampleControl.Name} 的真实字段再补候选名：" + ClrLayout.FieldNames(sampleControl);
            Trace.Warn(r.Warnings, Trace.Values, m);
            Trace.Unread(r, Trace.Values, "values.editors", "values.tables");
        }
        foreach (string cut in vm.Truncated) Trace.Warn(r.Warnings, Trace.Values, "值层已截断：" + cut);
    }

    private static void Cut(ValuesMeta vm, string what)
    {
        if (!vm.Truncated.Contains(what)) vm.Truncated.Add(what);
    }

    /// <summary>parent 读不出的哨兵（真实对象地址不会是 this），调用方按"判不了顶层"处理并写进 Note。</summary>
    private const ulong ParentUnreadable = ulong.MaxValue;

    /// <summary>一棵树在堆上归到的节点账。节点只记地址（父地址、文本各带一份），
    /// 顶层与虚拟根都等到末尾才判——虚拟根的地址来自 <c>TreeView._root</c>，与堆枚举先后无关。
    /// <see cref="TextUnread"/> 单独记：text 那一档没认出来时，既不能把这些节点当成"没有文本"，
    /// 也不能混进 Texts 里凑数。</summary>
    private sealed class TreeNodes
    {
        public List<(ulong Addr, ulong Parent)> Nodes = [];
        public List<(ulong Addr, string Text)> Texts = [];
        /// <summary>这棵树下按 CLR 类型全名数的节点对象条数（含内部虚拟根那一条）——
        /// 存在的理由只有一个：把"归进来的不是同一批节点"当场暴露出来（2026-12-26 现场撞数那一课）。</summary>
        public Dictionary<string, int> Types = [];
        public int TextUnread;
    }

    /// <summary>沿 <c>_parent</c> 往上找第一个有句柄的祖先（≤20 层，与 <see cref="PathOf"/> 同一个界），
    /// 找不到返回 0。存在的理由只有一条：<b>自己没句柄的控件根本没有窗口</b>，"这条窗口归谁"只能问承载它的那个窗口。</summary>
    private static ulong AncestorHandleOf(ClrLayout lay, ClrObject control)
    {
        ClrObject cur = control;
        for (int i = 0; i < 20; i++)
        {
            if (cur.Type is null) return 0;
            if (lay.Find(ClrLayout.Slot.CtlParent, cur.Type) is not ClrInstanceField pf) return 0;
            ClrObject p;
            try { p = pf.ReadObject(cur.Address, false); } catch { return 0; }
            if (p.IsNull) return 0;
            ulong? ph = lay.HandleOf(p);
            if (ph is > 0) return ph.Value;
            cur = p;
        }
        return 0;
    }

    /// <summary>给报得出的编辑器补 <see cref="EditorInfo.WindowThread"/>（窗口归属线程）。
    /// 按<b>去重后的句柄</b>问，一个窗口一次调用；两个自述计数同时落在这里，语义见 <see cref="ValuesMeta"/>。
    /// ⚠ 调用方负责别在 dump 上走这条路（那里 <c>Hwnd</c> 是当年快照的数值，问出来的是别人家的窗口）。</summary>
    private static void FillWindowThreads(CaptureReport r, List<EditorInfo> editors, Dictionary<EditorInfo, ulong> askHwnd, ValuesMeta vm)
    {
        HashSet<uint> osTids = [.. r.Threads.Select(t => t.OsThreadId)];
        uint targetPid = r.ProcessId > 0 ? (uint)r.ProcessId : 0;   // 凭据：答回别的进程 ⇒ 句柄值已被回收给别人
        Dictionary<ulong, uint> asked = [];
        vm.WindowThreadViaAncestor = 0;
        vm.WindowThreadUnmatched = 0;
        foreach (EditorInfo e in editors)
        {
            if (!askHwnd.TryGetValue(e, out ulong hwnd)) continue;
            if (!asked.TryGetValue(hwnd, out uint tid)) asked[hwnd] = tid = Win32Ui.WindowThreadId(hwnd, targetPid);
            if (tid == 0) continue;      // 问不出来（句柄已销毁）：字段缺席，不拿 0 冒充一条线程号
            e.WindowThread = tid;
            if (e.Hwnd == 0) vm.WindowThreadViaAncestor++;
            if (!osTids.Contains(tid)) vm.WindowThreadUnmatched++;
        }
    }

    /// <summary>沿 parent 链往上走（≤20 层），返回"顶层 › … › 本控件"的可读链、顶层的句柄与是否有句柄。
    /// 链上只有类型名与站点名（都是结构、不是业务文本）。</summary>
    private static (string Owner, string? OwnerTitle, int OwnerHwnd, bool OwnerHasHandle) OwnerChain(ClrLayout lay, ClrObject control, bool live)
    {
        List<string> chain = [];
        ClrObject cur = control, top = control;
        for (int i = 0; i < 20 && !cur.IsNull && cur.Type is not null; i++)
        {
            string? tn = cur.Type.Name;
            if (tn is null) break;
            string? site = SiteOf(lay, cur, cur.Type);
            chain.Add(string.IsNullOrEmpty(site) ? tn : $"{tn}[{site}]");
            top = cur;
            if (lay.Find(ClrLayout.Slot.CtlParent, cur.Type) is not ClrInstanceField pf) break;
            ClrObject p;
            try { p = pf.ReadObject(cur.Address, false); } catch { break; }
            if (p.IsNull) break;
            cur = p;
        }
        chain.Reverse();
        int topHwnd = (int)(lay.HandleOf(top) ?? 0);
        string? topText = TitleOf(lay, top, (ulong)topHwnd, live);   // 同上：没句柄的窗体退托管存文字段
        return (chain.Count == 0 ? "(读不到父链)" : string.Join(" › ", chain), topText, topHwnd, topHwnd != 0);
    }

    /// <summary>排序并列时才用：把树的两档出网集合拼成可比串（不并列就不调，没有额外开销）。</summary>
    private static string JoinDict(SortedDictionary<string, int>? d) =>
        d is null ? "\0" : string.Join("\u0001", d.Select(kv => kv.Key + "=" + kv.Value));

    private static string JoinTexts(List<string>? t) =>
        t is null ? "\0" : string.Join("\u0001", t);

    /// <summary>窗体/控件的标题，两条路按顺序：<b>活句柄先走系统侧</b> <see cref="Win32Ui.WindowTitle"/>
    /// （那才是标题栏上此刻显示的东西），拿不到再退<b>托管存文字段</b>（<see cref="ClrLayout.Slot.CtlText"/>）。
    /// 这条退路只在 <b>.NET Framework 4.8 上兑现</b>（字段 <c>text</c> 实存标题）；modern .NET 的 <c>_text</c>
    /// 是空壳——D40 实测过它的 <c>PropertyStore</c> 里也**没有**标题条目（只有 Name／Size 等），所以 modern
    /// 侧关掉的窗体仍报不出标题，不是漏解了哪个 key。别把字段命中当"读到了"，也别把"袋里没这条"编成候选名。
    /// ⚠ <b>dump 档（<paramref name="live"/>=false）不碰系统侧</b>：dump 里的句柄值是当年快照的数值，
    /// 拿它问今天的系统会问到恰好占着同一句柄值的那扇窗（回收复用），回来一个毫不相干的窗口标题还长得完全正常——
    /// 与 <see cref="EditorInfo.WindowThread"/> 整档闸掉是同一条理由；dump 下只认托管文字段（4.8 的 <c>text</c> 兑现，
    /// modern 的 <c>_text</c> 空壳 ⇒ 缺席）。</summary>
    private static string? TitleOf(ClrLayout lay, ClrObject o, ulong hwnd, bool live)
        => (live ? Win32Ui.WindowTitle(hwnd) : null) ?? lay.ReadString(lay.Find(ClrLayout.Slot.CtlText, o.Type), o);

    /// <summary>控件的界面路径：<c>顶层窗体标题/容器/本控件/</c>（尾带 <c>/</c>，分段约定同 <see cref="NodePath"/>，
    /// 段内的 <c>/</c> 换成 <c>∕</c>，这样一条路径不会被拆成两段）。走的是与 <see cref="OwnerChain"/> 同一条
    /// <c>_parent</c> 链，只是把形状换成**能跟 UiNode.Path／UiANode.Path 并列给人比对**的那种。并列不等于互校：
    /// 工具不拿这两条串比对方，等长双链那层已按用户决定不做（依据与翻案触发器见 <see cref="PathCheckInfo"/>）。
    /// 段名依次取：顶端窗体标题（见 <see cref="TitleOf"/>：活句柄走系统侧、没句柄退托管文字段；
    /// **dump 档不碰系统侧**，只认托管文字段 ⇒ 4.8 上带句柄主窗的标题会退成下一档 `Control.Name`）→ 站点名 → `Control.Name`（明面字段两档都
    /// 未命中；D40 起从 PropertyStore 属性袋按 key 对号读）→ 类型全名。上限 20 层；
    /// 链上某层连类型都读不出就整条放弃（字段缺席），不给半条路径让人当完整的读。</summary>
    private static string? PathOf(ClrLayout lay, ClrObject control, bool live)
    {
        List<string> seg = [];
        ClrObject cur = control;
        for (int i = 0; i < 20; i++)
        {
            string? tn = cur.Type?.Name;
            if (tn is null) return null;
            string? title = lay.DerivesFrom(cur.Type, "System.Windows.Forms.Form")
                ? TitleOf(lay, cur, lay.HandleOf(cur) ?? 0, live) : null;
            string? site = SiteOf(lay, cur, cur.Type);
            string? name = lay.ReadString(lay.Find(ClrLayout.Slot.CtlName, cur.Type), cur);
            // Name 两档都不是明面字段（CtlName 的候选两档都未命中）：D40 起按属性袋 key 对号补上
            if (string.IsNullOrEmpty(name)) name = lay.PropertyBagString(cur, ClrLayout.Slot.BagNameKey).Value;
            string pick = NonEmpty(title) ?? NonEmpty(site) ?? NonEmpty(name) ?? tn;
            seg.Add(NodePath.Seg(pick));
            if (lay.Find(ClrLayout.Slot.CtlParent, cur.Type) is not ClrInstanceField pf) break;
            ClrObject p;
            try { p = pf.ReadObject(cur.Address, false); } catch { break; }
            if (p.IsNull) break;
            cur = p;
        }
        seg.Reverse();
        return string.Join(NodePath.Sep.ToString(), seg) + NodePath.Sep;
    }

    private static string? NonEmpty(string? s) => string.IsNullOrEmpty(s) ? null : s;

    /// <summary>未解析控件的文本视图：界面路径打头（一眼定位），后面才是类型、站点名、结局与走过的字段链。
    /// 字段链那个词从"路径"改成"字段链"是因为界面路径也进来了，两个"路径"混在一行里读会读错。</summary>
    private static string NoteText(UnresolvedInfo u) =>
        $"{u.Path ?? "(无界面路径)"} ｜ {u.Type} 站点名={u.SiteName ?? "(无站点)"} → {u.Kind}（字段链 {u.Via}）" +
        (u.Note is null ? "" : "：" + u.Note);

    private static bool IsTopLevel(ClrLayout lay, ClrObject o)
    {
        if (lay.Find(ClrLayout.Slot.CtlParent, o.Type) is not ClrInstanceField pf) return true;
        try { return pf.ReadObject(o.Address, false).IsNull; } catch { return false; }
    }

    /// <summary>网格标签：优先站点名（设计期真名），没有就用类型名——归属这一跳必须能被使用者核对。</summary>
    private static string SiteLabel(ClrLayout lay, ClrObject obj, ClrType? t)
    {
        string? s = SiteOf(lay, obj, t);
        return string.IsNullOrEmpty(s) ? t?.Name ?? "?" : s!;   // ! 的理由见 CaptureEngine.Capture 开头那条（4.8 没标 NotNullWhen）
    }

    private static string? SiteOf(ClrLayout lay, ClrObject obj, ClrType? t)
    {
        if (lay.Find(ClrLayout.Slot.CtlSite, t) is not ClrInstanceField siteF) return null;
        ClrObject site;
        try { site = siteF.ReadObject(obj.Address, false); } catch { return null; }
        if (site.IsNull || site.Type is null) return null;
        return lay.ReadString(lay.Find(ClrLayout.Slot.SiteName, site.Type), site);   // null＝读不到，不是"没名字"
    }

    /// <summary>一张表：列（名与存储数组的元素类型）+ 行（按 record 升序）+ 哪几个控件指向它、各自归属哪个窗体。</summary>
    private static TableInfo BuildTable(ClrLayout lay, ClrRuntime rt, ulong addr, string name,
                                        List<TableOwner> refs, HashSet<int> recs, ValuesMeta vm,
                                        string path, List<string>? notes)
    {
        TableInfo ti = new()
        {
            Name = name, Owners = refs, RowCount = recs.Count, Via = path,
            Notes = [.. notes ?? []],
        };
        List<ClrObject> storages = [];
        ClrObject tobj = rt.Heap.GetObject(addr);
        bool colsCut = false;
        foreach (ClrObject col in Columns(lay, tobj))
        {
            if (ti.Columns.Count >= EngineLimits.MaxColumns) { colsCut = true; Cut(vm, $"表 \"{name}\" 列只报前 {EngineLimits.MaxColumns}"); break; }
            string colName = lay.ReadString(lay.Find(ClrLayout.Slot.ColName, col.Type), col) ?? "";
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

        // 身份键在列名读完之后算（行、值都会变，表名与列名不会）：现场结果表八成都市没有表名，跨快照全靠这一串认人
        ti.Fingerprint = FingerprintOf(name, [.. ti.Columns.Select(c => c.Name)], colsCut);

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

    /// <summary>表的身份键：表名 ＋ 列名按**声明顺序**（列序来自列集合的下标，不是堆枚举顺序，所以本来就稳定）走 FNV-1a 64 位，
    /// 出 16 位十六进制；<paramref name="columnsCut"/> 为真（列被 <c>MaxColumns</c> 截过）时末尾多一个 <c>+</c>，
    /// 让"截出来的键"不会被误当成"完整列名的键"。
    /// ⚠ 刻意不用 <c>string.GetHashCode()</c>：String 的哈希按进程随机化，两发之间、CLI 与 MCP 之间就对不上，
    /// 而这条键唯一的作用就是跨快照、跨进程认同一张表。列名先算再算行，是因为值会变而列名不会。</summary>
    internal static string FingerprintOf(string tableName, string[] columnNames, bool columnsCut)
    {
        const ulong offset = 0xcbf2_9ce4_8422_2325, prime = 0x100_0000_01b3;
        ulong h = offset;
        // 名字的长度先进哈希：不然 ("ab","c") 与 ("a","bc") 会喂出同一条字节流
        void Mix(ulong v) { for (int i = 0; i < 8; i++) { h ^= (v >> (8 * i)) & 0xff; h *= prime; } }
        void MixStr(string s) { Mix((ulong)s.Length); foreach (char c in s) { h ^= c; h *= prime; } }
        // 表名先进哈希：靶上实测「明细A」「明细B」「控制器表」七张表都只有一列且都叫 K，只喂列名会撞成一个键。
        // 现网结果表八成都市没名字（Name 为空串），那种时候它自然退化回列名集合——仍是 schema 键，不是实例键。
        MixStr(tableName ?? "");
        Mix((ulong)columnNames.Length);
        foreach (string n in columnNames) MixStr(n);
        return h.ToString("x16", System.Globalization.CultureInfo.InvariantCulture) + (columnsCut ? "+" : "");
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
