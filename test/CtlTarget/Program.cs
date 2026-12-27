// 控件靶进程：**答案已知的假数据**，用来验值层读法与 HWND 连接键，不连任何生产进程。
// 期望输出写死在这段注释里——打出来对不上就是工具错，不是这个进程的问题。
//
//   test/FieldProbe：FieldProbe <本进程 pid> FakeEdit   → 链上只该看到 fEditValue，没有别的存值/字段名档
//   值层 `--values` 打本进程的期望（2026-12-24 起实测全中；2026-12-25 接上列表控件后整份重新对过一遍）：
//     editors **7** 条（按 Hwnd→windowThread→站点名→值类型→值→值状态→Path→类型→绑定列→绑定路径→ValueNote 全序排（D43）；**没有 fieldName 这一列**，见文件末尾 FakeEdit 的说明）：
//         2026-12-23 07:47:30  value  System.DateTime                 ← 装箱 DateTime（editA）
//         "示例客户甲"           value  System.String                  ← 装箱 string（editB）
//         null                  null（这格必须写出来，不是崩、也不是字段缺席） ← editNull
//         1234                  value  System.Int32，且 siteName="editSited"
//         "AAA-0001"            value  System.String                  ← editBound：值不是谁赋的，是**绑定**从
//                                                          「样例表」第 0 行 CODE 列拉过来的（期望见 ⑭）
//         "A-1"                 value  System.String                  ← editBoundPath：同上，来自 DataSet 的 明细A.K
//         null                  null                                  ← editBoundOther：绑的是 Text，
//                                                          EditValue 没被填 ⇒ 这一格必须还是 null（反面证据）
//       前三条没设 Site，托管侧读不到 Name（modern .NET 的 Control.Name 收在属性袋、不是明面字段）→
//       siteName 字段缺席是**正确结果**；它们的真名（editA/editB/editNull）在 UIA 节点的 AutomationId 里，
//       按 editors[].hwnd 一跳配对，实测 7/7 全上（2026-12-27 ⑭ 那三条加入后一起数）。
//     tables 14 条（数据控件共 **33** 个 → 14 张出表、16 条进 unresolved（gridNotes 是它的文本视图）；
//       2026-12-25 值层改成认派生类之后，这组数从 28/12/15 变成 32/14/16，多出来的是 ⑧ 那四个形状；
//       同日把归属改成"一个控件一条"时又加了「gridShared」那个共用控件 ⇒ 33/14/16，出表数不变；
//       按表名 Ordinal 排序，两张没起名的结果表在最前，其余见下面"通用数据源形状"与"四条缺口"两段）：
//       "三方表" 2 行 × 2 列，**owners 出两条**（2026-12-25 改：旧契约这里是一条标签串加一组 Owner* 标量，
//         只取排序后第一个指向者，第二个就在结果里消失了）：
//         ① "DevExpress.XtraGrid.GridControl"（那个假类的全名就是要跟真 DevExpress 一样，值层认网格靠类型名；
//            **不能用 file 修饰**，file 类型会被编译器改名，就永远匹配不上），链只有它自己（假类没有 parent）
//         ② "System.Windows.Forms.DataGridView"（gridShared），链走到主窗
//         表本身仍只报**一张**——两张就是错的（同一张 DataTable 被两个控件指向，不是两张表）
//       "样例表" 3 行 × 6 列，owners 一条 ["System.Windows.Forms.DataGridView"]，列序与值都固定：
//     fields.gridsource 必须出**三个**名字 ["<DataSource>k__BackingField","_dataSource","dataSource"]：同一槽位在
//       DX 假网格、DataGridView 与 ListControl（ComboBox/ListBox 的基类，2026-12-25 接进来）上各命中一档，
//       只留一个就等于把另两条档说假。fields.ctlhandledirect 必须是 ["(未命中)"]（net10 走包装对象那条）
//       下面这几列写的是**表里躺的值**，其中 UID 那列按设计读不出来（Guid 没有专用 storage，落到 ObjectStorage）：
//       期望是每格 «不会解» ＋ 该表 Unread 一条「列 "UID" 的 …ObjectStorage 这一档«不会解»」，**不是**那些 3f2504e0 串。
//       CODE(String) | PRICE(Decimal) | QTY(Int32) | FLAG(Boolean) | TS(DateTime) | UID(Guid)
//       AAA-0001       | 1.25         | 12         | true        | 2026-12-23 07:47:30 | 3f2504e0-…-01
//       BBB-0002 乙型   | 3000.50      | 0          | false       | 2026-12-23 00:00:00 | 3f2504e0-…-02
//       （空）          | 0            | -1         | true        | （空）              | 3f2504e0-…-03
//       注意 PRICE 的尾零要保住（`3000.50` 不是 `3000.5`）——decimal 按 InvariantCulture 原样出，丢了尾零就是又造了个数。
//     `CtlTarget.exe --many-forms 65`（默认 0）再造 65 个**不 Show** 的顶层窗体（各带唯一站点名 bulkForm0000…，
//       没有句柄、不进两棵树），用来验窗体清单的截断是确定的：期望 Forms 恰 60 条 = PickForm×2 ＋ 幽灵窗体 2
//       （`GhostHeldForm`／`GhostFreeForm`，见文件末尾"关掉但还有人引用"那段）＋ bulkForm0000…0055
//       （按 Type→Hwnd→SiteName 排，主窗句柄非 0 排在最后、先被截），`Truncated` 带「识别到 **70** 个」
//       （65 ＋ 主窗 ＋ PickForm×2 ＋ 幽灵 2），且同一进程两发的 Forms 序列完全相同。站点名是**倒着发**的，所以
//       bulkForm0000…0055 恰好是**最后创建**的那一批：代码若退化成"先到先留"，留下的就是 bulkForm0064…0009，一眼可辨。
//       （旧：这两行写的是「68 个 / 到 0057」，漏数了两个幽灵窗体；2026-12-25 两次独立实测都是 70／0055）
//     `CtlTarget.exe --many 2050`（默认 0）再多加 2050 个只存在于堆上的假编辑器（不进 Controls，别把两棵树撑爆），
//       用来验"收齐→排序→再截"：期望 editors 恰 2000 条、editorValuesSeen 仍是 **2057**（2050＋默认 7；
//       ⑭ 加三条绑定编辑器之前是 2054）、truncated 带总数，
//       且同一进程两发的编辑器序列完全相同（截断若跟着堆枚举顺序走，这条就会翻）。
//     通用数据源形状（网格那一侧 17 个：DX 假网格 15 ＋ DataGridView 2；列表类 8 个见下面"四条缺口"那段）的期望：
//       "过滤表"  ← gridDV：数据源是 DataView，rowcount 必须是 **4（DataTable 全量）**而不是界面上的 2，
//                   且 notes 里要出现「设了 RowFilter…界面只是过滤后的子集」与 Sort="CODE ASC"
//       "明细B"    ← dxMember：via 含 `tables[明细B]`（DataSet 按 DataMember 命中）
//       "明细A"    ← dxFirst ：via 含 `tables[0]`（DataMember 留空，按源侧语义取首表）
//       dxWrong（dataMember="没这张表"）→ 不出表，进 gridNotes，且必须把现有表名摊出来
//       dxPoco / dxBind → 不出表，进 gridNotes 且 kind=objectList，条数分别为 2 与 1（不许报 0 行）
//       dxEmptyList → 同样 kind=objectList，但条数必须是 **0**（确实是空），不能报成"条数读不出"
//     2026-12-25 靶形：①–④ 是四条缺口（**一正一反**），⑤ 是控制器回退与自有条目的先后；
//     答案写死在这里，打出来对不上就是工具错：
//       ① 控制器回退缺 mainView 一跳：gridMainView → 表"控制器表" 2 行 × 1 列，
//          via 含 `mainView→dataController→listSource`（dataSource 是空的，不经主视图就走不通）；
//          反例 gridNoRows → 进 gridNotes，kind=nullListSource，**不许报成 0 行**
//       ② BindingSource 没解包：gridBs → 表"源表" 2 行，via 含 `dataSource→BindingSource.dataSource`；
//          gridBsMember → via 含 `tables[子表二]`（DataMember 从 BindingSource 那一侧带出来）；
//          gridBsNested → 还是"源表"（BS 套 BS 连跳两层）；
//          反例 gridBsDead → 进 gridNotes，kind=objectList「读到 0 条」：没绑东西的 BindingSource
//          自己就带一个空 _innerList，"没绑"与"绑了个空列表"在堆上长得一样，工具不分辨这两种成因，
//          只保证不把它报成"表是空的"
//       ③ 列表控件没接线：comboBound → 表"组合表" 2×2；treeBound → 表"树表" 2×2，
//          via 含 `tables[树表]`（TreeList 绑表与网格同一档，DataSet＋DataMember 也一样走得通）；
//          comboOwn → objectList「读到 3 条」；listOwn「读到 4 条」；
//          listViewOwn → 「读到 **12** 条」（12 项在 20px 高的框里：报 12 才是总条数，报个位数就是读到了可见项数）；
//          treeOwn → 「读到 2 条」（nodes→nodesCore，与 ComboBox 走同一条计数路，没有新特例分支）；
//          反例 comboEmpty → objectList 且**读到 0 条**（确实是空，不是"条数读不出"）
//       ④ 条数被列上限截：comboLong 有 305 条手工项 → 期望 **读到 305 条**
//          （旧写法在"没有计数字段就逐个元素数"那条路上借了列上限 300，会报成 300 条）
//       ⑤ 控制器回退与自有条目的先后（软/硬失败分档，不是第四条缺口）：
//          dxListOwn：dataAdapter 为空（软失败）＋ items 有 3 个手工项 → objectList「读到 3 条」
//          dxListNull：dataAdapter 在、listSource 空（硬失败）、items 为空 → nullListSource，
//          **不许被空的 items 报成「确实 0 条」**（dump 里的 DX 列表框正是这个形状）
//     ⑥ 界面路径（2026-12-25 新加；**2026-12-27 D40 后段名多出真名**）：`editors[].path` 与 `_meta.values.unresolved[].path`
//       形状 `顶层窗体标题/容器/本控件/`，段名依次取 顶层标题 → 站点名 → `Control.Name` → 类型全名
//       net10 靶实测（D40：Control.Name 从 PropertyStore 属性袋按 key 对号读出来之后）：
//         editSited → 对照窗体/editSited/                                      ← 站点名那一段对上了
//         editA     → 对照窗体/panel1/editA/                                   ← 两段都是属性袋里的 Name（旧：Panel / 编译器改名类）
//         editBound → 对照窗体/editBound/                                      ← Name 由 ⑭ 的绑定形状一起给出
//         comboPath → 对照窗体/pnlSited/System.Windows.Forms.ComboBox/          ← 容器有站点；该控件没设 Name，仍退类型全名
//         comboEmpty→ 对照窗体/comboEmpty/，且 kind=objectList「读到 0 条」    ← 设了 Name，所以出真名
//       ⚠ 那几个假网格不挂任何窗体 ⇒ 整条路径只有它自己一段（`dxListNull/`）。**这等于说它不在界面上**，
//          别把它读成"有个窗体叫 dxListNull"；链顶不是 Form 时就是这个形状。
//       ⚠ `fields.ctlname` **两档都必须是 ["(未命中)"]**：那说的是明面字段不存在（net10 靶与现网 4.8 活进程各实测过，
//          旧：以为 4.8 的 nameValue 是明面字段，2026-12-25 现网改判）——**不代表 Name 读不到**：D40 走属性袋，
//          命中回显在 `fields.bagnamekey`（modern `s_namePropertyProperty`／4.8 `PropName`）与 Bag* 那几档，期望见 **⑰**。
//          没设 Name 的控件才退类型全名；带真名的定位仍可走 UIA 的 AutomationId（下面回溯键那一段）
//       回溯键（同批，`--values`＋`--uia` 同开时）：`editors[].uiaPath`／`unresolved[].uiaPath` ＋ `.automationId`，
//         由 UIA 树算：段=AutomationId，同父撞车才加 [i]，没 id 的段用 `Name#ControlType[i]`
//           editA   → ctlTargetForm/panel1/editA        comboOwn → ctlTargetForm/comboOwn
//           comboPath（故意没命名）→ ctlTargetForm/pnlSited/#ComboBox[0]
//         ⚠ 顶端段是 AutomationId（ctlTargetForm），人读那条是窗体标题（对照窗体）——同一条链的两个视图，别当成两条链
//         `_meta.values.pathCheck` 期望：**WithKey 15**（Anchored 14 或 15、ViaHandle 1 或 0，两个数按下面的
//           等式互相兜；主窗被**最小化**时必定是 14＋1，见 ⑮）、HandleFailed 0、HandleTimeout false、NoHandle 10、
//           Ambiguous 0、**DuplicatePaths 0、DuplicateIds 0**；valueItems = editors **7** + unresolved 16 + treeViews 2 = **25**
//           （旧：unresolved 15 / valueItems 21 / NoHandle 9，2026-12-25 加进 ⑧ 那四个形状后各 +1；那个 +1 就是 gFakeTbl——
//           它没有句柄，也不该有。其后 ⑭ 再加三条编辑器 ⇒ 22→25，2026-12-27 实测）
//           后两个数为 0 才是"只靠 AutomationId 就能唯一指到控件"的证据；NoHandle 那 10 条（假网格与堆上控件）
//           UIA 里根本没有节点 ⇒ uiaPath/automationId 字段缺席，**回溯不了，不是没读到**
//           ⚠ ViaHandle/NotInUia **不是恒 0**（旧口径"靶的窗口全可见，第二条路用不上"已被 2026-12-25 推翻）：
//           靶里 comboPath 那个"运行时创建、无站点"的 ComboBox 真会掉出 ControlView 树——某个靶实例连采 6 发
//           全都掉（Anchored 11 + ViaHandle 1，补回的形状就是 `pnlSited/#ComboBox[0]`），另一个实例连采 14 发
//           全不掉（12 + 0）。**"为什么掉"2026-12-27 已钉住**：与 ⑮ 同一条——目标主窗被最小化时，
//           ControlView 与 RawView 两棵树同时不再枚举它的子窗口（旧归因"前台/可见性"被 A/B 否掉；
//           "拿第二个实例挡在前面"与"最小化"不是一回事）。
//           ⇒ **靶上能验的只有等式，不是单个数**：
//             Anchored + ViaHandle + HandleFailed + NoHandle == ValueItems（HandleTimeout 时还要加上没补的那些）
//             WithKey == Anchored + ViaHandle；NotInUia == ViaHandle + HandleFailed（＋没补的）
//           ⇒ 这条"树里配不到就按句柄补"的路子以前**只能靠现网验**（那一发 25 条），现在靶上就有了
//           纯数字的 AutomationId（WinForms 拿 HWND 顶的）**不算真名**，段里出现 919888 那种数字就是回归
//         纯 `--values`（没 --uia）时 pathCheck 整个字段缺席，并且 `_meta.unread` 里有 `values.pathCheck`
//     ⑦ 原生 TreeView（2026-12-25 接入）——**树不是表**，所以另走 `_meta.values.treeViews`：
//       它不进 tables[]、不进 unresolved[]、也**不计入 gridsFound**（那条等式 GridsUnresolved==len(Unresolved)==
//       len(GridNotes) 数的是"本该带一张表"的数据控件，把树混进去就会让它背一件不该背的事）
//       计数期望：treeViewsFound **2**、treeNodesSeen **8**、treeNodesUnowned **1**（那个 new 出来没 Add 的 orphan）
//       判据等式：sum(treeViews[].nodesOnHeap) + treeNodesUnowned + treeNodesInternal == treeNodesSeen → **5 + 1 + 2 == 8**
//       （treeNodesSeen 含两棵树的虚拟根；2 个内部根在末尾按 TreeView._root 的地址从 NodesOnHeap 里扣掉）
//       treeNative → topLevelNodes **3**、nodesOnHeap **5**（"乙"的两个子节点在 Add 那一刻就物化了）、
//                  texts **5 条按 Ordinal：丙、乙、子一、子二、甲**（Ordinal 只为两发可比，不代表界面上的先后）、
//                  path `对照窗体/treeNative/`、automationId `treeNative`
//       treeEmpty  → nodesOnHeap **0**、topLevelNodes **0**、texts **[]**、note 缺席
//                  （2026-12-25 实测：`[]` 才是"读了、确实没有"；字段缺席只表示 text 那一档没认出来）
//       ⚠ 现代档每棵树底下都垫一个内部虚拟根（net10 实测：`TreeView._root` 指着它，`TreeNodeCollection._owner`
//         同指一个对象；它是**普通 TreeNode，按类型名筛不掉**）。所以 treeEmpty 也会归到一个对象——
//         treeNodesInternal 期望 **2**（两棵树各一个），不剔掉它 treeNative 的 nodesOnHeap 会变 6、
//         topLevelNodes 会从 3 掉成 **1**（真顶层的 parent 指着这个根，不是 null）。
//         "一个节点都没归到"那条分支在 modern 档不会触发（虚拟根总会归到），要验它得等 4.8 那档
//       ⚠ treeNative 的 uiaPath 末段实测就是控件本体 `treeNative`（树节点元素没有原生句柄，抢不走这个 HWND）
//       ⚠ VirtualMode 与未 Databind 的绑定层压根没有 TreeNode 实例 ⇒ 那种树上的 nodesOnHeap 只是**下限**
//     ⑧ typed DataSet（2026-12-25：ADO 那六处判点从"全名相等"改成"认派生类"，判型口径集中在 `ClrLayout.AdoOf` 一处）：
//       gDerTbl → 表「派生明细」**3 行 × 2 列**，值 (甲-01,3)(乙-02,0)(丙-03,-5)。行是 `DerivedRow`——
//          **不认派生行就报 0 行**，而这正是"只改表侧没改行侧"会造出来的假空表，所以两件事压在同一形状里一起验。
//       gDerView → 还是「派生明细」（`DerivedDataView` 包着同一张表）：via 多出 `dataSource→table` 一条、
//          notes 带「行集合是 DataView，未见 RowFilter」，行数仍是**表全量 3**。
//       gDerSet → 表「派生集表」3 行 × 2 列，via 含 `tables[派生集表]`（撞的是 `Classify` 认 DataSet 那一处）。
//       gFakeTbl → **反面**：数据源那个类名叫 `NotDataTable` 但不派生自 DataTable，必须仍然
//          `kind=unresolved`、note「不是 DataTable/DataView/DataSet/Type，也没读出条数」。
//          谁把判型改成"名字里含 DataTable 就算"，这里就会凭空多出一张假表——比读不到更坏。
//       连带计数（旧值 → 新值）：数据控件 28→**32**、出表 12→**14**、unresolved/gridNotes 15→**16**、
//          TablesSeen 15→**17**、RowsSeen 28→**34**（派生行 6 条归上来了）、valueItems 21→**22**、NoHandle 9→**10**。
//     ⑨ `CtlTarget.exe --hidden`（第二个实例，跟默认那个同时起着）——回溯键第二条路的**确定触发器**：
//       另起一个窗体 `Show()` 之后置 `Visible=false`，句柄已创建且保留，但窗口不可见 ⇒
//       它上面那个编辑器**必然**不在 ControlView 树里，只能由 `FromHandle` 补。期望（2026-12-27 随 ⑭ 重测）：
//         editors **8**（默认 7 ＋ 它）、pathCheck：ValueItems **26**、Anchored 15、**ViaHandle 1**、
//         HandleFailed 0、NoHandle 10、NotInUia 1、WithKey **16**、`Notes` **出现**（"树里配不到 1 条 → 按句柄补上 1"）
//         它的 `uiaPath` = `藏起来的窗体#Window/editHidden`、`automationId` = `editHidden`、`hwnd` 非 0
//       ⚠ 顶端段是 `Name#ControlType` 而不是默认那条路的 `AutomationId`——同一个控件在"在树里/不在树里"两种状态下
//         拿到的整串不同，跨发比 `uiaPath` 会把这算成漂移（口径见 findings〈输出契约〉倒数那条 ⚠）。
//       三条等式在这种状态下照样闭合：Anchored+ViaHandle+HandleFailed+NoHandle==ValueItems。
//     ⑩ `CtlTarget.exe --gates`——四道在默认靶形上够不着的上限闸。期望（2026-12-25 实测）：
//       数据控件 **80** → 出表 **40**（`TablesSeen 64`）、unresolved 仍 **16**；
//       `Truncated` 五条：「表 "A_宽表" 列只报前 300」「表 "A_长表" 行只报前 200（共 250 行）」
//       「表只报前 40 张（堆上共 64 张）」「某棵树节点 text 共 250 条，排序后只报前 200 条」「TreeView 扫到 41 棵，只报前 40 棵」
//       `A_宽表` ColumnCount **300**（行也是 300 格）；`A_长表` RowCount **250** 而 `Rows` 只 200 条——
//       **RowCount 不被截断骗小**是对的，别为了"跟 Rows 一致"把它改成 200。
//       树：found 41／报出 40／Seen 335／Internal 41／Unowned 1，而报出的 `sum(NodesOnHeap)` 只有 **288**
//       ⇒ 等式在这种发上**不闭合（两边不同域，288+1+41≠335）**，这不是回归：判"节点账没静默丢"要拿
//          「被截的棵数」那棵树算全，或者干脆只在没截的发上验（findings〈界面上的树〉那条）。
//     ⑪ 表身份键（2026-12-25：现场结果表 9 张里 8 张 TableName 是空串，跨快照只剩"几行几列"可比 ⇒ 加
//       `tables[].Fingerprint`，值是**表名＋列名**（列按声明顺序）的 FNV-1a 64 位，16 位十六进制）。
//       期望的都是**关系**，不写死十六进制串（写死了改个列名就得跟着改，那是抄不是判）：
//       同一靶连采两发，每张表的键**逐字符相同**——这条才是它存在的理由，只看一次等于没验；
//       「明细A」「明细B」「控制器表」这种**列名同为 K、只有表名不同**的表必须各一个键
//          （2026-12-25 第一发只喂列名，这七张撞成一个键——键就此从"表身份"退化成"schema"，所以表名也算进去）；
//       同键**只允许**发生在"表名与列名都一样"的两张表上：靶上那两张没起名的结果表（列都叫 K）就是同一个键，
//          这是 schema 键不是实例键，落到"哪一个界面的哪一张"要配 owners[].Hwnd／父链——别拿它当唯一 ID 用；
//       「三方表」被两个控件指向 ⇒ 两条 owners 但**同一个键**（键跟谁指向它无关）；
//       `--gates` 那一发上 `A_宽表` 的键末尾带 `+`（列被 MaxColumns 截过，那种键不能当完整列名的键用）。
//       刻意不用 `string.GetHashCode()`：后者按进程随机化，两发之间、CLI 与 MCP 之间就飘。
//     ⑫ 窗体账 `_meta.values.closedButAliveTopForms`（2026-12-26 加；net10 与 net48 两份产物各打一发，数字一致）：
//       默认靶 `forms` 恰 **5** 条、这一档 **4**：两个速查弹窗（`Show()` 后 `Close()`）＋ `GhostHeldForm` ＋
//         `GhostFreeForm` 都没有句柄，主窗 `对照窗体` 句柄非 0，所以不进这一档。
//       ⑨ 那个 `--hidden` 实例上 `forms` 6 条而这一档**仍是 4**——`Visible=false` 只藏不销毁，句柄还在，
//         所以这一档数的是"没有原生句柄"，不是"看不见"。这两个数别拿来互推。
//       `--many-forms 65` 那一发上 `forms` 只报 60 条，而这一档报 **69**：它**在截断之前按全量数**
//         （70 个顶层窗体里只有主窗带句柄），跟"报出几条"无关 ⇒ 拿 60 去核 69 一定是错的读法。
//       ⚠ 语义只到"此刻没有句柄"：**关掉后 Dispose 掉了** 与 **这个 Form 从没 Show 过** 在堆上分不出
//         （`IsDisposed` 埋在 state/BitVector32 里、位值随版本变，已定死不读），所以它**不等于"泄漏了几个窗体"**；
//         要坐实"关了没走掉"得配下面那段 `--referrers` 看它挂在哪个根上。
//     ⑬ `CtlTarget.exe --custom-tree`（2026-12-26）——现网暴露的三种树错位，默认关着，
//       **不动 33/14/16 与 8/1/2 那两套基线**。期望（2026-12-26 实测）：
//         `DbxTreeA`（派生节点类名不含 "TreeNode" ＋ 树自己遮蔽 `root`）：`nodesOnHeap 3`／
//           `topLevelNodes 1`／`texts ["数据库连接","表","视图"]`。
//           ⚠ **这一形改前实测是 `0 / 0 / []` 而 `note` 缺席**——一棵画得出来的树被安静报成空树，
//           而 `texts: []` 正是四态里"这棵树确实没有节点"那一格，被拿来冒充"我没看见"。
//           这一形存在的理由就一句话：**报 0 不等于没有**。
//         `DbxTreeB`（节点类名含 "TreeNode"、同样遮蔽 `root`）：`3 / 1 / 3`，改前后一样。
//           它是对照组——证明 `ClrLayout.FindDeclaredOn`（只在声明类型那一层取字段）没把本来对的那档碰坏。
//         `DbxTreeC`（**一棵树上混两批、条数刻意接近**：2 个普通 `TreeNode` ＋ 3 个类名不含 TreeNode 的派生节点）：
//           `nodesOnHeap 5 / topLevelNodes 5`，`nodeTypes {"System.Windows.Forms.TreeNode":3（含虚拟根）,
//           "DbxNodeTable":2,"DbxNodeView":1}`。这形专治"漏了整套还撞数"：真节点 5 条、漏读只报 1 条，
//           光看 `nodesOnHeap` 差得看不出来——`nodeTypes` 是当场揭穿它的唯一入口。
//       三棵树的 `nodeTypes` 都必须在场；**整个字段缺席只有一种意思：这棵树一个节点都没归上**（那种情况 `note` 会说原因）。
//     ⑭ 绑定列名 `editors[].bindingMember` ＋ `bindingPath`（2026-12-27 加；`read-binding-member`）：
//       默认靶 editors **7** 条、valueItems **25**、WithKey **15**（＝⑭ 前的 4／22／12 各 +3）：
//         editBound      绑 `EditValue` ← 样例表 `CODE`：`bindingMember="CODE"`、`bindingPath=""`
//                        （直绑 DataTable 没有路径段；**空串＝确实没有路径段**，与字段缺席不是一回事）
//         editBoundPath  绑 `EditValue` ← DataSet `明细A.K`：`bindingMember="K"`、`bindingPath="明细A"`
//         editBoundOther **反面**：绑的是 `Text` 不是 `EditValue` → 两个字段都**缺席**
//                        （专抓"从袋里随便捞一条绑定报出去"——那会把显示文本的来源说成数据列）
//       三条的 EditValue 同时被绑定填成数据源首行（AAA-0001／A-1；editBoundOther 仍是 null）——列名与值双证。
//       `_meta.values.bindingBagsUnread` 必须为 **0**（所有编辑器的 PropertyStore 属性袋都解出来了；
//       不为 0 时上面那两个字段的缺席是「没读到」不是「没绑」，且 `Warnings` 会有一条。
//       `fields` 回显随运行时而异：`ctlbag`／`bindingcollcontrol`／`bindingpropname`／`memberfield`／`memberpath`
//       两档都该命中；`bindingmemberinfo` 只有 modern 命中（4.8 那档该是 "(未命中)"，改由 `bindtoobject`→
//       `datamember` 命中）；袋里装条目的那档 modern 是 `bagvalues`/`bagdictentries`、4.8 是 `bagobjentries`。
//     ⑮ 掉出 ControlView 树的成因（2026-12-27 钉住；`uia-dropout-cause`）：条件是**目标主窗被最小化**——
//       最小化后从根走的 ControlView 与 RawView 两棵树**同时**不再枚举该窗口的子窗口，而 `IsControlElement`
//       仍是 true、每个 HWND 用 `FromHandle` 都拿得到 ⇒ 是结构漏接，不是"被判非控件"、也不是可见性/遮挡。
//       对照实测：正常实例一条不掉（Anchored 15、ViaHandle 0、HandleFailed 0），最小化实例必掉 1 条
//       （Anchored 14、ViaHandle 1、HandleFailed 0），三条等式仍闭合；主窗最小化时这条是**确定**的。
//       复现法不进仓库（临时探针最小化窗口）；按 D5 不为它加靶形（⑦ 的 `comboPath` 是运行时突发，不要当确定触发）。
//     ⑯ 慢 provider（2026-12-27 收进靶，D37）：`CtlTarget.exe --slow-uia [毫秒]`（默认 200）另起 **6 窗 × 12 个 `SlowControl`**
//       （基类是 `Label`，在自己的 `WM_GETOBJECT` 上睡 N ms）。**默认关着 ⇒ 上面所有基线数字一个都不动**，也**不进 SameCheck 矩阵**
//       （它只改耗时、不改形状，进去只会让每轮矩阵多等一分钟）。存在的理由是让三件事能反复复跑：超时后**只输出已采完的顶层窗口**
//       （`unread` 记 `uia.ui.partialWindows`；一个窗口都没睡完时退化成整次作废、记 `uia.ui`）、**UIA 计时归因**那行（`Information` 级），
//       以及"单次往返基线到底有没有真跨进程"。实测判据：`--slow-uia 40` → 256 节点、导航单均 **≈45 ms**（＝sleep ＋ 往返）而缓存属性读 **≈3 ms**、
//       基线 **0.87 ms**／对照（读已缓存的 `Name`）**0.0008 ms**；`--slow-uia 900` → 60 s 超时走 `partialWindows`。⚠ 那 72 个控件**只为抬高每元素单价存在**，
//       别拿它们当界面形状或数进任何期望表。
//     ⑰ 属性袋按 key 对号读 `Control.Name`（2026-12-27 D40；**关窗标题那半被实测否掉**）：
//       `fields.ctlname` 仍是 `["(未命中)"]`（明面字段两档都没有），但 Name 现在从袋里读得出了——
//       键号码取**目标进程自己的** Control 静态 readonly int（不写死号码）：net10 `s_namePropertyProperty`、
//       4.8 `PropName`，命中哪档回显在 `fields.bagnamekey`。
//       net10 的袋：`_values`(Dictionary<int,Value>)→`_entries`(Entry[]：`hashCode`/`key`/`value`)→`value._object`；
//         合法条目的 `key` 可以是 **0**（主窗体 Name="ctlTargetForm" 就在 key=0 那条），删过的条目 `hashCode` 为负，
//         只看 `_count` 以内，所以 `fields` 相应命中 `bagdictcount`/`bagdictentryhash`/`bagdictentrykey`/
//         `bagdictentryvalue`/`bagvalueobject`；4.8 是 `propertyStore`(内联结构)→`objEntries`(ObjectEntry.Key Int16 /
//         Value1 Object)，命中 `bagobjentries`/`bagobjkey`/`bagobjvalue`，`bagvalues` 那几档在 4.8 如实 `(未命中)`。
//       期望（net10 靶实测）：`fields.bagnamekey=["s_namePropertyProperty"]`、`ctlbag=["<Properties>k__BackingField"]`、
//         `bagvalues=["_values"]`、`bagdictentries=["_entries"]`、`bagdictcount=["_count"]`、`bagdictentryhash=["hashCode"]`、
//         `bagdictentrykey=["key"]`、`bagdictentryvalue=["value"]`、`bagvalueobject=["_object"]`；`fields.ctlname` 仍 `(未命中)`；
//         路径见 ⑥（editA→`对照窗体/panel1/editA/`、editBound→`对照窗体/editBound/`、comboPath 无 Name 仍类型全名）。
//         取不到/结构不符 → 该控件 path 的那一段退回类型全名，**绝不报空串**。
//       ⚠ **关窗标题不在袋里**（D40 实测）：两档 Control/Form 都没有 text 的静态 key 字段；net10 已关窗体
//         （PickForm/GhostHeldForm）的属性袋逐条只有 Size/整数条目、没有任何字符串标题，`_text` 在句柄关闭后为空
//         ⇒ net10 关窗标题仍缺席（`forms[].Text` 空）是事实；4.8 由 `text` 字段兑现，不靠袋。4.8 侧 D40 只有
//         元数据级证据（MetaProbe：PropName/propertyStore/objEntries/Key/Value1），本轮未跑 4.8 活进程。
//         ⚠ 键号码按**控件自己类型的 AppDomain** 读（静态字段按域各存一份；类型问不出域才退运行时首域）——多域未实测。
//         4.8 活进程已兑现（2026-12-27 现网一发）：`fields.bagnamekey=["PropName"]`、`ctlbag=["propertyStore"]`、
//         `bagobjentries/bagobjkey/bagobjvalue` 命中、`bagvalues` 与 `ctlname` 如实未命中；15 个无站点控件的 Name 与
//         UIA AutomationId 逐条全等（0 处不一致）⇒ 独立第二来源证实按 key 没拿错条目。
//     ⑱ 屏外子树裁剪（2026-12-27 D36；**默认关**）：CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`——
//       节点**自身** `IsOffscreen=true` 时照常报出，但不再向它的子节点导航；被裁节点带 `ChildrenTrimmed=true`
//       （`bool?`，不开裁剪时字段缺席 ⇒ 默认档输出逐字节不变），`ChildCount=0` 与「确实没子节点」靠这一格分开。
//       `Warnings` 每次自述裁了几棵，并写明「那下面有几个节点给不出」（没导航就数不到，不编数）。
//       net10 靶实测（本路复跑）：默认 `--uia` **143 节点**（屏外 53、零 `ChildrenTrimmed`、无裁剪句）→
//         `--uia --uia-trim-offscreen` **125 节点**（35 个 `ChildrenTrimmed`，全部自身屏外、`ChildCount=0`、无 children；
//         被裁的含表头 `PRICE/QTY/FLAG/TS/UID` 与 DataItem 单元格）；`--values --ui --uia` 两档
//         `WithKey 15／Anchored 15／ViaHandle 0／NotInUia 0／HandleFailed 0／NoHandle 10` 完全一致
//         ⇒ ViaHandle／NotInUia 在靶上**没升**（「可能升」不是必然）。
//       ⚠ 开了裁剪后屏外的列头／菜单项**不在树里** ⇒ README「能看到菜单与列头」只在默认档成立。
//       `--uia-trim-offscreen` 没配 `--uia`、或出现在 `--list`／`--dump` 下 ⇒ 退出码 2（收了参数却不做事）。
//       ⚠ **2026-12-27 起多一条顶层豁免**：根窗口**自身**报屏外时，那一棵整棵不裁（否则整棵树会在根上被裁光，
//         1 个节点跟"那扇窗没有控件"分不开）。**本靶看不见这一档**——最小化时它的根窗口不报屏外（走的是 ⑮ 那条
//         结构漏接，87 节点里只有 37 个屏外），所以本靶的 143／125 与"裁 35 棵"一个数都不动；判据在 4.8 靶头 **⑨**。
//     ⑲ 窗口归属线程 `editors[].windowThread`（2026-12-27，D42 缩到只剩的这一格）：值＝**创建这条窗口**的 OS 线程号，
//       不是"此刻正在为它服务"的线程。期望：7 条编辑器**全等于同一个 tid**，而那个 tid 在 `threads[]` 里的栈顶是
//       `WaitMessage` 那一带 ⇒ **消息泵线程**；这是拿另一个子系统（ClrMD 的栈）独立对上的，不是自己跟自己比。
//       （tid 每次起靶都不同，别写死数字。）`_meta.values.windowThreadUnmatched` 必须 **0**，
//       `windowThreadViaAncestor` 在默认靶是 **0**（这 7 条都有自己的句柄）。
//       ⚠ 两种"缺席"不许混：`--many 2050` 上那 2050 条编辑器没挂到窗体（`editorsNoHandle 2050`、父链也是空的）
//         ⇒ 这一格**一律缺席**，是对的；**dump 档整档闸掉**——`--dump` 里 `Hwnd` 仍是当年快照的**真句柄数值**，
//         拿它问今天的系统会安静报回一个毫不相干的 tid，所以缺席之外 `_meta.notApplicable` 里必须有
//         `values.windowThread` 那一句（两个计数同时缺席，0 也算"全对上"那种冒充）。
//       ⚠ "自己没句柄就退到最近一个有句柄的祖先问一次"这一条：加 ⑲ 时**还没有靶形能触发**（当时写"分支留着但
//         未验"），同日靠 `--dropped-handle` 造出来了 ⇒ 判据挪到 **⑳**，这一条只说默认靶上它不咬合（viaAncestor 0）。
//     ⑳ `CtlTarget.exe --dropped-handle`（默认关；把 ⑲ 里"借最近有句柄的祖先"那条**从没触发过的分支**变成可复跑）：
//       主窗上多一条 `editDropped`，它的句柄由派生类自己 `DestroyHandle()` 拆掉、每 300 ms 拆一次（布局会建回去，
//       只拆一次不稳定）⇒ editors **8**、`editorsNoHandle` **1**、**`windowThreadViaAncestor` 必须 = 1**、
//       `windowThreadUnmatched` 仍 **0**；那一条 `hwnd=0` 却有 `windowThread`，且与其余 7 条自己窗口的 tid **相同**
//       （承载它的就是主窗）。回溯键等式照样闭合（`Anchored+ViaHandle+HandleFailed+NoHandle == ValueItems`）。
//       ⚠ 4.8 靶上有同名开关（⑥）：两档读句柄的路不同形（modern `_window`→HWND 结构 ／ 4.8 `window`→`handle`），
//         所以两边都要有，实测两档各命中 1；默认档（开关关）这些数一个都不动。
//     `--referrers Ghost`（反查引用链，**一正一反两条都要对**）：
//       GhostHeldForm（关掉后被静态集合 HeldForms.Forms 挂住）→ 必须报出链，链上至少一跳的 edge 点名
//         静态字段或数组元素（如 `字段 Forms` / `数组元素 +0x20`），末端地址＝那个窗体；rootsSwept=true
//       GhostFreeForm（关掉后没有任何引用）→ 多半还在堆上没被回收，但**必须一条链都报不出**，
//         并且 rootsSwept=true —— 这条验的是"到不了 ≠ 没有引用"那句话有没有写对
//       （GhostFreeForm 万一已被回收，TargetsSeen 只剩 1，也算正确；判读一律先看 rootsSwept）
//       还有一组"名字也算匹配但对象不是本体"的形状：6 个 `GhostHeldForm+Nest`（嵌套）＋1 个
//       `GhostHeldForm+<>c__DisplayClass…`（闭包显示类），都比本体先创建、地址更低，而取目标只有 5 个名额。
//       期望（2026-12-24 实测）：targetsSeen=13、nestedSeen=11（compilerGeneratedSeen=1 是它的子集，不相加）；
//       targets[0]=GhostHeldForm 本体（isNested=false）**且有链**、targets[1]=GhostFreeForm 本体且 0 链；
//       判据是硬的：Nest 的地址 0x…51b8 比本体 0x…5410 低，却排在本体之后——按地址排的旧写法必然反过来。
//       注意 "+" 这个判据也会命中类型实参里带嵌套类型的容器（List<GhostHeldForm+Nest>、GhostHeldForm+Nest[]
//       都被算进 nestedSeen）——它们本来也不是本体，排在后面正合适，只是别把它们当 Nest 的兄弟类
//     另有两张**没有任何网格指向**的表（查表源/缓存表形状），值层不该报它们，只在计数里出现：
//       "速查表" 2 行 × 2 列；"缓存表" 0 行 × 1 列（0 行要读成"确实是空表"，不是没读到）
//
// 刻意设计：装箱 DateTime 与装箱 int 是不同读法；`editSited` 的 `Control.Name` 为空、只有站点名，
// 用来验「先站点名、再框架自己的 Name」那条取名顺序（第三档明面字段两档都未命中，D40 起从属性袋按 key 对号读；见上面 ⑥ 与 ⑰）；
// `editNull` 验 null 不抛；`editA` 的日期值用来复现"UIA 的 Value 是显示文本、托管 EditValue 才是准的"那条差异。
// 网格那侧：decimal 与 DateTime 在 storage 里是**带类型数组的内联结构**、bool 存成字节、
// 空单元格是 DBNull（必须跟"没读到"长得不一样）；Guid 那一列故意留成值层没解的一档，
// 逼它把"这一档不会解"显式说出来而不是静默给空串。所有值写死，不许用 Guid.NewGuid()——
// 两发逐帧比对是本仓库的回归判据，随机值会让它永远比不齐。
using System.ComponentModel;
using System.Data;   // 假数据表：DataTable/DataColumn/DBNull

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

