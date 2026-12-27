# WinShutter

**从进程外部观察并驱动 .NET 桌面程序 —— 一个为 AI agent 造的进程与界面透视工具。**

> English: [README.en.md](README.en.md)

WinShutter 给运行中的 .NET 桌面程序按一次『快门』：托管线程与调用栈、锁与异常状态、GDI/USER 句柄压力、整棵控件树（名字、值、几何位置），输出成 AI agent 能直接推理的结构化 JSON。它对付的是最难复现那一类桌面问题——**"点了没反应"、"越用越慢"、"窗口关了内存不降"**：症状转瞬即逝，日志里又什么都没有。

> 状态：**早期 / alpha。** 当前的重点是读取路径（透视活进程或崩溃转储）。界面**驱动**（给控件赋值、触发按钮）排在后面，必须先过一层显式、可审计的写权限模型——见[安全与只读优先](#安全与只读优先)。

## 为什么要做这个

诊断一个卡住或泄漏的 WinForms/DevExpress 桌面程序，通常意味着：猜 → 加日志 → 发版 → 等几天复现。WinShutter 把这一轮压成**指向进程、采一份 JSON 快照、读它**。它一次拿齐普通调试器或日志文件抓不到的两层：

- **托管内部**，走 [ClrMD](https://github.com/microsoft/clrmd)：真实线程栈、每线程锁计数、未处理异常、堆上对象状态（控件编辑值、绑定的数据行）——**不下断点、除一次很短的快照外不暂停、不修改目标**。
- **界面层**，走 Win32 与 UI Automation：控件树带 `AutomationId`、标签、`ControlType`、屏幕矩形和逐节点 HWND——还包括纯 Win32 遍历完全看不到的菜单与表格列头（后面这条在默认档成立；开了屏外子树裁剪后屏外的菜单／列头不在树里，见下）。

WinShutter 明确**不是调试器**：ClrMD 是*诊断* API，不是调试 API。要断点请用真正的调试器。

## 能读到什么

| 子系统 | 来源 | 拿到什么 |
|---|---|---|
| 进程 | ClrMD | 托管线程、完整调用栈、`ManagedThreadId`、`LockCount`、当前异常、GC/终结器线程标记 |
| 资源 | Win32 `GetGuiResources` | GDI / USER 对象数**及其历史峰值**（句柄泄漏的信号） |
| 窗口树 | Win32（`EnumThreadWindows` / `EnumChildWindows`） | 每个窗口的祖先链真可见性、启用状态、类名、矩形 |
| UIA 树 | UI Automation（`System.Windows.Automation`） | 控件的 `AutomationId` / `Name` / `ControlType` / 矩形 / HWND，外加菜单与表格列头（默认档；开了 `--uia-trim-offscreen` 后屏外的那些不在树里） |
| 引用链 | ClrMD 的 GC 根遍历（`--referrers`） | 某类对象到底被**哪个根、经哪些字段/数组元素**挂住——判"关了却放不走"是持有还是等回收，只能靠它 |
| 两发之差 | `--watch` / MCP `diff`（同一份 `Core` 比较器） | 编辑器值变、表行数变、窗体与各类计数的增减；只比身份与计数，不比几何 |
| 转储 | `--dump <dmp>` | 同一套进程透视，离线从保存下来的崩溃转储读 |

双位数：发布 **x86 与 x64** 两份产物，因为透视 .NET 进程的工具位数必须与目标一致——x64 读不了 x86 进程。一条命令摆好整套：`tools\publish-both.cmd` 出 `publish\`，里面是位数 launcher（`WinShutter.exe`）加 `x86\`、`x64\` 两份自包含产物；launcher 只看目标进程是 32 位还是 64 位，然后**原样转发**参数与输出，所以现场只记一个名字。判不出位数（`--help`、同名多实例）一律走 x64 那份，"我不认"这句话始终由真正干活的引擎说。dump 的位数引擎自己从文件头读（不用告知），但 **launcher 挑不了**——它不引 ClrMD、读不到那条流，所以经 launcher 走 dump 时位数还是得你给。⚠ 更要紧的是：32 位进程跑在 64 位系统上（WoW64）时那份头里记的是**宿主**架构（实测 32 位进程的 dump 读出来是 x64），**这种 dump 无论走不走 launcher 都要显式 `--arch x86`**，否则会被位数闸拦下或被引到 64 位的 dac 上去；给了 `--arch` 就以它为准，与头不一致时结果里如实记一句。

引擎另有 **net48** 一档（`net10.0-windows` 与 `net48` 双目标）：现场机器装的是 .NET Framework 4.8（随 Windows 就有），丢一份过去不用先装运行时，UIA 客户端也直接用系统里那份。

## 架构

```
WinShutter.Core   只读引擎（ClrMD + Win32 + UIA）—— 类库；不写 stdout、不解析参数。双目标：net10.0-windows 与 net48
WinShutter.Cli    薄壳控制台前端：解析参数 → 调 Core → JSON 走 stdout，日志走 stderr（同样双目标）
WinShutter.Mcp    架在同一份 Core 上的 stdio MCP server —— 把透视能力暴露成具名工具
WinShutter.Launcher 位数 launcher（net48）：问一次目标位数 → 转发起 x86\ 或 x64\ 那一份，输出字节直拷
```

四个工程共用 `WinShutter.Core` 和同一份稳定的 JSON 契约。`stdout` 只留给机器输出（结果 JSON / MCP 帧），诊断信息一律走 `stderr`，**绝不混**。发布是 self-contained 的**目录**产物（不需要另装运行时）——单文件不是不能用，而是 ClrMD 找 dac（native）那条路在解开到临时目录之后还没验过，所以先按目录发；NativeAOT 刻意**不是**目标，因为 ClrMD 与 WPF 的 UIA 客户端都依赖反射和 COM，不支持 AOT。

## 快速开始

```bash
git clone https://github.com/liaiwu/AttnSoft.WinShutter
cd AttnSoft.WinShutter
dotnet build -c Release

# 透视一个活进程（结果 JSON 走 stdout，日志走 stderr）
dotnet run --project src/WinShutter.Cli -- --pid 12345 --ui --uia

# 按进程名找活目标（可不带 .exe；同名多实例时先按"是否 .NET 进程"、再按"有无可见主窗"各筛一层，仍不唯一就报错要求改用 --pid）
dotnet run --project src/WinShutter.Cli -- --name MyApp --ui

# 离线，从崩溃转储读（位数一般从 dump 头里读，不用告知）
dotnet run --project src/WinShutter.Cli -- --dump crash.dmp
# 32 位进程的 dump 要**用 32 位写手造**（见下一行加 -a x86）：dump 头记的是写手那一侧的视角，
# 64 位写手造出来的头里写 x64，那种读不动（--arch 与 --dac 都救不回来）

# 手上没有 dmp？给一个活进程造一份全量 minidump（开发用件，不进产品构建）
dotnet run tools\make-dump.cs -- <pid> out.dmp
#   目标是 32 位进程就加 -a x86（dump 头里的位数跟着写手走）：
dotnet run tools\make-dump.cs -a x86 -- <pid> out.dmp

# 不知道目标叫什么？先发现：列候选目标的 pid / 位数 / 是否 .NET / 窗口标题 / 工作集（不碰任何进程）
dotnet run --project src/WinShutter.Cli -- --list          # --list-all 连系统噪声一起列

# 读控件的值：编辑器的值（editors）与网格背后的数据表（tables），跟界面树的配对键是 HWND
dotnet run --project src/WinShutter.Cli -- --pid 12345 --values --ui --uia

# 持续采样并逐拍报差：stdout 变成 NDJSON——一行一份，第一行是快照，之后每拍是「快照＋它与上一发之差」
dotnet run --project src/WinShutter.Cli -- --pid 12345 --values --watch 2 --watch-count 5

# 判"关了却放不走"：反查引用链——报出这类对象被哪个 GC 根、经哪些字段挂住
dotnet run --project src/WinShutter.Cli -- --pid 12345 --referrers OrderDialog
```

> **引用链怎么读**：`referrers.targets[].paths[]` 是一条根到对象的链，`hops[].edge` 就是"从哪个字段/数组元素过去"（例：`字段 _items` → `数组元素 +0x20`）。
> `hops` 只列**对象之间**的边：根直接拿着目标时它是空的（**0 跳是合法链**），根的身份看 `rootKind`/`rootType`/`rootAddress`——注意 `rootAddress` 是根自己的地址（栈槽、句柄表项），不是对象地址。
> 超过跳数上限的链整条不报，会在 `truncated` 里单列计数；数组类型目标不报 `size`（那一档尺寸运行时给不可信的数）。
> 走的是深度优先，**不保证最短**，所以已按跳数升序排列——只看第一条。
> 类型名是**子串**匹配，所以 `Outer+Nested`、`Outer+<>c` 这类也算进去——`nestedSeen` 报其中嵌套类型有几个（`compilerGeneratedSeen` 是它的子集）。
> 目标名额有限时按 **对象本体 → 嵌套 → 编译器生成** 排，同档再按地址，所以本体一定先追；判"某某窗体被扣住"只认 `isNested=false` 的那几条。
> `rootsSwept=false`（超时、中途失败，或每个目标都已取满链而提前收工）时，**"某个对象没报出链"这句话不成立**，别读成"它没有引用"。
> 代价比值层高（把所有 GC 根都走一遍），但都在快照的冻结副本上算：实测 170 MB 托管堆 4.7 秒，目标只在按快门那一秒被挂起。

> **值层读的是托管堆，不是屏幕。** 未进编辑态的网格单元格里没有编辑器实例，值只在数据源那张表里；
> 编辑器也不走窗口文本（`WM_GETTEXT` 多半是空的），UIA 的 `ValuePattern` 给的是**显示文本**
> （日期格实测回读带 `12:00`，托管值是 `00:00`）。所以 `editors[].value` 与 `tables[].rows` 才是准的那一份，
> 跟 `uia` 树里的名字按 `hwnd` 一跳配对。每个值都带 `valueState`——`value`／`null`／`dbnull`／
> `unsupported`（这一档不会解它的类型）／`unread`，别把"没读到"当"空"。
> 每个编辑器还带 `bindingMember`（绑数据源里哪一列）与 `bindingPath`（原始路径的表段——数据源给 DataSet 时界面上常写 `Table.SP_NO`，这里就是 `Table`）：绑定收在 `Control` 的 PropertyStore 属性袋里，两个运行时档都得先解那个袋。⚠ **"确实没绑"与"那个袋没解出来"不是一回事**，分辨键是 `_meta.values.bindingBagsUnread`：**它为 0 时**缺席才读成"没绑"。
> 每个编辑器还带 `windowThread`：**这个控件的窗口归哪条线程**（OS 线程号，对上 `threads[].osThreadId`）。WinForms 里它就是替这个控件跑消息泵的那条线程——**跨线程操作控件**的现场最先在这儿露形；它说的是"谁创建了这条窗口"，不是"此刻谁在为它服务"。⚠ 缺席分三种，别折成一格：父链整条都没句柄；**dump 档整档闸掉**（dump 里的 `hwnd` 是当年快照的真句柄数值，拿它问今天的系统会安静报回一个毫不相干的线程号）并在 `_meta.notApplicable` 点名；有句柄但系统问不出来（句柄已销毁）。另外 `_meta.values.windowThreadUnmatched` **非 0 时，别拿 `windowThread` 跟 `threads[]` 互相印证**。

> **本工具抓到什么就报什么，不做任何掩码。** 窗口文本、控件显示名、编辑器值、表格单元格里就是界面上的真实内容
> （用户名、账号、单据号、金额都在这儿）。红线在"把结果写进文件、工单或对话"那一刻——那时由使用者自己摘，
> 工具不替你决定抹掉什么，因为它一旦抹了就无法证明"这里本来有没有值"。

> 网格归属是**自证**的，不靠猜：每张表带 `via`（实际走过的字段路径，如 `dataSource→tables[明细B]`、
> `dataConnection→dataSource→table`）与 `notes`（例："行集合是 DataView 且设了 RowFilter，DataTable 是全量、界面只是子集"）。
> 指向同一张表的控件**一个一条**记在 `tables[].owners[]`（各自带自己那条到顶的归属链与句柄）——多个网格共用一张表时不再只报第一个。
> 每张表还有一个 `fingerprint`（表名＋列名的 64 位哈希）：现场的结果表八成都市没有表名，跨快照本来只剩"几行几列"可比。⚠ 它是 **schema 键不是实例键**——表名与列名都一样的两张表就是同一个键，要落到"哪一个界面的哪一张"得配 `owners[].hwnd`；列被上限截过时键尾带 `+`。
> 解析不出行集合的网格逐个进 `_meta.values.gridNotes` 并**分种**——`nullListSource`（BindingContext 缺失，dump 上常见）、
> `lazyList`（DX 的懒物化包装）、`typeSource`（源是个 Type，会现造空表）、`objectList`（对象列表，报条数不报列），
> 外加两种兜底 `unresolved`（连形状都没认出来）与 `tableNotScanned`（解到的表不在本趟扫到的表里）——
> **没有一种会伪装成「这表没行」**。这些条目另有结构化那一份 `_meta.values.unresolved[]`（类型／站点名／`Hwnd`／`path`／`uiaPath`／种类／字段链），`gridNotes` 是它的文本视图。

> 界面上的**原生 `TreeView` 走单独一根 `_meta.values.treeViews[]`**：节点不是表，所以既不进 `tables` 也不进上面那根注记。
> 每棵树给顶层节点数、堆上已物化节点数与节点文本。⚠ 已物化数是**下限**——`VirtualMode` 与没 Databind 的绑定层压根没有节点实例；
> 「确实没有节点」是空集合，「text 这一档没认出来」才是字段缺席。判据：各棵树的节点数 ＋ 没归上的 ＋ 内部虚拟根 ＝ 扫到的节点总数。`_meta.values.fields` 则回显每个字段档实际用的名字，找过而没命中的标 `(未命中)`。

> 要看**变化**：CLI `--watch <秒> [--watch-count <发数>]` 每拍多一份"它与上一发之差"；MCP 连着 `capture` 几发再调第三个工具 `diff`（比会话里已有的两发，**不再打扰目标**，只留最近 10 发、可按 `_meta.runId` 指定）。比较器只有一份（在 `Core`），两个前端交出去的差**逐字段同形**。差只比**身份与计数**（编辑器按 `hwnd`、表按 `fingerprint`＋第一个归属句柄、窗体按 类型＋站点名＋标题），**不比几何**；⚠ **不是回归判据**（目标在动时线程数与栈文本本来就飘）。一发没开 `--values` 就说"没比"而不是"没变化"；表名与列名都相同的两张表在差里同一个键，`truncated` 会报撞几处，每档超上限也留痕，**不静默截**。

> 两堵常见的墙：目标**位数**与工具不一致（`--list` 会告诉你目标是 x86 还是 x64；跑 `tools\publish-both.cmd` 出 `publish\` 那一套就绕开了这堵墙——里面的位数 launcher 按目标位数自己挑那一份）；目标**以管理员运行**而工具不是——这时连模块都枚举不了，`--list` 里它的 `managed` 字段会缺席，采集会直接报"拒绝访问"，请用管理员身份再起一个。

> **UIA 屏外子树裁剪（默认关）**：`--uia` 再加 `--uia-trim-offscreen`（MCP `capture` 的 `trimOffscreen: true`，只在 `uia: true` 时生效）后，**节点自身 `IsOffscreen=true`** 的节点照常报出，但不再下探它的子树——省的是 provider 每个元素的固定成本。代价是**输出形状变**：树里少一整批节点，`Path` 的 `#序号` 与 `ChildCount` 跟着变，被裁节点带 `ChildrenTrimmed=true`（此时 `ChildCount=0` 不再等于「没有子节点」），`Warnings` 每次自述裁了几棵（那下面本来有几个节点给不出：没导航就数不到）；**屏外的菜单项与表格列头不再在树里**（所以上面「能看到菜单与列头」只在默认档成立）。⚠ `IsOffscreen` 实测不可信（正常显示的状态栏也会报屏外），可能误裁看得见的子树，开开关的人自担。⚠ 唯一的例外是**根窗口自己就报屏外**的那些（多半被最小化或整扇藏起来）：那几棵**整棵不裁**、按原样采出，`Warnings` 里点名有几个——让窗口根参与裁剪的话，整棵树会在根上被裁光，剩下的 1 个节点跟"那扇窗没有控件"分不开；代价是目标处在这个状态时这一刀省不下时间。开关只收在 `--uia` 下，误配（没开 `--uia`、配 `--list`/`--dump`）按参数错退出码 2。

> 快照会短暂挂起目标（几十到几百毫秒）。把透视生产进程当成一个需要刻意为之的动作。

## 输出示例

一份稳定的 JSON 文档。`SchemaVersion` 守住契约；`_meta` 报告工具这次**实际**覆盖到了什么（位数、运行时 flavor、各子系统耗时与计数、以及哪些**没读到**），让消费方能分清"确实是空"和"没去读"。**下面样例里的值全是编造的。**

```json
{
  "SchemaVersion": 1,
  "Mode": "snapshot",
  "ProcessName": "MyApp",
  "TargetBitness": "x86",
  "ArchitectureMatch": true,
  "Threads": [
    { "ManagedThreadId": 1, "LockCount": 0,
      "Stack": [
        { "Text": "System.Windows.Forms.Application+ThreadContext.RunMessageLoopInner(...)" },
        { "Text": "[InlinedCallFrame] UnsafeNativeMethods.WaitMessage" }
      ] }
  ],
  "GdiObjects": 256, "UserObjects": 205, "GdiObjectsPeak": 265,
  "_meta": { "Flavor": "Desktop", "ElapsedMs": 571, "UiaMs": 196, "Walker": "ControlView", "Unread": [], "NotApplicable": [] }
}
```

## 安全与只读优先

- **默认只读。** 不下断点、不单步、不写目标内存。
- **写操作（计划中，有门槛）。** 驱动界面——赋值、触发按钮——会落在一层显式的权限模型之后：环境标记（生产环境默认拒绝，除非放行）、操作者/授权来源、预览 → 确认 → 执行 → 回读，以及一条关不掉的审计日志。**默认动词是采集，不是命令。**
- **隐私数据。** 真实进程的采集结果含用户名、账号标识、业务记录和绝对路径，而工具**不做掩码**：把结果写进文件、工单或聊天之前，摘要由使用者自己做。仓库里只放答案已知的假数据靶；**原始采集件不要提交进仓库**。

## 路线图

读取引擎 → 共享 `Core` ＋ CLI 与 MCP 两个前端（MCP 暴露 `targets`／`capture`／`diff` 三个工具）→ 控件取值（含"绑的是哪一列"）→ 多次快照对比（`--watch` / MCP `diff`）→ **崩溃转储对齐（已通：4.8 与 net10 的 dump 都能读到同一份值层，界面上那两层本来就不在 dump 里）** → **然后**才是可审计的界面驱动层。

## 许可证

MIT —— 见 [LICENSE](LICENSE)。
