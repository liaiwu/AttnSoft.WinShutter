using System.Text.Json.Serialization;

namespace AttnSoft.WinShutter.Core;

/// <summary>一次采集的结果。Cli 与 Mcp 共用这一份契约（见 <see cref="CaptureJson"/>），所以字段只增不改义。</summary>
public sealed class CaptureReport
{
    /// <summary>契约版本。消费方据此判断字段语义，破坏性改名要跳号。</summary>
    public int SchemaVersion { get; set; } = CaptureJson.SchemaVersion;

    public string Mode { get; set; } = "snapshot";
    public int ProcessId { get; set; }
    public string ProcessName { get; set; } = "";
    public bool ToolIs64 { get; set; }
    public int TargetPtr { get; set; }
    public string ToolBitness => ToolIs64 ? "x64" : "x86";
    public string TargetBitness => TargetPtr switch { 8 => "x64", 4 => "x86", _ => "unknown" };
    /// <summary>true=同位数，false=不匹配。null=目标位数没读到（活目标问不出来，或 dump 的头里没有 SystemInfo 流），
    /// 与 <see cref="TargetBitness"/> 的 "unknown" 对齐——序列化时按 null 省略，不伪装成 true。</summary>
    public bool? ArchitectureMatch => TargetPtr == 0 ? null : (TargetPtr == 8) == ToolIs64;
    public int DeadThreadRecords { get; set; }
    public uint? GdiObjects { get; set; }
    public uint? UserObjects { get; set; }
    public uint? GdiObjectsPeak { get; set; }
    public uint? UserObjectsPeak { get; set; }
    public List<RuntimeInfo> Runtimes { get; set; } = [];
    public List<ThreadInfo> Threads { get; set; } = [];
    public List<UiNode>? Ui { get; set; }
    public List<UiANode>? UiA { get; set; }
    /// <summary>编辑器控件的值（开了值层才有；整个字段缺席＝这次没跑值层，不是"这进程没有编辑器"）。
    /// 与界面树的连接键是 <see cref="EditorInfo.Hwnd"/>。</summary>
    public List<EditorInfo>? Editors { get; set; }
    /// <summary>网格背后的数据表（同上；只报**有网格指向**的，堆上其它表的总数在 _meta.values.tablesSeen）。</summary>
    public List<TableInfo>? Tables { get; set; }
    /// <summary>反查引用链的结果（给了 <c>referrers</c>／<c>--referrers</c> 才有；整个字段缺席＝这次没查）。
    /// 回答的是"这些对象到底被谁挂住"，链上每一跳带父对象指向子对象的那条边（字段名或数组元素）。</summary>
    public ReferrerReport? Referrers { get; set; }
    public List<string> Warnings { get; set; } = [];
    [JsonPropertyName("_meta")] public CaptureMeta Meta { get; set; } = new();
}

/// <summary>自述块：这份结果的覆盖率、这次跑的用时与关键决策，让 agent 判"是真空还是没读到"。</summary>
public sealed class CaptureMeta
{
    public string RunId { get; set; } = "";
    public long ElapsedMs { get; set; }
    public string Flavor { get; set; } = "";
    public string ReadProfile { get; set; } = "";
    public string Dac { get; set; } = "auto";
    public string? Walker { get; set; }
    public long? UiMs { get; set; }
    public long? UiaMs { get; set; }
    public int? UiNodes { get; set; }
    public int? UiaNodes { get; set; }
    public List<string> Unread { get; set; } = [];          // 这次没读到的（值层的某一层、控件的值等）
    public List<string> NotApplicable { get; set; } = [];   // 本模式压根给不了（dump 下的 ui/uia/gdi）
    /// <summary>值层的自述块。null＝这次没开值层——与"开了但一个都没读到"（里有计数与原因）不是一回事。</summary>
    public ValuesMeta? Values { get; set; }
}