Container components = new Container();   // Container 不可用集合表达式初始化
Form form = new() { Name = "ctlTargetForm", Text = "对照窗体" };
Panel panel = new() { Name = "panel1" };

FakeEdit a = new() { Name = "editA" };
a.SetEditValue(new DateTime(2026, 12, 23, 7, 47, 30));

FakeEdit b = new() { Name = "editB" };
b.SetEditValue("示例客户甲");

FakeEdit nul = new() { Name = "editNull" };   // fEditValue 留 null：这一条验"确认是空"要打成 null

FakeEdit sited = new();                                            // 不设 Name
sited.SetEditValue(1234);

panel.Controls.Add(a);
panel.Controls.Add(b);
panel.Controls.Add(nul);
form.Controls.Add(panel);
form.Controls.Add(sited);
components.Add(sited, "editSited");          // 命名只挂在 Site 上

// ---- 网格与数据源：值层读的是这张 DataTable，不是界面上实现了几个行节点 ----
DataTable car = new("样例表");
car.Columns.Add("CODE", typeof(string));
car.Columns.Add("PRICE", typeof(decimal));
car.Columns.Add("QTY", typeof(int));
car.Columns.Add("FLAG", typeof(bool));
car.Columns.Add("TS", typeof(DateTime));
car.Columns.Add("UID", typeof(Guid));
// decimal 尾零照写：3000.50 与 3000.5 在存储里是同一个数，比对时按数值不按规定小数位
car.Rows.Add("AAA-0001", 1.25m, 12, true, new DateTime(2026, 12, 23, 7, 47, 30), new Guid("3f2504e0-4f89-11d3-9a0c-03e000000001"));
car.Rows.Add("BBB-0002 乙型", 3000.50m, 0, false, new DateTime(2026, 12, 23, 0, 0, 0), new Guid("3f2504e0-4f89-11d3-9a0c-03e000000002"));
car.Rows.Add(DBNull.Value, 0m, -1, true, DBNull.Value, new Guid("3f2504e0-4f89-11d3-9a0c-03e000000003"));
DataGridView grid = new() { Name = "gridA", DataSource = car, Dock = DockStyle.Bottom, Height = 140 };
form.Controls.Add(grid);

