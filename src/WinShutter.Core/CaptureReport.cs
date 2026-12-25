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
    /// <summary>true=同位数，false=不匹配。null=目标位数没读到（dump 未给 arch 或探测失败），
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
    public string Type { get; set; } = "";
    /// <summary>设计期真名，来自控件的站点。modern .NET 的 Control.Name 收在属性袋里不是明面字段，运行时创建的
    /// 控件根本没有站点，它们的真名在 UIA 节点的 AutomationId 里，按 Hwnd 配。
    /// <b>字段缺席＝没有站点，或有站点但名字读不出</b>，不是"名字等于空串"。</summary>
    public string? SiteName { get; set; }
    /// <summary>值的读取状态，四态在这里分死：value 真值 / null 取到了是空引用 /
    /// dbnull 取到了是数据库空 / unsupported 取到了但这一档不会解它的类型 / unread 读取出错。
    /// 曾经还有一档 nofield（类型链上没有值字段、只带框架自己的字段名）——那条判据随 `fieldName` 一起撤了，
    /// 现在认编辑器只认存值字段，没有值字段的对象根本不进 `editors`。</summary>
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
    /// <summary>哪些数据控件指向这张表（设计期真名，没有就用类型名；网格与列表控件同列）。归属就是这么认的，不是按行数猜的。</summary>
    public List<string> Grids { get; set; } = [];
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
    /// <summary>这张表挂在哪个控件链上：<c>顶层 › … › 网格</c>，段里是类型名（有站点名就带上）。
    /// 现网速查开几次就留几份结果表，光靠行列数分不清谁是谁，这条就是用来分的。</summary>
    public string? Owner { get; set; }
    /// <summary>父链顶端那个窗体的标题（自由文本，常带客户名/单据号）。读不到就字段缺席。</summary>
    public string? OwnerTitle { get; set; }
    public int? OwnerHwnd { get; set; }
    /// <summary>顶端窗体当前有没有原生句柄：false＝没有（关掉后仍被引用、或从没显示过，两种都长这样）。
    /// WinForms 没有可读的 IsDisposed 字段（埋在 state/BitVector32 里，位值随版本变），所以不写"已释放"。</summary>
    public bool? OwnerHasHandle { get; set; }
    /// <summary>指向这张表的网格自己的句柄（0＝还没创建）。带 <c>--ui</c> 时能拿它去界面树里找这个网格。</summary>
    public int? GridHwnd { get; set; }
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
    /// <summary>这次扫到的**数据控件**数：网格（DX GridControl、DataGridView）＋列表类
    /// （DX BaseListBoxControl、TreeList、WinForms 的 ListControl 家族与 ListView）。键名沿用 Grids 不改——
    /// 语义在 2026-12-25 变宽过一次，逐条是谁在 <see cref="GridNotes"/> 与 tables[].Grids 里都带着类型名。</summary>
    public int GridsFound { get; set; }
    /// <summary>没解析出 DataTable 的数据控件数（等于 <see cref="GridNotes"/> 的条数）。</summary>
    public int GridsUnresolved { get; set; }
    /// <summary>每个没解析出的数据控件一条，写明控件类型、站点名、结局与路径与原因。
    /// 结局分种：<c>nullListSource</c>（BindingContext 缺失，不代表没行）、<c>lazyList</c>（DX 的懒物化包装还没物化）、
    /// <c>typeSource</c>（数据源是个 Type，源侧会现造空表，是假空）、<c>objectList</c>（自定义对象列表，本档不读它的字段值）、
    /// <c>unresolved</c>（连形状都没认出来）。<b>这些都不是"表是空的"。</b></summary>
    public List<string> GridNotes { get; set; } = [];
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
    public List<UiANode> Children { get; set; } = [];
}

/// <summary>Path 的拼接约定：以 '/' 分段；段内的 '/' 换成 '∕'，否则一条路径会被拆成两段、
/// 按 '/' 数出来的 Depth 也会错。</summary>
internal static class NodePath
{
    public const char Sep = '/';
    public static string Seg(string s) => s.Replace(Sep, '∕');
    public static string Join(string parent, string seg) => parent.Length == 0 ? seg : $"{parent}{Sep}{seg}";
}