/// <summary>一个编辑器控件的值。读的是托管侧的存值字段，不是 UIA 的显示文本（两者对日期类就是有差别）。</summary>
public sealed class EditorInfo
{
    /// <summary>原生窗口句柄，0＝这个控件的原生句柄没建（或未创建），也是真实状态。
    /// 与 <see cref="UiANode.NativeHwnd"/>、<see cref="UiNode.Hwnd"/> 同一把钥匙，一跳配对界面节点。</summary>
    public int Hwnd { get; set; }
    /// <summary><b>这个控件的窗口归哪条线程</b>（OS 线程号，对上 <see cref="ThreadInfo.OsThreadId"/>）。
    /// 语义是"谁创建了这条窗口"——WinForms 里就是替它跑消息泵的那条线程，跨线程操作控件的现场最先在这里露形。
    /// 它<b>不是</b>"此刻正在为这个控件服务"的线程（那件事运行中才定，快照问不出来）。
    /// ⚠ 缺席有三种，各有各的意思，不许折成一格：① 整条父链上都没有句柄（控件句柄还没建）；
    /// ② <b>dump 档一律缺席</b>并记进 <c>_meta.notApplicable</c> 的 <c>values.windowThread</c>——dump 里的
    /// <see cref="Hwnd"/> 是当年那份快照的数值，拿它问今天的系统会安静报回一个毫不相干的 tid；
    /// ③ 自己有句柄但系统问不出来（句柄已销毁）。自己没句柄时退到<b>最近一个有句柄的祖先</b>问一次
    /// （那才是将来承载它的窗口），这种条数在 <c>_meta.values.windowThreadViaAncestor</c>；
    /// 报出的 tid 在 <see cref="CaptureReport.Threads"/> 里找不到对应线程的条数在
    /// <c>_meta.values.windowThreadUnmatched</c>——<b>它非 0 时"每个控件都归 Threads 里某条线程"这句不成立</b>。</summary>
    public uint? WindowThread { get; set; }
    public string Type { get; set; } = "";
    /// <summary>设计期真名，来自控件的站点。modern .NET 的 Control.Name 收在属性袋里不是明面字段，运行时创建的
    /// 控件根本没有站点，它们的真名在 UIA 节点的 AutomationId 里，按 Hwnd 配。
    /// <b>字段缺席＝没有站点，或有站点但名字读不出</b>，不是"名字等于空串"。</summary>
    public string? SiteName { get; set; }
    /// <summary>值的读取状态，四态在这里分死：value 真值 / null 取到了是空引用 /
    /// dbnull 取到了是数据库空 / unsupported 取到了但这一档不会解它的类型 / unread 读取出错。
    /// 曾经还有一档 nofield（类型链上没有值字段、只带框架自己的字段名）——那条判据随 `fieldName` 一起撤了，
    /// 现在认编辑器只认存值字段，没有值字段的对象根本不进 `editors`。</summary>
    /// <summary>界面路径：<c>顶层窗体标题/容器/本控件/</c>（尾部带 <c>/</c>）。段名依次取 顶端窗体标题 → 站点名 →
    /// 框架自己的 <c>Control.Name</c> → 类型全名。<c>Control.Name</c> 两档都不是明面字段（<c>fields.ctlname</c>
    /// 两档都 <c>(未命中)</c>；旧：以为 4.8 存在明面 <c>nameValue</c> 上，2026-12-25 现网改判），
    /// <b>D40（2026-12-27）起改为从 PropertyStore 属性袋按 key 对号读</b>（<c>fields.bagnamekey</c>：modern
    /// <c>s_namePropertyProperty</c>／4.8 <c>PropName</c>），读到了就进段名（如 <c>panel1/editA</c>）；
    /// 没设 Name 的控件才退类型全名；带真名的定位仍可走 <see cref="AutomationId"/>。走的是托管 <c>_parent</c> 链，
    /// 分段约定与 <see cref="UiNode.Path"/>／<see cref="UiANode.Path"/> 同一条（<c>NodePath</c>），所以能**并列给人比对**——
    /// 工具自己不做互校，见 <see cref="PathCheckInfo"/>。
    /// <b>它给的是逻辑归属不是几何</b>：谁在谁里面它有，谁挨着谁要看界面树的 <see cref="UiNode.Rect"/>。</summary>
    public string? Path { get; set; }
    /// <summary><b>能走回去的那一条</b>：从 UIA 树算的可寻址路径，段名依次 AutomationId →（同父撞车时）<c>id[i]</c>
    /// → <c>Name#ControlType[i]</c>。以后的点击/改值按它定位，所以段名一律取 UIA 侧的键，不用托管的站点名/类型名。
    /// 字段缺席＝这个控件没有原生句柄（dump、或句柄还没创建），UIA 里根本没有它的节点——**这时候谁也别想去点它**。</summary>
    public string? UiaPath { get; set; }
    /// <summary>这个控件自己的 AutomationId（WinForms 填的就是 <c>Control.Name</c>）——最省事的回溯键：
    /// 拿它 <c>FindFirstDescendant</c> 就行。字段缺席＝没句柄，UIA 里没有它；空串在这里不会出现（空即缺席）。
    /// 全局唯不唯一看 <c>_meta.values.pathCheck</c>，不唯一时改用 <see cref="UiaPath"/> 整串。</summary>
    public string? AutomationId { get; set; }
    /// <summary><b>这个编辑器绑的是数据源里的哪一列</b>：取 <c>DataBindings</c> 里
    /// <see cref="BindingMember"/> 那条的 <c>BindingMemberInfo.BindingField</c>。绑定收在
    /// <c>Control</c> 的 PropertyStore 属性袋里，两档都要解那个袋（2026-12-26 接通）：
    /// modern 是 <c>&lt;Properties&gt; → Dictionary&lt;int,Value&gt; → _object</c>，4.8 是
    /// <c>propertyStore → objEntries[] → Value1</c>。
    /// <b>字段缺席有两种意思，靠 <c>_meta.values.bindingBagsUnread</c> 分辨</b>：那个计数为 0 时缺席＝
    /// 这个控件确实没有 EditValue 绑定（手工赋值的编辑器就是这样）；计数不为 0 时缺席＝袋没解出来，
    /// <b>不能读成"没绑"</b>。</summary>
    public string? BindingMember { get; set; }
    /// <summary>绑定的<b>原始路径</b>，即 <c>BindingMemberInfo.BindingPath</c>：数据源给的是 DataSet 时
    /// 界面上常写 <c>Table.SP_NO</c>，这里就是 <c>Table</c>；直接给 DataTable 时是空串。
    /// ⚠ 必须与 <see cref="BindingMember"/> 一起看——只报解析后的列名等于把"来自哪张表"说假了。
    /// 空串与字段缺席不是一回事（前者＝确实没有路径段）。</summary>
    public string? BindingPath { get; set; }
    public string ValueState { get; set; } = "";
    /// <summary>值的运行时类型名（装箱前的那一层）。</summary>
    public string? ValueType { get; set; }
    /// <summary>格式化后的值（不变文化：日期一律 yyyy-MM-dd HH:mm:ss，数字用 InvariantCulture）。
    /// 强制写出：null 在这里是"确实读到了空"，跟字段缺席（没读）必须长得不一样。</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Value { get; set; }
    public string? ValueNote { get; set; }
}

