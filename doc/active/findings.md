# 事实与判断：split-core-cli-mcp

> 只收会影响实现的结论，一条一行。用法看 `README.md`，靶子怎么跑看 `test/README.md`。

## 硬约束
- 只读：不下断点、不单步、不写目标内存（ClrMD 本就不是调试 API）。
- stdout 只放结果 JSON／MCP 帧，日志只走 stderr，两者永不混。
- 不 AOT、不 trim：ClrMD 与 WPF 的 UIA 客户端靠反射与 COM。
- 快照模式挂起目标几十至几百毫秒；动别人的进程前先获同意。
- 工具位数必须与目标位数一致：x64 读不了 x86（ClrMD 在建 `DataTarget` 时就抛 `Mismatched architecture`）。这道闸放在建 `DataTarget` **之前**判：不匹配只跳托管那层，句柄数与两棵控件树照常交付（它们是系统级 API，跨位数实测有效），CLI 退出码 4 区别于 0/1/2。

## 位数与框架
- 目标位数问 Win32 `IsWow64Process2`；**同位数时 `processMachine` 返回 0，必须用 `nativeMachine` 兜底**，否则 64 位目标静默判成 unknown。
- dump 的位数ClrMD 拿不到，只能由调用方告知。
- 私有字段名按 **(Flavor, 版本) 两维**选，不是 Framework/Core 一刀切：ADO 那套按 Flavor（`newRecord` / `_newRecord`）；WinForms 句柄在 Core 8 才变（`Control.window` + 包装对象里裸 nint `handle` → `Control._window` + `<HWND>k__BackingField`，内含单个 nint，按 8 字节直读）。
- 每个档内留**候选名数组**；取不到就打印该类型的真实字段清单（`test/FieldProbe`），**绝不静默跳过**——取错字段名是静默失败：整批数据丢掉、不报错。
- 选中的读取档要回显到 `_meta`，判错档会静默出歪数据。
- **按进程名指定目标（`--name` / MCP `name`）**：0 个命中直接报错；1 个命中照用（非托管也允许，只是没有线程/栈，走"未发现 CLR"告警）；多个命中才按"已加载 CLR 模块"（`coreclr.dll`/`clr.dll`/`mscorwks.dll`/`mscoree.dll`）筛一层——恰好剩 1 个 .NET 就选中并记日志，其余情形（多个 .NET、掺着读不到模块的、全非 .NET）一律不猜、报错并列出 pid。**读不到模块算"无法判断"，不当成"不是 .NET"**（权限不足或进程刚退出都会读不到）。已知短板：**还没做"默认只匹配有可见主窗"**，所以隐藏的窗与启动残留的空壳都算命中候选。

## 三条采集路各自的能力边界
| | Win32 | UIA | ClrMD 堆 |
|---|---|---|---|
| 打扰 | 零 | 零挂起，但要过目标 UI 线程 | 快照挂起一下 |
| 耗时 | 0.18 s／156 节点 | 6.5 s／224 节点；界面越热闹越慢（实测 26 s） | 0.56 s／48 万对象 |
| 多给 | 真可见性、启用态、矩形 | 控件真名、显示文字、菜单项、列头、状态栏 | 焦点控件、任何私有字段 |
| 缺 | 菜单、列头、自绘内容 | 单元格的值（本工具没读 pattern） | 要自己解码才有表格数据 |
| dump | 否 | 否 | **是** |

- **真可见性要沿祖先链相与**：`IsWindowVisible` 只看自身 `WS_VISIBLE`，未激活页里的控件照样返回真。`EnumChildWindows` 还扁平返回所有后代，层级要自己用 `GetAncestor(GA_PARENT)` 还原。
- **UIA 的 `IsOffscreen` 不可信**：实测状态栏各格屏幕上正常显示却全报屏外，且同批节点的矩形是没做 DPI 变换的值。判可见只认 Win32 的 `VisibleForReal`。
- 两棵树坐标系不同：UIA 给物理像素，Win32 对 DPI-unaware 进程给虚拟化坐标，实测差 2.0 倍；格式也不同。配对键用 `Path`，**别用 Name**——同一个中文串可能同时是 `TabItem`/`Pane`/`ListItem`。
- UIA 的 `AutomationId` 里混着纯数字（宿主拿 HWND 顶上，每次运行都变），已按"全数字即非真名"标 `IsRealName`。
- 匿名节点的 `类名#序号` 会随兄弟增删重排而漂，跨会话不可靠。
- **UIA 超时当前的取舍**：整棵树都不输出并记 `unread: uia.ui`（旧写法是直接把还在被 worker 写的树序列化，是数据竞争，必须修）。代价是丢掉**已采完的顶层窗口**子树——多窗口场景（弹层那发 root 从 1 变 3）本来留得住前面几个窗口。要既保留又不竞争得周期性发布快照，归 Todo `keep-partial-uia-on-timeout`。
- 右键弹层在 UIA 里是独立顶层 root，不在主窗子树内，且菜单项的 `ControlType` 是 `Button` 不是 `MenuItem`；Win32 路线对弹层 0 命中。
- 工具栏/条上的按钮不是 `Control`（是组件），从控件树往下遍历永远找不到，要独立根去捞。
- **被采的 GUI 进程必须在跑消息循环**：只 `new Form` 不 `Show`、或 `Show` 了却把主线程堵在等待句柄上，界面层根本没建立——UIA 一个节点都读不到，Win32 那边只剩非客户区的壳。自己的靶子就栽过一次（修成 `Application.Run` 后同一发从 UIA 0 节点变 13 节点）。