// 假第三方网格：类名与 DevExpress 的 GridControl **全名一致**，数据源字段用 Framework 那一档的裸名字 dataSource。
// 为什么要它：fields 要把"这一档实际用的字段名"如实报出来，而两种网格同时在场时，gridsource 只留一个名字
// 就等于把另一条档说假了。这一发的期望是 gridsource 出**两个**名字（dataSource 与 <DataSource>k__BackingField）。
DataTable dxTable = new("三方表");
dxTable.Columns.Add("CODE", typeof(string));
dxTable.Columns.Add("NUM", typeof(int));
dxTable.Rows.Add("A-1001", 1);
dxTable.Rows.Add("B-2002", 2);
DevExpress.XtraGrid.GridControl dxGrid = new() { dataSource = dxTable };

// 多控件共用一张表（期望见头注释 ⑪ 与 tables 那段）：同一个 dxTable 再挂一个**真实**控件。
// 为什么用真实控件：它和那个假网格的类型名与父链都不一样，owners[] 出两条才看得出"归属不再只取第一个"；
// 刻意只挂这一个——再加就只是把同一条性质数三遍了。
DataGridView gridShared = new() { Name = "gridShared", DataSource = dxTable, Width = 8, Height = 8 };
form.Controls.Add(gridShared);

// ---- 通用数据源的其余形状：每一种都对着值层解析器的一条分支与一个"假空"陷阱 ----
// DataView：界面上只有过滤后的 2 行，DataTable 里是 4 行——值层必须把这件事说出来，
// 否则读出的 rowCount=4 会被当成"界面有 4 行"，或者反过来被当成数据错了。
DataTable filterTbl = new("过滤表");
filterTbl.Columns.Add("CODE", typeof(string));
filterTbl.Columns.Add("QTY", typeof(int));
filterTbl.Rows.Add("F-01", 5);
filterTbl.Rows.Add("F-02", 0);
filterTbl.Rows.Add("F-03", 7);
filterTbl.Rows.Add("F-04", 0);
DataView dv = new(filterTbl) { RowFilter = "QTY > 0", Sort = "CODE ASC" };
DataGridView gridDV = new() { Name = "gridDV", DataSource = dv, Width = 8, Height = 8 };
form.Controls.Add(gridDV);