/// <summary>一张网格背后的数据表。行列数都说的是**数据源**那一层，不是界面上实现了几个节点。</summary>
public sealed class TableInfo
{
    public string Name { get; set; } = "";
    /// <summary>哪些数据控件指向这张表，<b>一个控件一条</b>（网格与列表控件同列），每条带自己那条到顶的归属链。
    /// 归属就是这么认的，不是按行数猜的。
    /// （旧：这里是一条标签串加一组 <c>Owner*</c>/<c>GridHwnd</c> 标量，多网格共用一张表时只取排序后第一个，
    /// 另外几个网格指不回界面，2026-12-25 改成按控件各带一份）</summary>
    public List<TableOwner> Owners { get; set; } = [];
    /// <summary>这张表的 schema 键：<c>ValueReader.FingerprintOf</c> 从<b>表名＋报出的列名</b>（列按声明顺序）算出的
    /// 16 位十六进制。现场结果表的 <see cref="Name"/> 常是空串（2026-12-25 现网实测 9 张里 8 张），跨快照本来只剩
    /// 「几行几列」可比，两条同名同形状的结果表就分不开了。列被 <c>MaxColumns</c> 截过时末尾多一个 <c>+</c>，
    /// 那种键不能跟完整列名的键当同一张表。
    /// ⚠ 它是 <b>schema 键，不是实例键</b>：两张表名与列名都一样的表就是同一个键（靶上实测七张单列且列名都叫
    /// <c>K</c> 的表撞在一起）。要落到"哪一个界面的哪一张"，拿它配 <see cref="Owners"/> 里的 <c>Hwnd</c>／父链。
    /// 现网那些没名字的表本来就退化回列名集合，这层退化是设计，不是失效。</summary>
    public string? Fingerprint { get; set; }
    /// <summary>数据源行数（从堆上的 DataRow 实例归组数出来的）。界面上实现了几个行节点是另一回事。</summary>
    public int RowCount { get; set; }
    public int ColumnCount { get; set; }
    public List<ColumnInfo> Columns { get; set; } = [];
    /// <summary>行，按 record 号升序（堆枚举顺序不保证，这里固定下来才可比对）。
    /// 单元格：字符串＝值，null＝确认是空（引用列的 null 或 DBNull），<c>«不会解»</c>/<c>«没读到»</c>＝这一格没取到，
    /// 具体哪列为什么在 <see cref="Unread"/> 里。</summary>
    public List<List<string?>> Rows { get; set; } = [];
    /// <summary>这张表里没读到/不会解的东西，一条一句。</summary>
    public List<string> Unread { get; set; } = [];
    /// <summary>这张表是怎么被认出来的：走过的字段路径，例 <c>dataSource</c>、<c>dataSource→table</c>、
    /// <c>dataController→listSource</c>。多个网格指向同一张表时并列。归属与形状全靠它自证，不靠猜。</summary>
    public string? Via { get; set; }
    /// <summary>解析时发现的注意事项，例如"行集合是 DataView 且设了 RowFilter：DataTable 是全量、界面只是子集"。</summary>
    public List<string>? Notes { get; set; }
}

/// <summary>一个指向某张表的数据控件，加上它自己往上到顶的那条链。
/// 多网格共用一张表时每个控件各带一条——只留第一条的话，另外几个网格就指不回界面了。</summary>
public sealed class TableOwner
{
    /// <summary>控件标识：设计期站点名，没有就类型全名。</summary>
    public string Label { get; set; } = "";
    /// <summary>这个控件自己的原生句柄（0＝还没创建）。带 <c>--ui</c> 时能拿它去界面树里找这个控件。</summary>
    public int Hwnd { get; set; }
    /// <summary>这个控件的父链：<c>顶层 › … › 本控件</c>，段里是类型名（有站点名就带上）。</summary>
    public string Owner { get; set; } = "";
    /// <summary>父链顶端那个窗体的标题（自由文本，常带客户名/单据号）。读不到就字段缺席。</summary>
    public string? OwnerTitle { get; set; }
    /// <summary>父链顶端窗体的句柄（0＝没有）。判"这个窗体还活着"用它，别拿标题缺席当证据。</summary>
    public int OwnerHwnd { get; set; }
    /// <summary>顶端窗体当前有没有原生句柄：false＝没有（关掉后仍被引用、或从没显示过，两种都长这样）。
    /// WinForms 没有可读的 IsDisposed 字段（埋在 state/BitVector32 里，位值随版本变），所以不写"已释放"。</summary>
    public bool OwnerHasHandle { get; set; }
}

public sealed class ColumnInfo
{
    public string Name { get; set; } = "";
    /// <summary>存储数组的元素类型名（如 System.String、System.Decimal）——值就是按它解的，解错了在这里能看出来。</summary>
    public string? Type { get; set; }
}

/// <summary>堆上一个顶层窗体（parent 为空且派生自 Form）。用来把"关窗不释放"变成数得出来的东西。</summary>
public sealed class FormInfo
{
    public string Type { get; set; } = "";
    /// <summary>站点名（设计期真名）；运行时 <c>new</c> 出来的窗体没有站点，字段缺席（不是空串）。</summary>
    public string? SiteName { get; set; }
    /// <summary>窗体标题（自由文本）。同类窗体开多次时，标题往往是唯一能把它们分开的线索。</summary>
    public string? Text { get; set; }
    /// <summary>原生窗口句柄，0＝当前没有（已关或未显示）。</summary>
    public int Hwnd { get; set; }
}

/// <summary>回溯键的自述：光靠 AutomationId 够不够，看 <see cref="DuplicatePaths"/> 与 <see cref="NoHandle"/>。</summary>
public sealed class PathCheckInfo
{
    public int UiaNodes { get; set; }
    /// <summary>值层里参与认领的条数（editors ＋ unresolved ＋ treeViews）。</summary>
    public int ValueItems { get; set; }
    /// <summary>跟着 UIA 树配到的条数（便宜那条路）。</summary>
    public int Anchored { get; set; }
    /// <summary>树里没有、改用 <c>AutomationElement.FromHandle</c> 补上的条数。
    /// 典型原因：窗体还活着、句柄有效，但被未激活的停靠页/tab 挡住（<c>真可见=false</c>），ControlView 不枚举不可见子树。</summary>
    public int ViaHandle { get; set; }
    /// <summary>按句柄也问不到元素的条数（窗口销毁了、或没有 provider）——这些<b>回溯不了</b>。</summary>
    public int HandleFailed { get; set; }
    /// <summary>按句柄补键的预算用完、剩下的没补：为 true 时 <see cref="ViaHandle"/> 只是下限。</summary>
    public bool HandleTimeout { get; set; }
    /// <summary>最终拿到回溯键的条数 = <see cref="Anchored"/> ＋ <see cref="ViaHandle"/>。</summary>
    public int WithKey { get; set; }
    /// <summary>有原生句柄、却不在 UIA 树里的条数（= 送去按句柄补的那批）。</summary>
    public int NotInUia { get; set; }
    /// <summary>没有原生句柄的条数（dump 与句柄未创建时必然）——这些<b>回溯不了</b>，字段缺席。</summary>
    public int NoHandle { get; set; }
    /// <summary>同父撞 AutomationId 的 UIA 节点数：这些段被加了 <c>[i]</c> 才唯一。</summary>
    public int Ambiguous { get; set; }
    /// <summary><c>uiaPath</c> 在全过程里重复的条数。<b>0 就等于"光靠这一条串能唯一指到控件"</b>；
    /// 不为 0 说明同一个键有两个候选，回溯必须再比一层（这时才谈得上加参照）。</summary>
    public int DuplicatePaths { get; set; }
    /// <summary>控件自己的 AutomationId 重复的条数（只用末段找的场景）。</summary>
    public int DuplicateIds { get; set; }
    /// <summary>重复样本（最多 5 条）。</summary>
    public List<string>? Notes { get; set; }
}

