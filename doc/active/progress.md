# 进度日志：split-core-cli-mcp

## 仍然成立（当前值 · 上次核对 2026-12-24）
- **值层已落地并实测打靶全中**：`--values`（MCP `values`）读编辑器值与网格数据表；靶上 4 个编辑器（装箱 DateTime/String/Int32 + 确认空 null）、表 `样例表` 3 行 × 6 列逐格与写死的假数据一致；值层子树同一进程两发全等（字节数随句柄值浮动，只当"结构可比对"的证据）
- **值与界面树的连接键 HWND 实测有效**：`editors[].hwnd` 一跳配上 UIA 的 `AutomationId` 4/4；注意 Win32 那侧的 `Hwnd` 是 `"0x…"` 字符串，配时要换算
- **空值两态读法已实测**：值类型列的 DBNull 靠 `DataStorage._dbNullBits` 位图（net10 位图本体是 `BitArray._array:Byte[]`，4.8 是 `m_array:Int32[]`，按元素类型定位宽）；不读位图就会把 NULL 报成 0
- **读取档命中回显进 `_meta.values.fields`**（靶上 27 个被查槽位全部如实回显、`ctlhandledirect` 记 `(未命中)`，含 DataGridView 在 modern .NET 的两跳 `<DataConnection>k__BackingField`→`<DataSource>k__BackingField`）；找过没命中的标 `(未命中)`
- **`editors[]` 已经没有 `fieldName` 这一列**（2026-12-24 撤档）：那是自家控件库一个编辑器基类接口的明面属性、不是数据绑定的来源，界面上用 `DataBindings` 绑的它多半空着。连带 `ValueState` 的 `nofield` 一档取消——认编辑器只剩 `fEditValue` 一条判据。列名要等解 `DataBindings` 那一档（Todo `read-binding-member`）
- **速查窗体"关窗不释放"只有单发证据，未定论**：需要趋势采集（连开连关多轮，比 `repeatedForms`／GDI／USER／工作集是否单调不回落）；堆上有已关闭的窗体实例仅说明"这一刻还没回收"
- **表的归属能追到窗体**：`tables[].owner` 是 `顶层 › … › 网格`，`ownerTitle` 走系统侧 `GetWindowText`（关掉的窗体没句柄 → 字段缺席，这本身就是信息），`_meta.values.forms` 按类型数顶层窗体、重复类型进 `repeatedForms`；现网实测速查宿主窗体 5 个实例、4 个各带 740×4 结果表且全无句柄（关窗不释放的可数证据）
- **`ReadString` 不再把"读不到"折成空串**（返回 null ⇒ 字段缺席）：`FieldName`/`SiteName`/标题这几处原来都混着，违反四态纪律
- **`--help` 已补**（`--help`/`-h`/`-?`/`/?` → 说明写 stdout、exit 0；参数错仍走 stderr、exit 2）
- **值层的网格归属已换成通用解析**：不再假设「DataSource 就是 DataTable」，按序试 DataTable／DataView／DataSet＋DataMember／包装对象两跳／对象列表，每张表带 `via`（走过的字段路径）与 `notes`；没解出的网格逐个进 `_meta.values.gridNotes` 并分种（`nullListSource`／`lazyList`／`typeSource`／`objectList`／`unresolved`），**没有一种被报成「表是空的」**（**"通用"现在只在两类网格上兑现**：ComboBox／ListView／TreeList 未接线，另有四条缺口见 `findings.md`〈通用解析层现在还不能说「接完」〉）
- **Framework 候选名已实测复核**（此前是唯一一条"未验"）：4.8 活进程命中 `dbNullBits`/`m_array`/`newRecord`/`values`/`tableName`/`tables`，与 net10 的带下划线一档并存；未命中只剩 `ctlhandledirect` 与 `listsize`，都符合预期
- **DataView 的 RowFilter 已进自述**：读到 DataView 就在 `notes` 里说明「DataTable 是全量、界面只是过滤后的子集」并带 `sort` 文本
- 骨架成型且真跑绿：`AttnSoft.WinShutter.slnx` + `src/{Core,Cli,Mcp}` + `test/{ThreadTarget,CtlTarget,FieldProbe}`，`dotnet build -c Release` **0 警告 0 错误**
- 逐帧比对基线已建立：同一目标两发，两棵树的节点路径序列与线程栈全等（native 目标 129／277 节点，托管目标 5 线程 29 帧）
- 两个前端出同一份契约：CLI 与 MCP 的键路径 **96/96 全等**（两棵树全展开时）
- stdout 纪律守住：CLI 的 stdout 可直接 JSON 解析，MCP 的 stdout 每行都是合法协议帧
- MCP host 端到端可用：`initialize` → `tools/list`＝`['capture','targets']` → `tools/call`；**坏 pid 返回 `isError=true` 且 host 存活**
- runId 贯穿：每次采集的日志行 `[run]` 与结果 `_meta.RunId` 同号
- Core 无入口（`grep Main src/WinShutter.Core` 命中 0），两个前端各恰好一处入口
- 包版本中央管理（`Directory.Packages.props`）；TFM 刻意不集中——Core/Cli 要加 `net48`，MCP 只上 modern .NET
- Core 8+ 的句柄字段形状（`Control._window` → `ControlNativeWindow.<HWND>k__BackingField`）已在 net10 靶上实测复核；Framework 侧老形状本地未复核
- **modern .NET 的 `Control.Name` 不是明面字段**（在 PropertyStore 属性袋里），托管侧真名只能从站点 `_site` 取；运行时创建的控件 `siteName` 为空是正确结果，名字走 UIA
- `LockCount` 取不出时按未读处理：字段缺席 + `_meta.unread` 记 `clr.lockCount`（原来的 -1 转 uint 会显示成 4294967295）
- 位数不匹配不再裸崩：只跳托管那层（线程/栈与**值层**一起跳，`_meta.unread` 记 `values.editors`/`values.tables`），句柄数与两棵控件树照常交付；CLI 退出码 4 区别于 0/1/2
- stderr 与协议帧通道已定 UTF-8 且**显式不要 BOM**（带 BOM 会把 stdout 开头的结果 JSON 与 MCP 首帧弄脏）
- 控件靶必须走 `Application.Run`：只 `new Form` 或拿 `ManualResetEventSlim` 堵着都没有消息泵，界面层建不起来、UIA 0 节点
- 工具自己能发现目标：CLI `--list [--list-all]`、MCP `targets`，默认只列"有可见主窗或已加载 CLR"（实测候选 32／全量 342），全程不挂起进程
- 读位数只要 `PROCESS_QUERY_LIMITED_INFORMATION`；管理员目标读得到位数、读不到模块，`managed` 如实缺席不冒充"不是 .NET"
- **完整性级别这堵墙只对「目标以管理员启动」成立，不等于"现网读不了"**：2026-12-24 已在非管理员下读通现网 4.8 活进程（runtime Desktop 4.8.10008.0，控件 400／编辑器 69／网格 5→表 3，见历史节）；真遇管理员目标才吃 Win32 错误 5，出路是以管理员再起工具、且位数与目标一致
- ⚠ **`src/WinShutter.Cli/bin/Release/net10.0-windows/win-x86/publish/` 那份 x86 产物是 2026-12-23 14:12 编的**：里面**没有 `--values`、还收 `--redact`**。要走现网值层，先重新 `dotnet publish src/WinShutter.Cli -c Release -r win-x86 --self-contained -o <那个目录>`（文档别再指路到旧产物）
- `csc.exe 已退出，代码为 5` 且跨多工程零诊断 ⇒ 先怀疑 Roslyn 共享编译服务，`dotnet build-server shutdown` 后真错才露出来
- 未验范围：`--dump`、`--attach`、`net48`；`LockCount` 在 Framework 目标上能否给值（本地没有 Framework 靶）；装箱枚举只给底层整数；`listsize` 在 4.8 未命中（条数仍有 CollectionOf 兜住）
- **工具不做掩码，`--redact` 已移除**（用户 2026-12-24 定）：抓到什么报什么。红线只在"写进仓库/工单/对话"那一刻，由我扫描+人工摘；不再让工具去决定抹什么——抹掉就证明不了"本来有没有值"
- `--list` 现在拒收 `--ui/--uia/--values/--attach/--dac/--arch`（退出码 2）：参数收了又不做事，调用方就会以为它生效了，所以必须报错
- pid 不存在时不再说"多半是管理员"——先分辨"进程根本不在"与"在但完整性级别更高"，两条出路相反
- **值层三个清单都是收齐→排序→再截**（编辑器／表／顶层窗体）：截断若发生在堆枚举里，同一进程两发会各留一半，`--watch` 的 diff 凭空多出删增。靶 `CtlTarget.exe --many-forms 65` 用**倒序发放的站点名**做判别——留下的必是最后创建的那批（`bulkForm0000…0057`），代码退化回"先到先留"就会留下 `bulkForm0064…0005`，一眼可辨。副作用：`forms` 的排序把 `Hwnd` 非 0 的排最后，所以顶层窗体超 60 个时先被截掉的是**有句柄的活窗体**；想反过来改排序键，别改截断位置