// DataSet：同一份源配三种 DataMember——命中、留空取首表、名字写错（源侧返回 null 不抛异常，
// 所以"写错"和"空表"在数据侧长得一样，只能由工具把现有表名摊出来）
DataSet ds = new("业务集");
DataTable aTbl = ds.Tables.Add("明细A");
aTbl.Columns.Add("K", typeof(string));
aTbl.Rows.Add("A-1");
DataTable bTbl = ds.Tables.Add("明细B");
bTbl.Columns.Add("K", typeof(string));
bTbl.Rows.Add("B-1");
bTbl.Rows.Add("B-2");
DevExpress.XtraGrid.GridControl dxMember = new() { dataSource = ds, dataMember = "明细B" };
DevExpress.XtraGrid.GridControl dxFirst = new() { dataSource = ds };
DevExpress.XtraGrid.GridControl dxWrong = new() { dataSource = ds, dataMember = "没这张表" };

// 对象列表与 BindingList：有行是事实，但"列"不是堆上现成的表——值层只能报形状与条数
List<PocoRow> poco = [new("P-1", 3), new("P-2", 4)];
BindingList<PocoRow> blist = [new("Q-1", 9)];
DevExpress.XtraGrid.GridControl dxPoco = new() { dataSource = poco };
DevExpress.XtraGrid.GridControl dxBind = new() { dataSource = blist };