/// <summary>一个没解析出数据表的数据控件，带全身份：<b>能被指认</b>是这根存在的全部理由——
/// 只有文本行时现网三条注记里有两条逐字节相同，谁也不知道是屏幕上哪一个。</summary>
public sealed class UnresolvedInfo
{
    public string Type { get; set; } = "";
    /// <summary>设计期真名（来自站点）。字段缺席＝没有站点，或有站点但名字读不出，不是"名字为空串"。</summary>
    public string? SiteName { get; set; }
    /// <summary>这个控件自己的原生句柄，0＝还没创建。与 <see cref="UiANode.NativeHwnd"/> 同一把钥匙。</summary>
    public int Hwnd { get; set; }
    /// <summary>界面路径，形状与 <see cref="EditorInfo.Path"/> 同一套；读不出就字段缺席。</summary>
    public string? Path { get; set; }
    /// <summary>可回溯的那一条，同 <see cref="EditorInfo.UiaPath"/>；没句柄就字段缺席。</summary>
    public string? UiaPath { get; set; }
    /// <summary>这个控件自己的 AutomationId，同 <see cref="EditorInfo.AutomationId"/>。</summary>
    public string? AutomationId { get; set; }
    /// <summary>结局种类：objectList／nullListSource／lazyList／typeSource／unresolved／tableNotScanned。
    /// 最后一种是<b>自相矛盾的兜底形状</b>：解析到了一个 DataTable，但它的地址不在本趟堆枚举扫到的表里（堆上表数写进
    /// <c>note</c>）——它也得进这一根，否则 <c>GridsUnresolved==len(Unresolved)==len(GridNotes)</c> 那条判据就不成立。
    /// <b>这六种没有一种是"表是空的"。</b></summary>
    public string Kind { get; set; } = "";
    /// <summary>走过的字段路径，例 <c>itemsCollection</c>、<c>dataSource→BindingSource.dataSource→tables[明细B]</c>。</summary>
    public string Via { get; set; } = "";
    public string? Note { get; set; }
}

/// <summary>界面上的一棵原生 <c>System.Windows.Forms.TreeView</c>。
/// 它的节点<b>不是表</b>——没有列、也不是 <c>DataTable</c>，所以既不进 <c>tables[]</c> 也不该塞进
/// <c>unresolved[]</c>（那根的每一条都在说"这里本该有一张表"），单列一根才不假报。
/// 身份口径与 <see cref="UnresolvedInfo"/> 同一套（类型／站点名／Hwnd／两条路径），能按 Hwnd 落回界面树。</summary>
public sealed class TreeViewInfo
{
    public string Type { get; set; } = "";
    /// <summary>设计期真名（来自站点）。字段缺席＝没有站点，或有站点但名字读不出，不是"名字为空串"。</summary>
    public string? SiteName { get; set; }
    /// <summary>这棵树自己的原生句柄，0＝还没创建。与 <see cref="UiANode.NativeHwnd"/> 同一把钥匙。</summary>
    public int Hwnd { get; set; }
    /// <summary>界面路径，同 <see cref="EditorInfo.Path"/>；读不出就字段缺席。</summary>
    public string? Path { get; set; }
    /// <summary>可回溯的那一条，同 <see cref="EditorInfo.UiaPath"/>；没句柄就字段缺席。</summary>
    public string? UiaPath { get; set; }
    /// <summary>这棵树自己的 AutomationId，同 <see cref="EditorInfo.AutomationId"/>。</summary>
    public string? AutomationId { get; set; }
    /// <summary><b>顶层节点数</b>，不含内部虚拟根。判据两档不同（modern 一档 2026-12-25 靶实测，4.8 一档未验）：
    /// modern .NET 是 <c>parent</c> 指向这棵树的<b>内部虚拟根</b>——它是 <c>TreeView._root</c> 指着的一个
    /// <b>普通 <c>TreeNode</c></b>，不是派生类，按类型名筛不掉；只认"parent 为空"会把现代档整个判成 1 个顶层。
    /// 4.8 那档应是 <c>parent</c> 为空（<b>还没在 4.8 活进程上验过</b>）：认不出虚拟根时只能按这条数，
    /// 并在 <see cref="Note"/> 里明说数出来的顶层数不可信。
    /// 这一档不看展开，比 <see cref="NodesOnHeap"/> 硬。</summary>
    public int TopLevelNodes { get; set; }
    /// <summary><b>堆上真实存在的节点总数</b>（含各层子节点，<b>不含</b> <see cref="ValuesMeta.TreeNodesInternal"/>
    /// 那个内部虚拟根）。⚠ 这是<b>下限</b>不是全量：
    /// 未物化的绑定层与 <c>VirtualMode</c> 下的子节点压根没有 <c>TreeNode</c> 实例（虚拟模式只有
    /// <c>VirtualTreeNode</c>），所以"这里比界面上的少"是设计，不是漏读。</summary>
    public int NodesOnHeap { get; set; }
    /// <summary>这棵树名下<b>按 CLR 类型全名</b>数的节点对象条数（key=类型全名，value=条数，按 Ordinal 排死）。
    /// 含内部虚拟根那一条，也含界面上没铺开的子节点——它回答的是"<b>这批对象是谁</b>"，不是"界面上有几个"。
    /// 加它只有一个理由（2026-12-26 现场）：同一棵树下同时挂着 3676 个空文本的普通 <c>TreeNode</c> 与 3656 个
    /// <b>有文本的派生节点</b>，两批<b>只差 1 条</b>，光看 <see cref="NodesOnHeap"/> 与文本发现不了漏了整套——
    /// 而这一格一眼就能看出"归进来的不是同一批"。整个字段缺席＝这棵树一个节点都没归上（原因见 <see cref="Note"/>）。
    /// todo(claude): 这一格<b>没有上限</b>——一棵树下类型很多时它会跟着长（现网 8 类，暂时不设闸）；
    /// 真要截就照 <c>MaxTreeViews</c> 那套"收齐→排序→再截"办，别在计数中途截。</summary>
    public SortedDictionary<string, int>? NodeTypes { get; set; }
    /// <summary>节点显示文本。排序是<b>空文本最后 → Ordinal → 地址兜底</b>（只为两发可比对，
    /// <b>不代表界面上的先后</b>——那是几何与展开顺序）。空文本刻意排后面：否则条数上限的名额会被
    /// "确实没有文本"的那批占满，界面上明明挂着名字的一整批被截在名额之外（2026-12-26 现场就是这么误读的）。
    /// <b>工具不掩码</b>（用户 2026-12-25 定：报）——
    /// 界面上那棵树里可能就是服务器名与库名，红线在"写进文件／工单"那一刻由使用者摘。
    /// <b>空串＝这个节点确实没有文本</b>（WinForms 的 <c>TreeNode.Text</c> 就这么回），不是没读到；
    /// <b>空集合＝这棵树确实没有节点</b>（2026-12-25 靶实测的 treeEmpty 就是这个形状）。
    /// 整个字段缺席只有一种意思：<b>text 这一档一个都没认出来</b>——不是"树是空的"。
    /// 条数少于 <see cref="NodesOnHeap"/> 时，差额是"读不出"的那些，写在 <see cref="Note"/> 里。</summary>
    public List<string>? Texts { get; set; }
    /// <summary>text 被条数闸截过就说清截到哪、还剩几条；缺席＝没截。</summary>
    public string? TextsTruncated { get; set; }
    /// <summary>节点归组没走通的原因（<c>treeView</c>／<c>parent</c> 两档字段名对不上）。缺席＝正常。</summary>
    public string? Note { get; set; }
}