## 历史节（只增不改结构；与〈仍然成立〉冲突时以块为准并当场改节）

# 2026-12-23 三层骨架 ＋ MCP `capture` 工具

### 做了什么
- `WinShutter.Core`：无入口，不解析参数、不写 stdout、不配 sink，只用日志门面；读不了就记日志后抛出，退出码由前端定
- `WinShutter.Cli`：argv→选项、日志配置、结果写 stdout、退出码 2/1/0
- `WinShutter.Mcp`：stdio host ＋ 单个 `capture` 工具；每次调用一个 runId 推进日志上下文
- `test/` 加三个不依赖外部环境的回归入口：线程形态靶、答案已知的假数据控件靶、钉字段名的元工具 `FieldProbe`
- `Directory.Build.props`／`Directory.Packages.props` 统一公共属性与包版本

### 创建的文件
`AttnSoft.WinShutter.slnx`、`Directory.Build.props`、`Directory.Packages.props`、`src/WinShutter.Core/{WinShutter.Core.csproj,CaptureEngine.cs,Win32Ui.cs,UiaWalker.cs,CaptureReport.cs,CaptureOptions.cs,CaptureJson.cs,EngineLimits.cs,Logging/StderrSink.cs}`、`src/WinShutter.Cli/{WinShutter.Cli.csproj,Program.cs}`、`src/WinShutter.Mcp/{WinShutter.Mcp.csproj,Program.cs,CaptureTool.cs}`、`test/README.md`、`test/{ThreadTarget,CtlTarget,FieldProbe}/`

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程构建 | 过 ｜ 0 警告 0 错误 | slnx ＋ 六个 csproj ＋ 两个 Directory.*.props |
| 逐帧基线（native 目标，走"无 CLR"提前返回） | 过 ｜ 窗口树路径 129/129、UIA 277/277 全等，`Warnings` 去数字后全等，`_meta` 键值全等 | `CaptureEngine`／`Win32Ui`／`UiaWalker`／`CaptureReport` 任一改动 |
| 逐帧基线（托管目标，走 ClrMD 全路径） | 过 ｜ 5 线程 29 帧，栈文本逐帧全等，线程其余字段与读取档全等 | 同上 |
| 两个前端同构 | 过 ｜ 键路径 96/96 全等；同一目标 UI 129/129、UIA 417/417、GDI 763/763 | `CaptureJson`／`CaptureTool` |
| stdout 纯净 | 过 ｜ CLI stdout 直接可解析、日志全在 stderr；MCP stdout 每行合法 | 两个 `Program.cs` 的 sink 配置 |
| MCP 端到端与失败不崩 | 过 ｜ 见〈仍然成立〉 | `CaptureTool.cs`／`Mcp/Program.cs` |
| 日志档位 | 过 ｜ `--log-json` 4/4 行可解析；`--log-file` 落盘按天滚动 | `Cli/Program.cs` 的 `ConfigureLog` |
| Core 无入口 | 过 ｜ grep 命中 0 | Core 里新增任何顶层入口 |
| 靶进程形态 | 过 ｜ 活线程 6、深链 `Level5→…→Level0→Sleep` 完整、GDI 0／USER 1 | `test/ThreadTarget/Program.cs` |
| 值层字段靶 | 过 ｜ `FieldProbe` 打出 `fEditValue:System.Object`、`<FieldName>k__BackingField:System.String`，并沿基类链列字段 | `test/CtlTarget/Program.cs`／`FieldProbe` |
| `LockCount` 语义 | ⚠ 未过 ｜ 全是 `-1`，快照模式没给数量 ⇒ `fix-lockcount-sentinel` | `ThreadInfo.LockCount` |
| `--help` | ⚠ 未做 ｜ 无参数才出用法 ⇒ SHOULD 项，未做 | `Cli/Program.cs` |

### 同日：三条小债与一处靶子缺陷