// 空列表：条数必须是 0（"确实是空"），不能因为 0 就掉回"条数读不出"——这两种结局对使用者是两回事
List<PocoRow> pocoEmpty = [];
DevExpress.XtraGrid.GridControl dxEmptyList = new() { dataSource = pocoEmpty };

// ==== 绑定列名（2026-12-26：Todo read-binding-member）====
// 「这编辑器绑的是数据源里哪一列」收在 Control 的 PropertyStore 属性袋里，两档都要解那个袋才问得到。
// 三个形状，期望见文件头 **⑭**：
//   editBound      直绑列        → bindingMember="CODE"、bindingPath=""（**空串＝确实没有路径段**，不是没读到）
//   editBoundPath  数据源是 DataSet → bindingMember="K"、bindingPath="明细A"（现场写法就是 "表.列"，
//                  只报解析后的列名等于把"来自哪张表"说假，所以原始路径必须一起出）
//   editBoundOther **反面**：绑的是 Text 不是 EditValue → 两档都必须字段缺席。
//                  这条专抓"从袋里随便捞一条绑定报出去"——那会把控件的显示文本来源说成数据列。
// 三条都真的挂上了绑定（不是只造个字符串），所以 bindingMember 出来的同时，EditValue 会被绑定填成
// 数据源第一行的值——那是**双向证据**：列名对了、值也顺着这条列过来了。
FakeEdit bound = new() { Name = "editBound" };
bound.DataBindings.Add("EditValue", car, "CODE");
form.Controls.Add(bound);
FakeEdit boundPath = new() { Name = "editBoundPath" };
boundPath.DataBindings.Add("EditValue", ds, "明细A.K");
form.Controls.Add(boundPath);
FakeEdit boundOther = new() { Name = "editBoundOther" };
boundOther.DataBindings.Add("Text", car, "CODE");
form.Controls.Add(boundOther);

// ==== 缺口①：网格的控制器回退缺 mainView 那一跳 ====
// 真 DevExpress 的 dataController 声明在 BaseView 上，GridControl 要经 mainView 才到得了；
// dataSource 直连的网格暴露不出这个洞，所以这里刻意让 dataSource 为空、行只躺在控制器链上。
DataTable srvTbl = new("控制器表");
srvTbl.Columns.Add("K", typeof(string));
srvTbl.Rows.Add("M-1");
srvTbl.Rows.Add("M-2");
DevExpress.XtraGrid.GridControl gridMainView = new()
{
    mainView = new DevExpress.XtraGrid.Views.Grid.GridView
    {
        dataController = new DevExpress.Data.GridDataController { listSource = srvTbl },
    },
};
components.Add(gridMainView, "gridMainView");
// 反例：同一条链上 listSource 为空（DX 在 BindingContext 缺失时就这么放着）——必须报 nullListSource，不许报 0 行
DevExpress.XtraGrid.GridControl gridNoRows = new()
{
    mainView = new DevExpress.XtraGrid.Views.Grid.GridView
    {
        dataController = new DevExpress.Data.GridDataController(),
    },
};
components.Add(gridNoRows, "gridNoRows");

// ==== 缺口②：BindingSource 没解包 ====
DataTable bsTbl = new("源表");
bsTbl.Columns.Add("K", typeof(string));
bsTbl.Rows.Add("BS-1");
bsTbl.Rows.Add("BS-2");
BindingSource bsDirect = new() { DataSource = bsTbl };
DevExpress.XtraGrid.GridControl gridBs = new() { dataSource = bsDirect };
components.Add(gridBs, "gridBs");
// BindingSource 自己带 DataMember（控件那一侧留空）——期望 via 里出现 tables[子表二]
DataSet dsBs = new("级联集");
DataTable c1 = dsBs.Tables.Add("子表一"); c1.Columns.Add("K", typeof(string)); c1.Rows.Add("C-1");
DataTable c2 = dsBs.Tables.Add("子表二"); c2.Columns.Add("K", typeof(string)); c2.Rows.Add("D-1"); c2.Rows.Add("D-2");
DevExpress.XtraGrid.GridControl gridBsMember = new() { dataSource = new BindingSource { DataSource = dsBs, DataMember = "子表二" } };
components.Add(gridBsMember, "gridBsMember");
// BindingSource 套 BindingSource（级联绑定的常见形状），解包要能连跳两层
DevExpress.XtraGrid.GridControl gridBsNested = new() { dataSource = new BindingSource { DataSource = bsDirect } };
components.Add(gridBsNested, "gridBsNested");
// 反例：BindingSource 什么都没绑——实测它自己就带一个空 _innerList，期望 objectList「读到 0 条」，
// 而不是"表是空的"（这两种成因在堆上分不开，工具不去分）
DevExpress.XtraGrid.GridControl gridBsDead = new() { dataSource = new BindingSource() };
components.Add(gridBsDead, "gridBsDead");

// ==== 缺口③：ComboBox／ListBox／ListView／TreeList 没接线 ====
DataTable comboTbl = new("组合表");
comboTbl.Columns.Add("K", typeof(string));
comboTbl.Columns.Add("V", typeof(string));
comboTbl.Rows.Add("E1", "甲");
comboTbl.Rows.Add("E2", "乙");
ComboBox comboBound = new() { Name = "comboBound", DataSource = comboTbl, DisplayMember = "V" };
components.Add(comboBound, "comboBound");
form.Controls.Add(comboBound);
// 手工 Add 的下拉框与列表框：行是控件自有的条目集合，不是数据源——报形状与条数，条数走 CollectionOf 同一条下降路
ComboBox comboOwn = new() { Name = "comboOwn" };
comboOwn.Items.AddRange(["甲", "乙", "丙"]);
components.Add(comboOwn, "comboOwn");
form.Controls.Add(comboOwn);
// 反例：一个条目都没有的下拉框——期望"读到 0 条"（确实是空），不是"条数读不出"，更不是"表是空的"
ComboBox comboEmpty = new() { Name = "comboEmpty" };
components.Add(comboEmpty, "comboEmpty");
form.Controls.Add(comboEmpty);
ListBox listOwn = new() { Name = "listOwn" };
listOwn.Items.AddRange(["P", "Q", "R", "S"]);
components.Add(listOwn, "listOwn");
form.Controls.Add(listOwn);
// ListView 的条数这一档要能证伪：12 项塞进 20px 高的框里，界面上放得下的只有一两行。
// 工具报 12 才说明它读的是**总条数**（net10 的 _itemCount）；报个位数就是读到了"可见项数"那一类东西。
ListView listViewOwn = new() { Name = "listViewOwn", Height = 20, Width = 60 };
for (int i = 0; i < 12; i++) listViewOwn.Items.Add(new ListViewItem("V" + i.ToString("D2")));
components.Add(listViewOwn, "listViewOwn");
form.Controls.Add(listViewOwn);
// TreeList：绑数据源时走 dataSource（跟网格同一档），不绑时行在自己自有的节点集合里（nodes→nodesCore）
DataSet treeDs = new("树集");
DataTable treeTbl = treeDs.Tables.Add("树表");
treeTbl.Columns.Add("K", typeof(string));
treeTbl.Columns.Add("P", typeof(string));
treeTbl.Rows.Add("T1", "(根)");
treeTbl.Rows.Add("T2", "T1");
DevExpress.XtraTreeList.TreeList treeBound = new() { dataSource = treeDs, dataMember = "树表" };
components.Add(treeBound, "treeBound");
DevExpress.XtraTreeList.TreeList treeOwn = new()
{
    nodes = new DevExpress.XtraTreeList.Nodes.TreeListNodes
    {
        nodesCore = [new DevExpress.XtraTreeList.Nodes.TreeListNode { Text = "N-1" },
                     new DevExpress.XtraTreeList.Nodes.TreeListNode { Text = "N-2" }],
    },
};
components.Add(treeOwn, "treeOwn");
// DX 列表框的一对形状：控制器回退的软/硬失败如何与自有条目分先后。
// 软：dataAdapter 为空（未绑定）＋ items 里有 3 个手工项 → 必须走自有条目，读到 3 条；
// 硬：dataAdapter 在、listSource 空、items 空 → 必须报 nullListSource（"可能有看不见的行"），
//     不许被自己的 items 报成"确实 0 条"——dump 里的 DX 列表框正是这个形状。
DevExpress.XtraEditors.BaseListBoxControl dxListOwn = new()
{
    dataSource = null,   // 显式赋值：未绑定；不赋会留 CS0649（字段一直 null）
    items = new DevExpress.XtraEditors.ListBoxItemCollection { list = ["X", "Y", "Z"] },
};
components.Add(dxListOwn, "dxListOwn");
DevExpress.XtraEditors.BaseListBoxControl dxListNull = new()
{
    dataAdapter = new DevExpress.Data.GridDataController(),
    items = new DevExpress.XtraEditors.ListBoxItemCollection { list = [] },
};
components.Add(dxListNull, "dxListNull");

// ==== 界面路径（Path）====
// 一个**有站点**的容器里放一个**运行时创建、无站点**的下拉框：段名要把"站点名对得上"与"对不上就退类型全名"
// 两种样子同时摆出来。comboPath 这一段出类型全名是因为它**压根没设 Name**（只有变量名叫 comboPath）——
// D40 解袋之后也仍如此，别把它当"解袋之后就会出 comboPath"的靶形来改；真正验 Name 段的是 editA（经 panel1）与
// editBound／comboEmpty 那几个设了 Name 的控件。
Panel pnlSited = new() { Dock = DockStyle.Right, Width = 140 };
components.Add(pnlSited, "pnlSited");
ComboBox comboPath = new() { Dock = DockStyle.Top };
comboPath.Items.AddRange(["一", "二"]);
pnlSited.Controls.Add(comboPath);
form.Controls.Add(pnlSited);

// ==== 缺口④：条数被列上限（300）截 ====
// 305 条手工项的下拉框：旧写法在"没有计数字段就逐个元素数"那条路上借了列上限，报成 300 条。
// 期望 **读到 305 条**（经 _itemsCollection→_innerList 的 _size 数出来，不是数到 300 就报 300）。
ComboBox comboLong = new() { Name = "comboLong" };
object[] many305 = new object[305];
for (int i = 0; i < many305.Length; i++) many305[i] = "L" + i.ToString("D4");
comboLong.Items.AddRange(many305);
components.Add(comboLong, "comboLong");
form.Controls.Add(comboLong);