/// <summary>值层自述：这次扫了多少、读到多少、哪些档对不上、有没有截。</summary>
public sealed class ValuesMeta
{
    public long ElapsedMs { get; set; }
    public int ControlsScanned { get; set; }
    /// <summary>这次**报出来**的编辑器条数（受上限截断）。</summary>
    public int Editors { get; set; }
    /// <summary>识别到的编辑器**总数**（含被截断的、以及值读不出来的）。比 <see cref="Editors"/> 大就说明截了，
    /// 截断原因同时进 <see cref="Truncated"/> 与 Warnings。</summary>
    public int EditorValuesSeen { get; set; }
    public int EditorValuesRead { get; set; }
    public int EditorValuesUnsupported { get; set; }
    /// <summary>没有原生句柄的编辑器数——这些在 UIA／Win32 树里本来就不出现，配对配不上不是 bug。</summary>
    public int EditorsNoHandle { get; set; }
    /// <summary><see cref="EditorInfo.WindowThread"/> 里<b>自己没句柄、靠最近一个有句柄的祖先问出来</b>的条数。
    /// 它兜的是"这条 windowThread 说的就是这个控件自己的窗口"那句误读：借来的那条说的是<b>承载它</b>的窗口的线程。
    /// ⚠ 字段缺席＝这一整档没跑（dump），0 才是"每条都出自自己的窗口"。</summary>
    public int? WindowThreadViaAncestor { get; set; }
    /// <summary>报出的 <see cref="EditorInfo.WindowThread"/> 中，在 <see cref="CaptureReport.Threads"/> 的
    /// <c>OsThreadId</c> 上<b>找不到对应线程</b>的条数：线程已退出、纯原生线程建的窗口，或 <c>--attach</c> 下
    /// ClrMD 本来就没报全（attach 只在 net10 验过）。<b>非 0 时别拿 windowThread 与 Threads 互相印证。</b>
    /// ⚠ 字段缺席＝这一档没跑（dump），不是"全对上"。</summary>
    public int? WindowThreadUnmatched { get; set; }
    /// <summary><c>DataBindings</c> 那个属性袋<b>没解出来</b>的编辑器数（BCL 形状没见过）。
    /// 它是 <see cref="EditorInfo.BindingMember"/> 能不能读的前提：<b>为 0 时"这个编辑器没有 bindingMember"
    /// 才成立</b>；不为 0 时那些缺席的条目一律按"不知道有没有绑"读，同时会有一条 Warnings 与
    /// <c>_meta.values.fields</c> 里对应槽位的 <c>["(未命中)"]</c> 互相印证。</summary>
    public int BindingBagsUnread { get; set; }
    /// <summary>这次扫到的**数据控件**数：网格（DX GridControl、DataGridView）＋列表类
    /// （DX BaseListBoxControl、TreeList、WinForms 的 ListControl 家族与 ListView）。键名沿用 Grids 不改——
    /// 语义在 2026-12-25 变宽过一次，逐条是谁在 <see cref="GridNotes"/> 与 <see cref="TableInfo.Owners"/> 里都带着类型名。</summary>
    public int GridsFound { get; set; }
    /// <summary>没解析出 DataTable 的数据控件数。判据：<c>== len(Unresolved) == len(GridNotes)</c>。</summary>
    public int GridsUnresolved { get; set; }
    /// <summary>没解析出 DataTable 的数据控件，<b>结构化那一份</b>：类型、站点名、Hwnd、界面路径、结局种类、走过的路径与原因。
    /// 为什么不再只有一根文本行：现网实测三条注记前缀全同、其中两条<b>逐字节相同</b>——分不出彼此，也指不回界面。</summary>
    public List<UnresolvedInfo> Unresolved { get; set; } = [];
    /// <summary><see cref="Unresolved"/> 的文本视图，一条一句，给人一眼扫读；身份与坐标以上面那根为准。
    /// 结局分种：<c>nullListSource</c>（BindingContext 缺失，不代表没行）、<c>lazyList</c>（DX 的懒物化包装还没物化）、
    /// <c>typeSource</c>（数据源是个 Type，源侧会现造空表，是假空）、<c>objectList</c>（自定义对象列表，本档不读它的字段值）、
    /// <c>unresolved</c>（连形状都没认出来）、<c>tableNotScanned</c>（解到了表但那张表不在本趟扫到的表里，见
    /// <see cref="UnresolvedInfo.Kind"/>）。<b>这些都不是"表是空的"。</b></summary>
    public List<string> GridNotes { get; set; } = [];
    /// <summary>界面上扫到的原生 <c>TreeView</c> 棵数（详情在 <see cref="TreeViews"/>）。
    /// 它<b>不计入</b> <see cref="GridsFound"/>：那一档数的是"本该带一张表"的数据控件，把树混进去等于让
    /// <c>GridsUnresolved==len(Unresolved)==len(GridNotes)</c> 这条判据去背一件它不该背的事。</summary>
    public int TreeViewsFound { get; set; }
    /// <summary>每棵原生 <c>TreeView</c> 一根（节点不是表，见 <see cref="TreeViewInfo"/>）。
    /// 空集合＝这堆上没有 TreeView；<b>整个字段缺席才是"没跑值层"</b>。</summary>
    public List<TreeViewInfo> TreeViews { get; set; } = [];
    /// <summary>堆上扫到的 <c>TreeNode</c> 实例总数（含内部虚拟根）。
    /// <b>判据</b>：各棵树的 <c>NodesOnHeap</c> 之和 ＋ <see cref="TreeNodesUnowned"/> ＋
    /// <see cref="TreeNodesInternal"/> ＝＝ 这个数——归不进去的必须有名字，不能让节点静默消失。
    /// （树多到被 <c>MaxTreeViews</c> 截过时，报出的那些棵之和自然小于总数，<c>truncated</c> 里会说。）</summary>
    public int TreeNodesSeen { get; set; }
    /// <summary>没能归到任何一棵树上的节点数（"这节点属于哪棵树"那一档字段名对不上，或 <c>owner</c> 本就为空——
    /// 手工 new 出来还没 <c>Add</c> 的节点确实长这样）。</summary>
    public int TreeNodesUnowned { get; set; }
    /// <summary>被剔掉的<b>内部虚拟根</b>数：现代 WinForms 每棵 <c>TreeView</c> 底下垫一个<b>普通 <c>TreeNode</c></b>
    /// （2026-12-25 靶实测：<c>TreeView._root</c> 指着它，<c>TreeNodeCollection._owner</c> 同指一个对象；
    /// 它不是派生类，<b>按类型名筛不掉</b>，只能按地址扣——第一版就是按 <c>+CollectionNode</c> 猜的，结果这一档报 0、
    /// 每棵树多半一个节点。不剔它还更坏：真顶层的 <c>parent</c> 指着它、<c>parent==null</c> 那条判据会掉成 1）。
    /// 它不是界面上的节点，但必须进等式，不能静默丢。</summary>
    public int TreeNodesInternal { get; set; }
    /// <summary>回溯键这次到底配上了多少、配上的那些唯不唯一（同时开了 <c>--values</c> 与 <c>--uia</c> 才有；
    /// 否则字段缺席并记进 _meta.unread）。它回答的是<b>回溯可不可信</b>：<see cref="PathCheckInfo.WithKey"/> 是覆盖率，
    /// <see cref="PathCheckInfo.DuplicatePaths"/> 与 <see cref="PathCheckInfo.DuplicateIds"/> 是唯一性。
    /// ⚠ 它<b>只量 <c>uiaPath</c> 这一条串</b>——<c>path</c> 与 <c>uiaPath</c> 之间<b>没有互校</b>，两个数也不拿对方当判据
    /// （等长双链 2026-12-25 已按用户决定不做：dup 实测为 0 时一条串已经指得准，真撞了再加参照）。</summary>
    public PathCheckInfo? PathCheck { get; set; }
    /// <summary>堆上 DataTable 总数（含没人指向的查表源/缓存表——它们只进这个计数，不出细节）。</summary>
    public int TablesSeen { get; set; }
    public int Tables { get; set; }
    public int RowsSeen { get; set; }
    public int RowsSkipped { get; set; }
    /// <summary>读取档命中回显：槽位 → 这次实际用上的字段名（去重、按 Ordinal 排序）；找过而一个都没命中的槽位是
    /// <c>["(未命中)"]</c>，这次没用上的槽位不出现。一条链上不同网格可以各自命中一档，所以这里给数组而不是一个名字。
    /// 判错档会静默出歪数据，所以这块必须跟着结果走。</summary>
    public Dictionary<string, List<string>>? Fields { get; set; }
    /// <summary>堆上的顶层窗体清单（按类型、句柄排序）。同一类型出现多次是"关掉后仍在堆上"的线索。
    /// 空集合＝这进程堆上没有顶层窗体；整个 _meta.values 缺席才是"没跑值层"。</summary>
    public List<FormInfo> Forms { get; set; } = [];
    /// <summary><see cref="Forms"/> 里<b>没有原生句柄</b>的那几个的数量（<c>Hwnd==0</c>）。
    /// 这一档从前只能人工数报出的清单，"关窗不释放"每查一次都要重数一遍，所以落成计数。
    /// ⚠ 它<b>按全量算、不受 <c>MaxForms</c> 截断影响</b>：清单只报 60 条时这里仍可能是 69，两个数不该互相对。
    /// ⚠ 语义只到"此刻没有原生句柄"——<b>关掉后 Dispose 销毁了句柄</b>与<b>这个 Form 从没 Show 过</b>在堆上区分不了
    /// （<c>IsDisposed</c> 埋在 state/BitVector32 里、位值随版本变，已定死不读），所以这个数<b>不等于"泄漏了几个窗体"</b>。
    /// 要坐实"关了没走掉"，还得配 <c>--referrers</c> 看它挂在哪个根上。</summary>
    public int ClosedButAliveTopForms { get; set; }
    /// <summary>出现多于一次的顶层窗体类型，一条一句。只是计数事实，不是"泄漏"结论。</summary>
    public List<string> RepeatedForms { get; set; } = [];
    public List<string> Truncated { get; set; } = [];
}