- `.gitattributes`：仓库内与检出一律 LF（采集比对对换行敏感）；`git add --renormalize .` 复跑无内容变化，说明已入库文件本来就是 LF
- stderr／协议帧通道定 UTF-8，用 `new UTF8Encoding(false)` 显式不要 BOM
- 位数前置检查提到建 `DataTarget` 之前：不匹配就只跳托管层并返回报告，Win32 与 UIA 照常采（这两路是系统级 API，与位数无关）；CLI 加退出码 4
- `LockCount` 改 `int?`：ClrMD 的 -1 哨兵按未读处理，字段缺席 + `_meta.unread: clr.lockCount` + 一条 warning；attach 模式额外提示即使取到也不可信
- 控件靶补消息泵（`Application.Run(form)`）——修前跨位数那一发只有 2 个窗口节点、UIA 0 节点，等于界面层没建起来
- 靶的 x86 版从本地缓存 self-contained 发布成功（离线），用来造位数不匹配的场景；三个靶进程跑完都已停

验证结果（同日续）：

| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程重新编译 | 过 ｜ 0 警告 0 错误 | 本轮改动的五个文件 |
| stderr 是 UTF-8 且中文可读 | 过 ｜ `iconv -f utf-8` 校验通过，能 grep 到"未发现 CLR""完成" | 两个 `Program.cs` 的 `Console.OutputEncoding` |
| stdout 无 BOM | 过 ｜ 首 4 字节 `7b 0d 0a 20`（`{`），JSON 正常解析 | 同上——改成带 BOM 的 UTF8 就会脏 |
| 锁计数按未读 | 过 ｜ 输出里再无 `4294967295`；5 条线程全无 `LockCount` 字段；`_meta.unread=['clr.lockCount']` | `CaptureEngine` 的哨兵判断与 `ThreadInfo.LockCount` |
| 位数不匹配优雅跳过 | 过 ｜ x64 CLI 打 x86 靶：exit 4、stderr 零裸栈、warning 直接给出该换哪个产物、`unread=['clr.threads']` | `CaptureEngine` 的前置检查分支 |
| 跨位数仍交付界面层 | 过 ｜ x64 工具打 x86 GUI 靶：窗口 14 节点、UIA 13 节点、12 个带真名、7 个带 HWND；`--redact` 把中文换成 `«redacted:4»` 而真名结构原样 | `CollectUiParts` 的调用位置 |
| 两个前端同构（复跑） | 过 ｜ native 目标 96/96 路径全等、托管目标 50/50 全等（这一发覆盖 `LockCount` 缺席那条路径） | `CaptureJson`／`CaptureTool` |
| MCP 遇位数不匹配 | 过 ｜ 工具结果正常返回（`isError` 为空）且结果自描述，坏 pid 仍 `isError=true` | `CaptureTool.Run` |
| `.gitattributes` 无副作用 | 过 ｜ `git add --renormalize .` 后暂存区除新文件外零改动 | `.gitattributes` 内容 |

### 复核并行批次（目标定位不甩堆栈、`--name` 按 .NET 过滤）＋ 修哨兵协议

- 复读了这批改动的代码面：`TargetLookupException`（继承 `ArgumentException`）+ 引擎单列 catch 只记一行 `Log.Error`、其余异常仍走完整日志；`LooksManaged` 用已加载模块判 .NET，读不到模块记 `Unknown` 而不是冒充"非 .NET"——这个保守取向是对的
- **我自己那套 stop.flag 被抓到真缺陷**：先轮询到的实例把哨兵删了，第二个实例永远等不到 → 一个 flag 只放倒一个进程（实测 `29000` 存活）。改成**mtime 协议**：哨兵写入时间晚于本进程启动才生效，且**不删文件**——一次写入放倒当时全部活实例，上一轮遗留的旧 flag 对新实例无效
- 停靶全程没用任何 kill；混合同名场景用"一个 .NET 靶 ＋ 一个同名原生进程（Windows 自带工具，限时长运行、自己到点退）"造出来

验证结果（复核批次）：

| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 定位失败不再甩堆栈/本机路径 | 过 ｜ 两个同名 .NET 实例：exit 1、stderr 只有启动 INF ＋ 一行 `ERR`，grep `at AttnSoft\|E:\\APP` 命中 0 | `CaptureEngine` 的 `catch (TargetLookupException)` |
| .NET 过滤的计数口径 | 过 ｜ 1 .NET + 2 原生同名 → 报"找到 2 个 .NET 进程（pid…；同名共 3 个）"时原生不计入 .NET 但计入总数 | `ResolveProcessName` |
| 混合同名自动选中（原批次未实跑） | 过 ｜ 1 .NET + 2 原生 → 日志"同名进程 3 个，按 .NET 运行时过滤后唯一 → pid=26524"，exit 0、采到 5 线程、位数匹配 | 同上 |
| 全同名原生（原批次未实跑） | 过 ｜ exit 1，文案点名四个 CLR 模块名并提示"如确要采非托管进程请改用 pid 指定" | 同上 |
| 一次哨兵放倒全部实例 | 过 ｜ 两实例并存时写一个 `stop.flag` → 2 秒内两个都退，文件保留 | 两个靶 Program.cs 的 mtime 循环 |
| 旧哨兵不误杀新实例 | 过 ｜ 遗留 flag 存在时起的新实例活了 3 s 以上；再写一次（mtime 变新）才退 | 同上 |
| 六工程编译 | 过 ｜ 0 警告 0 错误 | 本轮全部改动 |

### 补"发现目标"这个动词 + 真机上一发被权限挡住

- 新增 `ProcessProbe`（位数用最小权利句柄 `PROCESS_QUERY_LIMITED_INFORMATION`、CLR 判断从引擎里挪过来共用）、`TargetScanner`/`TargetReport`，前端各加一个入口：CLI `--list [--list-all]`、MCP `targets`（`all`）
- `Win32Ui.ResolveTargetPtr` 改走 `ProcessProbe.Bitness`：原来用 `Process.Handle`（含 VM_READ）在管理员目标上白白报"拒绝访问"，实测同一目标换最小权利就读到了；Win32Ui 里那份 P/Invoke 与机器码常量随之删掉
- 拒绝访问新增单独 catch 分支，只给一行出路提示（原形态是 `FTL` ＋ 堆栈，还会把开发机绝对路径带到使用者机器上）
- 中英 README 补 `--list` 用法与"两堵墙"（位数、完整性级别）
- 真实业务进程那一发：`--list` 认出了它（x86、工作集、窗口标题齐全，`managed` 因权限缺席），采集被拒绝访问挡住 → 需要用户以管理员身份跑；x86 版 CLI 已发布到 `src/WinShutter.Cli/bin/Release/net10.0-windows/win-x86/publish/WinShutter.exe`
- 一次编译事故记录：连报 `csc.exe 已退出，代码为 5`、覆盖四个工程且无任何源码诊断——不是代码错，是 Roslyn 共享编译服务卡住；`dotnet build-server shutdown` 之后立刻露出真正的 CS1010/CS0103 两处真错。**csc 崩溃码要先怀疑编译器服务器**

