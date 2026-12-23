# 进度日志：split-core-cli-mcp

## 仍然成立（当前值 · 上次核对 2026-12-23）
- 骨架成型且真跑绿：`AttnSoft.WinShutter.slnx` + `src/{Core,Cli,Mcp}` + `test/{ThreadTarget,CtlTarget,FieldProbe}`，`dotnet build -c Release` **0 警告 0 错误**
- 逐帧比对基线已建立：同一目标两发，两棵树的节点路径序列与线程栈全等（native 目标 129／277 节点，托管目标 5 线程 29 帧）
- 两个前端出同一份契约：CLI 与 MCP 的键路径 **96/96 全等**（两棵树全展开时）
- stdout 纪律守住：CLI 的 stdout 可直接 JSON 解析，MCP 的 stdout 每行都是合法协议帧
- MCP host 端到端可用：`initialize` → `tools/list`＝`['capture','targets']` → `tools/call`；**坏 pid 返回 `isError=true` 且 host 存活**
- runId 贯穿：每次采集的日志行 `[run]` 与结果 `_meta.RunId` 同号
- Core 无入口（`grep Main src/WinShutter.Core` 命中 0），两个前端各恰好一处入口
- 包版本中央管理（`Directory.Packages.props`）；TFM 刻意不集中——Core/Cli 要加 `net48`，MCP 只上 modern .NET
- Core 8+ 的句柄字段形状（`Control._window` → `ControlNativeWindow.<HWND>k__BackingField`）已在 net10 靶上实测复核；Framework 侧老形状本地未复核
- `LockCount` 取不出时按未读处理：字段缺席 + `_meta.unread` 记 `clr.lockCount`（原来的 -1 转 uint 会显示成 4294967295）
- 位数不匹配不再裸崩：只跳托管那层，句柄数与两棵控件树照常交付（跨位数实测有效）；CLI 退出码 4 区别于 0/1/2
- stderr 与协议帧通道已定 UTF-8 且**显式不要 BOM**（带 BOM 会把 stdout 开头的结果 JSON 与 MCP 首帧弄脏）
- 控件靶必须走 `Application.Run`：只 `new Form` 或拿 `ManualResetEventSlim` 堵着都没有消息泵，界面层建不起来、UIA 0 节点
- 工具自己能发现目标：CLI `--list [--list-all]`、MCP `targets`，默认只列"有可见主窗或已加载 CLR"（实测候选 32／全量 342），全程不挂起进程
- 读位数只要 `PROCESS_QUERY_LIMITED_INFORMATION`；管理员目标读得到位数、读不到模块，`managed` 如实缺席不冒充"不是 .NET"
- 真实业务进程卡在完整性级别（拒绝访问）：要读它得用户以管理员身份跑 x86 产物 `src/WinShutter.Cli/bin/Release/net10.0-windows/win-x86/publish/WinShutter.exe`
- `csc.exe 已退出，代码为 5` 且跨多工程零诊断 ⇒ 先怀疑 Roslyn 共享编译服务，`dotnet build-server shutdown` 后真错才露出来
- 未验范围：`--dump`、`--attach`、`net48`；`LockCount` 在 Framework 目标上能否给值（本地没有 Framework 靶）
- 主窗标题**默认明文是有意决定**（用户定）：这些信息在任务栏/窗口上本来就看得见，列出来不算泄漏；红线在入库或贴工单那一刻，那时用 `--redact`（只抹标题）。不为此每次刷警告
- `--list` 现在拒收 `--ui/--uia/--attach/--dac/--arch`（退出码 2）：`--redact` 被静默忽略就是这么来的，不收又不做事的参数必须报错
- pid 不存在时不再说"多半是管理员"——先分辨"进程根本不在"与"在但完整性级别更高"，两条出路相反
- **重启后第一动作**：把工作区这批未提交改动落地（经用户点头后按主题拆分提交、显式具名 `git add`——必须带上 `ProcessProbe.cs`/`TargetScanner.cs`/`TargetsTool.cs` 三个新文件，漏了就编不过 → 提交 → 推送）；远端 tip 是 `d48dd7c`，本批清单见 `plan.md`〈下次会话交接〉第 1 条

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
