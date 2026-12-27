---
name: winshutter
description: "用 WinShutter 从进程外部透视运行中的 .NET 桌面程序（WinForms / DevExpress）：托管线程与完整调用栈、每线程锁计数、未处理异常、GDI/USER 句柄压力及其峰值、Win32 窗口树与 UIA 控件树、编辑器控件的托管值与绑定的数据列、网格背后的数据表、原生 TreeView 节点账、反查引用链（判\"窗口关了却不释放\"是持有还是等回收）、崩溃转储离线读取、x86/x64 位数 launcher、两发快照差分成 NDJSON。CLI 与 MCP host 两个前端共用同一份 Core 与同一份 JSON 契约。触发关键词：WinShutter / 卡死 / 点了没反应 / 越用越慢 / 窗口关了内存不降 / 关了还活着 / 进程透视 / 托管线程栈 / UIA 控件树 / 取控件的值 / 绑定哪一列 / 网格数据源 / 引用链 / dump / --watch / MCP capture"
agent_created: true
---

# WinShutter 使用指南

**从进程外部按一次"快门"**，输出机器可读 JSON，对付"点了没反应、越用越慢、窗口关了内存不降"这类日志里没有的桌面问题。

- **不是调试器**：不下断点、不单步、不写目标内存；除按快门那一瞬（快照模式挂起几十~几百 ms）外不动目标。
- **不做掩码**：抓到的就是界面上的真实内容（用户名、账号、单据号、金额）。红线在"把结果写进文件／工单／对话"那一刻，由使用者自己摘要。

## 工具在哪（随技能附带，先认清再动手）

三份可执行件都在 `scripts/`（64 位 Windows；exe 别单独拷走，同目录那堆 dll 是必需的）：

| 路径 | 是什么 |
|---|---|
| `scripts/cli/WinShutter.exe` | CLI，.NET 10 档（机器上要有 .NET 10 桌面运行时） |
| `scripts/cli-net48/WinShutter.exe` | 同一份源码的 .NET Framework 4.8 档（Windows 自带；没装 .NET 10 运行时换这份，输出同形） |
| `scripts/mcp/WinShutter.Mcp.exe` | MCP host（stdio，.NET 10 档） |