验证结果（发现动词）：

| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| CLI `--list` | 过 ｜ exit 0、30 条候选、用时约 2.1 s；13 条有可见主窗、20 条 `managed=true`、3 条 `managed` 缺席（读不到模块） | `TargetScanner`／`ProcessProbe` |
| `--list` 认出现实目标 | 过 ｜ 真实业务进程被列出且 `bitness=x86`、工作集 286、`title` 有值、`managed` 缺席＝权限不够，没冒充"不是 .NET" | 同上 |
| `--list-all` | 过 ｜ 342 条（候选 32 → 全量），说明默认过滤有效 | 同上 |
| MCP `targets` | 过 ｜ `tools/list`＝`['capture','targets']`；返回同构 JSON；错参数名 `ll` → `isError=true`；host 退出码 0 | `TargetsTool`／`CaptureTool.Dispatch` |
| 位数探测换最小权利 | 过 ｜ x86 目标报"工具=x86/目标=x86 匹配=True"（同目标在旧写法下是"拒绝访问→unknown"） | `Win32Ui.ResolveTargetPtr` |
| 拒绝访问的形态 | 过 ｜ stderr 只有启动 INF ＋ 解析行 ＋ 一行 `ERR`，grep 堆栈与开发机路径命中 0，exit 1 | 引擎新增的 `Win32Exception(5)` catch |
| 重构后采集回归 | 过 ｜ x64 CLI 打 x64 靶：exit 0、6 线程 30 帧、runtime `Core 10.0.1626.57010` | `ProcessProbe.Bitness` |
| 真实业务进程的完整读取 | ⚠ 未过 ｜ 完整性级别不够，读不了 ⇒ 需用户以管理员身份跑一次（x86 产物路径见上） | 环境，非代码 |

### 并行批次的收尾（标题口径、参数拒收、误导文案）

| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| `--list --redact` 掩码全量生效 | 过 ｜ 候选 31、带标题 13 条，全部 `«redacted:N»` 形态 | `TargetScanner.Scan(all, redact)` |
| `--list` 默认明文（有意） | 过 ｜ 13 条标题原样保留，且 WRN/ERR 级日志 0 条（提示降到 Debug） | `Cli/Program.cs` 的 list 分支 |
| `--list` 拒收采集类开关 | 过 ｜ `--list --ui` → exit 2，文案点名五个开关 | `TryParse` 的 list 校验 |
| 不存在的 pid 的文案 | 过 ｜ 报"pid=… 已不存在"，不再误指"多半是管理员" | `Win32Ui.ResolveTargetPtr` 的存活判断 |
| 编译 | 过 ｜ 六工程 0 警告 0 错误 | 本轮全部改动 |

### 复跑
```bash
dotnet build -c Release
./src/WinShutter.Cli/bin/Release/net10.0-windows/WinShutter.exe --pid <pid> --ui --uia --redact
./test/FieldProbe/bin/Release/net10.0/FieldProbe.exe <pid> FakeEdit
# 造位数不匹配：dotnet publish test/CtlTarget -c Release -r win-x86 --self-contained -o <dir>，起它再用 x64 CLI 打
```

# 2026-12-24 `--help` 收口 ＋ 值层（编辑器值 / 网格数据表）

### 做了什么
- `--help`：`--help`/`-h`/`-?`/`/?` 把用法写 **stdout**、退出码 0（显式要帮助不是错误，`WinShutter --help > usage.txt` 要能用）；参数错仍走 stderr、退出码 2；`--help` 抢在"必须给目标"这类校验前，但循环里已撞上的解析错仍先返回
- 新增 `ClrLayout.cs`：**读取档**＝逻辑槽位 → 候选名数组，命中哪个记哪个并回显 `_meta.values.fields`（找过没命中标 `(未命中)`）；含句柄三代、DataGridView 的两跳包装对象、DBNull 位图两种字宽
- 新增 `ValueReader.cs`：一次堆枚举同时捞编辑器、网格（连数据源地址）、DataRow（按 `_table` 归组）；旧探针跑两趟堆是"先按表名筛表"逼出来的假需求
- 契约新增 `editors[]`/`tables[]`/`_meta.values`；`ValueState` 六态把"真值/空引用/DBNull/不会解/无值字段/读不出"分死，`Value` 强制写出（null 有意义，不能被"字段缺席"顶掉）
- 单元格三态：字符串＝值、`null`＝确认空、`«不会解»`/`«没读到»`＝没取到（原因在该表 `Unread`）；`--redact` **保留这两个记号**——抹掉等于销毁"这一格没取到"的证据
- 只报**有网格指向**的表，其余进 `tablesSeen` 计数（实测靶 3 张表只报 1 张；真实进程 43 张候选表里只有几张是界面的）
- 四道上限：编辑器 2000／表 40／列 300／每表行 200，超了写 `Warnings` + `_meta.values.truncated`
- 靶 `CtlTarget` 加一张答案已知的假网格（3 行 × 6 列，decimal 尾零/DateTime/bool/DBNull/Guid 各占一档，两张没网格指向的表），值全部写死——`Guid.NewGuid()` 会让"两发逐帧一致"这条回归判据永远比不齐