// ==== 原生 TreeView（2026-12-25 接入）====
// 这一根为什么存在（现网暴露的漏）：界面上那棵"数据库浏览器"树**以前**在结果里完全看不见——白名单里没有原生
// TreeView，2026-12-25 才接上（树不是表，所以走 treeViews 一根，不进 tables/gridNotes，也不计 gridsFound）。
// 计数、路径与判据等式的期望全部写死在头注释 ⑦，这一节只放形状。
// 三个形状同时摆出来，正反都有：treeNative 有节点、treeEmpty 一个都没加、orphan 是 new 出来没 Add 的游离节点。
// 读法与 DataRow 同一条：TreeNode 不是 Control，只能在堆上枚举、按"这是哪棵树的节点"归组。
TreeView treeNative = new() { Name = "treeNative" };
TreeNode n1 = new("甲"), n2 = new("乙"), n3 = new("丙");
n2.Nodes.Add(new TreeNode("子一"));      // 子节点在 Add 那一刻就 new 出来了，所以 nodesOnHeap 数得到 5
n2.Nodes.Add(new TreeNode("子二"));
treeNative.Nodes.AddRange([n1, n2, n3]);
components.Add(treeNative, "treeNative");
form.Controls.Add(treeNative);
TreeView treeEmpty = new() { Name = "treeEmpty" };   // 刻意空着：期望 note 说"堆上没有 TreeNode 实例"，而不是"没读到"
components.Add(treeEmpty, "treeEmpty");
form.Controls.Add(treeEmpty);
TreeNode orphan = new("没挂上的节点");   // 故意不 Add → owner 为空，按"没归上"计一笔，界面上本来也看不见它
                                        // 活引用挂在下面的 roots 上（在它声明之前用 roots 会 CS0841）

// ==== typed DataSet 形状（2026-12-25：值层改成"认派生类"之后才看得见）====
// 从前 ADO 那几类按**类型全名相等**认，typed DataSet 的派生表/派生行/派生集/派生视图一律不认。
// 四个形状正反都摆，期望写进头注释 ⑧：
//   gDerTbl → dtDer「派生明细」：DerivedTable（行是 DerivedRow）直绑，认出派生表与派生行才出得了 **3 行**
//   gDerSet → dsDer：DerivedDataSet **本体**＋DataMember="派生集表"，撞的是 Classify 认 DataSet 那一处
//   gDerView → dvDer：DerivedDataView 包着 dtDer，撞的是认 DataView 那一处，行数仍是表全量 **3**（不是界面子集）
//   gFakeTbl → fake：数据源是个**名字里带 DataTable、但根本不派生自它**的类 → 必须仍然报 unresolved。
//          这一条专抓"图省事改成 tn.Contains(\"DataTable\")"的假正例：名字像就当表，比读不到更坏。
DataTable dtDer = new DerivedTable("派生明细");
DerivedDataSet dsDer = new();
DerivedDataView dvDer = new() { Table = dtDer };
NotDataTable fake = new() { Label = "我不是表", Tag2 = "名字里带 DataTable 只是诱饵" };
DevExpress.XtraGrid.GridControl gDerTbl = new() { dataSource = dtDer };
DevExpress.XtraGrid.GridControl gDerSet = new() { dataSource = dsDer, dataMember = "派生集表" };
DevExpress.XtraGrid.GridControl gDerView = new() { dataSource = dvDer };
DevExpress.XtraGrid.GridControl gFakeTbl = new() { dataSource = fake };
components.Add(gDerTbl, "gDerTbl"); components.Add(gDerSet, "gDerSet");
components.Add(gDerView, "gDerView"); components.Add(gFakeTbl, "gFakeTbl");

// 两张没有网格指向的表：值层只报"有网格指向"的，它们进计数、不进 Tables（现实里这类表成把存在，全打出来淹掉结果）
DataTable lookup = new("速查表");
lookup.Columns.Add("K", typeof(string));
lookup.Columns.Add("V", typeof(string));
lookup.Rows.Add("E001", "业务员甲");
lookup.Rows.Add("D100", "部门乙");
DataTable empty = new("缓存表");
empty.Columns.Add("ID", typeof(int));
// 不挂到任何控件上，但要有个活的引用根（挂 form.Tag）——不然 Release 下 JIT 认为它们已死，
// 快照时这两张表可能早回收了，"没扫到"就变成假通过。
List<object> roots = [lookup, empty, dxGrid, dxTable, filterTbl, dv, ds, aTbl, bTbl, dxMember, dxFirst, dxWrong, dxPoco, dxBind, dxEmptyList, poco, blist, pocoEmpty,
    gridMainView, srvTbl, gridNoRows, gridBs, bsDirect, bsTbl, gridBsMember, dsBs, gridBsNested, gridBsDead, treeBound, treeTbl, treeOwn,
    dxListOwn, dxListNull, orphan,
    dtDer, dsDer, dvDer, fake, gDerTbl, gDerSet, gDerView, gFakeTbl];
form.Tag = roots;

// ---- 关掉但还有人引用的弹窗：验"顶层窗体清单 + 标题 + 有没有句柄"这三件事 ----
// 现网速查每开一次就刷一份结果表、窗体不释放，工具要能把"几个窗体还活着、各自挂哪张表"说出来。
// 这里刻意开两个同名弹窗（各带一份表），关掉后仍被 roots 引用。
PickForm popA = new() { Text = "速查（样例弹窗甲）" };
DataTable pickA = new();                       // 与现网一样：结果表不起名字，只能靠所属窗体区分
pickA.Columns.Add("K", typeof(string));
pickA.Rows.Add("S-A1");
pickA.Rows.Add("S-A2");
DevExpress.XtraGrid.GridControl popGridA = new() { dataSource = pickA };
popA.Controls.Add(popGridA);
PickForm popB = new() { Text = "速查（样例弹窗乙）" };
DataTable pickB = new();
pickB.Columns.Add("K", typeof(string));
pickB.Rows.Add("S-B1");
DevExpress.XtraGrid.GridControl popGridB = new() { dataSource = pickB };
popB.Controls.Add(popGridB);
roots.AddRange(new object[] { popA, popB, popGridA, popGridB, pickA, pickB });
popA.Show(); popA.Close();                     // Close 会销毁句柄：值层应当报「顶层窗体 + 无句柄」
popB.Show(); popB.Close();

// ---- 可选：`--many <n>` 批量造假编辑器，验截断是不是确定的 ----
// 截断如果发生在堆枚举里（"先到先留 2000"），同一进程两发可能各留一半，--watch 的 diff 会凭空多出删增。
// 期望：n 大于上限时 editors 恰为上限条数、editorValuesSeen 仍是 n，且两发的编辑器集合完全相同。
int many = args.Length > 1 && int.TryParse(args[1], out int m) && args[0] == "--many" ? m : 0;
if (many > 0)
{
    List<FakeEdit> bulk = [];
    for (int i = 0; i < many; i++)
    {
        FakeEdit fe = new();   // 值按序号写死：值本身就是排序与比对所需的唯一标识
        fe.SetEditValue(i);
        bulk.Add(fe);
    }
    roots.Add(bulk);   // 不进 Controls：只要堆上活着就够，挂上去反而把两棵树撑爆
}

// ---- 可选：`--many-forms <n>` 批量造顶层窗体，验窗体清单的截断是确定的 ----
// 不 Show：这样没有句柄、不进 Win32/UIA 两棵树，只在堆上多 n 个"parent 为空的 Form"。
// 每个都挂唯一站点名，排序（Type→Hwnd→SiteName→Text）才认得出留下的是哪几个。
// 站点名**故意倒着发**（最先 new 的那个拿到最大号）：这样堆枚举顺序与排序顺序相反，
// "先到先留"与"排完再留"就会留下两批不同的窗体——这条测试才真有判别力，否则两种写法都碰巧留下同一批。
int manyForms = args.Length > 1 && int.TryParse(args[1], out int mf) && args[0] == "--many-forms" ? mf : 0;
if (manyForms > 0)
{
    List<Form> bulkForms = [];
    for (int i = 0; i < manyForms; i++)
    {
        Form bf = new();
        components.Add(bf, $"bulkForm{manyForms - 1 - i:D4}");
        bulkForms.Add(bf);
    }
    roots.Add(bulkForms);
}

// ---- 反查引用链的靶形：一条有根、一条没根，缺一条都算没验上 ----
// 另加 6 个**嵌套类型**实例与 1 个**编译器生成的闭包显示类**，全部比本体先创建（地址更低）：
// "Ghost" 这个子串会把它们和本体一起匹配到，而取目标只有 5 个名额——旧写法按地址升序取，
// 名额正好被这 7 个占满，本体追不到、于是被报成"没根"；现在必须排到 [0] 并报出链。
for (int i = 0; i < 6; i++) HeldForms.Nests.Add(new GhostHeldForm.Nest { Tag = i });
HeldForms.Closures.Add(GhostHeldForm.MakeClosure());
// 有根这条挂在**静态集合**上（真实项目里最常见就是这一类：静态事件、静态列表、缓存字典）。
GhostHeldForm heldG = new() { Text = "被静态集合挂住的幽灵窗" };
heldG.Show(); heldG.Close();                 // Close 会销毁句柄：它已经是"关了但走不掉"的样子
HeldForms.Forms.Add(heldG);
roots.Add(heldG);
// 没根这条：出作用域后没有任何东西引用它，于是留在堆上等回收——工具必须报"到不了"，而不是"没有引用"
GhostDropper.Free();

// ---- 可选：`--hidden` 造一个"Show 过又藏起来"的窗体（2026-12-25 从仓库外的临时靶收进来）----
// 收它的理由只有一个：这条形状让回溯键的**第二条路**（树里配不到就按句柄 FromHandle 补）与
// `_meta.values.pathCheck.Notes` 变成每次都能复现的状态——从前只能靠 comboPath 那种成因没定住的偶发掉落，
// 两前端同构那条验收就长期挂着"等现网撞"。默认关着，是为了不动 32/14/16 那套基线数字。
if (args.Length > 0 && args[0] == "--hidden")
{
    Form hidden = new() { Text = "藏起来的窗体" };
    hidden.Controls.Add(new FakeEdit { Name = "editHidden" });
    hidden.Show();
    hidden.Visible = false;      // 句柄已创建并保留，但窗口此刻不可见 ⇒ UIA ControlView 不枚举它，只能按句柄补
    roots.Add(hidden);
}

// ---- 可选：`--dropped-handle` 造"父窗有句柄、子控件没句柄"（2026-12-27；验 windowThreadViaAncestor 那条分支）----
// 这条也不是自然状态：给已建句柄的窗体加子控件，WinForms 通常连带把子的句柄也建出来，所以让派生类自己调一次
// `Control.DestroyHandle()`（protected，派生类能碰），并且**每个 tick 都拆一遍**——布局与校验可能把它建回去。
// 4.8 靶上有同一形状（⑥）：两档读句柄的路不同（modern 是 `_window`→HWND 结构，4.8 是 `window`→`handle`），
// 所以两边都要有，不能拿一档的结果替另一档说"验过了"。默认关着，不动 editors 7 与 33/14/16 那套基线。
if (args.Length > 0 && args[0] == "--dropped-handle")
{
    FakeEdit editDropped = new() { Name = "editDropped", Location = new Point(16, 470), Size = new Size(180, 24) };
    editDropped.SetEditValue("丁");
    form.Controls.Add(editDropped);
    System.Windows.Forms.Timer tDrop = new() { Interval = 300 };
    tDrop.Tick += (_, _) => editDropped.DropHandle();
    tDrop.Start();
}