> **`scripts/` 里的 exe 不在 git 里**（`.gitignore` 把 `AttnSoft.WinShutter.Skill/scripts/` 整包挡住——18 MB 二进制不进公开仓库）。
> 新克隆的机器自己出一次：仓库根 `dotnet build -c Release`，再把三个输出目录**整目录**拷进来——
> `src/WinShutter.Cli/bin/Release/net10.0-windows` → `scripts/cli/`、`src/WinShutter.Cli/bin/Release/net48` → `scripts/cli-net48/`、
> `src/WinShutter.Mcp/bin/Release/net10.0-windows` → `scripts/mcp/`。
> ⚠ **别只拷 `*.exe`**：net10 那两份要连 `*.runtimeconfig.json`／`*.deps.json` 一起带（少了起不来，退 131）；
> net48 那份要带 `WinShutter.exe.config`（bindingRedirect 在里面——少了它 `--help` 照样过，一跑 `--list` 就 CLR 异常）。
> `.pdb` 不要带（里面是编译机的源码路径）。要"丢过去就能跑、还能读 32 位目标"的那套，用 `tools\publish-both.cmd` 出 `publish\`。

下文命令里的 `WinShutter` 就指 `scripts/cli/WinShutter.exe`（或 net48 那份）。⚠ 两份 CLI 在 64 位 Windows 上都是 64 位进程 ⇒ **读不了 32 位目标**（退出码 4）；要读 x86 目标得用仓库 `tools\publish-both.cmd` 出的 `publish\`（自选位数的 launcher ＋ x86／x64 两份自包含产物）——本技能没带 x86 那份。

## 第一步：定住目标，别先猜 pid

```bash
WinShutter --list                 # 不碰任何进程：Targets[] 每条 Pid／Name／Title／Bitness／Managed／WorkingSetMb（读不到的键缺席）；--list-all 连系统噪声一起列
WinShutter --name MyApp --ui      # 可不带 .exe；同名多实例先按"是否 .NET"、再按"有无可见主窗"各筛一层，仍不唯一就报错要求改用 --pid
```

两堵常见的墙，先过掉再谈结果：

- **位数**：透视 .NET 进程的工具位数必须与目标一致（x64 读不了 x86；自带的 64 位产物打 32 位目标直接退 4）。要双位数就跑仓库里的 `tools\publish-both.cmd` 出 `publish\`＝位数 launcher ＋ `x86\`／`x64\`，launcher 只看目标位数再原样转发参数与输出，现场只记一个名字。
- **完整性级别**：目标以管理员运行而工具不是 ⇒ 连模块都枚举不了，`--list` 的 `Targets[]` 里它那条的 `Managed` 会**缺席**（缺席＝读不到，不是"不是 .NET"；`Bitness`／`WorkingSetMb` 同理），capture 直接报拒绝访问。用管理员身份再起一个。

## 常用五发

```bash
WinShutter --pid 12345 --ui --uia                          # 两棵界面树（Win32 窗口树 ＋ UIA 控件树，含菜单与表格列头）
WinShutter --pid 12345 --values --ui --uia                 # 加值层：编辑器值、网格数据表、原生树节点、窗体账
WinShutter --pid 12345 --referrers OrderDialog             # 判"关了还活着"：这类对象被哪个 GC 根、经哪些字段挂住
WinShutter --dump crash.dmp --values                       # 离线读崩溃转储（位数一般自己从文件头读）
WinShutter --pid 12345 --values --watch 2 --watch-count 5  # 持续采样并逐拍报差（stdout 变 NDJSON）
```

`stdout` 只有一份结果 JSON，日志一律 `stderr`（`--log-file <path>` 可另落），**绝不混**；`--quiet` / `--verbose` / `--log-json`（JSONL）。

退出码：`0` 成功 ｜ `2` 参数错 ｜ `1` 采集失败 ｜ `4` 位数不匹配（结果里没有线程/栈，只有句柄数与控件树）。

## 读结果的第一条规矩：键是 PascalCase

结果里的键**除顶层 `_meta` 外全部是 PascalCase**：`Threads`、`Editors`、`Tables`、`Warnings`、`_meta.Values`、`_meta.Values.EditorsNoHandle`、`_meta.RunId`。
仓库文档里写成 `editors[]`、`_meta.values.fields` 那种 camelCase **只是行文**——照它去取 JSON 会取到空，而"取到空"最容易被读成"这里没有"。

```python
r = json.load(...)
r["Editors"], r["_meta"]["Values"]["TreeViews"], r["_meta"].get("Unread", [])
```

`_meta` 整块回答的是**这次到底读到了什么、没读到什么**（`Unread`／`NotApplicable`／各子系统耗时与计数／`Fields` 字段档命中回显），先看它再看数据根。⚠ 唯一例外：清单里那些**值**（`Kind`、`ValueState` 的内容，如 `"Kind": "nullListSource"`）是 lowerCamel，别按键名规矩去猜。

## 四态读法：缺席 ≠ 空 ≠ 0

四种"没有"长得不一样，这是本工具最容易被读错、也最值钱的一格：

| 形状 | 含义 | 怎么确认 |
|---|---|---|
| `"Value": null` | **取到了，是空引用** | `ValueState = "null"` |
| `"Value": ""` | 取到了，是空串 | `ValueState = "value"` |
| 字段**缺席** | 这一档没读到／这个模式给不了 | 看 `_meta.Unread`、`_meta.NotApplicable`，或同一条目里的分辨计数 |
| 计数报 `0` | 真的是零个 | 只在"这一档跑了"的前提下成立——所以关键计数刻意做成可缺席 |

逐条要命的分辨键：

- **`ValueState` 五档**：`value`／`null`／`dbnull`／`unsupported`（这一档不会解它的类型）／`unread`（读取出错）。**别把"没读到"读成"空"**。
- **`BindingMember` 缺席**有两种意思：`_meta.Values.BindingBagsUnread == 0` 时才读作"这个编辑器确实没绑"；不为 0 时那些缺席一律按"不知道有没有绑"读。旁边的 `BindingPath` 是原始路径的表段（数据源给 DataSet 时界面常写 `Table.SP_NO`，这里就是 `Table`）——**两个必须一起看**，只报列名等于把来源说假。
- **`GridNotes` 的每种假空都有名字**：`nullListSource`／`lazyList`／`typeSource`／`objectList`，兜底两种 `unresolved`／`tableNotScanned`。**没有一种代表"这表没行"**。结构化那一份在 `_meta.Values.Unresolved[]`（`Type`／`SiteName`／`Hwnd`／`Path`／`UiaPath`／`AutomationId`／`Kind`／`Via`／`Note`），`GridNotes` 是它的文本视图。判据：`GridsUnresolved == len(Unresolved) == len(GridNotes)`。
- **`RootsSwept=false` 时，"某个对象没报出引用链"这句话不成立**（超时／中途失败／每个目标都已取满链三种情形都会让它 false）。`Paths[].Hops[]` **只列对象之间的边**，根直接拿着目标时它是**合法的 0 跳**；根的身份看 `RootKind`／`RootType`／`RootAddress`（那是根自己的地址：栈槽、句柄表项，不是对象地址）。走深度优先、**不保证最短**，已按跳数升序，只看第一条。取目标名额有限时按 本体 → 嵌套（`IsNested`）→ 编译器生成 排，所以判"某某窗体被扣住"只认 `IsNested=false` 那几条。
- **`ClosedButAliveTopForms` 不等于"泄漏了几个窗体"**：它只说"此刻没有原生句柄"——关掉后 Dispose 掉 与 从没 Show 过 在堆上分不出。而且它**按全量数、不受截断影响**（`Forms` 清单只报 60 条时它可能仍是 69，两个数不该互相对）。坐实"关了没走掉"要配 `--referrers`。
- **原生树另走一根 `_meta.Values.TreeViews[]`**（节点不是表，不进 `Tables`／`Unresolved`，不计入 `GridsFound`）。判据等式：各棵树 `NodesOnHeap` 之和 ＋ `TreeNodesUnowned` ＋ `TreeNodesInternal` ＝ `TreeNodesSeen`。`NodesOnHeap` 只是**下限**（`VirtualMode` 与没 Databind 的绑定层压根没有节点实例）；`NodeTypes` 是按类型记的账，专治"归进来的不是同一批节点"。"确实没有节点"是空集合，"text 这一档没认出来"才是字段缺席。
- **`WindowThread`（窗口归属线程，OS 线程号，对上 `Threads[].OsThreadId`）**说的是"谁创建了这条窗口"，**不是**"此刻谁在为它服务"。三条读法红线：`_meta.Values.WindowThreadUnmatched` **非 0 时别拿它与 `Threads[]` 互相印证**；`WindowThreadViaAncestor` 告诉你有几条是自己没句柄、**借最近有句柄的祖先**问来的；**dump 上这一格整档缺席**（见下节）。
- **回溯键有两条**：人读的 `Path`（`顶层窗体标题/容器/本控件/`，走托管 `_parent` 链）与机走的 `UiaPath`／`AutomationId`（UIA 树算，以后的点击/改值按它定位）。**两条只管逻辑归属，不管几何**（谁挨着谁看 `Rect`）；工具不拿这两条互校。纯数字的 `AutomationId` **不是真名**（WinForms 拿 HWND 顶的，跨启动就变，已标 `IsRealName=false`）。唯一性看 `_meta.Values.PathCheck` 的 `DuplicatePaths`／`DuplicateIds`；覆盖率看 `WithKey == Anchored + ViaHandle`，等式 `Anchored + ViaHandle + HandleFailed + NoHandle == ValueItems` 与 `NotInUia == ViaHandle + HandleFailed`（`HandleTimeout=true` 时 `ViaHandle` 只是下限：补键预算用完、剩下的没补）。

## dump（离线转储）能读什么、不能读什么

同一套值层从 dump 里出得来，但**凡是要问"今天的操作系统"的读数一律缺席**——dump 里的句柄值是**当年那份快照的数值**，同一数值今天可能已被回收给别的窗口，拿它去问会安静地报回一个毫不相干却长得完全正常的结果。已定死的三格：

- `UiaPath`／`AutomationId`／`PathCheck` 缺席（UIA 派生），`_meta.Unread` 记 `values.pathCheck`。
- `Editors[].WindowThread` 整档缺席，`_meta.NotApplicable` 点名 `values.windowThread`，两个自述计数也缺席（**写 0 会被读成"全对上"**）。
- **窗体标题只认托管存文字段**：4.8 的 `text` 字段能兑现（所以"已关的窗体"报得出最后一次设的标题），modern 的 `_text` 是空壳；**当时活着、有句柄的窗体在 dump 里注定没标题**，`Path` 顶段退成 Name／类型全名——这是预期，不是回归。
- 两棵界面树（`Ui`／`UiA`）与 GDI/USER 句柄数（`GdiObjects*`／`UserObjects*`）**也不在**：`_meta.NotApplicable` 点名 `win32.ui`／`uia.ui`／`gdi.handle`，对应键缺席而不是 0（要问活系统的读数 dump 一律给不了）。

读 dump 要求**与目标同构建的 dac**（工具刻意不开 `ignoreMismatch`：不匹配的 dac 会静默读错）。拿不到就如实报错——用 `--dac <mscordacwks.dll>` 指一份与目标同构建的 dac（工具自己不去下载符号）。⚠ 32 位进程的 dump 必须**用 32 位写手造**（仓库 `tools\make-dump.cs`：`dotnet run tools\make-dump.cs -a x86 -- <pid> out.dmp`）：dump 头记的是造它那一侧的视角，64 位写手给 32 位进程造的那种读不动，`--arch` 与 `--dac` 都救不回来。

## MCP host（同一个 Core 的第二个前端）

stdio server（本技能里就是 `scripts/mcp/WinShutter.Mcp.exe`），三个工具：

| 工具 | 参数 | 干什么 |
|---|---|---|
| `targets` | `all` | 列候选进程（pid／位数／是否 .NET／主窗标题／工作集），不挂起任何进程 |
| `capture` | `pid` \| `name` \| `dump`、`arch`、`dac`、`attach`、`ui`、`uia`、`trimOffscreen`、`values`、`referrers` | 采一份快照，返回与 CLI **同形**的单个 JSON |
| `diff` | `prev`、`cur` | 比会话里**已经采过**的两发，**不再打扰目标**；不给参数＝比最近两发 |

- 不常驻：每个目标起一个 host、位数与目标一致，会话结束退。会话内多次快照与 `diff` 在进程内做，**环只留最近 10 发**，被挤出的比不了（这时它会把现在有哪几发摊出来）。
- 两前端的差由同一份比较器出（在 Core），交出去的差逐字段同形；键路径同构由仓库里的 `test/SameCheck/` 钉着。
- **`diff` 的文档**：`DiffReport` 是**独立文档、不进 `CaptureReport`**，`Mode = "diff"`，两侧身份在 `Prev`／`Cur`，内容在 `EditorValues`／`TableRowCounts`／`Counters`／`Added`／`Removed`／`Truncated`。
- **UIA 超时后的行为**：worker 在节点边界自己收手（实测最狠的慢 provider 形状下总寿命约 120 s），这期间新的 `capture` 被**拒而不排队**，`isError` 里会说清"上一发 UIA 遍历还在收手"。**不用重启前端**；超过约 2 分钟仍不放行再考虑重启。

## 已知的坑（读错比读不到更贵）

- **`IsOffscreen` 不可信**（实测：正常显示的状态栏各格也报屏外）。判可见只认 Win32 那侧的 `VisibleForReal`。`--uia-trim-offscreen`／MCP `trimOffscreen:true`（**默认关**）拿它当判据，开了就少一整批节点、`Path` 的 `#序号` 与 `ChildCount` 跟着变，被裁节点带 `ChildrenTrimmed=true`（此时 `ChildCount=0` 不再等于"没有子节点"），`Warnings` 每次自述裁了几棵。**唯一例外**：根窗口**自己**就报屏外的那些（多半被最小化或整扇藏起来）那一棵**整棵不裁**、按原样采出——代价是目标处在这个状态时这一刀省不下时间。
- **未进编辑态的网格单元格里没有编辑器实例**，值只在数据源那张表里；编辑器也不走窗口文本（`WM_GETTEXT` 多半是空的）。UIA 的 `ValuePattern` 给的是**显示文本**（日期格实测回读带 `12:00`，托管值是 `00:00`）⇒ 以 `Editors[].Value` 与 `Tables[].Rows` 那一份为准。
- **两棵树坐标系不同**：UIA 给物理像素，Win32 对 DPI-unaware 进程给虚拟化坐标（实测差 2.0 倍），格式也不同。**连接键是 HWND**，但 Win32 的 `UiNode.Hwnd` 是 `"0x…"` **字符串**、UIA 的 `NativeHwnd` 与值层的 `Hwnd` 是整数，配时要换算。
- **`--attach` 不挂起目标**：值层读到的编辑器值与表格行可能前后不是同一刻，结果里必然带一句警告 ⇒ 别拿 attach 模式做逐格对账。
- **`--watch` 不是回归判据**：目标在动时线程数与栈文本本来就会飘；跨进程的两发一律不发差（第一拍后锁 pid）。它的 stdout 是 **NDJSON**（一行一份），要按行切，不能整份当单个 JSON 读。慢 provider 上第二拍可能因等不到上一发 UIA worker 收手而退 `1`（等待上限 30 s 短于 worker 的自愈时间，这是有意的）。
- **`Tables[].Fingerprint` 是 schema 键不是实例键**（表名＋列名的哈希）：表名与列名都一样的两张表就是同一个键，要落到"哪个界面的哪一张"得配 `Owners[].Hwnd`；列被上限截过时键尾带 `+`。多个控件指向同一张表时 `Tables[].Owners[]` **一个控件一条**，不按名字去重（条数本身就是信息）。每张表还带 `Via`（实际走过的字段路径，如 `dataSource→tables[明细B]`）与 `Notes`（如"行集合是 DataView 且设了 RowFilter，DataTable 是全量、界面只是子集"）——归属是**自证**的，不是猜的。
- **上限会截，但会留痕**：编辑器 2000、窗体 60、树 40 棵…… 截断信息在 `_meta.Values.Truncated` 与 `Warnings` 里，不静默少。四个清单都是**收齐 → 排序 → 再截**，所以同一目标两发的顺序与"留下哪一批"都稳定。
- **值层读的是托管堆，不是屏幕**：所以"堆上有"不等于"界面上看得见"（运行时创建、没挂到窗体的控件照样进 `Editors`，只是 `Hwnd=0`、两个回溯键都缺席——那时候**谁也别想去点它**）。

## 想自证"没改坏"，不要靠现网

仓库 `test/` 放着一组**答案写死的假数据靶**（`CtlTarget`、`CtlTarget48`、`ThreadTarget` ＋ 离线读字段的 `FieldProbe`／`MetaProbe` ＋ 验两前端同构的 `SameCheck`）：期望就钉在靶源码的头注释里，工具打出来对不上就是工具错。跑法与逐项基线见 `test/README.md`（那不是测试套件，是靶的说明书）。原始采集件**不要提交进仓库**。

> 能力表与承诺口径看仓库根的 `README.md`；靶子怎么跑看仓库的 `test/README.md`。本技能只讲"怎么用、怎么读"。