### 创建的文件
`src/WinShutter.Core/ClrLayout.cs`、`src/WinShutter.Core/ValueReader.cs`

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ 0 警告 0 错误 | 本轮全部改动（靶进程占着 CtlTarget.exe 时会报 MSB3021/MSB3027 文件锁，停靶即好） |
| 值层打靶：编辑器 | 过 ｜ 4 条：`START_DATE=2026-12-23 07:47:30`(装箱 DateTime)、`REM=示例客户甲`(string)、`CUSTOMER=null`(确认空、字段写出来)、`WAREHOUSE=1234`(装箱 int，`siteName=editSited`) | `ValueReader` 的编辑器分支／`ClrLayout.ShowValue` |
| 值层打靶：网格表 | 过 ｜ `样例表` 3 行 × 6 列逐格对写死的假数据；`3000.50` 尾零保真；bool 出 `true/false`；日期 `yyyy-MM-dd HH:mm:ss` | `ValueReader.Columns`/`BuildTable`/`ClrLayout.ReadCell` |
| DBNull 位图 | 过 ｜ 第三行 `CODE`/`TS` 出 `null`，不是编造的 `0`/`0001-01-01` | `ClrLayout.IsNullCell`（位图字宽按数组元素类型定） |
| 不会解的档显式响 | 过 ｜ Guid 列落 `ObjectStorage` → 格标 `«不会解»` + `Unread` 点名这一列 | `ClrLayout.ReadCell` 的 default 分支 |
| 归属过滤 | 过 ｜ `tables=1`、`tablesSeen=3`（速查表/缓存表没网格指向，细节不出） | `ValueReader.Collect` 的 owners 归组 |
| 读取档命中 | 过 ｜ 20 个被查槽位中 19 个命中、`ctlhandledirect` 记 `(未命中)`，含 `gridwrap=<DataConnection>k__BackingField`→`gridsource=<DataSource>k__BackingField` 两跳 | `ClrLayout.Names` 候选名表 |
| 值 ↔ UIA 真名一跳 | 过 ｜ 4/4 配上 `AutomationId`＝editA/editB/editNull/editSited | `HandleOf` 三代形状；配 Win32 树要先把 `"0x…"` 串换算 |
| `--redact` 覆盖值层 | 过 ｜ 编辑器值与单元格全成 `«redacted:N»`，`null` 仍是 `null`，列名/表名/类型留，假数据 grep 不到；`«不会解»` 原样保留 | `CaptureEngine.RedactInPlace` 的 `IsMarker` |
| 值层两发可比对 | 过 ｜ `editors`+`tables`+`_meta.values`（去计时）全等；输出顺序已按 hwnd→站点名→字段名、表名、网格标签、fields 键名排死 | 行序按 record 升序、表名与列序稳定；整份报告仍有跨发浮动项（栈基址、句柄数） |
| 位数不匹配 + `--values` | 过 ｜ x86 产物打 x64 靶：exit 4、`unread=[clr.threads, values.editors, values.tables]`、`editors`/`tables` 缺席、窗口树 20 节点照常、stderr 零裸栈 | `CaptureEngine` 的架构分支 |
| MCP `values` | 过 ｜ 参数名进 schema（10 个）；`isError` 空、返回 8928 字节；拼错 `valuez` → `isError=true`；host 退出码 0 | `CaptureTool` 的 AllowedArgs/InputSchema |
| 两前端同构 | 过 ｜ 键路径 78/78 全等（带值层） | `CaptureJson`／契约类 |
| `--help` 四种写法 | 过 ｜ 全 exit 0、说明只在 stdout（9 行）、stderr 零字节；无参数仍 exit 2；`--arch foo --help` 先报错 | `Cli/Program.cs` 的 `Help` 分支 |
| `--list --values` 拒收 | 过 ｜ exit 2，文案点名六个开关 | `TryParse` 的 list 校验 |

### 中途翻的两个小车
- 装箱 `DateTime` 走了泛型 `TryBoxed<T>` 的 `"G"` 格式，打出来是 `12/23/2026 07:47:30`，跟契约里定的不变文化格式不符——日期这一档单独走 `yyyy-MM-dd HH:mm:ss`
- `--values` 的 case 标签被重复插入一次（CS0152），`--help` 那段用法字符串里塞进了真换行（CS1010）；都是批量改字符串时的老毛病，改完必须重编一次而不是只看 diff

### 复跑
```bash
dotnet build -c Release
./test/CtlTarget/bin/Release/net10.0-windows/CtlTarget.exe &      # 记下 pid
./src/WinShutter.Cli/bin/Release/net10.0-windows/WinShutter.exe --pid <pid> --values --ui --uia
# 停靶：touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag（不用 kill）
# 位数不匹配：dotnet publish src/WinShutter.Cli -c Release -r win-x86 --self-contained -o <dir>，用它打 x64 靶 → 期望 exit 4
```

### 同日外部审核：改掉的 5 处都是我的缺陷（自行复测确认）

1. **`(未命中)` 是死代码**：`ClrLayout._looked` 只声明、`Find()` 里从没 `Add`，`MarkMisses()` 遍历空集。更该记的是流程教训——我在验证表里写"19 个槽位全命中"，这句话**本身为真**，却被我当成 miss 路径也工作了；那条路径根本没跑过，所以缺陷带着它通过了验证。以后"某机制在自述块里可见"必须正反两样都验一次（命中 + 故意未命中）。
2. **`MarkMisses()` 调得太早**：在 `BuildTable` 之前，建表阶段才查的 `tablecolumns/collist/colname/colstorage/storagevalues` 永远进不了 `fields`——恰好是最需要自述的 ADO 那条链。
3. **`HandleOf` 把"真没句柄"报成"布局没认出"**：包装对象 `_window` 为 null、或 direct 字段在但值为 0 且没有包装字段，原来都返回 `null`（触发告警 + 计入 `editorsNoHandle` 的错配语义）。现在这两种返回 0，只有连候选字段都不存在才 `null` 并告警。
4. **非 CLR 目标那条早退漏记 unread**：位数不匹配分支我加了 `values.*`，`ClrVersions.Length == 0` 那条没加——同一条纪律只守了一半。
5. **值层输出顺序跟着堆枚举走**：`editors`/`tables`/`grids`/`fields` 都没排序，`--watch`/`diff` 一上就是噪音。现已按 hwnd→站点名→字段名→类型→值、表名、网格标签、fields 键名（Ordinal）排死。

**留下的两条已知限制**（未改，见 `findings.md`）：`fields` 每槽位只记最后一个命中的字段名，同一进程里同时有 DevExpress 与 DataGridView 两种网格时 `gridsource` 只能留一个名字；编辑器截断是"堆枚举里先到先留前 2000"，真要跨发展开对比得先排序再截。

### 同日第二轮（照审核意见改的两处，均已实测）

- `_meta.values.fields` 从"槽位 → 一个名字"改成 **槽位 → 名字数组**（去重、Ordinal 排序，`["(未命中)"]` 表示找过没命中）；靶里加一个全名等于 `DevExpress.XtraGrid.GridControl` 的假网格（数据源字段用 Framework 那档的裸名 `dataSource`）→ 实测 `gridsource = ["<DataSource>k__BackingField","dataSource"]`、表 2/4、`三方表` 归属正确。踩到的坑：**假第三方类型不能用 `file` 修饰**，`file` 类会被编译器改名（靶里 `FakeEdit` 的运行时全名就是 `<Program>F14…__FakeEdit`），加了 `file` 那一条匹配永远不成立——第一发就是这么"看着对、其实没跑到"。
- 编辑器改成 **收齐 → 排序 → 再截**（原来是堆枚举里"先到先留 2000"），并新增 `_meta.values.editorValuesSeen` 报"识别到多少"（`editors` 是"报出多少"）。靶加 `--many <n>`（默认 0，只在堆上造假编辑器、不进 Controls）→ 实测 `--many 2050`：识别 2054、报出 2000、`truncated` 与 `Warnings` 都带总数、两发编辑器序列与整个值层子树全等；2050 个无句柄控件计入 `editorsNoHandle` 而**不**触发布局告警（审核第 3 条修复的连带验证）。
- 顺带：`fields` 里 `(未命中)` 现在是 `["(未命中)"]`；`ctlhandledirect` 在 net10 上如实显示未命中（走包装对象那条），所以"19/20"这个数从此有了反例可查。
- 停靶与编译顺序记一笔：**先 `touch stop.flag` 再 `dotnet build`**。靶进程占着自己的 exe，编译会报 MSB3021/MSB3027 文件锁（本轮就因此白跑了一发旧二进制，看起来"改了没生效"）。