/// <summary>反查引用链这一块的自述：查了多少对象、走到哪、有没有走完。**没报出来不等于没有根**，
/// 所以 <see cref="RootsSwept"/> 与 <see cref="Truncated"/> 是这块能不能下结论的前提。</summary>
public sealed class ReferrerReport
{
    public string TypeFilter { get; set; } = "";
    /// <summary>堆上类型名匹配到的对象数（可能比追的多，追几个看上限）。<b>含嵌套类型</b>——
    /// 子串匹配会把 <c>Outer+Nested</c>、<c>Outer+&lt;&gt;c</c> 一起算进来，所以"匹配到 9 个"不等于"9 个窗体"，
    /// 本体有几个看 <see cref="NestedSeen"/> 减掉。</summary>
    public int TargetsSeen { get; set; }
    /// <summary>匹配对象里类型名带 "+" 的有几个（嵌套类型，含编译器生成的那一档）。</summary>
    public int NestedSeen { get; set; }
    /// <summary>匹配对象里类型名带 "&lt;&gt;" 的有几个（lambda 静态单例 <c>+&lt;&gt;c</c>、闭包 <c>+&lt;&gt;c__DisplayClassN</c> 这类）。
    /// <b>是 <see cref="NestedSeen"/> 的子集</b>，两个数不相加。</summary>
    public int CompilerGeneratedSeen { get; set; }
    /// <summary>枚举到的链条数（含因为每条目标已取满而丢掉的）——比 PathsReported 大就说明有取舍。</summary>
    public int PathsEnumerated { get; set; }
    /// <summary>实际报出来的链条数（各目标 paths 之和）。</summary>
    public int PathsReported { get; set; }
    /// <summary>是否把所有 GC 根都走完了。<b>只有 true，"某个对象没报出链"才能读成"从根到不了它"</b>。</summary>
    public bool RootsSwept { get; set; }
    public long ElapsedMs { get; set; }
    public List<string> Truncated { get; set; } = [];
    public List<string> Notes { get; set; } = [];
    public List<ReferrerTarget> Targets { get; set; } = [];
}