## 控件的值
- 编辑器的值在私有字段 `fEditValue`（DevExpress），getter 直接返回它，无间接层；装箱的 `DateTime`/`int` 都要能解出来。
- 网格单元格的值**不在**编辑器的值里：未进编辑态就没有编辑器实例，值只在数据源那张表里。归属要顺着网格的数据源字段找——同一进程里常同时躺着多张网格表，靠"堆上按行数猜"必错。
- 行列数**别从 UIA 数**：可见行节点只是落在可视区的那部分；列分三层（数据源列 / 网格列 / 可见列），UIA 表头只是最里那层。
- 字段名的来源分优先级：控件明面字段 → 数据绑定里的绑定成员 → 从控件名推断。最后一档是猜的，只在读不到托管对象时用。
- 控件的设计期名不等于它绑定的字段名，两者可以完全不同；靠名字推字段只适用于按约定命名的界面。
- UIA 侧也能取值（元素暴露 Value pattern），但**那是显示文本**：实测日期格 UIA 回读带 12:00，托管值是 00:00。读值以托管为准；写值只能走 UIA。
- 窗口文本不是值的来源： DevExpress 的编辑器基本不走 `WM_GETTEXT`。
- **真名 ↔ 托管值的连接键是 HWND**：UIA 节点的 `NativeHwnd` 与从 `Control` 挖出的句柄一跳相等（实测多组全等）。配不上不等于读错——未激活页里的控件根本不进 UIA 树。

## 输出契约
- **四态必须长得不一样：真值 / 空串 / 未读 / 不适用。** 没去取＝`unread` 或字段缺席＋`_meta` 记一笔；取了确认是空＝`""`；该模式给不了＝`notApplicable`。**绝不让"没读"伪装成"空"。**
- `LockCount`：ClrMD 在 CoreCLR 上给不出锁计数，返回 `unchecked((uint)-1)`，实测连正持有 monitor 的线程也一样。按未读处理——字段缺席 ＋ `_meta.unread: clr.lockCount` ＋ 一条 warning；原样输出会显示成 `4294967295`，读起来像"这线程有 42 亿把锁"。`--attach` 模式另加一句"即使取到也不可信"（ClrMD 文档明写不停住就高度不一致）。
- 每个子系统在 `_meta` 自述覆盖率：位数、Flavor＋版本＋选中的读取档、walker、用时、扫过/命中/丢弃的计数与原因、dac 来源、runId。工具自己没读全必须在输出里响。
- `redact` 抹自由文本（窗口文本、UIA 显示名），留结构、真名、句柄、矩形，并对**日志一起抹**。
- `SchemaVersion` 守契约，发布后不做破坏性改名。
- 坐标要成对：句柄链与名字链**等长**、空段用 `?` 占位、以 JSON 数组给出，回溯时逐层并列下钻、两路互校，任一层对不上就停并报第几层，不往下猜。
- 线程数不能当回归判据（实测同一进程两发之间 5→9）；要看**栈形态**。

## 日志
- 三条流分死：结果→stdout；运行日志→stderr（+可选文件）；未来的审计→独立通道、独立保留策略。
- 级别 Error/Warn/Info/Debug，默认 Info（关键决策都要在：目标解析到哪个 pid、位数、走了哪条读取档、各子系统耗时与计数）；`--quiet` 只 Warn 以上，`--verbose` 出 Debug。
- 格式 `[HH:mm:ss.fff] [LV] [run] 正文`；`--log-json` 出 JSONL；`--log-file` 按天滚动、默认不落文件。runId 每次采集一个，同时进结果与日志。
- stderr 汇自写：console sink 的重定向参数各版本签名不稳。
- 坑：模板里 `{Level:u3}` 会走 `Enum.TryFormat`（枚举不认 `u3`）抛异常并被 sink 吞掉 → 级别字符串手动映射。
- 坑：重定向后 .NET 写控制台用系统 ANSI 码页，机器侧按 UTF-8 解全成乱码。开关只有 `Console.OutputEncoding`（没有单独管 stderr 的），定 UTF-8 时**必须 `new UTF8Encoding(false)` 显式不要 BOM**——BOM 落在 stdout 开头会把结果 JSON 和 MCP 首帧弄脏。结果 JSON 与 JSONL 本身不受影响：`System.Text.Json` 默认把非 ASCII 转义，输出全 ASCII。

## MCP 前端
- 不常驻：每个目标起一个 host、位数与目标一致，会话结束退。会话内多次快照与 `diff` 在进程内做。
- 工具失败要 `isError=true` 并给可操作信息（位数不匹配就点名该换哪个产物），**不能崩 host**；参数类型不对要报错并附收到的原文，别静默当缺省。
- 共用的说明走 server instructions，不在每个工具描述里复述。

## 待决问题
- `LockCount` 在 .NET Framework 目标上到底能不能给出真值：本地只有 net10 靶（全是 -1 哨兵），旧实测在 Framework 上见过 0，但没有"确实持锁"的样本来证伪。**这条没结论前，别把 Framework 上的 0 当"没持锁"下判断。**
- `--diff` 与 MCP 的 `diff` 是否共用一个比较器实现。