# 2026-12-24 通用数据源解析（网格不再假设「DataSource 就是 DataTable」）

### 做了什么
- 新增 `DataSourceResolver.cs`：按序尝试 `dataSource`（含 WeakReference 解包 `_target`）→ 包装对象两跳（DataGridView 的形状）→ DataTable／DataView／DataSet＋DataMember → 控制器 `dataController`/`dataAdapter` → `listSource`；每种结局一个名字，见 `findings.md`〈通用数据源解析〉
- `ClrLayout` 加 12 个槽位（`datamember`/`datacontroller`/`listsource`/`currencymanager`/`weaktarget`/`dataviewtable`/`dataviewsort`/`dataviewfilter`/`datasettables`/`lazylist`/`lazyarray`/`listsize`）＋通用集合展开 `CollectionOf`（数组／ArrayList／`List<T>`／`DataTableCollection` 走同一条，不再每种集合开特例）
- 契约：`tables[].via`、`tables[].notes`、`_meta.values.gridNotes`；删掉值层自己那套 `GridSourceOf`（通用层取代后它是孤儿）
- 靶补到 8 个网格、7 张表，覆盖 DataView＋RowFilter＋Sort、DataSet 命中 DataMember、空 DataMember 取 Tables[0]、DataMember 写错、`List<T>`、`BindingList<T>`

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ 0 警告 0 错误 | 本轮全部改动（**顺序必须是 停靶 → build → 起靶**，靶占着 exe 时编出来的是旧二进制，本轮我又踩了一次） |
| 原 DataTable 直读没退化 | 过 ｜ 三方表 `via=dataSource`、样例表 `via=<DataConnection>k__BackingField→<DataSource>k__BackingField`，行列与逐格值仍对 | `DataSourceResolver.Resolve` 的候选顺序 |
| DataSet＋DataMember 命中 | 过 ｜ `明细B` `via=dataSource→tables[明细B]` | `DataSetTables` 候选名（net10 真名 `_tableCollection`，4.8 是 `tables`） |
| 空 DataMember 取首表 | 过 ｜ `明细A` `via=dataSource→tables[0]` | 同上 |
| DataMember 写错不静默 | 过 ｜ gridNotes 给出 `现有：明细A,明细B` 并说明源侧无法区分 | `Classify` 的 DataSet 分支 |
| DataView 与 RowFilter | 过 ｜ `过滤表` 行 4（全量），notes 明确「界面只是过滤后的子集；Sort="CODE ASC"」 | `DataViewTable`/`DataViewSort`/`DataViewFilter` 槽位 |
| 对象列表与 BindingList | 过 ｜ `objectList`，分别读到 2 条 / 1 条，不报 0 行也不硬凑列 | `CountOf`（`_size` 或 `CollectionOf`） |
| 4.8 现网活进程一发 | 过 ｜ runtime Desktop 4.8.10008.0：控件 400、编辑器 69（读到 45）、网格 5 → 表 3 解析成功（含 4×65 表身、一张 737 行查表源），另 2 个报 `objectList`（其一 `BindingList<T>`） | 环境相关，非基线 |
| Framework 字段名复核 | 过 ｜ 命中 `dbNullBits`/`m_array`(int[])/`newRecord`/`values`/`tableName`/`tables`；未命中只有 `ctlhandledirect`、`listsize` | `ClrLayout.Names` 里无下划线那一档 |
| 脱敏 | 过 ｜ 编辑器值与单元格全掩、`null` 仍是 `null`、`«不会解»` 保留、假数据 grep 不到 | `RedactInPlace` |
| 值层两发可比对 | 过 ｜ 同一进程两发全等 | 排序键（表名→地址、网格标签、fields 键名） |
| 两前端同构 | 过 ｜ 键路径 90/90 全等（新增 via/notes/gridNotes 三键） | `CaptureJson`／契约 |
| `--help` 与参数拒收 | 过 ｜ exit 0／2 | `Cli/Program.cs` |

### 过程记录（两条都是我自己造的）
- **工具缓存竞态**：一次 Edit 报成功、随后 Grep 与 Read 显示旧内容、再 Edit 又找不到原文。用 `git diff` 直接读盘才看清"其实已经落了"。教训：这个工作区里判断文件状态只认 `git diff`/编译结果，别信单次 Read 的回显。
- **`dotnet build` 放在停靶之前**，导致"改了没生效"的假象一次（靶占着自己的 exe，MSB3021/MSB3027）。已在〈复跑〉段写死顺序，仍然踩了——下次把 `touch stop.flag` 与 build 写成同一条命令的前半段。
- 红线：现网那一发的输出里会出现内部框架与程序集的类型名（属于工具读到的事实，走 stdout 没问题），**一律不写进仓库文件**，文档里改成"现网目标／内部派生的网格控件"这种中性说法。

### 同日第二次外部审核：又改掉 4 处（都在工作区，随这批一起提交）

1. **`gridsUnresolved` 与 `gridNotes` 会不一致**：`tables` 里查不到解析地址那条分支漏了计数；`gridNotes` 又用 `Contains` 去重，两个同类同站点的网格未解析时会少一条——与契约注释里"等于 GridNotes 条数"矛盾。已补计数、逐网格写入，并在输出前按 Ordinal 排序（堆枚举顺序不能再影响两发的可比对）。
2. **空的 `BindingList<T>`／`List<T>` 会被报成"条数读不出"**：`CountOf` 原来要求 `CollectionOf(...).Count > 0`，0 个元素就掉回 -1；"确实是空"与"读不出"是两回事。已改成认得出集合字段就返回元素数（0 合法），且 `count == -1` 时不再输出"读到 -1 条"这种话。**这条当时只有代码没有测试，我补了靶形 `dxEmptyList`（空 List\<PocoRow\>）才算验上**：现在报「读到 0 条」。
3. **同一张表被多个网格指向时 `notes` 只留第一条**：`srcNotes` 改成累加去重的列表，`BuildTable` 收完整列表；`grids` 排序补上 Path/Note 二级 tie-break。
4. 清掉删除 `GridSourceOf` 后残留的过时 XML 注释。