/// <summary>一个被追的对象。一条链都没有时，<see cref="RootsSwept"/> 决定这句话该怎么读。</summary>
public sealed class ReferrerTarget
{
    public string Address { get; set; } = "";
    public string Type { get; set; } = "";
    /// <summary>对象字节数；<b>数组不报（字段缺席）</b>——ClrMD 4.2 的 <c>ClrObject.Size</c> 对引用数组实测给的是类型静态大小、
    /// 不随长度变，写成 0 或那个数都是假数据。</summary>
    public long? Size { get; set; }
    /// <summary>类型名带 "+"——这是嵌套类型的实例，不一定是"那个对象本体"。取目标时这类排在最后，
    /// 超上限先截它们，所以 <c>isNested=false</c> 的本体一定在里面。</summary>
    public bool IsNested { get; set; }
    /// <summary>类型名带 "&lt;&gt;"——编译器生成的嵌套类型（lambda 静态单例、闭包）。它有自己的根（常是静态字段）
    /// 不代表外层窗体/控件被扣住，判"关不掉"别看它。</summary>
    public bool IsCompilerGenerated { get; set; }
    public bool RootsSwept { get; set; }
    public List<ReferrerPath> Paths { get; set; } = [];
}

/// <summary>一条从 GC 根到目标的链。<see cref="RootKind"/> 是根的类型（StaticVar／Stack／StrongHandle／
/// FinalizerQueue…）；上游 ClrMD 明写根的顺序跨次运行不保证一致，所以这里按链文本排过序。</summary>
public sealed class ReferrerPath
{
    public string RootKind { get; set; } = "";
    public bool IsPinned { get; set; }
    public bool IsInterior { get; set; }
    public string RootAddress { get; set; } = "";
    /// <summary>根那个对象本身的类型名（ClrMD 这版给不出"是哪个静态字段"，静态变量的身份只能从第一跳的边上看）。</summary>
    public string? RootType { get; set; }
    public List<ReferrerHop> Hops { get; set; } = [];
}

/// <summary>链上的一跳：父对象 → 子对象，<see cref="Edge"/> 就是"从哪个字段／数组元素过去"的答案。</summary>
public sealed class ReferrerHop
{
    public string From { get; set; } = "";
    public string? FromType { get; set; }
    public string To { get; set; } = "";
    /// <summary>例：<c>字段 _parent</c>、<c>数组元素 +0x20</c>。缺席＝这条边没认出来，原因见 <see cref="EdgeNote"/>。</summary>
    public string? Edge { get; set; }
    public string? EdgeNote { get; set; }
}

public sealed class RuntimeInfo
{
    public string Version { get; set; } = "";
    public string Flavor { get; set; } = "";
}

public sealed class ThreadInfo
{
    public uint OsThreadId { get; set; }
    public int ManagedThreadId { get; set; }
    public bool IsGcThread { get; set; }
    public bool IsFinalizer { get; set; }
    /// <summary>该线程当前持有几把托管锁（monitor）。取不出时字段缺席（见 _meta.unread 的 clr.lockCount），
    /// 不是 0——ClrMD 在这档给的是 -1 哨兵，转成无符号会显示成 4294967295。</summary>
    public int? LockCount { get; set; }
    public string Address { get; set; } = "";
    public string? CurrentException { get; set; }
    public string StackBase { get; set; } = "";
    public string StackLimit { get; set; } = "";
    public string? StackError { get; set; }
    public List<FrameInfo> Stack { get; set; } = [];
}