// ---- 可选：`--gates` 造越上限的形状：表 40／列 300／行 200／树 40 棵／每树 text 200 条 ----
// 与 --many、--many-forms 同一态度：**只为越闸存在，不代表界面上真有这些东西**，默认关着。
// 收进来是因为这四道闸在默认靶形上永远够不着，"代码有、形状没有"的分支谁复跑不了。
if (args.Length > 0 && args[0] == "--gates")
{
    List<object> gateHold = [];
    for (int i = 0; i < 45; i++)                 // 45 张各有网格指向的表 → 越 MaxTables=40
    {
        DataTable gt = new("g" + i.ToString("D3"));
        gt.Columns.Add("K", typeof(string));
        gt.Rows.Add("v" + i);
        gateHold.Add(gt);
        gateHold.Add(new DevExpress.XtraGrid.GridControl { dataSource = gt });
    }
    DataTable wide = new("A_宽表");               // 320 列 → 越 MaxColumns=300；名字带 A_ 是要排进被报出的那 40 张
    for (int c = 0; c < 320; c++) wide.Columns.Add("c" + c.ToString("D3"), typeof(string));
    object[] wideRow = new object[320];
    for (int c = 0; c < 320; c++) wideRow[c] = "w" + c;
    wide.Rows.Add(wideRow);
    gateHold.Add(wide); gateHold.Add(new DevExpress.XtraGrid.GridControl { dataSource = wide });
    DataTable tall = new("A_长表");               // 250 行 → 越 MaxRowsPerTable=200；RowCount 仍须报 250
    tall.Columns.Add("K", typeof(string));
    for (int i = 0; i < 250; i++) tall.Rows.Add("r" + i);
    gateHold.Add(tall); gateHold.Add(new DevExpress.XtraGrid.GridControl { dataSource = tall });
    TreeView big = new() { Name = "treeBig" };    // 250 个节点 → 越 MaxTreeTexts=200
    for (int i = 0; i < 250; i++) big.Nodes.Add(new TreeNode("节点" + i.ToString("D4")));
    form.Controls.Add(big);
    for (int i = 0; i < 38; i++)                  // 38 棵只躺在堆上的树 → 跟默认那 3 棵合起来越 MaxTreeViews=40
    {
        TreeView tv = new();
        tv.Nodes.Add(new TreeNode("T" + i + "根"));
        gateHold.Add(tv);
    }
    roots.Add(gateHold);
}

// ---- 可选：`--custom-tree` 复刻 2026-12-26 现网暴露的树错位，**三个变量分开造**（默认关着，不动基线）----
// 形状 A：派生节点类的**全名里没有 "TreeNode" 这一串**。值层分组从前第一道是 tn.Contains("TreeNode")
//         ⇒ 整棵树的真节点一条都进不来（现网正中这一类：类名本身不含 TreeNode，只有命名空间那段是 TreeView）。
// 形状 B：节点类名里**有** "TreeNode"（能被数到），但 TreeView 的派生类自己再声明一个私有 root 字段，
//         遮蔽 System.Windows.Forms.TreeView.root（4.8 里基类那个也叫 root、modern 叫 _root——同名才咬得住）。
// 形状 C：一棵树上**混两批、条数刻意接近**（2 个普通 TreeNode ＋ 3 个类名不含 TreeNode 的派生节点）：
//         漏读时两边的数只差一两条，光看 nodesOnHeap 根本看不出漏了整套——只有 nodeTypes 那格能揭穿。
// A/B 结构一模一样（1 个顶层 + 2 个子节点），差别只在类名 ⇒ 数字差到哪一格就是那一道筛干的。
if (args.Length > 0 && args[0] == "--custom-tree")
{
    DbxTreeA treeA = new() { Name = "dbxTreeA" };
    DbxNodeRoot rootA = new("数据库连接");
    rootA.Nodes.Add(new DbxNodeTable("表"));
    rootA.Nodes.Add(new DbxNodeTable("视图"));
    treeA.Nodes.Add(rootA);
    treeA.root = rootA;                 // 现网就是这么用的：自己的 root 指着真正的顶层节点
    form.Controls.Add(treeA);

    DbxTreeB treeB = new() { Name = "dbxTreeB" };
    DbxTreeNodeRoot rootB = new("函数");
    rootB.Nodes.Add(new DbxTreeNodeItem("过程"));
    rootB.Nodes.Add(new DbxTreeNodeItem("标签"));
    treeB.Nodes.Add(rootB);
    treeB.root = rootB;
    form.Controls.Add(treeB);

    // 形状 C：**一棵树上混两批、条数刻意接近**（2 个普通 TreeNode ＋ 3 个类名不含 TreeNode 的派生节点）。
    // 这是现网那发最要命的形状：预筛只放过普通 TreeNode，报出来的数与真实条数只差一两条，
    // 从数字上根本看不出"整套派生节点没进来"——只有按类型的节点账能当场暴露（见靶头 ⑬）。
    DbxTreeC treeC = new() { Name = "dbxTreeC" };
    treeC.Nodes.Add(new TreeNode("普通甲"));
    treeC.Nodes.Add(new TreeNode("普通乙"));
    treeC.Nodes.Add(new DbxNodeTable("表一"));
    treeC.Nodes.Add(new DbxNodeTable("表二"));
    treeC.Nodes.Add(new DbxNodeView("视图一"));
    form.Controls.Add(treeC);

    roots.Add(new object[] { treeA, rootA, treeB, rootB, treeC });
}

// ---- 可选：`--slow-uia [毫秒]` 造"provider 慢"的形状（2026-12-27：D37）----
// 收进靶的理由与 `--hidden` 同一句：仓库外的裸探针是一次性证据（上一轮那发已经随临时目录蒸发过），
// 而超时那一刀的**部分树**、UIA **计时归因**、以及"往返基线到底有没有真跨进程"这三件事都要能反复复跑。
// WinForms 控件都是 HWND 级的：UIA 走到哪个子窗口就要发一次 `WM_GETOBJECT`，所以在控件自己的 WndProc 里睡
// 就等于把"每元素单价"人为抬高（现网 DevExpress 的慢就是这个形状，靶默认 2.4 ms/节点量不到）。
// 默认关着 ⇒ 33/14/16 与 139 节点那套基线一个数都不动；它也**不进 SameCheck 矩阵**（矩阵比的是键路径，
// 这一档只改耗时不改形状，进去只会让每轮矩阵多等一分钟）。期望见靶头 **⑯**。
if (args.Length > 0 && args[0] == "--slow-uia")
{
    int slowMs = args.Length > 1 && int.TryParse(args[1], out int sm) && sm > 0 ? sm : 200;
    for (int w = 0; w < 6; w++)
    {
        Form sf = new() { Text = $"慢窗 {w}", StartPosition = FormStartPosition.Manual,
                          Location = new Point(760, 30 + 26 * w), Size = new Size(330, 230) };
        for (int c = 0; c < 12; c++)
            sf.Controls.Add(new SlowControl(slowMs) { Name = $"slow{w}_{c}",
                Bounds = new Rectangle(10 + 50 * (c % 6), 12 + 62 * (c / 6), 40, 40) });
        sf.Show();
        roots.Add(sf);
    }
    Console.WriteLine($"CtlTarget 慢 provider 已开：6 窗 × 12 个控件，每次 WM_GETOBJECT 睡 {slowMs} ms");
}

// 收尾：exe 同目录出现 stop.flag 就关窗退出——与 ThreadTarget 同一个约定，回归脚本不必 kill 进程。
// 判据是"写入时间晚于本进程启动"且不删哨兵：删了就只能放倒第一个轮询到的实例（实测）。
// Path/File 写全限定：TFM 带 -windows 后 System.IO 不在隐式 using 里。
var startedAtUtc = DateTime.UtcNow;
string stopFile = System.IO.Path.Combine(AppContext.BaseDirectory, "stop.flag");
new System.Threading.Thread(() =>
{
    while (true)
    {
        try
        {
            if (System.IO.File.GetLastWriteTimeUtc(stopFile) >= startedAtUtc) break;
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        System.Threading.Thread.Sleep(300);
    }
    form.BeginInvoke(new Action(() => form.Close()));
})
{ IsBackground = true }.Start();

Console.WriteLine($"CtlTarget pid={Environment.ProcessId}，窗口已显示；关窗口或在同目录放 stop.flag 即退出");
// 必须走 Application.Run：光 new Form 而不 Show、或 Show 了却堵在 ManualResetEventSlim 上，
// 都没有消息泵——界面层压根没建立，UIA 一个节点都读不到（实测：窗口节点 2＝只有非客户区，UIA 节点 0）。
Application.Run(form);

/// <summary>假网格：只为了让堆上出现一个全名等于 DevExpress.XtraGrid.GridControl 的 Control 派生类型，
/// 并把数据源挂在 Framework 那一档的裸字段名 `dataSource` 上（真 DevExpress 就是这么存的）。
/// 它不显示、不建句柄——值层认网格靠类型名与字段，不靠界面。</summary>
namespace DevExpress.XtraGrid
{
    // 不能写 file：file 类型会被编译器改名（靶里那个 FakeEdit 的运行时全名是 <Program>F14…__FakeEdit），
    // 而值层认网格靠的正是"全名等于 DevExpress.XtraGrid.GridControl"这条。
    class GridControl : Control
    {
        // 字段名照真 DevExpress 的 GridControl 抄：显式命名字段，不是 auto-property（没有 k__BackingField），
        // 值层沿基类链按候选名找的就是这两个。
        public object? dataSource;
        public string? dataMember;
        // 2026-12-25 补：真 GridControl 上没有 dataController，控制器挂在 mainView 指向的视图上
        //（DevExpress 25.2 程序集元数据钉名：GridControl.mainView:BaseView、defaultView:BaseView）。
        public object? mainView;
    }
}

/// <summary>假视图与假控制器：字段名照真 DevExpress 抄（视图上挂 dataController，控制器的基类上有 listSource），
/// 用来验"GridControl 经 mainView 才到得了控制器"这一跳。它们不是 Control，堆上出现就够了。</summary>
namespace DevExpress.XtraGrid.Views.Grid
{
    class GridView
    {
        public object? dataController;
    }
}

/// <summary>假数据控制器：分层照真的来——listSource 在基类 <c>DataControllerBase</c> 上，不在派生类上，
/// 所以值层必须沿基类链找（这正是它现在的做法）。</summary>
namespace DevExpress.Data
{
    class DataControllerBase
    {
        public object? listSource;
    }

    class GridDataController : DataControllerBase { }
}

/// <summary>假 TreeList：真 TreeList 既有 dataSource（绑表时与网格同一档），又有自有的 nodes 集合
/// （不绑数据源时行就在 nodes→nodesCore 这一串上）。 DevExpress 25.2 程序集元数据钉名。</summary>
namespace DevExpress.XtraTreeList
{
    class TreeList : Control
    {
        public object? dataSource;
        public string? dataMember;
        public object? nodes;
    }
}

namespace DevExpress.XtraTreeList.Nodes
{
    class TreeListNodes
    {
        public List<TreeListNode>? nodesCore;
    }

    class TreeListNode
    {
        public string? Text;
    }
}

/// <summary>假 DX 列表框：字段名照真实（dataSource／dataAdapter／items）。它验的是控制器回退与自有条目的先后：
/// dataAdapter 为空（软失败）→ 让自有条目说话；dataAdapter 在而 listSource 空（硬失败）→ 必须报 nullListSource，
/// 不许被空的 items 报成"确实 0 条"。</summary>
namespace DevExpress.XtraEditors
{
    class BaseListBoxControl : Control
    {
        public object? dataSource;
        public object? dataAdapter;
        public ListBoxItemCollection? items;
    }

    /// <summary>手工项集合的形状：本体在 <c>list</c>（CollectionBase 的字段名），CountOf 经 ColList 的 "list" 候选降下去数。</summary>
    class ListBoxItemCollection
    {
        public List<object>? list;
    }
}

/// <summary>速查弹窗的样子：顶层窗体，标题是人看的，表体挂一份不起名的结果表。</summary>
class PickForm : Form { }

/// <summary>关掉后被**静态集合**挂住的窗体——反查引用链的正面靶（真实项目里"关不掉"最常见就挂在这一类根上）。</summary>
class GhostHeldForm : Form
{
    /// <summary>嵌套类型：类型名是 <c>GhostHeldForm+Nest</c>，同样被 "Ghost" 这个子串匹配到。
    /// 靶用它验"子串匹配会把嵌套类型一起算进来"这件事——取目标时必须让本体先占名额。</summary>
    public sealed class Nest { public int Tag; }

    /// <summary>造一个闭包：编译器生成的显示类名字是 <c>GhostHeldForm+&lt;&gt;c__DisplayClassN_M</c>，
    /// 既含 "+" 又含 "&lt;&gt;"，所以它该被标成 <c>isCompilerGenerated=true</c> 并排在最后取。</summary>
    public static Action MakeClosure()
    {
        int keep = 7;                       // 被捕获 → 生成显示类实例（不是静态单例那种无状态 lambda）
        return () => System.Diagnostics.Debug.WriteLine(keep);
    }
}

/// <summary>关掉后没有任何东西引用的窗体：留在堆上等回收。反查必须报"从根到不了"，而不是"没有引用"。</summary>
class GhostFreeForm : Form { }

/// <summary>故意留着的静态集合，就是 <see cref="GhostHeldForm"/> 的那条根。</summary>
static class HeldForms
{
    public static readonly List<Form> Forms = new();
    /// <summary>嵌套类型实例，**故意比本体先创建**（地址更低）：旧写法按地址升序取前 5 个时，
    /// 名额会被这些嵌套类型占满、<see cref="Forms"/> 里那个本体反而追不到（报成"没根"）。</summary>
    public static readonly List<GhostHeldForm.Nest> Nests = new();
    /// <summary>装着闭包委托，委托的 <c>_target</c> 就是那个编译器生成的显示类实例。</summary>
    public static readonly List<Action> Closures = new();
}

/// <summary>把 <see cref="GhostFreeForm"/> 造出来、关掉、然后什么都不留：方法返回后它就是等回收的垃圾。
/// <c>NoInlining</c> 是必要的——被内联进 Main 之后局部变量会活到 Main 结束，反面靶就变成有根的了。</summary>
static class GhostDropper
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Free()
    {
        GhostFreeForm g = new() { Text = "没人要的幽灵窗" };
        g.Show();
        g.Close();
    }
}