**我复测**：0 警告 0 错误；靶 9 网格 → `gridsUnresolved=4` 与 `gridNotes` 条数一致、且已按 Ordinal 排好；条数分别 0／1／2，DataMember 写错那条不带条数；表 5/7。
审核方另提到曾把 DataView 的 `rowFilter` 判断误改成按字符串读、随即回退——实测 `_rowFilter` 是 `System.Data.IFilter` 对象（不是串），"非空即设了过滤"才是对的判据，`过滤表` 的 note 已恢复。

**下一批必须做的四条**已写进 `findings.md`〈通用解析层现在还不能说「接完」〉：GridControl 缺 `mainView→dataController` 一跳、`BindingSource` 未解包、ComboBox/ListView/TreeList 未接线（含 TreeList 自有 `list`）、无计数字段的长列表条数会被列上限截到 300。

### 同日口径变更：把 `--redact` 从工具里删掉（用户定）

`--redact` 存在的全部理由都是"外发时别带 PII"，而这件事的正确位置是**写文件那一步**，不是采集那一步：工具一旦抹掉某个字段，就再也无法证明"这里本来有没有值"，恰好砸掉本报告最要命的四态纪律。所以整条撤掉，不保留、不留兼容开关。

删的范围：`CaptureOptions.Redact`、`CaptureReport._meta.redacted`、引擎里 `RedactInPlace`/`RedactUi`/`RedactUia`/`Mask`/`IsMarker`（63 行）、CLI `--redact` 与用法行、`TargetScanner.Scan(all, redact)`、MCP `capture.redact` 与 `targets.redact`（参数名一并从白名单与 schema 里去掉）、中英 README 的"外发务必带 --redact"承诺、`test/README` 与三件套里相关表述。
留下的两处易混物，都不是脱敏：`«不会解»`/`«没读到»`（工具自述记号）、`--values` 等的参数拒收（原来拿 `--redact` 举的例句换成了 `values`）。

替代它的流程约束（写进 README 与 `findings.md`〈输出契约〉）：仓库里只放答案已知的假数据靶；现场采集件留在本机；由我在提交前跑红线扫描（词表 + 本机路径 + 业务真值三段）并人工核对将入库的每一个字。本轮实测已经证明这条会真的咬人——靶里的料号、金额、列名，以及现网输出的内部类型名，全是在扫描那一步被拦下的。

### 同日：表归属追到窗体（`owner` / `ownerTitle` / `forms` / `repeatedForms`）

新增 `CtlParent` 槽位（4.8 `parent`、net10 `_parent`，两边活进程都钉过）＋ `Win32Ui.WindowTitle(hwnd)`；值层给每张表算父链、给每个顶层窗体登记类型/句柄/标题，重复类型另列一份。
**原本计划的 `Disposed` 槽位没做，因为读不出来**：`System.ComponentModel.Component` 在 net10 只有 `_site` 与 `_events` 两个字段，`IsDisposed` 埋在 `Control` 的 `state/BitVector32` 里、位值随版本变。按"不猜"的规矩改成报三件站得住的事实：`parent` 为空、有没有句柄、在不在界面树里，结论由人下。

| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 靶·顶层窗体清单 | 过 ｜ `System.Windows.Forms.Form`(有句柄，标题「对照窗体」)＋`PickForm`×2（已关，句柄 0、标题缺席） | `ValueReader` 的 forms 块、`Win32Ui.WindowTitle` |
| 靶·重复类型计数 | 过 ｜ `repeatedForms=['堆上同时有 2 个 PickForm 顶层窗体实例']` | 同上 |
| 靶·归属链 | 过 ｜ 主窗两张表 `owner='Form › DataGridView'`；弹窗两张只剩 `GridControl`——**`Form.Close()` 会 Dispose，Dispose 清空孩子的 `parent`，这条链注定接不回去**，工具如实退化而非硬凑 | `CtlParent` 槽位；退化行为是设计 |
| 现网·窗体计数 | 过 ｜ 14 个顶层窗体；`repeatedForms` 点名速查宿主类型 **5 个实例** | 环境相关 |
| 现网·表归属 | 过 ｜ 单据明细 4×65 与派车 1×24 带主窗标题且有句柄；四张 740×4 与那张 737×4 **标题缺席、句柄全无** ⇒ 属已关的速查窗体，"开一次刷一次不释放"被量化 | 同上 |
| `ReadString` 语义修正 | 过 ｜ 读不到返回 null（JSON 里字段缺席），标题/站点名/字段名三处不再把"没读到"伪装成空串 | `ClrLayout.ReadString` |
| 两发一致 | 过 ｜ 值层子树（含 forms/repeatedForms/owner）两发全等 | 排序键（forms 按类型→句柄） |
| 参数面 | 过 ｜ `--redact` 现在报"无法识别的参数"exit 2；`--help` exit 0；`--list --values` exit 2 | `Cli/Program.cs` |
| MCP 同构 | 过 ｜ `capture` 参数已无 `redact`（9 个）；键路径 96/96 全等；host 退出码 0 | `CaptureTool`/`TargetsTool` schema |
| 六工程编译 | 过 ｜ 0 警告 0 错误 | 全部改动（顺序仍是 停靶→build→起靶） |

# 2026-12-24 复核收口：窗体截断、孤儿注释、文档里那两处自相矛盾

### 做了什么
- `forms` 从"堆枚举里先到先留 60"改成**收齐→排序→再截**，与编辑器同一套。截断判据改用 `vm.Forms.Count`，`formTotal` 随之成为孤儿删掉
- 三处 XML 注释由"为空"改成"字段缺席"（`EditorInfo.SiteName`／`EditorInfo.FieldName`／`FormInfo.SiteName`）：`ReadString` 已改返回 null，"为空"是它留下的孤儿描述，按 CLAUDE.md「修改导致原有注释过时必须处理」收掉
- 靶加 `--many-forms <n>`：造 n 个**不 Show** 的顶层窗体（无句柄、不进两棵树，只多堆上实例），站点名**倒序发放**——这样"先到先留"与"排完再留"留下的是两批不同的窗体，回归才有判别力（正序发放的话两种写法碰巧都过）
- 文档同步三处矛盾：`progress.md`〈仍然成立〉里"现网卡在完整性级别"改成"只对以管理员启动的目标成立"（12-24 已非管理员读通现网 4.8）；删掉「重启后第一动作＋远端 tip `34f089b`」那条（动作只留 `plan.md` 一份，第二份交接必然腐烂）；新增一条 x86 发布产物过期的告警。`plan.md` 验收表"真实业务进程上验"判过，`wire-list-controls` 等三条的 `Blocked by: read-control-values` 解除（该任务已 complete）
- `findings.md`〈输出契约〉补一句 `--redact`/`_meta.redacted` 的形状变更记录，同时定下 **SchemaVersion 不跳号**