public sealed class FrameInfo
{
    public string Ip { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>UI 树节点。Path 就是"这控件在哪儿"的答案，例：订单录入/查询条件/lc/请输入搜索内容...</summary>
public sealed class UiNode
{
    public string Path { get; set; } = "";
    public int Depth { get; set; }
    public string Hwnd { get; set; } = "";
    public string Class { get; set; } = "";
    public string Text { get; set; } = "";
    public bool SelfVisible { get; set; }
    public bool VisibleForReal { get; set; }
    public bool Enabled { get; set; }
    public bool Minimized { get; set; }
    public int ChildCount { get; set; }
    public string Rect { get; set; } = "";
    public List<UiNode> Children { get; set; } = [];
}

/// <summary>UIA 节点。与 UiNode（Win32）语义不同：带 ControlType 与界面文字 Name；
/// 这里的 IsOffscreen 原样记录但不作可见性判据（实测不可信），真可见性只认 Win32 的 VisibleForReal。</summary>
public sealed class UiANode
{
    public string Path { get; set; } = "";
    public int Depth { get; set; }
    public string ControlType { get; set; } = "";
    public string AutomationId { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsRealName { get; set; }
    public bool IsOffscreen { get; set; }
    /// <summary>元素的宿主 HWND（0＝这个节点没有窗口载体，比如纯布局/自绘元素）。
    /// 有了它，UIA 真名就能跟 ClrMD 从托管层读到的值对上是同一个控件。</summary>
    public int NativeHwnd { get; set; }
    public string Rect { get; set; } = "";
    public int ChildCount { get; set; }
    /// <summary>开了 <c>--uia-trim-offscreen</c> 且这个节点自身 <c>IsOffscreen=true</c> 时为 true：
    /// 节点本身照报，但<b>它的子节点一个都没走过</b>。刻意与 <see cref="ChildCount"/>＝0 分开——
    /// 后者是「确实没有子节点」，前者是「没去看」，两者长得一样就是把「没读到」报成「没有」。
    /// 所以这一格是 <c>bool?</c>：不开裁剪时永远为 null（字段缺席），默认档的输出与裁剪前逐字节同。</summary>
    public bool? ChildrenTrimmed { get; set; }
    public List<UiANode> Children { get; set; } = [];
}

/// <summary>两发快照之差：CLI 的 <c>--watch</c> 每拍出一份，MCP 的 <c>diff</c> 工具返回一份，
/// <b>两个前端共用这一个形状</b>。<br/>
/// 比的是身份与计数，<b>不比几何</b>：编辑器按 <c>Hwnd</c> 配，表按 <c>Fingerprint</c>＋第一个 <c>Owners[].Hwnd</c>
/// 配（同名字段的两张表本来就分不开，见 <see cref="TableInfo.Fingerprint"/>），窗体按 类型＋站点名＋标题 配。
/// ⚠ 两发之间目标本来就在变（线程数实测 5→9），所以这份差<b>不是回归判据</b>，只给人看趋势；
/// 每段的条数都封顶（<see cref="EngineLimits.MaxDiffEntries"/> 级别），超了写进 <see cref="Truncated"/>，不静默截。</summary>
public sealed class DiffReport
{
    public int SchemaVersion { get; set; } = CaptureJson.SchemaVersion;
    public string Mode { get; set; } = "diff";
    public string ProcessName { get; set; } = "";
    /// <summary>比较的两发是谁（runId 与它们各自的用时）。</summary>
    public DiffSide Prev { get; set; } = new();
    public DiffSide Cur { get; set; } = new();
    /// <summary>编辑器值变了：一条一个控件，<see cref="DiffEntry.Key"/> 是 <c>Hwnd</c>。</summary>
    public List<DiffEntry> EditorValues { get; set; } = [];
    /// <summary>表行数变了：<see cref="DiffEntry.Key"/> 是 <c>fingerprint@ownerHwnd</c>。</summary>
    public List<DiffEntry> TableRowCounts { get; set; } = [];
    /// <summary>各处计数变了（GDI/USER 句柄与峰值、窗体数、编辑器数、表数、节点数、关而未走的窗体数）。</summary>
    public List<DiffEntry> Counters { get; set; } = [];
    /// <summary>这一发才有的东西（编辑器／表／窗体），一条一句，只给身份与计数，不给编辑器值（表那条带行数）。</summary>
    public List<string> Added { get; set; } = [];
    public List<string> Removed { get; set; } = [];
    public List<string> Truncated { get; set; } = [];
}

/// <summary>差分的一侧：拿 runId 认出是哪一发，用时便于看出"这一拍花了多久"。</summary>
public sealed class DiffSide
{
    public string RunId { get; set; } = "";
    public long ElapsedMs { get; set; }
}

/// <summary>差分里的一条变化。<see cref="Prev"/>／<see cref="Cur"/> 是<b>格式化后的文本</b>
/// （值为真值时给文本；其余状态原样带状态名，如 <c>«null»</c>／<c>«unread»</c>／<c>«unsupported»</c>），
/// 缺席不代表没读，读不出就写文本。</summary>
public sealed class DiffEntry
{
    /// <summary>配对用的身份键，见 <see cref="DiffReport"/> 的说明。</summary>
    public string Key { get; set; } = "";
    /// <summary>给人认的标签：类型名＋站点名/路径，或表名。</summary>
    public string Label { get; set; } = "";
    public string? Prev { get; set; }
    public string? Cur { get; set; }
}

/// <summary>Path 的拼接约定：以 '/' 分段；段内的 '/' 换成 '∕'，否则一条路径会被拆成两段、
/// 按 '/' 数出来的 Depth 也会错。</summary>
internal static class NodePath
{
    public const char Sep = '/';
    public static string Seg(string s) => s.Replace(Sep, '∕');
    public static string Join(string parent, string seg) => parent.Length == 0 ? seg : $"{parent}{Sep}{seg}";
}