/// <summary>对象列表的行形状：值层看得见"有 2 条"，但它的"列"不是堆上现成的表，只能报形状与条数。</summary>
record PocoRow(string Code, int Qty);

/// <summary>刻意把存值字段起成跟 DevExpress BaseEdit 一样的 `fEditValue`，用来验字段查找与装箱取值。
/// 这里**故意没有** "字段名" 那种属性：原先照抄过自家控件库一个编辑器基类接口的 `FieldName`，但那一档不是数据绑定
/// 的来源（界面上是 DataBindings 绑的，值多半空着），报出去会被误读成"这控件绑的是这一列"，2026-12-24 撤掉。
/// 认编辑器从此只有 `fEditValue` 一条判据——所以本类如果哪天连 fEditValue 都不被认出来，值层的编辑器那条路就全断了。</summary>
/// <summary>`--slow-uia` 的载体：在自己的 <c>WM_GETOBJECT</c> 上睡固定毫秒。
/// 用 Label 当基类是刻意的——它照常进 UIA 树（`ControlType=Text`、有 HWND、属性读得出），
/// 所以这一档**只改耗时、不改形状**，才能专门拿来量"每元素单价"与超时后剩多少。</summary>
file sealed class SlowControl(int sleepMs) : Label
{
    const int WM_GETOBJECT = 0x003D;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_GETOBJECT) System.Threading.Thread.Sleep(sleepMs);
        base.WndProc(ref m);
    }
}

file class FakeEdit : TextBox
{
    protected object? fEditValue;
    public void SetEditValue(object v) => fEditValue = v;

    /// <summary>真 DevExpress 的 BaseEdit 就有这一位（getter 就是 <c>return fEditValue</c>），靶补上它才使得
    /// <c>DataBindings.Add("EditValue", …)</c> 能在运行时装起来——装不起来，绑定列名那三条形就是假的。
    /// ⚠ 刻意写成手动属性而不是 auto-property：**不能多出一个后备字段**，头注释与 FieldProbe 的期望是
    /// 「链上只有 fEditValue 一个存值档」，多一位就会把那条期望变成假通过。值的读取仍以 fEditValue 为准。</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public object? EditValue
    {
        get => fEditValue;
        set => fEditValue = value;
    }

    /// <summary>`--dropped-handle` 用：把自己的窗口拆掉（父窗的句柄留着）。`Control.DestroyHandle()` 是
    /// protected，派生类能调；值层因此读回 <c>hwnd=0</c>，而"归哪条线程"只能沿 <c>_parent</c> 退到父窗去问。
    /// modern 这一档读句柄走 `_window`→HWND 结构，与 4.8 的 `window`→`handle` 不同形，所以两档都要有这个形状。</summary>
    public void DropHandle() => DestroyHandle();
}

/// <summary>typed DataSet 生成的表长这样：**表类派生自 DataTable，行类派生自 DataRow**（由 NewRowFromBuilder 决定）。
/// ⚠ 认表与认行必须同批改：只认表的话，表进结果而行归不了组，报出来的就是一张"确实 0 行"的假空表——
/// 那比从前整张看不见更坏（见 findings〈值层〉那条顺序硬约束）。</summary>
class DerivedTable : DataTable
{
    public DerivedTable(string name) : base(name)
    {
        Columns.Add("CODE", typeof(string));
        Columns.Add("N", typeof(int));
        Rows.Add("甲-01", 3);
        Rows.Add("乙-02", 0);
        Rows.Add("丙-03", -5);
    }
    protected override DataRow NewRowFromBuilder(DataRowBuilder builder) => new DerivedRow(builder);
    protected override Type GetRowType() => typeof(DerivedRow);
}

/// <summary>派生行：从前按全名相等认 <c>System.Data.DataRow</c>，这些行一条都归不进表，
/// <c>rowCount</c> 于是报 0，看着就像"这表真是空的"。</summary>
class DerivedRow : DataRow
{
    public DerivedRow(DataRowBuilder builder) : base(builder) { }
}

/// <summary>派生 DataSet 本体：控件直接绑 typed DataSet ＋ DataMember 是现场最常见写法，
/// 从前撞的是 <c>Classify</c> 里认 DataSet 那一处（连"现有表名摊出来"那条路都走不到）。</summary>
class DerivedDataSet : DataSet
{
    public DerivedDataSet() => Tables.Add(new DerivedTable("派生集表"));
}

/// <summary>派生 DataView：验认 DataView 那一处也吃派生。它包着 <c>dtDer</c>，所以行数报的是**表全量 3**，
/// 界面上实现了几个行节点是另一回事（同一处口径还管 RowFilter，见"过滤表"）。</summary>
class DerivedDataView : DataView { }

/// <summary>**反面靶**：名字里带 "DataTable"、但根本不派生自 <c>DataTable</c> 的类。它必须仍然报
/// <c>unresolved</c>——谁把判型改成"名字含 DataTable 就算表"，这里就会凭空多出一张假表。
/// ⚠ 不要用 <c>file</c> 修饰本类：编译器会改名，"名字像"这件事就测不出来了。</summary>
class NotDataTable
{
    public string? Label;
    public string? Tag2;
}

// ---- `--custom-tree` 的三个形状用的类型（2026-12-26 照现网暴露的错位造，形状说明见上面那段，期望见文件头 ⑬）----
// ⚠ 一律不要用 file 修饰：编译器一改名，"类名里有没有 TreeNode"这件事就测不出来了（与 NotDataTable 同一条）。

/// <summary>形状 A 的树：TreeView 的派生类**自己再声明一个私有 root 字段**，遮蔽
/// <c>System.Windows.Forms.TreeView.root</c>（4.8 元数据里基类那个确实就叫 root，modern 叫 _root——
/// MetaProbe 两份并排钉过）。基类那个是 private，所以这里不报 CS0108；而 ClrMD 沿类型链枚举字段时
/// 两层都看得见，"先派生后基类、命中即返回"就会挑到派生那个——<c>ClrLayout.FindDeclaredOn</c> 就是为堵这个加的。</summary>
class DbxTreeA : TreeView { public DbxNodeRoot? root; }

/// <summary>形状 A 的节点：**类名里没有 "TreeNode" 这一串**（现网那棵业务树的派生节点全这样——
/// 命名空间里那个是 TreeView，不算）。值层从前第一道 <c>tn.Contains("TreeNode")</c> 把它们整批丢掉
/// ⇒ 这棵树被安静地报成"一个节点都没有"，而另一批占位节点的条数几乎一样，数字上看不出来。</summary>
class DbxNodeRoot : TreeNode { public DbxNodeRoot(string text) : base(text) { } }
/// <summary>形状 A 的子节点，同一条：名字里没有 TreeNode。</summary>
class DbxNodeTable : TreeNode { public DbxNodeTable(string text) : base(text) { } }

/// <summary>形状 B 的树：也遮蔽 root，但它的节点类名里**带 TreeNode**、进得来那道预筛。
/// 与 A 的结构完全一样（1 个顶层 + 2 个子节点），只差类名 ⇒ 两棵树的数字差在哪一格，就是那道筛的账。</summary>
class DbxTreeB : TreeView { public DbxTreeNodeRoot? root; }
/// <summary>形状 B 的顶层节点：名字里有 TreeNode（对照组）。</summary>
class DbxTreeNodeRoot : TreeNode { public DbxTreeNodeRoot(string text) : base(text) { } }
/// <summary>形状 B 的子节点：同上。</summary>
class DbxTreeNodeItem : TreeNode { public DbxTreeNodeItem(string text) : base(text) { } }

/// <summary>形状 C 的树：<b>不</b>遮蔽 root，专管"一棵树上混着两批节点、条数还接近"这个撞数形状。</summary>
class DbxTreeC : TreeView { }

/// <summary>形状 C 的派生节点：类名里同样没有 "TreeNode"（与 <see cref="DbxNodeTable"/> 共用，不另开一份）。</summary>
class DbxNodeView : TreeNode { public DbxNodeView(string text) : base(text) { } }