### 另一路复核（仓库外的一条线）的事实核对
那条线报告它修了 6 处：`--help` 口径行去重、中英 README 两处残句、`CtlParent` 缩进、`forms` 超限自述、`HandleOf` 只调一次、两个清单的排序键。**这六处是它改的，本仓只复测与验收**——依据是：本仓代码轮 9:51–9:58 结束，而那六个文件的 mtime 集中在 10:01:30/31（一次成批写入），落在代码轮之后、交接写于 10:05 之前；本仓那两轮的记录里都没提这六处；撕句与重复行本身正是上一批字符串编辑留下的产物，由另一条线修掉比"自己修了自己不记"自洽。**先前那句"它的编辑没有落进来"是拿 mtime 当作者证据用，只能证明写入时刻，不成立，已改**。它引用的行号取自 HEAD `ca42917`，比工作区差 1；"`plan.md` 说没有待落地的改动"确是 HEAD 原文，工作区那行当时已是"这批 19 个文件仍未提交"。它的会话件目录被 `.gitignore` 挡住，不进提交。它同意的三条里，"移除 `--redact` 属破坏性变更要写进提交说明"与"`Owner`/`GridHwnd` 多网格共表只取排序后第一个"两条成立，后者记进〈下次会话交接〉待后续拆。

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ `dotnet build -c Release` 与 `-t:Rebuild` 各一发，均 0 警告 0 错误 | 本轮全部改动 |
| 改前基线（先采后改） | 过 ｜ 旧二进制打靶：`Forms` 3 条（PickForm×2 无句柄＋主窗）、表 7 张、`GridsUnresolved=4`；先存 `R:\claude-tmp\formsfix\old1.json` 再动代码 | 环境相关 |
| 改后没退化 | 过 ｜ 默认靶的 `Forms`／`RepeatedForms`／七张表的 `Owner`/`OwnerTitle`/`OwnerHasHandle` 与改前逐条一致（只去计时与句柄数值） | `ValueReader` 的 forms 块 |
| 截断路径（61+ 窗体） | 过 ｜ `--many-forms 65`：`Forms` 恰 60＝PickForm×2＋`bulkForm0000…0057`（＝**最后创建**那批，倒序发放故可判别）、主窗（有句柄）被截掉、`Truncated` 与 `Warnings` 都带「识别到 68 个」 | 排序键或截断位置任一改动 |
| 两发可比对 | 过 ｜ 默认靶与 65 窗体靶各两发：整份 `_meta.Values`＋`editors`＋`tables` 去计时/句柄后**逐字节全等** | 任何跟着堆枚举顺序走的地方 |
| 停靶 | 过 ｜ 三次都用 `stop.flag` 停（25136/25568/25260 各 exit 0），无 kill；会话前就在的 pid 12876 未动 | 哨兵 mtime 协议 |

### 复跑
```bash
# 截断判别（默认靶的 forms 只有 3 条，够不着上限）
./test/CtlTarget/bin/Release/net10.0-windows/CtlTarget.exe --many-forms 65 &
./src/WinShutter.Cli/bin/Release/net10.0-windows/WinShutter.exe --pid <pid> --values --quiet | python -c "import json,sys;v=json.load(sys.stdin)['_meta']['Values'];print(len(v['Forms']),v['Truncated'])"
touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag
```

# 2026-12-24 撤掉 `fieldName` 这一档（它不是绑定来源）

### 做了什么
用户一句"我不记得那个控件有这个属性"追出来的。查下来：**`FieldName` 这个名字最初是从自家控件库一个编辑器基类接口抄来的**，而那一档根本不是数据绑定的来源——界面上是 `DataBindings.Add("EditValue", ds, "列名")` 绑的，那个明面属性多半空着，报出去会被误读成"这控件绑的是这一列"。撤三层：`ClrLayout.Slot.FieldName` 候选名（留注释说明为什么没有这一档）、契约键 `editors[].fieldName`（`CaptureReport.cs`）、靶 `FakeEdit` 的假属性与 6 处赋值。
连带两件事必须一起处理，否则留死代码：`ValueState` 的 **`nofield` 一档取消**（原先"没有值字段、只带字段名"也算编辑器，现在认编辑器只剩 `fEditValue`，进不了 `editors` 的对象谈不上 nofield）；`editors` 的排序键去掉 `FieldName` 一级。
"这编辑器绑的是哪一列"改由新 Todo **`read-binding-member`** 承接——唯一正路是 `DataBindings` 里 `PropertyName=="EditValue"` 那条的 `BindingMemberInfo.BindingField`，Framework 与 Core 都把它收在 `Control` 的 PropertyStore 属性袋里，得先解那个袋子。
文档同步：`findings.md`〈控件的值〉换成撤档理由与正路、〈输出契约〉的形状变更从两处改三处；`progress.md`〈仍然成立〉的 fields 槽位数 20→27 并新增一条撤档事实；`test/CtlTarget` 头注释的 4 条编辑器期望改为按**值**与站点名描述（原来靠 `START_DATE`/`REM` 这些字段名当标识）。

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ 0 警告 0 错误 | 本轮全部改动 |
| 默认靶 editors | 过 ｜ 4 条，`ValueState` 只剩 `value`／`null`（`nofield` 不再出现）；`1234`(Int32，`siteName=editSited`)、`2026-12-23 07:47:30`(DateTime)、`null`（确认空，字段照样写出来）、`示例客户甲`(String) | `ValueReader` 的编辑器判据；靶的假数据 |
| 契约里彻底没有 fieldName | 过 ｜ `grep -i fieldname` 在 `Editors` 整块 JSON 里 0 命中；`_meta.values.fields` 27 档中不含 `fieldname` | `CaptureReport`／`ClrLayout` |
| **排序键去掉 FieldName 后截断仍确定** | 过 ｜ `--many 2050`：识别 2054、报出 2000、`Truncated` 带总数，**两发 editors 逐条全等**（唯一标识改由"值按序号写死"承担） | `editors` 排序键、或 `--many` 的值不再唯一 |
| 两发可比对（方法学） | 过 ｜ 默认靶与 2050 靶各两发：`_meta.values` 深比较**去 Hwnd/计时后 0 处差异**。⚠ 先前那种"序列化后正则替换句柄再比字符串"的写法会误报不一致，深比较才可信 | 任何跟着堆枚举顺序走的地方 |
| 停靶 | 过 ｜ 24400／17648 两发都用 `stop.flag` 停，无 kill；pid 12876 未动 | 哨兵 mtime 协议 |
