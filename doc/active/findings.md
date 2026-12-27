# 事实与判断：values-gap-closeout

> 只收会影响实现的结论，一条一行。用法看 `README.md`，靶子怎么跑看 `test/README.md`。

## 硬约束
- 只读：不下断点、不单步、不写目标内存（ClrMD 本就不是调试 API）。
- stdout 只放结果 JSON／MCP 帧，日志只走 stderr，两者永不混。
- 不 AOT、不 trim：ClrMD 与 WPF 的 UIA 客户端靠反射与 COM。
- 快照模式挂起目标几十至几百毫秒；动别人的进程前先获同意。
- 工具位数必须与目标位数一致：x64 读不了 x86（ClrMD 在建 `DataTarget` 时就抛 `Mismatched architecture`）。这道闸放在建 `DataTarget` **之前**判：不匹配只跳托管那层，句柄数与两棵控件树照常交付（它们是系统级 API，跨位数实测有效），CLI 退出码 4 区别于 0/1/2。

## 位数与框架
- 目标位数问 Win32 `IsWow64Process2`；**同位数时 `processMachine` 返回 0，必须用 `nativeMachine` 兜底**，否则 64 位目标静默判成 unknown。
- dump 的位数 ClrMD 拿不到，只能由调用方告知。
- **读位数只要 `PROCESS_QUERY_LIMITED_INFORMATION`**：用 `Process.Handle`（要多得多的权利，含 VM_READ）会在以管理员运行的目标上白白失败，实测同一目标换最小权利句柄就读到了。枚举模块（判是否 .NET）要的权利比这更高，跨完整性级别仍会失败——所以 `managed` 如实缺席，不当"不是 .NET"。
- **目标是管理员进程时采集直接被拒**（Win32 错误 5）。已改成一行可操作提示（不甩堆栈，堆栈里还带开发机绝对路径）；出路只有让用户以管理员身份再起一个工具。
- **发现候选目标已经是工具自己的动词**：CLI `--list [--list-all]`、MCP `targets`（`all`）。默认只列**有可见主窗或已加载 CLR**的，字段 pid/位数/managed/主窗标题/工作集，读不到的缺席。不挂起任何进程、不读内存，所以随时能调。
- **工具全程明文，没有掩码开关**（用户 2026-12-24 定，`--redact` 已从工具里移除）：抓到的就是界面上的真实内容——窗口文本、控件显示名、编辑器值、表格单元格。红线只在"把结果写进文件、工单或聊天"那一刻，那一步由使用者人工摘。理由：工具一旦抹掉某个字段，就再也无法证明"这里本来有没有值"，而这正是本报告必须守住的四态。
- 私有字段名按 **(Flavor, 版本) 两维**选，不是 Framework/Core 一刀切：ADO 那套按 Flavor（`newRecord` / `_newRecord`）；WinForms 句柄在 Core 8 才变（`Control.window` + 包装对象里裸 nint `handle` → `Control._window` + `<HWND>k__BackingField`，内含单个 nint，按 8 字节直读）。
- 每个档内留**候选名数组**；取不到就打印该类型的真实字段清单（`test/FieldProbe`），**绝不静默跳过**——取错字段名是静默失败：整批数据丢掉、不报错。
- 选中的读取档要回显到 `_meta`，判错档会静默出歪数据。
- **按进程名指定目标（`--name` / MCP `name`）**：0 个命中直接报错；1 个命中照用（非托管也允许，只是没有线程/栈，走"未发现 CLR"告警）；多个命中才按"已加载 CLR 模块"（`coreclr.dll`/`clr.dll`/`mscorwks.dll`/`mscoree.dll`）筛一层——恰好剩 1 个 .NET 就选中并记日志，其余情形（多个 .NET、掺着读不到模块的、全非 .NET）一律不猜、报错并列出 pid。**读不到模块算"无法判断"，不当成"不是 .NET"**（权限不足或进程刚退出都会读不到）。**2026-12-26 补第二层筛**：CLR 那层筛完还剩多个，再按"有没有可见主窗"（`Process.MainWindowHandle`，它本身就是"枚举线程找一个可见顶层窗"）筛一层，筛后唯一才认。实测：一个真靶＋一个**同名的无窗托管件**→ 选中真靶并记 `[target] …再按有无可见主窗筛后唯一`；两个都有窗→ 仍拒绝，且报错里把"有可见主窗的是哪几个 pid"摊出来给人挑。两条口径没变：`unknown`（读不到模块）非空时**不许**靠这一层定案；`MainWindowHandle` 读不到只当"没窗"，不当"确认这是废进程"。⚠ 这一层只解决"同名里挑一个"，`--list` 那份可见性仍是给人看的，两者不是同一件事。

### 引擎多一档 net48（2026-12-26 落地；2026-12-27 起真 4.8 活进程也有了常驻靶可验）
- **net48 产物打真 4.8 活进程已验穿**（2026-12-27，`test/CtlTarget48/` 同一个实例、两个产物各打一发）：值层＋两棵树在掩掉句柄/矩形/耗时之后**全等**（`UiaNodes 14`、`UiNodes 13`、`editors 4`、`forms 4`/`closedAlive 3`、`unread` 空），字段档 `bagnamekey=[PropName]`、`ctlbag=[propertyStore]`、`bagobjkey=[Key]`、`bagobjvalue=[Value1]`、`editvalue=[fEditValue]`、`ctlname` 仍 `(未命中)` 两边一致；线程与栈不参与这种比对（本来随时刻飘）。上面那条 `Prefer32Bit=false` 在这里不只是注释：它决定这个靶能不能被 x64 那档产物读到。
- **4.8 的托管 UIA 客户端确实有带 `CacheRequest` 的导航重载**——net48 产物走打包那一路打靶出 139 节点、等式闭合。这条值得记：原先担心"打包只在 modern .NET 的 WindowsDesktop 那份里有"，真那样 net48 档就得退化成"只能取栈"。
- **4.8 的 AnyCPU 可执行文件默认 `Prefer32Bit=true`**（在 64 位系统上跑成 32 位）。不显式关掉，net48 那份就静默变成"只能读 x86 目标"的工具——正好是它想解决的问题的反面。
- **net48 的缺口分两类处理**：能补成与 BCL 同名同语义的（`Contains(StringComparison)`、`Dictionary.GetValueOrDefault` 两重载、`KeyValuePair.Deconstruct`、record 要的 `IsExternalInit`）一律补进 `Polyfills/Downlevel.cs`，调用点不动；补不动或补起来比改调用点更重的（`Index`/`Range` 截断、`Split(char,选项)`、`Marshal.Set/GetLastPInvokeError`、单参 `Zip`）改调用点，两档共用一种写法。判据是"哪种做法留下的两档差异更少"，不是"哪边改动行数少"。
- **`System.Text.Json` 的版本下界不是自己定的**：ClrMD → Azure.Identity → Azure.Core 把它顶到 ≥10.0.3，而 10.0.3 自带两条高危 NU1903；⚠ **直接引用才被审计**，传递依赖在默认 `direct` 模式下不查——所以它一进 `PackageReference` 就撞出警告，取 10.0.16 是同一条 10.0.x 上已修的那发（仍带 net462 载体）。
- **launcher 只多做一件事**：用自己的 `IsWow64Process2`/`IsWow64Process` 问目标位数，然后原样转发；"该采谁"的判断**一份都不复制**（`--name` 的多实例规则、dump 缺 `--arch` 的拒绝，都由引擎本体说）。判不出就退 x64 那份，所以 launcher 永远不会替工具拿主意。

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
- **屏外子树裁剪（D36，2026-12-27 实测；默认关）**：CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`——节点**自身** `IsOffscreen=true` 时照常报出，但不再向它的子节点导航（`Build` 里 `cutSubtree = trimOffscreen && offscreen`）；被裁的节点带 `ChildrenTrimmed=true`（`bool?`，不开裁剪时字段缺席 ⇒ 默认档输出逐字节不变），`ChildCount=0` 与「确实没子节点」靠这一格分开，绝不能长得一样。`Warnings` 每次自述裁了多少棵，并写明「那下面有几个节点**给不出**」（没导航就数不到，不编数）。net10 靶实测：默认 143 节点（屏外 53、零 trimmed、无裁剪句）→ 裁剪 125 节点（35 个 trimmed，全部自身屏外且 `ChildCount=0`／无 children；被裁的正是表头 `PRICE/QTY/FLAG/TS/UID` 与 DataItem 单元格）；`--values --ui --uia` 两档 `WithKey 15／Anchored 15／ViaHandle 0／NotInUia 0／HandleFailed 0／NoHandle 10` 一字不变（值层控件不在被裁子树里，所以 ViaHandle/NotInUia **没有**升——别把「可能升」当必然）。⚠ 由此 README「能看到菜单与表格列头」只在**默认档**成立；开裁剪后屏外的列头／菜单项不在树里。`--uia-trim-offscreen` 没配 `--uia`、或出现在 `--list`／`--dump` 下按「收了参数却不做事」拒（退出码 2）。 **现网两发新数（2026-12-27）**：一发 253 个 UIA 节点里屏外只 **22（8.7%）**（靶 37%；另一发大画面曾测 92%）⇒ 这刀在现网省多少**随画面剧烈变化**，不能按一个比例说；记过的「现网约 56% 低信息」是按 `ControlType` 算的、**不是**按 `IsOffscreen`。能对照的 69 个有句柄节点里 `IsOffscreen` 与 Win32 真可见性 **0 处矛盾**；但 253 个里 184 个没有句柄（DX 自绘的单元格/列头/标签），那 22 个报屏外的正好落在这批查不了的人里 ⇒ **误裁风险既没被证伪也没被证实**，开关仍自担。同发 8542 ms / 253 节点 ≈ 33.8 ms/节点，比记过的 46~74 ms 低（画面构成不同），别当常数。
- 两棵树坐标系不同：UIA 给物理像素，Win32 对 DPI-unaware 进程给虚拟化坐标，实测差 2.0 倍；格式也不同。配对键用 `Path`，**别用 Name**——同一个中文串可能同时是 `TabItem`/`Pane`/`ListItem`。
- UIA 的 `AutomationId` 里混着纯数字（宿主拿 HWND 顶上，每次运行都变），已按"全数字即非真名"标 `IsRealName`。
- 匿名节点的 `类名#序号` 会随兄弟增删重排而漂，跨会话不可靠。
- **UIA 超时的取舍（2026-12-26 改成"部分输出"；2026-12-27 在慢 provider 上两条分支都跑通了）**：以前整棵树都不输出并记 `unread: uia.ui`，代价是丢掉**已采完的顶层窗口**子树（多窗口场景 root 从 1 变 3 那种本来留得住）。现在 worker **每采完一个顶层窗口**就整份换一次引用——子树建完就不再改，所以只拷一层列表，拷出去那份随便序列化；主线程超时拿的就是这一份：`Warnings` 说"只输出已采完的 N 个顶层窗口（顶层共 M 个，还有 M−N 个没走到）"，`_meta.unread` 记新 token **`uia.ui.partialWindows`**（不再记 `uia.ui`——那一档现在确实给出去了一部分）。一个顶层窗口都没采完时仍退化成整次作废。⚠ **部分树会让 `pathCheck` 变脸**：没走到的窗口里的控件全落到 `ViaHandle`/`HandleFailed`、`Anchored` 掉下来，等式照样闭合但绝对值必须连着"这棵树不完整"一起读。旧写法（直接把还在被 worker 写的树序列化）是数据竞争，这一条没变。
  - **实测（2026-12-27，仓库外慢 provider：控件在 `WndProc` 睡 `WM_GETOBJECT`）**：60.4 s 超时那发记 **`uia.ui.partialWindows`**、只输出已采完的 2 窗/26 节点，`Warnings` 说清"共 6 个里还有 4 个没走到"；MCP host 同现，worker 于节点边界留 `Information` 收手。**另一档也验到**：一个窗口都没采完 ⇒ 整次作废、记 `uia.ui`（两档 token 与措辞都不同）。
- **4.8 的 dump 卡在哪（2026-12-27，给 `read-from-dump` 的现场答案）**：x86 全量 dump 里 runtime 认得出（`Desktop 4.8.10008.0 → Framework`），**过不去的是 DAC**——不带 `--dac` 报 "Could not find matching DAC"，拿本机 `Framework\v4.0.30319\mscordacwks.dll` 顶上则 `CreateDacInstance 0x80131c30` ⇒ Framework 要**与目标同构建**的 dac，同机装了 4.8 不算；**已裁（D39）：不开 `ignoreMismatch`**——只认同构建 dac（`--dac` 或符号服务器拿到对应 `mscordacwks.dll`），拿不到就如实报错（拿不匹配的 dac 硬读可能静默读错，与"没读到不许装成读到了"相冲）。附带一条会咬人的：**`comsvcs.dll MiniDump` 造的 dmp ACL 只给 SYSTEM/Administrators**，非提升进程连读都读不了（`icacls /grant` 也拧不动）——只有自制 dbghelp `MiniDumpWriteDump` 做出来的 dump 能被工具读。
- **UIA 每节点的代价实测 74 ms**（现网单据页全开那发：332 节点 / 24 620 ms），且**非线性**——同一目标界面由简到繁的三发是 20 → 23 → **74** ms/节点，所以"界面越热闹越慢"不只是节点多，是每节点本身变贵。对照：同一次采集 Win32 树 102 节点 15 ms（0.15 ms/节点，约 500 倍差）、值层扫整堆 507 ms。**只想数堆上残留、读值就别带 `--uia`。** ⇒ **这三个数全是现网的，靶上没有这个量级**：同一工具打自家靶是 **139 节点 / 339 ms ≈ 2.4 ms/节点**（`_meta.UiaMs` 每发都自述）。所以"UIA 慢"这类改动在靶上只能验**形状不变**，验不出收益——本地想拿到有意义的数字要么带 `--uia` 打现网（要单独点头），要么自建慢 provider（本轮用只在 `WM_GETOBJECT` 上睡 400 ms 的临时靶，见 `progress.md` 同日节）。
- **UIA 超时后 worker 不取消——已修并实测**（2026-12-25；旧：这条原本是"真缺陷未修"，按 74 ms/节点推算超时后还要再压目标约 310 s）：`Join(60 s)` 超时即 `CancellationTokenSource.Cancel()`，`Walk`/`Build` 在节点边界收手，worker 在节点边界撞上取消标志时**不再发布新结果**（发布只发生在"采完一个顶层窗口"那个边界，见上一条），只留一句 Information 级自述（⚠ 不能是 Debug：MCP host 的日志下限就是 Information，写 Debug 等于这条机制在唯一需要它的场合毫无痕迹）。
  - **标志只在节点边界生效**：在途那一次请求与卡死的 provider 拦不住；托管包装 `System.Windows.Automation` **完全没有超时**（`CacheRequest`/`AutomationElement`/`UiaCoreApi` 全文 grep `timeout` 零命中，FlaUI 对托管实现这两个属性直接抛 `NotSupportedByFrameworkException`）——要"让单次在途请求自己到点"只有原生 COM 的 `IUIAutomation2.TransactionTimeout`（默认 20 s）／`ConnectionTimeout`（默认 2 s）。
  - **实测（MCP host ＋ 只在 `WM_GETOBJECT` 上磨 400 ms 的临时慢靶）**：主线程 60.9 s 按时返回（`Unread: uia.ui`），worker 在 **64.0 s** 收手并留日志「已走 10 个节点…后收手」；这个靶约 6 s 才走一个节点，整棵树要 ~70 分钟，等于省下 ~69 分钟的压目标。
  - ⚠ **修的时候踩到一处隐蔽形状**：子节点循环的条件里带了 `!IsCancellationRequested`，所以取消是从循环**静默退出来**的——既不抛也留不下日志，还会把半棵树发布进没人读的结果里。补法是 `Walk(...)` 之后紧跟一次 `tok.ThrowIfCancellationRequested()`。**"能停"与"看得见它停了"是两件事。**
  - 同一条缺陷在 `PathPairing` 的 `FromHandle` worker 上是第二处：那里用 `gaveUp` 标志（`Volatile` 读写），主线程不等了就叫它别再发起新调用；它本来就在超时那发打 `Log.Warning`，痕迹是够的。
- **UIA 属性打包在托管路线上怎么做（2026-12-25 落地并实测）**：`TreeWalker` 的 `GetFirstChild`/`GetNextSibling` **都有收 `CacheRequest` 的重载**，导航那一发把要的属性一起带回来，之后读 `element.Cached.*` 不再跨进程——这就是 FlaUI 的 UIA2 路线，**不需要新增 COM 互操作**。⚠ 我第一发探针是拿**不带 request** 的 `GetFirstChild` ＋ `Cached` 去试的，结果抛 `Cannot request a property that is not cached`，据此写下"托管做不到打包"——**结论是错的，错在没用重载**（`CacheRequest` 上也没有 `Properties`/`Automatic` 那些成员，只有 `Add(prop)`；托管也没有 `FindAllBuildCache`）。
  - **靶上实测收益只有 8.6%**（交替六轮取中位：289.5 → 264.5 ms，抖动 5/14 ms，所以这个差是真的但小）。这与外部量到的成本模型一致：**provider 每个元素固定 0.4~0.5 ms，请求几个属性几乎不影响**（一家把整树打包做成 A/B 的项目原话），托管路线上另一家受控对比也只有 901→711 ms（+21%）。⇒ **打包不是那一刀的主体**，能砍单价的只有"少访问元素"。
  - **红线：不要用 `TreeScope.Subtree` ＋ 一次 `FindAll` 把整棵子树一次取回**（虽然托管确实支持，`Descendants`→`MaxDepth=-1`，`CachedChildren` 零往返）。一次不可取消的整树请求把"最多卡多久"整个交给 provider，而我们的 `MaxNodes` 与取消标志**在那一次调用内部全部够不着**；外部项目正是为此从整树请求回退到逐元素的（"provider 会一直建树、驱动放弃之后它还挂着"）。我们是取证工具、目标常常已经可疑，所以宁可保留"每节点一次可取消的调用"。
  - ✅ **现网已验（2026-12-27，真 4.8 活进程一发）**：缓存确实生效，判据不是"看着正常"而是 **`Anchored=16 / ViaHandle=0 / HandleFailed=0`**——这 16 条值层条目是靠缓存里的 `NativeWindowHandle` 配进 UIA 树的，provider 若整体忽略缓存请求那一格就读回 0、一条都配不上；同发另有属性读取失败 **0**、屏外 22（非全 false）、带 Name 205/253。原担心（缓存读法拿不到值时给**类型默认值**——`Name=""`／`IsOffscreen=false`／`NativeWindowHandle=0`，与"确实没有"分不开）在靶上本来也逐字段全等（139/139，含 `屏外 53`、`真名 39`、`数字 id 64`、`属性失败 0`，根窗口自身属性也没读空），现这一发把"现网 DevExpress 必须先验缓存树与逐节点树全等"这条落了地。
- **UIA 计时归因（2026-12-26 写；2026-12-27 第一次跑出数）**：整棵树的耗时拆成 顶层 `FindAll`／导航（`Safe` 里那两种 `TreeWalker` 调用）／缓存属性读／节点内其余，另加一发 `GetRuntimeId()` 的**单次往返基线**。没有这几段，"每节点 X ms"就拆不开"每次导航的往返贵"与"每个元素 provider 固定要花时间"——而这两种结论指向完全不同的改法（前者要子进程隔离，后者要裁元素）。基线探针刻意放在**整树走完之后**：它不吃超时预算，超时那一发根本走不到它，不会给已经放弃的目标再加一发。不进契约（多一个键就要两前端与靶头跟着改）；⚠ 代价是老账——MCP host 日志下限是 Information，原写 Debug 时走 host 采集看不见；**D41 已落地（2026-12-27，`9c08055`）：提级到 `Information`**（每发 uia 只出一行汇总、不进 JSON 契约）。
  - **第一次出数（2026-12-27，慢 provider，CLI `--verbose`）**：`60003 ms ＝ FindAll 70 ＋ 导航 41230（50 次，单均 **824.6 ms**）＋ 缓存属性读 **1.0 ms** ＋ 其余 18702`；同发 26 节点里 14 个带 `Name`、`AutomationId` 全出 ⇒ **打包把属性读的跨进程成本压到近零，单价全在导航往返**（与靶上"收益仅 8.6%"不矛盾：靶上导航本来就便宜，省的那点看不出来）。
  - ⚠ **但"单次往返基线"是废的**：`GetRuntimeId` 读回 **0 ms**（RuntimeId 是元素身份、UIA 自动缓存，这一发没跨进程）⇒ "每节点贵是往返还是 provider"仍未拆开，而那正是 `uia-walk-subprocess` 该不该付钱的判据（进 Todo）。
- 右键弹层在 UIA 里是独立顶层 root，不在主窗子树内，且菜单项的 `ControlType` 是 `Button` 不是 `MenuItem`；Win32 路线对弹层 0 命中。
- 工具栏/条上的按钮不是 `Control`（是组件），从控件树往下遍历永远找不到，要独立根去捞。
- **被采的 GUI 进程必须在跑消息循环**：只 `new Form` 不 `Show`、或 `Show` 了却把主线程堵在等待上，界面层就没建立——UIA 一个节点都读不到。自家靶 2026-12-25 栽过一次、2026-12-27 造慢 provider 时**又栽一次**（写成 `Thread.Sleep(Infinite)`，"慢 400 ms"实测成"永不回"）⇒ 自造带界面的靶/探针，先证明它在泵消息（UIA 读到 ≥1 节点）再谈别的测量。
- ✅ **host 互斥在"超时之后"的洞已修（D38，2026-12-27 实测）**：旧状是 `inFlight` 归主线程、60 s 放弃即放闸而 worker 还在压目标（第二发 0.1 s 被接受、重叠 1.7 s）。现闸的生命周期跟 worker 走：`UiaWalker._activeWorker` 记住在跑的 worker（claim 在 Start 前、清槽在 worker 的 `finally`，含取消/异常），Core 在旧 worker 未退时**拒绝再起第二发**（`InvalidOperationException`，直接调 Core 也不叠）；`CaptureTool` 的 `inFlight` 加第三态 **2**：超时返回时若 worker 还活着就置 2 不起放，后台等 `worker.Join()` 真退再清 0；期间新 capture 立即 `isError`（"上一发 UIA 遍历 worker 还在收手"）不排队。慢靶 `--slow-uia 1000` 实测：主线程 60.3 s 返回 partialWindows，+0.0 s／+1.0 s 两发被拒（0.00 s 返回），worker 61.54 s 收手日志后第二轮 +2.1 s 自动放行、0.07 s 成功。代价已接受：provider 真卡死则该 host 拒收直到重启——比并发叠 worker 安全。CLI `--watch` 的同一条闸见〈两发之差〉：每拍前等 worker 真退（≤30 s），等不到退 1。

## 控件的值
- 编辑器的值在私有字段 `fEditValue`（DevExpress），getter 直接返回它，无间接层；装箱的 `DateTime`/`int` 都要能解出来。
- 网格单元格的值**不在**编辑器的值里：未进编辑态就没有编辑器实例，值只在数据源那张表里。归属要顺着网格的数据源字段找——同一进程里常同时躺着多张网格表，靠"堆上按行数猜"必错。
- 行列数**别从 UIA 数**：可见行节点只是落在可视区的那部分；列分三层（数据源列 / 网格列 / 可见列），UIA 表头只是最里那层。
- **`fieldName` 这一档已撤（2026-12-24）**：读的是自家控件库一个编辑器基类接口的明面属性，而**它不是数据绑定的来源**——界面上 `DataBindings.Add("EditValue", ds, "列名")` 绑的，这个属性多半空着，报出去会被误读成"这控件绑的是这一列"。撤掉的三层：靶的假属性、`ClrLayout.Slot.FieldName` 候选名、契约键 `editors[].fieldName`；连带 `ValueState` 的 `nofield` 一档也没了（认编辑器只剩 `fEditValue` 一条判据，没有值字段的对象根本不进 `editors`）。
- 真要"这编辑器对应哪一列"，唯一正路是 **`DataBindings` 里 `PropertyName=="EditValue"` 那条的 `BindingMemberInfo.BindingField`**；Framework 与 Core 都把绑定收在 `Control` 的 PropertyStore 属性袋里，得先解那个袋子。**已落地（2026-12-27 实测）**：契约键 `editors[].bindingMember` ＋ `bindingPath`，读法在 `ClrLayout.EditValueBindingOf`。现场写法是 `edit.DataBindings.Add("EditValue", ds, "SP_NO")`（键名 2026-12-24 定）。`BindingMemberInfo` 会把路径拆开，所以**原始路径一起报**——数据源给 DataSet 时绑定常写 `Table.SP_NO`，只报解析后的列名等于把来源说假。从控件名推列名是最后一档、且是猜的，只在读不到托管对象时用（仍没用上）。这一路的四条要点：
  - **两档不同形，一路都要带 `interior` 标志**：载体 modern 是 `<Properties>k__BackingField`（引用）、4.8 是 `Control.propertyStore`（**内联结构**）；装键值对的数组 modern 走 `_values`(Dictionary)`→_entries`、4.8 直接是 `objEntries`（每条 `ObjectEntry` 有 `Value1`…）。Binding 侧 modern 是属性后备字段、4.8 是 `propertyName` ＋ `bindToObject.dataMember`→`BindingMemberInfo{dataField,dataList}`；条目下降复用现成的 `CollectionOf`（只收非空元素，不按容量数组长度数）。**这几档 2026-12-27 在真 4.8 x86 活进程上全命中**（`fields` 回显逐档带名字，`bindingmemberinfo` 如实 `(未命中)` 并自动走 `bindToObject` 那条）。
  - **身份由两端互证，不靠号码**：`PropertyStore.CreateKey()` 就是 `s_currentKey++`，号码由静态字段声明顺序决定、跨 BCL 版本必漂 ⇒ 改成"按类型找到 `ControlBindingsCollection` ＋ 让它自己的 `_control` 回认归属"（4.8 那个字段叫 `control`）。认不上归属就接着找，**宁可报"没解出来"也不把兄弟控件的列名报给这个编辑器**。三态靠 `_meta.values.bindingBagsUnread` 分死（为 0 时缺席才＝确实没绑）；反面靶形（绑 `Text`）专抓"从袋里随便捞一条报出去"。
  - **Name 已由 D40 兑现；关窗标题那半被实测否掉（2026-12-27）**：按 key 对号读 `Control.Name` 走通——号码取**目标进程自己的**静态 key 字段（modern `s_namePropertyProperty`、4.8 `PropName`，不写死），且**域跟着控件自己的类型走**（`Control.Module.AppDomain`；静态字段按 AppDomain 各存一份，多域进程里两个域的 key 号码可以不同，拿错域的号码最坏会撞中另一个字符串属性＝静默读错——所以缓存按槽位存但带「读时的域」，域变了重读；类型问不出域才退运行时首域并留一句 Debug 说明这一步是猜的。多域未实测：仓库里没有两域靶）；modern 袋：`_values`(Dictionary<int,Value>)→`_entries`(Entry[]：`hashCode`/`key`/`value`)→`value._object`，**合法条目 key 可为 0**（靶主窗体 Name 就在 key 0），删过的条目 `hashCode<0` 跳过、只看 `_count` 以内；4.8 袋：`propertyStore`(内联结构)→`objEntries`(ObjectEntry.Key Int16／Value1 Object)。取不到／结构不符→path 该段退类型全名，**不报空串**。实测 net10：`fields.bagnamekey=["s_namePropertyProperty"]`、`bagdictcount/bagdictentryhash/bagdictentrykey/bagdictentryvalue/bagvalueobject` 全命中，`path` 见〈输出契约〉。**4.8 活进程也已兑现（2026-12-27，现网真 4.8 一发）**：`fields.bagnamekey=["PropName"]`、`ctlbag=["propertyStore"]`、`bagobjentries`／`bagobjkey`／`bagobjvalue` 全命中，`bagvalues` 与 `ctlname` 如实 `(未命中)`；更硬的一条：**15 个「无站点、段名来自属性袋」的控件，其 Name 与 UIA 的 `AutomationId` 逐条全等、0 处不一致**（WinForms 的 `AutomationId` 就是 `Control.Name`）⇒ 用第二个独立来源证实按 key 对号没拿错条目。⚠ 关窗标题不在袋里（袋里无文本条目、无 text 静态 key，见〈窗体归属与标题〉）；多域 AppDomain 仍无靶未测。
- 控件的设计期名不等于它绑定的字段名，两者可以完全不同；靠名字推字段只适用于按约定命名的界面。
- UIA 侧也能取值（元素暴露 Value pattern），但**那是显示文本**：实测日期格 UIA 回读带 12:00，托管值是 00:00。读值以托管为准；写值只能走 UIA。
- 窗口文本不是值的来源： DevExpress 的编辑器基本不走 `WM_GETTEXT`。
- **真名 ↔ 托管值的连接键是 HWND**：UIA 节点的 `NativeHwnd` 与从 `Control` 挖出的句柄一跳相等（实测多组全等）。配不上不等于读错——未激活页里的控件根本不进 UIA 树。

## 值层（2026-12-24 落地并实测）
- **一次堆枚举够拿三样**（编辑器、网格连同它的数据源地址、DataRow 按 `_table` 归组）。旧探针跑两趟堆是"先按表名筛表"逼出来的假需求——按地址归组不要求表先被扫到。
- **网格的数据源就是 `DataSource`，但它在哪儿要看框架**：DevExpress 的挂在 `GridControl` 上（`GridView` 是组件不是 Control，从 Control 派生对象里根本扫不到它）；WinForms 的 `DataGridView` 在 modern .NET 把字段藏进包装对象，net10 实测是 `<DataConnection>k__BackingField` → `<DataSource>k__BackingField`。ClrMD 调不了属性，只能读支撑字段，所以这两条路都得留。
- **空单元格有两副面孔**：引用类型列（string/object）看数组元素本身是不是 null／`DBNull`；值类型列（int/decimal/DateTime/bool）在数组里存的是**默认值**，真空值记在 `DataStorage._dbNullBits` 那张位图上。漏读位图会把 NULL 报成 `0`——等于凭空造一个数。
- **位图本体的字宽跨框架不同**：net10 是 `BitArray._array:Byte[]`（8 位一字），4.8 是 `m_array:Int32[]`（32 位一字）。按**数组元素类型**决定位移量，不按框架版本猜。
- **modern .NET 的 `Control.Name` 不是明面字段**（net10 实测 Control 链上只有 `<Properties>k__BackingField`，Name 收在属性袋里）——**2026-12-27 D40 起从属性袋按 key 对号读**（见上一条），设计期站点名仍优先，运行时创建的控件名走 UIA 节点的 `AutomationId` 也仍可（按 HWND 一跳配上即可）。
- **三棵树的句柄形态不统一**：Win32 的 `UiNode.Hwnd` 是 `"0x…" **字符串**，UIA 的 `NativeHwnd` 与值层的 `EditorInfo.Hwnd` 是**整数**。配对时要换算，别以为配不上。（沿用既有契约，没为值层去改 Win32 那侧。）
- **没解的类型显式说，不静默给空**：Guid 一类没有专用 storage 的列落到 `ObjectStorage`，值标 `«不会解»` 并进该表的 `Unread`；`«不会解»`／`«没读到»` 是工具自述的记号，与任何业务值都长得不一样，所以永远不会被误读成一个真值。
- **只报有网格指向的表**：真实进程堆上躺着几十张查表源/缓存表（实测 43 张候选表里只有几张是界面的），全打出来会淹掉结果；它们的总数进 `_meta.values.tablesSeen`，细节不出。
- **排序键必须是全序（2026-12-27 现网抓到、已修在 `ValueReader`）**：同一条现网进程连采两发，值层集合相同、**顺序不同**——「值层可复现」那条 MUST 在现网根本不成立。根因：`editors` 原键只有 `Hwnd→SiteName→ValueType→Value` 四级，29 条里 **11 条**四级全并列（Hwnd=0＋无站点＋值 null，正是「运行时创建、句柄没建、各绑不同列」那批），真正不同的 `Type`／`Path`／`BindingMember` 一个都不在键里；`List.Sort` 不稳定，谁在前跟着堆枚举顺序走，GC 一动就漂；**超 2000 截断时「留下哪一批」也跟着漂**。修法：补到 `ValueState→Path→Type→BindingMember→BindingPath→ValueNote`（复核再补最后两键，覆盖排序时点**全部出网字段**；只到 BindingMember 仍会给「列名同、来源表不同」留并列）。A/B 在同一现网进程：改前两发同口径不等 → 改后**逐字节相等**。⚠ **靶永远抓不到**：靶那 7 条、连 `--many 2050` 造的 2050 条恰好每条值都不同、键碰巧唯一——同类 MUST 不能只在「键碰巧唯一」处证明。复核顺手把同族并列键补齐（`grids` 补 `OwnerTitle`/`Type`、`TableOwner` 补全 6 字段、`treeViews` 补计数字段/`NodeTypes`/`Texts`）；`forms` 的 `Type→Hwnd→SiteName→Text` 本就覆盖其全部 4 个字段（现网 2 组并列是全等，换序不可见）。
- **值层共六道闸，2026-12-25 全部首次跑到顶**：编辑器 2000（仓库靶 `--many 2050`）、表 40（临时靶 49→40）、列 300（320 列）、每表行 200（250 行）、窗体 60（仓库靶 `--many-forms 65`）、树 40 棵／每树 text 200 条（临时靶 46 棵／250 条）。超了写进 `Warnings` 与 `_meta.values.truncated`，不静默截；`RowCount` **不被截断骗小**（250 行的表照样报 250，只是 `Rows` 只给 200 条）——这两件事分开报是对的，别为了"看着一致"把 RowCount 也改成 200。后四道的形状在**仓库外的临时靶**上，仓库靶不覆盖，按 D5 也不为分支可测去改仓库靶形（⇒ 这四条不可复跑，只能照 `progress.md` 同日节重造形状）。
- **值层在线程那一趟的同一份快照上跑**，不额外挂起目标；位数不匹配时跟线程一起跳，`_meta.unread` 记 `values.editors`／`values.tables`（实测 x86 产物打 x64 靶：exit 4、无裸栈、窗口树照常）。
- **读取档命中必须回显**：`_meta.values.fields` 给出每个槽位实际用的字段名，找过而没命中的标 `(未命中)`；靶上实测 20 个被查槽位里 19 个命中、`ctlhandledirect` 记 `(未命中)`（net10 走 `_window` 包装形态，预期如此）。判错档会静默出歪数据，所以这块跟着结果走，不能只在日志里说。
- **`fields` 是"槽位 → 字段名数组"**（去重、Ordinal 排序）：同一槽位在不同类型上可以各命中一档——靶上同时放 DevExpress 形状的网格（直读 `dataSource`）与 `DataGridView`（`<DataSource>k__BackingField`），`gridsource` 就该出两个名字；只留一个等于把另一条档说假。没用上的槽位不出现，找过而一个都没命中的是 `["(未命中)"]`。
- **编辑器是"收齐 → 排序 → 再截"**：截断若发生在堆枚举里（先到先留 2000），同一进程两发会各留一半，`--watch` 的 diff 凭空多出删增。靶上 `--many 2050` 实测：识别 **2057**（2050 ＋ 默认 7 个编辑器，含 2026-12-27 ⑭ 那三条绑定形；⑭ 之前是 2054）、报出 2000、两发序列全等，`truncated` 与 `Warnings` 都带总数。
- **靶子里冒充第三方类型不能用 `file` 修饰**：`file class` 会被编译器改名（同一个靶里的 `FakeEdit` 运行时全名是 `<Program>F14…__FakeEdit`），而值层认网格靠的正是"全名等于 `DevExpress.XtraGrid.GridControl`"，加了 `file` 就永远匹配不上。
- **`--values` 在 dump 上没加闸也没测**：ClrMD 读堆这条路 dump 本来就给得了（见〈三条采集路〉表），所以刻意不拦，留给 `read-from-dump` 那一发实测；届时注意 dump 里没有活界面树，HWND 配对这一跳给不了。
- **.NET Framework 4.8 这一档已在现网活进程上整体复核过**（2026-12-24，此前只有旧记录）：`text`／`dbNullBits`／`m_array`(int[])／`window`＋`handle`／`parent`／`site`／`dataSource`／`dataMember`／`fEditValue`／`newRecord`／`_table`／`columnCollection`／`_list`／`_items`／`tableName`／`values`／`_columnName`／`_storage` **全部命中并回显**，唯一未命中的是 `ctlhandledirect`（4.8 不走 `windowHandle` 那代，符合预期）。装箱枚举仍只给底层整数（成员名要读枚举元数据）。
- **两处"提前 return 让槽位不进 `fields`"的静默（只报告，未修）**：① `SiteOf` 在 `site` 字段值为 null 时直接返回，`sitename` 这一档因此永远不出现在 `fields` 里——换一代 BCL 把站点字段改了名，这里不会响（现网 95 个编辑器的 `site` 全为 null，因为那些控件是运行时手工创建、没有站点，与工具无关）；② `MarkMisses` 只覆盖被 `Find` 过的槽位，所以任何"没走到 `Find`"的分支都是同类盲点。判据：**新加读取档时，若某条路径可能不经过 `Find`，要么显式记进 `_looked`，要么在注释里写死为什么不必**。
- **ADO 那几类现在是"认派生类"，判型口径收在 `ClrLayout.AdoOf` 一处（2026-12-25 落地）**。原先按类型全名精确比，判点 **6 处**，用命令钉（行号会漂，别抄行号）：`grep -n 'AdoOf\|ado\.' src/WinShutter.Core/ValueReader.cs src/WinShutter.Core/DataSourceResolver.cs`（命中 2 个调用点 ＋ 6 处标记使用；ADO 全名字面量现在只存在于 `ClrLayout.cs` 那四个常量里）
（旧：这条给的是 grep 全名的命令，`typed-dataset-derive` 落地后它**零命中**，2026-12-25 换成上面这条）—— 表侧 3（`ValueReader` 那趟堆枚举里认表、`DataSourceResolver.HasTable`、`Classify` 认 `dataTable`）＋ 行侧 1（`ValueReader` 认 `DataRow`，`records` 归组与 `rowCount` 的唯一来源）＋ `Classify` 的 `dataView`、`dataSetTable` 各 1。typed DataSet 的派生表／派生行／派生 `DataSet`（`Xxx+DetailsDataTable`、`Xxx` 本体）四处全绕不开；**控件直接绑 typed DataSet 本体**（`dataSource = typedDs` ＋ `dataMember`，经典写法）撞的就是 `dataSetTable` 那一处。（旧：本条原写"四处判点"并把后果一口断定为"`records` 归不了组 ⇒ `rowCount` 报 0"，2026-12-25 读源码复核改判：判点是 6 处，而假 0 是**半改之后**的形状，见下一条）
- **⚠ 改这一刀的顺序是硬约束：表侧与行侧必须同批改**。认了派生表而行侧仍认不出派生行，`records` 就归不上组，`rowCount` 报 **0 而表确实进了结果**——那才是"长得像确实是空表"。今天的结局**已实测钉死**（2026-12-25，仓库外临时靶：派生表直绑 ＋ 派生 DataSet 直绑＋DataMember，各配一个全名等于 `DevExpress.XtraGrid.GridControl` 的假网格）：两条都报 `unresolved`，note 是「不是 DataTable/DataView/DataSet/Type，也没读出条数」；`TablesSeen` 连计都不计派生表，`RowsSeen` 只数裸表的行 ⇒ **今天不是假 0，是"看不见"**。我从代码推的"可能顺到列集合、把列数当条数报成 `objectList`"**没发生**——DataTable 的列集合字段是 `_columnCollection`，不在 `ColList` 候选名里，`CountOf` 四步全落空返回 -1。（旧：本条原写"还没实测，两种都可能"，2026-12-25 实测后改成一种）
  - **落地后的样子（同日）**：六处判点全走 `AdoOf`，靶补了 `DerivedTable`/`DerivedRow`/`DerivedDataSet`/`DerivedDataView` 四个形状**与一个反面**——`NotDataTable`（名字里带 DataTable、其实不派生）必须仍然 `unresolved`，专抓"图省事改成 `tn.Contains("DataTable")`"那种拿像的名字当判据的假正例。靶基线随之 28/12/15 → **32/14/16**，`TablesSeen 15→17`、`RowsSeen 28→34`（6 条派生行归上来了）、`valueItems 21→22`、`NoHandle 9→10`。同日做「归属按控件各带一份」时靶又加了一个共表控件（`gridShared`）⇒ **33/14/16**（出表数不变，因为共用的是已有那张表），`TablesSeen 17`/`RowsSeen 34`/`ValueItems 22`/`NoHandle 10` 都不动。
  - **为什么不设"名字含 DataTable/Row 就预选"的便宜**：`AdoOf` 一次问四个、按类型名缓存，整堆扫下来代价可以接受；而名字预筛会把"用户自己起的派生类名不含 DataTable"这种情况**静默漏掉**——正是本仓库反复栽的那类假阴性。（缓存 key 不拼串：`DerivesFrom` 每次要 `leaf + "|" + base` 拼一个 key，整堆每个对象问四次看得出来，所以四个标记一次算完。）

### 通用数据源解析（2026-12-24 落地；net10 靶 + 现网 .NET Framework 4.8 活进程两边都实测过）
- **别假设「控件的 DataSource 就是 DataTable」**。同一条链上实测到的形状：DataTable 直达、DataView（包着 DataTable）、DataSet＋DataMember、`BindingList<T>`、`List<T>`、以及 DX 的懒物化包装。解析按序尝试、命中即停，并把**走过的路径**交出去（`tables[].via`，如 `dataSource→tables[明细B]`、`…→table`、`dataConnection→dataSource`）。
- **DataGridView 在 modern .NET 要两跳**（`dataConnection` 包装对象里才是 `dataSource`），DevExpress 的网格一跳直达。靶里两种同时在场，所以 `gridsource` 实测出两个命中名。
- **DataView 的 RowFilter 让「行数」变成两件事**：DataTable 里是全量，界面上只是过滤后的子集。读到 DataView 必须写进 `tables[].notes` 并带上 `sort` 文本，否则行数会被当成"界面上有几行"。
- **四种「看着空、其实不是空」各有名字**（进 `_meta.values.gridNotes`，绝不报成 0 行）：`nullListSource`（控制器在、行集合为空。**2026-12-25 降格**：旧措辞是"listSource 与 currencyManager 同时为空＝BindingContext 缺失"，而现网 DX 那一发的 `currencymanager` 是 `(未命中)`——那是**没读到**，不能当**确认为空**；现在分三态：字段档没有＝只说"没能据此判断 BindingContext"，字段在而值为空＝才说 BindingContext 缺失，字段在有值＝说"可能是真没数据"）、`lazyList`（DX 的包装列表没被随机访问过，本体是 null）、`typeSource`（数据源是个 Type，源侧会现造一个空 `List<T>`，是货真价实的假空表）、`objectList`（自定义对象列表：有行、报得出条数，但「列」不是堆上现成的表；2026-12-25 起也涵盖**控件自有的条目集合**——手工 Add 的下拉框项、ListView 的项、TreeList 的节点）。另有两种**兜底**同样进这一根、同样不报成 0 行：`unresolved`（连形状都没认出来，原因在 note）与 `tableNotScanned`（解到了一个表对象，但它的地址不在本趟堆枚举扫到的 `DataTable` 里——自相矛盾的形状也得有自己的名字，否则 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 这条判据不成立）。
- **`ds.Tables["写错的名字"]` 返回 null 且不抛异常**——「DataMember 打错」与「表本来就空」在源侧完全一样，只能由工具把现有表名摊出来让人判。
- **Framework 与 modern .NET 的 ADO/BCL 私有字段名，两档都实测过了**（此前 Framework 只有旧记录）：4.8＝`dbNullBits` / `m_array`(int[]) / `newRecord` / `values` / `tableName` / `tables`；net10＝`_dbNullBits` / `_array`(Byte[]) / `_newRecord` / `_values` / `_tableName` / `_tableCollection`。位图字宽按数组元素类型定（32 位一字 vs 8 位一字），这条两边都成立。
- **DevExpress 侧实测**：4.8 活进程里 `DataControllerBase.listSource:IList`、`BaseGridController.dataSource`/`dataMember`、`CurrencyDataController.bindingContext`/`currencyManager`、视图上的 `dataController` 都在，类链与 2026.x 源码一致；源码里列表框（ListBox 家族）与网格共用同一个控制器基类，所以 ComboBox/ListBox 走同一条路。但这些名字**只在这两个版本上证过**（一个源码树 + 一台活进程），换版本仍以 `fields` 的命中回显为准，别把它当唯一档写死。
- **钉第三方控件的私有字段名不一定要挂活进程**：程序集元数据里就有——PEReader 直读 TypeDef＋FieldDef（含 private），不加载程序集、不解析依赖、目标进程零打扰，Framework 与 NetCore 两份并排读还能直接看出两档差异。本批 `mainView`/`nodes`/`nodesCore`/`_entries`/`_innerList` 全这么钉的（`FieldProbe` 只在活进程复核到 net10 这一档）。**2026-12-26 起这一件在仓库里有实现：`test/MetaProbe/`** ——当初那发原件已不在盘上（全盘只剩文档提到它），所以是按本条记的规格**重写**的，不是搬回来的；用法与两条路的分工写在 `test/README.md`。⚠ **元数据只证明"字段在、叫什么"，不证明"这一刻它装着什么"**：`_listViewItems` 字段在而值为空（12 项照样空）就是元数据看不出来的那一半——所以 `fields` 命中回显与靶实测两样都不能省。
- **`fields` 现在能证伪了**：找过而没命中的槽位显式给 `["(未命中)"]`（4.8 那一发只有 `ctlhandledirect` 与 `listsize` 未命中，都符合预期），没用上的槽位不出现。上一轮「19 个槽位全命中」这句话本身为真，却被当成了 miss 路径也在工作——自述机制必须正反两条都验。
- **现网那一发的实测口径**：控件 400、编辑器 69（读到值 45）、网格 5 → 3 张表解析成功（含 4×65 的表身与一张 737 行的查表源）、2 个报 `objectList`（其一是 `BindingList<T>`）。这些数字只属于那一次那一版，不当基线。

### 通用解析层：四条缺口已接（2026-12-25，net10 靶实测；4.8 一次没跑）
- **控件入口从 2 类网格扩到 6 类数据承载控件**：DX GridControl／BaseListBoxControl／TreeList ＋ DataGridView／ListControl（ComboBox、ListBox、CheckedListBox 的共同基类）／ListView。全部同一条 `DataSourceResolver`——**控件类型只决定从哪一栏进，不决定解析规则**，所以没有为任何一种控件加特例分支（这条是判"接线算不算做完"的依据，不是风格偏好）。
- **`mainView` 那一跳是真的**（缺口①）：程序集元数据钉出 `GridControl.mainView:BaseView`、`defaultView:BaseView`，而 `dataController` 声明在 `BaseView` 上——所以控制器回退的载体必须是 **自己 → 主视图** 两档。靶 `gridMainView` 的 `dataSource` 留空、行只在 `mainView→dataController→listSource` 上，实测出表；反例 `gridNoRows` 报 `nullListSource`。
- **`BindingSource` 解包按 `dataSource`→`_innerList` 两档跳**（缺口②）：DataMember 在控件那一侧为空时从中间人身上采用；能连跳两层（BS 套 BS）。**没绑东西的 BindingSource 自己就带一个空 `_innerList`**——"没绑"与"绑了个空列表"在堆上长得一样，工具不分辨这两种成因，只保证不报成"表是空的"。
- **自有条目集合是列表控件的主路**（缺口③）：不绑数据源的行躺在 `_itemsCollection`(现代)/`itemsCollection`(4.8)、`_listViewItems`(现代)/`listItemsArray`(4.8)、DX `nodes`→`nodesCore`；TreeList 与 ComboBox 共用 `CollectionOf` 那条下降路。**条数优先看控件自带的 `_itemCount`/`itemCount`**（见下条坑）。
- **计数不再借列上限**（缺口④）：`CountOf` 返回 `(Count, Exact)`，四步是 数组长度 → 计数字段 → 往集合本体降一层再走前两步 → 才逐个元素数；只有第四步会到顶，到顶报 **「≥1000」而不是 1000**。305 条的下拉框实测报 305（旧写法报 300）。⚠ 「≥N」这一档**只有代码没有靶**——真实形状都能降到计数字段，造一个只能逐个数到 1000 的形状等于为分支可测而造假形状。
- **两个"字段名像、语义不是"的实测坑（都已在代码注释里点名）**：
  - ListBox 的 `_itemsCount` 名字像条数，**4 条项读回 0**（是"排版后可见项数"那一类，具体是哪一档没查证）→ 已从 `OwnCount` 候选里撤掉。这是"取错字段名是静默失败"的反向版本：**取到一个像的字段名，会造出一个可信的假 0**。
  - ListView 的条数只在 `_itemCount` 上，集合字段 `_listViewItems` 实测为空（12 项照样空）→ `OwnCount` 排在集合本体之前。靶做成"12 项塞 20px 高的框"，报 12 才证明读的是总条数而不是可见项数。
- **现网 .NET Framework 4.8 实测（2026-12-25 两发）**：`ownitems=["itemsCollection"]` **命中**——4.8 就是裸名那一档，net10 是 `_itemsCollection`，两档各自钉过一次了。另外 `owncount`／`mainview`／`datacontroller` 都是显式 `["(未命中)"]`：现网那批网格类（自家控件库的网格）**压根没有** DX 的 `mainView`/`dataController` 这一串，靠 `dataSource` 直连就解出来 —— 所以缺口①那条「经主视图回退」对它们是**不适用**（不是字段名错，是这条链在这个形状上不存在），只有标准 DX GridControl 且 `dataSource` 空/异形时才用得上。同发还实测到一条精确计数：ComboBox 绑自家组件库的一个枚举数组 → `objectList` 读到 5 条（数组长度那条计数路在 4.8 也对，且没借列上限）。
- **现网 4.8 第二发（同目标换了画面，2026-12-25）补上的命中**：`ownitems=["itemsCollection","listItemsArray"]`、`owncount=["itemCount"]` —— 挂着的三档里 **`listItemsArray` 与 `itemCount` 都命中了**，而且 `itemCount` 给的是真值（一个 ListView 按它读到 3 条，UIA `AutomationId` 也配上了）。`datacontroller=["dataAdapter"]`、`listsource=["listSource"]` **同发命中** ⇒ DX 列表框那条控制器链在现网 4.8 是真走通的，不是只有 25.2 元数据。`mainview` 仍然 `(未命中)`（现网那批网格 `dataSource` 直连，用不到主视图那一跳）。
  - ⚠ **TreeList／BaseListBoxControl 现网堆上零实例**（FieldProbe 扫 54 万对象，连类型名含 TreeList 的都没有）⇒ `nodes`→`nodesCore` 那两档**没机会验**，DX 树形控件要到打开弹层那一刻才被创建；同类"验不到"的原因值得记一笔：**不是字段名错，是那类控件此刻根本不在堆上**
  - ✅ **`currencymanager` 定位结案（2026-12-27，现网真 4.8 活进程 `test/FieldProbe` 钉出）**：装的那版 DX 就把该字段声明在控制器类型自身上（旁边是 `bindingContext`／`listSource`），**名字正是候选名单第一条 `currencyManager`**——2026-12-25 那发 `(未命中)` 是链上类型取错了层级（`Find` 现在传控制器类型，层级对），**不用补候选名**，`DataSourceResolver` 里那条 `todo(claude)` 已销。原注记（那条 `nullListSource` 是从 DX 的一个视图类报出来的，`currencyManager` 不在候选名里 ⇒ 少一档；2026-12-25 降格措辞）保留为历史。
  - ⚠ **`ctlname` 两档都 `(未命中)`——我原先"4.8 有明面 nameValue 字段"的假设是错的**。两档的 `Control.Name` 都不在明面字段上（`fields.ctlname` 两档都 `(未命中)` 仍是自证）。**D40（2026-12-27 起）已从属性袋按 key 对号读出来**：`fields.bagnamekey` 命中 modern `s_namePropertyProperty` / 4.8 `PropName`，于是设了 Name 的控件 `path` 段名出真名（靶 `对照窗体/panel1/editA/`、`editBound`→`对照窗体/editBound/`）；没设 Name 的（comboPath）仍退类型全名。`read-binding-member` 的解袋因此不再是"modern .NET 专属"，是两档都要。
  - **回溯键的现网实数**：UIA 节点 323，值层条目 94 —— **配到 26、没句柄回溯不了 68**，`Ambiguous=0`、`DuplicatePaths=0`、`DuplicateIds=0`。⇒ "只靠 AutomationId 一条串"在这屏成立，但**代价是只覆盖 26/94**：没原生句柄的控件（这屏 68 条，多是没建句柄的编辑器）压根不在 UIA 树里。两发的 UIA 树本身逐字节全等（这屏静止，靶上那个 117↔118 的漂没复现）。
- **2026-12-25 现网 4.8 又多采了几发（同目标、目标不需提权、dac 自动拿到、全 exit 0）**，几条现场账值得单独记：
  - ✅ **原生树在 4.8 现场"命中了却读错"这一案已结（2026-12-26，两个因都在，都不是字段名）**：那一发 `fields.treeviewroot`／`treenodetext` 都显示命中，可 `topLevelNodes=0`、text 全空串。真因三条叠在一起：
    ① 值层分组那道 `tn.Contains("TreeNode")` **预筛把整批派生节点丢掉**（现场那棵树的派生节点类，全名里没有 "TreeNode" 这一串——只有命名空间那段是 TreeView）；
    ② 留下来的恰好是同一棵树下**条数几乎相同的空文本普通 `TreeNode`**（现场交叉确认：那是应用为让节点初始就画出"＋"号塞的**占位子节点**，不是复制品、不是包装树、也不是泄漏），于是"看见了节点、文本却都是空"；
    ③ 再加 `TreeView` 的派生类自己声明一个**私有 `root`** 遮蔽基类同名字段（4.8 里基类那个确实就叫 `root`，MetaProbe 在系统程序集钉过；modern 叫 `_root`——**同名才咬得住**）。
    **修法三件**：分组只按 `DerivesFrom`；树那四个槽位（root／owner／parent／text）改走 `ClrLayout.FindDeclaredOn`，只在声明类型那一层取字段；`treeViews[].nodeTypes` 加"按类型的节点账"。靶形 `--custom-tree` 的 A/B/C 三棵分别钉这三件事（靶头 ⑬）。
    ⚠ 我自己在这案上错过两次，都记着：先推"`_root` 认不出 → 退 `parent==0` → `Texts` 混进虚拟根"（现场否掉），后拿旧构建的数字反推"遮蔽没咬到"（也否掉——遮蔽是真的）。**错位有三个源头时，任何反推出来的成因都只值一次实测。**
  - **UIA 在现网的单价与构成**：280 个节点 13 s（≈**46 ms/节点**），占整发 89%；同一目标不带 `--uia` 只用 1.5 s。节点里约 **56%** 是菜单项／面板／表头／文本／分隔条这类低信息或纯结构噪声 ⇒ 这是"属性打包还是裁节点"那条待办的现场依据；⚠ 仍未**分项计时**证实构成（`uia-perf-attribution` 没做，46 ms 与靶上 74 ms 也说明单价随界面热闹程度浮动，不是常数）。
  - **表身份在现网比靶上更缺**：9 张表里 **8 张 `TableName` 是空串**，只有 1 张能凭 owner 链精确落回可见界面；其余的链断在关窗时被清掉的 `parent`（这是设计，不是故障），另有 1 张只剩一个树形控件当 owner。⇒ `table-column-fingerprint`（含"多网格共一张表时 owner 只取第一个"）由现场证据抬到第二位。
  - **锚定比例是常态，不是这次采坏了**：95 条值层条目里 69 条没原生句柄、能配上 UIA 的 26 条；86 个编辑器 61 个没句柄。⇒ 别把"大部分条目回溯不了"读成 bug；要继续提比例，当时列的两条正路里 `read-binding-member`（解 PropertyStore）2026-12-27 已建成，只剩 LookUpEdit 家族那类"数据源挂在 repository item、压根不是 Control"的形状。
  - **`--referrers` 的"0 条链"两种读法在现网出现了**：3 个实例全 0 链且 `rootsSwept=true` ⇒ 按口径只能读成"从这次枚举到的根到不了"，**不能**读成"没引用"或"没泄漏"；要分"等回收"与"真没根"仍然得一发独立证据（`typeperf` 看 CLR Gen 2 collections 是否增长）。
- **还剩的缺口**：①`entries`（ListBox 的 `ItemArray` 本体那档）**仍未在 4.8 命中过**——这屏没有未绑定的原生 ListBox；要验得等一个用它们的界面，或 `TreeListLookUpEdit` 展开后下拉宿主里那棵真 TreeList；②DX 列表框的自有条目（`items`→`ListBoxItemCollection.list`）net10 有假类靶，4.8 真形状（`CollectionBase` 的本体字段名）仍未经活进程验证；③现网两个未绑定 ComboBox 报「读到 0 条」，按代码语义就是"界面确实空着"，但**没在界面上核过**——下次采之前请人看一眼那两处下拉框；④`gridNotes` 长度实测：现网两发分别 **0 条与 3 条**，之前担心的"接进 ListControl 后注记淹屏"**不成立，限流不加**；⑤LookUpEdit 家族的数据源挂在 repository item 上（不是 Control），仍不在本档——现网这一个界面就有十几个这类编辑器，这是下一个最值钱的缺口。
- **未解析的数据控件现在能指认了（2026-12-25）**——原先的毛病是：`gridNotes` 是自由文本行，只有类型名＋站点名。现网运行时创建的 ComboBox 没有站点 ⇒ 三条注记前缀全同，其中两条「读到 0 条」**逐字节相同**，既分不出彼此也对不回界面（值层的身份口径本来靠 Hwnd，`editors[]` 带、注记不带）。**靶上我给这些控件都挂了站点名，正好把这件事盖住了**——靶形必须留一个"运行时创建、无站点"的才测得出来。修法已实施：`_meta.values.unresolved[]` 结构化（Type／SiteName／**Hwnd**／**Path**／Kind／Via／Note），`gridNotes` 降级成它的**文本视图**（同一根生成，永不漂移），判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)`；靶补了 `对照窗体/pnlSited/System.Windows.Forms.ComboBox/` 这种"容器有站点、控件没有"的形状。**剩下的是互校那一半**（见〈输出契约〉双 Path）。

### 界面上的树：原生 TreeView（2026-12-25 接入，net10 靶实测）
- **原生 `System.Windows.Forms.TreeView` 的节点不是表**——没有列、也不是 `DataTable`，所以另走 `_meta.values.treeViews` 一根：不进 `tables[]`、不进 `unresolved[]`、不计入 `GridsFound`。塞进 unresolved 等于假报"这里本该有一张表"，还会让 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 背一件它不该背的事。
- **读法照抄本仓 `DataRow` 那一套**：`TreeNode` 不是 Control（是 Component），只能堆上枚举、按"这节点属于哪棵树"归组（net10 实测 `_treeView`）；归组不要求树先被扫到，所以仍然一趟堆。
- ⚠ **现代 WinForms 每棵 `TreeView` 底下垫一个内部虚拟根**（FieldProbe 实测：`TreeView._root` 指着它，`TreeNodeCollection._owner` 同指一个对象）。它是**普通 `TreeNode`，按类型名筛不掉**——本轮第一发就是按 `+CollectionNode` 猜，结果 `treeNodesInternal=0`、每棵树多半一个节点、`topLevelNodes` 从 3 掉成 1。判法只能按 `_root` 的地址扣，扣掉的进 `TreeNodesInternal` 参与等式，不静默丢。
- **顶层判据两档不同**：modern 是 `parent == _root`；4.8 应是 `parent == 0`（`TreeViewRoot` 那档对不上时自动退这条，并在 `note` 里明说"这样会把顶层数压成 1"）。
- ⚠ **`root` 认不出来时（4.8 那一档），退的不止顶层判据**：扣内部根与剔虚拟根的文本都以 `root != 0` 为前提，所以那条路上 `NodesOnHeap` 不扣虚拟根、`Texts` 也可能混进虚拟根那一条。等式不破（两边都没扣，同一域），而那条 note 原本只说 `topLevelNodes` 不可信、没说 `Texts` 里可能多一条 ⇒ **2026-12-25 已把这句话补进 note**（读代码读出来的形状，net10 靶因 `_root` 命中走不到，只有 4.8 那一发才会；所以这条仍是**未实测**，兑现要等现网）。
- ⚠ **省代价的预筛不能当判据**（2026-12-26 现场，代价是三千多条真节点整批漏读）：`tn.Contains("TreeNode")` 这种"按名字先筛一刀"只能用于"明显无关的类型就别去走基类链"，**绝不能替代 `DerivesFrom`**。它最阴的地方是撞数——现场被漏掉的真节点与留下来的占位节点条数只差 1，`nodesOnHeap` 看起来完全正常。⇒ 凡按名字预筛的地方，都要配一条"按类型/来源的账"（这次就是 `treeViews[].nodeTypes`），否则漏读在数字上不存在。
- ⚠ **派生类可以和 BCL 的 private 字段同名，而且不报 CS0108**（2026-12-26 现场+靶实测）：基类字段是 private 时，派生类再声明一个同名字段编译器不告警，而 ClrMD 沿类型链两层都枚举得到——"先派生后基类、命中即返回"就会拿到派生那个。现场两个 `root` 的地址不同（一个是 WinForms 隐藏根、一个是应用自己的顶层节点），拿错之后 `treeNodesInternal` 多 1、`topLevelNodes` 数成"真顶层的孩子"那一层、最上面那条文本消失，而 `fields` 回显仍是"命中"。⇒ **凡语义属于 BCL 那一层的槽位一律走 `ClrLayout.FindDeclaredOn`**（只在声明类型那一层取；声明层读不出就当没认出来，绝不退回派生层的同名字段）。
- 那条 4.8 note 的措辞已改（2026-12-26）：不再写"多半是虚拟根那一档换了名"——那是被现场否掉的猜测；现在只报事实（"没有一个节点的 parent 等于 root 那一档读到的地址"）并把人指向 `nodeTypes`。
- **判据等式**：`sum(treeViews[].NodesOnHeap) + TreeNodesUnowned + TreeNodesInternal == TreeNodesSeen`（靶实测 **5 + 1 + 2 == 8**；`+1` 是那个 `new` 出来没 `Add` 的游离节点）。
- ⚠ **等式只在"树没被截"时同域**（2026-12-25 实测；现在有仓库靶 `CtlTarget.exe --gates` 可复跑，期望写死在靶头 ⑩）：那一发 41 棵树被 `MaxTreeViews=40` 截过之后，报出的 40 棵 `NodesOnHeap` 之和 288 ＋ `TreeNodesInternal` 41 ＋ `TreeNodesUnowned` 1 ＝ **330 ≠ `TreeNodesSeen` 335**。原因是两边不同域：内部根按**全部**树累计（这是对的），`NodesOnHeap` 却只覆盖报出的那些棵（差的 5 个节点就在被截掉的那 1 棵里）。要闭合就得再加一个"全部树的 `NodesOnHeap` 合计"，现在只有 `truncated` 里那句"TreeView 扫到 41 棵，排序后只报前 40 棵"。⇒ **判据等式在截短发上不能当回归用**，先确认那发没被截。（更早的临时靶 46 棵→40、`80+46+0 ≠ 386` 是同一个形状，现已被仓库靶 `--gates` 取代。）
- **`NodesOnHeap` 是下限不是全量**：未 Databind 的绑定层与 `VirtualMode` 下的子节点压根没有 `TreeNode` 实例（虚拟模式只有 `VirtualTreeNode`）。"比界面上的少"是设计，不是漏读。
- **节点文本也是四态**（`TreeNodeText`，net10 实测 `_text`）：字段档没有＝读不出（计入差额、写进 `note`）；字段在而值为 null＝这个节点确实没有文本 → **空串**；**空集合＝这棵树确实没有节点**（靶 `treeEmpty` 正是这个形状）；**字段缺席只表示 text 这一档一个都没认出来**。本轮第一发把空树写成了字段缺席，等于又把"读了没有"和"没去读"折一起。
- **节点 `text` 报不报：报**（用户 2026-12-25 定）。不掩码是已定死的口径，现网那棵树里就是服务器名与库名，摘要属于"写进文件／工单"那一步、由人做。体积闸只卡条数（`MaxTreeTexts=200`），单条 text 不截——与单元格里同一口径。
- **4.8 那一档从此也有常驻靶**（`test/CtlTarget48/`，2026-12-27）：一棵两顶层（其中一个带一子）实测 `4 ＝ 堆上 3 ＋ 无主 0 ＋ 内部虚拟根 1`、`TopLevelNodes 2`、`texts` 三条非空、`nodeTypes` 只有 `System.Windows.Forms.TreeNode`；4.8 的字段档 `root`／`parent`／`text`／`treeView` 全命中，顶层判据走 `parent==0` 那一档。此前 4.8 侧只有现网证据，而现网一关就没——这种错位（D31/D32）本该有天天跑得动的判据。
- **树也进回溯键**：`treeViews[].uiaPath`／`automationId` 与 editors／unresolved 同一套认领。靶实测末段就是控件本体 `treeNative`——树节点元素没有原生句柄，抢不走这个 HWND（旧担心"末段可能是树节点"不成立）。

### 窗体归属与标题（2026-12-24 实测，回答"这几张表到底是谁的"）
- **`_parent` 只到"还挂着"的那一层**：`Form.Close()` 会 Dispose，Dispose 时把子控件的 `parent` 清空 ⇒ **关掉的窗体接不回父链**。这时工具的 `owner` 如实退化成"只剩网格自己"，不是解析失败。所以归属只对活着的窗体成立。
- **窗口标题两档都要读，别再"统一走系统侧"**（2026-12-24 改口径）：`ValueReader.TitleOf()` 先 `GetWindowText`（活句柄才是此刻显示的），拿不到再退 `Slot.CtlText = ["text","_text"]`。`.NET Framework 4.8` **兑现**——已关、`hwnd=0` 的窗体照样报出它最后一次设的标题（现网活进程实测）；modern .NET 的 `_text` 字段在但**是空壳**（`Find` 命中、`ReadString` 回 null）。⚠ **2026-12-27 D40 实测推翻了"modern 标题在 PropertyStore 属性袋里"这句**：两档 `Control`/`Form` 都没有 text 的静态 key 字段，实看已关 `PickForm`/`GhostHeldForm` 的属性袋条目（modern `_values._entries`）只有 Size/整数键、**没有任何字符串标题条目** ⇒ modern 关窗后标题**无处可读**（`_text` 空、袋里也没有），仍缺席是事实，不是没解对 key；4.8 由 `text` 字段兑现，不靠袋。别把"袋里没这条"编成候选名。
- ⚠ **4.8 也不是关掉就都报得出标题**（2026-12-27 常驻 4.8 靶实测）：同一进程里三条 `Hwnd==0` 的窗体，**消息泵起来之前就 Show/Close 的那条标题读不回**，而泵起来之后关的与从没显示过的都读得出。机制没查，只钉现象——别说成「Close 会清 text」这类因果。⇒ `closedButAliveTopForms` 只回答「几个没句柄」，**与「几个报得出标题」不同域，别互相对**。
- ⚠ **这条口径当年是怎么错的，值得记住**：原结论「`_text` 读不出来 ⇒ 统一走系统侧」只在 modern .NET 一档上验过，却给两档下了裁决，后果是标题**从没进 `ClrLayout` 槽位表**——既不命中也不报 `(未命中)`，**静默**；紧接着的验收又把"已关窗体标题缺席"记成**通过**，缺口就此固化成设计，本地靶（关窗动作发生在 net10 上）还与那句结论互相印证。**判"窗体已关"从此只认 `Hwnd==0`／`OwnerHasHandle==false`。**
- **`_meta.values.forms` 把"关窗不释放"变成可数的东西**：顶层窗体（`parent` 为空且派生自 Form）按类型计数，同一类型出现多次就进 `repeatedForms`。**"同一个窗体类型堆上一大堆、且全无句柄"就是可数的复现证据**；能带出标题与句柄的那几张属于还活着的主窗——两类一屏就分得开。
- **窗体清单是收齐→排序→再截，不是先到先留**：排序键 `Type→Hwnd→SiteName→Text`，截断在排序之后，所以超过 60 个顶层窗体时**先被截掉的是有句柄的活窗体**（Hwnd 非 0 排最后）。要反过来就改排序键，别把截断挪回枚举里——那会让同一进程两发各留一半。判别方法见靶 `--many-forms`（站点名倒序发放）。
- **多网格共用一张表：归属改成按控件各带一份（2026-12-25 落地）**——`tables[].Owners[]` 一条一个指向者（`Label`／`Hwnd`／`Owner`／`OwnerTitle`／`OwnerHwnd`／`OwnerHasHandle`），旧的标量 `Owner`/`OwnerTitle`/`OwnerHwnd`/`OwnerHasHandle`/`GridHwnd` 与标签串 `Grids` 一起撤掉（未发布、无旧消费方，所以不留兼容位）。
  （旧：`ownersMeta` 只在首次见这张表时记，`Owner`/`GridHwnd` 只取排序后第一个网格 ⇒ 现网那种"一张结果表被两个控件指着"的情形里，第二个控件在结果中**整条消失**，而分"哪份结果表属于哪个窗体实例"靠的正是那条链。）
  - **不按 Label 去重**：一趟堆枚举每个控件只进来一次，两条同名条目就是真的两个控件；现网运行时创建的控件既没站点也可能没句柄，标签与链都能一样，**条数本身就是信息**，去重等于把它抹掉。
  - 与之配套的是 `tables[].Fingerprint`（表名＋列名的 FNV-1a-64）：现场 9 张表 8 张没名字，跨快照本来只剩行列数可比。**它是 schema 键不是实例键**——表名与列名都一样的两张表就是同一个键（靶上实测七张单列且都叫 `K` 的表撞在一起），要落到"哪一个界面的哪一张"得配 `Owners[].Hwnd`／父链。列被 `MaxColumns` 截过时键尾带 `+`。
- **四态纪律的一处漏气已堵**：`ClrLayout.ReadString` 原来把"字段不存在"和"读抛出异常"都折成 `""`，于是"没读到"与"这就是个空标题/空字段名"在 JSON 里长得一模一样。现改为返回 `null`（字段缺席）。教训：这类合并最爱发生在标题、站点名、字段名这种"看着无害"的短字符串上。

- **"关掉但还在堆上"这一档现在数得出来**（2026-12-26，`_meta.values.closedButAliveTopForms`）：从前每查一次都要人工数 `forms` 里 `Hwnd==0` 的有几条。三个边界：① 按**全量**数，`MaxForms` 截断只影响报出几条（靶 `--many-forms 65`：`forms 60`、这一档 `69`）；② `Visible=false` **不进**这一档（靶 `--hidden`：`forms 6`、这一档仍 `4`）——所以它数的是"没有原生句柄"，不是"看不见"；③ 关掉后 Dispose 与 从没 Show 过 在堆上分不出 ⇒ **不等于"泄漏了几个窗体"**，坐实要配 `--referrers`。期望写死在靶头 **⑫**。

## 反查引用链（`--referrers` / MCP `referrers`）
- **它回答的是唯一能定"关不掉"性质的那个问题**：值层能数出"关了但还在堆上"，只有引用链能说"为什么走不掉"——不可达的对象不会成为根，报出链＝有根，报不出且 `rootsSwept=true`＝它是等回收的垃圾。
- **实现照抄 microsoft/clrmd 的 `GCRoot.cs`**（`dotnet-dump` 的 `gcroot` 就是它）：`heap.EnumerateRoots()` 逐根深度优先，靠 `ClrObject.ContainsPointers` 剪枝。**它交出来的链只有地址**，`ChainLink` 没有字段名——所以每一跳要用 `ClrObject.EnumerateReferencesWithFields(carefully:true)` 反推是哪条边（`ClrReference.Field.Name` 或 `IsArrayElement`＋`Offset`）。没有这一跳，工具只能报一串地址，对定位毫无用处。
- **DFS 给的路径不保证最短**：实测同一条链枚举到 7／13／15／18／30 跳都有（这批是**旧语义**下的数，含链头那一跳；2026-12-24 起 `hops` 不含链头，同一跳法按 −1 读），30 跳那条钻进了 `EventHandlerList` 的 `next` 串（噪声，不代表因果）。所以报出来一律**按跳数升序**，第一条才是能拿去改代码的那条。
- **上游明写根的顺序跨次运行不保证一致**：一个对象有多条根时"取前 N 条"不是稳定集合。这里目标按地址、链按（跳数,文本）排序，并在 `truncated` 里写明"被截掉的部分下次可能换成别的链"——别拿它做两发逐帧比对的对象。
- **`rootsSwept` 是这块的唯一读法开关**：`false` 时"某对象没报出链"这句话不成立。超时与中途失败两种还会同时进 `Warnings` 与 `_meta.unread`；"每个目标都取满、提前收工"那一种只写 `notes`（每个目标都有链，不算故障，但确实没扫完）——`false` 的含义一律相同，别拿它反推"别的对象没根"。（旧：只把超时／失败当 false，取满那种报 true，2026-12-24 改判）
- 代价比值层高（所有 GC 根都要走一遍），但都在快照的冻结副本上算：实测百来 MB 的托管堆整块几秒，目标只在按快门那一秒被挂起——所以它可以慢，不必怕打扰。
- 上限：目标 5 个、每条目标 3 条链、链长 32 跳、单跳最多标 3 条边、整块 90 s。`上限外一律自述`，不静默。
- **判"是等回收还是有根"要一件独立于快照的证据**：`typeperf` 读 CLR 的 `Gen 0/1/2 Collections`，看它是否随取样增长；只有 Gen 2 跑过之后仍然报出的链才算持有。
- **靶必须一正一反**（`GhostHeldForm` 挂静态集合 → 必须出链；`GhostFreeForm` 关掉后无人引用 → 必须 0 链且 `rootsSwept=true`）。只验正面是这仓库的老毛病：上次"19 个槽位全命中"这句话为真，却被当成 miss 路径也在工作。
- **类型名子串匹配会连带嵌套类型与编译器生成类型**：`Outer+Nested`、`Outer+<>c`（lambda 静态单例）、`Outer+<>c__DisplayClassN`（闭包）都算匹配，所以 `targetsSeen` **不等于**"多少个业务对象"。判据就是名字里有没有 `+` / `<>`，连类型实参里带嵌套类型的容器（`List<Outer+Nest>`）也会被标成嵌套——它本来也不是本体，排在后面正合适，但别当成 `Outer` 的兄弟类。取目标名额有限时一律按 **本体 → 嵌套 → 编译器生成** 排、同档按地址升序，所以本体必被追、被截掉的多半是嵌套。
- **`PinnedHandle`／`StrongHandle` 指向的大 `System.Object[]` 根是 .NET Framework 的静态字段存储块**（实测三块分别 4080／8160／16320 槽，元素是一堆互不相关的 `String`、`RuntimeType`、`PermissionSet`、第三方枚举值…），所以链上那句 `数组元素 +0x…` 的意思就是"**某个类型的某个静态字段**指着它"，不是什么神秘持有者。⚠ 但 `paths[].rootAddress` 给的是**句柄地址、不是对象地址**（拿它去 `GetObject` 会得到"不是有效托管对象"），要看对象取第一跳的 `from`。
- **静态单例被根指着 ≠ 外层对象被扣住**：现网一度把 `Outer+<>c` 报成"窗体有根"，实际那是 lambda 的无状态单例——读数一律先看 `isNested`。
- **`hops[]` 只列"对象与对象之间"的边**（2026-12-24 定）：ClrMD 4.2 的 `GCRoot` 链头就是根直接持有的那个对象（＝`root.Object`，强句柄／栈根／静态根都一样），所以链头的 `addrs[0]` 不占一跳——把它当一跳，每条链开头就会多出一条 `from==to` 的假边加一条假 edgeNote（旧实测里确实有，我当时还照原样读过一条）。**"根 → 第一个对象"那条边不在 `hops` 里**，根的身份看 `rootKind`/`rootType`/`rootAddress`；根直接持有目标时 `hops` 为空，**0 跳是合法链**（栈槽/句柄直接拿着它，靶里 `List<Outer+Nest>` 就是这条）。⚠ 改判前所有实测跳数都 **多 1**（旧：把链头当一跳，"最短 7 跳"那一发新口径下是 6 跳）。
- **`rootAddress` 是根自己的地址**（栈槽位置、句柄表项），不是对象地址——拿它 `GetObject` 会得到"不是有效托管对象"；要看对象取第一跳的 `from`，0 跳链没有 `from`，此时根持有的就是目标本身。
- **`rootsSwept` 三种情形都为 false**（2026-12-24 收紧）：超时、中途抛异常、**每个目标都取满 3 条链而提前收工**——最后那种旧写法报的是 true，而它确实没走完所有根。`false` 时"某个对象没报出链"这句话一律不成立；靶实测反面那条仍是 true（因为有目标 0 链，"取满"条件不成立）。
- **超过 `MaxReferrerChainHops`（32）的链整条不报，另有计数**：所以"0 条链且 `rootsSwept=true`"还要瞄一眼 `truncated` 里有没有"超长链未报"那条——它意味着这个对象的根只有一条远路，没验到。
- **现网实证过一次它给得出现象级答案**（2026-12-27，真 4.8 活进程）：一个已关、句柄已销毁的顶层窗体，两条链都到得了它——一条从 `StrongHandle/Timer` 经 `字段 onTimer → 字段 _target`（29 跳），一条从 `StrongHandle/Object[]` 经活动 sender（31 跳），且 `rootsSwept=true`（所以「只报出这两条」这句成立、不是扫到一半）。原始类名与字段名只留在会话里，不进仓库。
- **数组目标不报 `size`**：ClrMD 4.2 对引用数组给的尺寸不可信（靶上 6 元素的 `Nest[]` 报 24），按四态让字段缺席，别写 0 也别写那个假数；普通对象照报。

## 输出契约
- **四态必须长得不一样：真值 / 空串 / 未读 / 不适用。** 没去取＝`unread` 或字段缺席＋`_meta` 记一笔；取了确认是空＝`""`；该模式给不了＝`notApplicable`。**绝不让"没读"伪装成"空"。**
- `LockCount`：ClrMD 在 CoreCLR 上给不出锁计数，返回 `unchecked((uint)-1)`，实测连正持有 monitor 的线程也一样。按未读处理——字段缺席 ＋ `_meta.unread: clr.lockCount` ＋ 一条 warning；原样输出会显示成 `4294967295`，读起来像"这线程有 42 亿把锁"。`--attach` 模式另加一句"即使取到也不可信"（ClrMD 文档明写不停住就高度不一致）。**Framework 档的 0 可以读成"此刻没持有 monitor"**（2026-12-25 结案）：本机 net48 探针把三条线程的身份事先写死——已知持 1 把的报 **1**、嵌套持 2 把的报 **2**、一把不持的报 **0**，`_meta.unread` 空。报的是**持有数**不是布尔，嵌套 lock 会累加。（此前只有现网那发"某线程报 1、其余 0"，缺已知持锁的样本，故当时不敢下这句；探针是本机自造的，CLR 版本号 4.8.10008.0 与现网同一档。）
- 每个子系统在 `_meta` 自述覆盖率：位数、Flavor＋版本＋选中的读取档、walker、用时、扫过/命中/丢弃的计数与原因、dac 来源、runId。工具自己没读全必须在输出里响。
- **不掩码是契约的一部分**：报告里出现的文本就是读到的文本。曾经的 `--redact`（抹窗口文本/UIA 名/编辑器值/单元格，并对日志一起抹）已于 2026-12-24 移除；替代它的是"写文件前人工摘要"这条流程约束（红线词表在记忆，扫描命令也在）。
- **中文不转义（2026-12-24 起）**：`CaptureJson` 用 `UnsafeRelaxedJsonEscaping`，窗口标题、界面文字、表格单元格原样出 UTF-8，两前端共用这一处出口。代价三条：文件必须按 UTF-8 解（两个前端都已定 UTF-8 无 BOM）、`< > &` 不再转义（把结果 JSON 嵌进 HTML 要自己防）、中文从 6 字符变 3 字节。此前"输出全 ASCII"那条口径作废。
- ⚠ **契约键始终是 PascalCase**（`RowCount`／`OwnerTitle`／`LockCount`／`_meta.Values.Fields`）。三件套与 README 里写 `gridNotes`、`_meta.values.fields` 那种 camelCase **只是行文简称**——按它去取真 JSON 会取到空。本轮就有人（我）按 camelCase 读自己的采集件，把取到的空当成现场结论。
- **`SchemaVersion` 守契约，发布后不做破坏性改名；未发布期间的形状变更只在这里记一笔，不跳号**。当前没有 tag、没有任何按旧形状写死的消费方，跳号等于凭空造一条不存在的版本分界。已发生的四处变更（均在 v1 未发布期间）：`_meta.redacted` 随 `--redact` 一起删除；`editors[].siteName` 与 `forms[].siteName` 从"读不到给空串"改成"读不到字段缺席"；`editors[].fieldName` **整列撤掉**、`ValueState` 的 `nofield` 一档随之取消（理由见〈控件的值〉）。`forms[].Text` 与 `tables[].ownerTitle` **语义变宽**——4.8 上已关、无句柄的窗体也能报出标题，所以"标题缺席"不再等于"窗体已关"（判活死改认 `Hwnd==0`／`OwnerHasHandle==false`）。**如果哪天发现有旧采集件在外面流通，这四处就是要跳 2 的理由。** 2026-12-25 又变宽两处（同样**没加键、没跳号**）：`_meta.values.GridsFound`/`GridsUnresolved`/`GridNotes` 数的是**数据控件**（网格＋列表控件），`tables[].Grids` 的标签里也会出现 ComboBox/TreeList 这些；`gridNotes` 里 `objectList` 的说法新增「控件自有的条目集合（非数据源）」与「≥N」两种。 同一天再加三组键（仍**不跳号**）：`editors[].path`／`unresolved[]`（整根，`gridNotes` 降为它的文本视图）／`editors[].uiaPath`＋`.automationId`＋`_meta.values.pathCheck`。`GridNotes` 没删，为的是老读者与一眼扫读。同日再接原生树时加 `_meta.values.treeViews[]` ＋ 四个计数（`TreeViewsFound`/`TreeNodesSeen`/`TreeNodesUnowned`/`TreeNodesInternal`），`pathCheck.ValueItems` 的口径同时含树——**仍不跳号**。同日「归属」这一刀**删了键也加了键**（仍不跳号，同一理由）：`tables[].Owner`／`.OwnerTitle`／`.OwnerHwnd`／`.OwnerHasHandle`／`.GridHwnd` 与标签串 `tables[].Grids` **撤掉**，换成 `tables[].Owners[]`（一个指向者一条，字段名沿用上面那五个 ＋ `Label`／`Hwnd`）；`tables[]` 另加 `Fingerprint`。⚠ 按 `Owner`/`Grids` 去取旧采集件的人会拿到空——**旧采集件都在谁手上**目前不清楚，真发现有外面流通的就是跳 2 的理由。
- **两条位置串不互校（2026-12-25 改判；旧：用户定的口径是句柄链与名字链等长、空段 `?` 占位、逐层并列下钻、两路互校，任一层对不上就停在第几层）**：`editors[].path` 走托管 `_parent` 链给人读，`uiaPath` 走 UIA 树给机走，段名不同源；**代码里没有互校这一步**，`pathCheck` 只量 `uiaPath` 这一条串的覆盖率与唯一性。等长那层为何不做的实测依据见下面第二条，翻案触发器见 `plan.md`。
  - **人读那一条**：值层有 `editors[].path` 与 `_meta.values.unresolved[].path`，形状 `顶层窗体标题/容器/本控件/`，走的就是 `OwnerChain` 那条 `_parent` 链，分段约定与两棵树的 `Path` 同一条（`NodePath`），所以**三条路径能并列给人比对，但工具自己不比**。段名依次 顶端窗体标题 → 站点名 → `Control.Name` → 类型全名；`Control.Name` 的明面字段两档都不存在（`fields.ctlname` 两档 `(未命中)` 是自证；旧：以为 4.8 存在明面 `nameValue`，2026-12-25 现网改判），**D40 起从 `PropertyStore` 属性袋按 key 对号读出**（`fields.bagnamekey` 命中），设了 Name 的控件出真名、没设的才退类型全名。
  - **等长双链这一层按用户决定不做了（2026-12-25）**：改成一串 `uiaPath` ＋ 一个 `automationId`（UIA 树算；段=AutomationId，同父撞车才 `[i]`，没 id 用 `Name#ControlType[i]`）。依据是实测：靶内 `DuplicatePaths=0`、`DuplicateIds=0` ⇒ 一条串已经指得准。**"等长"不是目的，"指得准"才是**——两条串互参只在一条指不准时才有价值，真撞了再加。
  - **两个前提**：① 键只存在于**有原生句柄**的控件上——dump 与句柄未创建的控件在 UIA 里没有节点，`uiaPath`/`automationId` 一律字段缺席（靶 19 条里 9 条如此），别读成"没读到"。⚠ 但**别把这句读反**：2026-12-25 首跑 dump 实测，dump 里托管侧的句柄**读得出、且非 0**（`editors[].Hwnd` 全是真句柄），缺席的只是 `uiaPath`/`automationId`——因为 dump 里没有活 UIA 可配，不是因为控件没句柄。② 唯一性是**每个进程每个界面**的性质，不是契约性质：同一窗体类开两份、详情网格的 DataItem 都可能撞 id，所以 `_meta.values.pathCheck` 得跟着每发走；`DuplicateIds>0` 时回溯要再比一层句柄。
  - 纯 `--values`（没 `--uia`）时 `pathCheck` 字段缺席并记进 `_meta.unread`——"没跑 UIA"不等于"回溯键都是好的"。
  - ⚠ **UIA 树只枚举"此刻可见"的界面**：现网实测 25 条控件的窗体被未激活的停靠页/tab 挡住（Win32 侧 `真可见=false`、`自身 WS_VISIBLE=true`），`Anchored` 从 26 掉到 **0**。判"关了还是被挡住"的可靠办法是**拿同发的 Win32 树比句柄**——关了句柄归 0，被挡住句柄照旧在树里。所以现在两条路都得走：跟树 ＋ `FromHandle` 逐个补（实测 25/25 补回、`HandleFailed=0`）。
  - ⚠ **纯数字的 `AutomationId` 不是真名**（WinForms 拿 HWND 顶上去的，现网 63 个，`UiaWalker.IsRealName` 早就判过）。回溯键必须用同一条判据，否则补出来的路径带一堆 HWND 数字段——**当场能用、跨一次启动全废**，而跨启动正是回溯唯一的用途。
  - **兄弟序号只算末段**：每层都问 `FindAll` 实测把 8s 预算打满（25 条只补到 19，剩下 6 条 `HandleTimeout` 明说没补）。上层段只作上下文，唯一性由末段真名 ＋ `DuplicatePaths`/`DuplicateIds` 兜——**要花预算的地方先测一遍，别拍**。
  - **控件会从 UIA ControlView 树里消失的条件已钉住：目标主窗被最小化**（2026-12-27 复现，期望进靶头 **⑮**）。同一靶实例，`ShowWindow(SW_MINIMIZE)` 前后各采一发 `--values --ui --uia`：`Anchored 15→14`、`ViaHandle 0→1`、`NotInUia 0→1`、`HandleFailed 0`、`WithKey` 仍 **15**（补回来了），而 UIA 节点 143→**87**、Win32 节点 47→**38**。掉的那条正是无站点运行时创建的 `comboPath`。⇒ 这是**结构漏接**（根那一层不再枚举被最小化窗口的子窗口），不是"被判非控件"，也不是可见性/遮挡：`IsControlElement` 仍是 true，每个 HWND 用 `FromHandle` 都拿得到。**这条把 2026-12-25 那三轮怪事一次解释干净**：`Anchored 11 + ViaHandle 1` 的那 6 发，是那个实例当时处于最小化；`12 + 0` 的 14 发不是；"拿第二个实例挡在前面反而不掉"——**遮挡≠最小化**（旧口径"靶上窗口全可见、第二条路用不上"作废；旧归因"前台/可见性起伏"是没被证实的假设，同日已收回，2026-12-27 由最小化这条替掉）。⇒ 靶上钉的仍然只能是**等式**：`Anchored + ViaHandle + HandleFailed + NoHandle == ValueItems`、`WithKey == Anchored + ViaHandle`、`NotInUia == ViaHandle + HandleFailed`（这几条 28 发里全成立）。
  - ⚠ **`Notes[]` 的触发手段有了第一条可复现的**（2026-12-25，仓库外临时靶）：窗体 `Show()` 之后置 `Visible=false`——句柄已创建且保留，但窗体此刻不可见 ⇒ 它上面的控件**必**掉出 ControlView 树，由第二条路 `FromHandle` 补回（那一发 `Anchored 3 + ViaHandle 1`，`Notes` 随之出现，MCP 侧同现）。⇒ 「祖先不可见 → 必掉」这条是硬的，`--hidden` 也就是靠它当确定触发器（仓库靶 `CtlTarget.exe --hidden` 每次都给 `Notes`）。当时另挂的那半句"靶上 `comboPath` 是在**可见**主窗里掉的，不是同一个条件，成因仍未定"已结案——它属于上面那条最小化，不是第三种条件。顺带把两前端同构那条挂账的键补上了（见 `progress.md` 同日节的固定 8 发矩阵）。
  - ⚠ **两条路补出来的整串形状不同**：跟树走顶端段是 `AutomationId`（`ctlTargetForm/…`），按句柄补的是 `窗体名#Window/真名`（`隐藏窗体#Window/editHidden`，且不带 `[i]`）。同一个控件在"在树里"与"不在树里"两种状态下拿到的字符串**不一样** ⇒ 跨发、跨可见性比对 `uiaPath` 会误报漂移。"上层段只作上下文、唯一性靠末段"那条口径管住了大部分后果，但这条得记着。
  - 这条口径是 2026-12-24 前就定下的，**从未排进 Todo**，跨一次会话就当"已落地"读过去了。教训：**口径不等于实现**，用户定的形状没写代码就必须占一个待办位。
  - 它与〈还剩的缺口〉最后那条（未解析控件没身份）本是**同一件事的两半**，2026-12-25 两半都已落地（`unresolved[]` 带 Hwnd／`path`／`uiaPath`，`gridNotes` 降为它的文本视图）。**剩的不是"把两条串并起来"**：`pathCheck` 里那两个 `Duplicate*` 一旦不为 0，才轮到加第二层参照（触发器记在 `plan.md`）。
- 线程数不能当回归判据（实测同一进程两发之间 5→9）；要看**栈形态**。
- **2026-12-26 的三处契约增量，都没跳 `SchemaVersion`**（未发布、无已知消费方 ⇒ 加键不算破坏；一旦发现有旧采集件在外面流通，下面第一条就是跳号的理由）：
  - `_meta.values.closedButAliveTopForms`（int）＝`forms` 里 `Hwnd==0` 的个数，**按全量数、在截断之前**，所以它跟"报出几条"是两个域（靶 `--many-forms 65`：`forms 60`、这一档 `69`）。语义只到"此刻没有原生句柄"，**不等于"泄漏了几个窗体"**（关掉 Dispose 与 从没 Show 过分不出；`Visible=false` 不进这一档）。
  - `_meta.unread` 新增 token **`uia.ui.partialWindows`**：UIA 超时但**已采完的顶层窗口照样输出**时用它（此时不再记 `uia.ui`）。消费方要按"部分结果"读 `pathCheck` 的 `Anchored`/`ViaHandle`，判据见〈三条采集路〉。
  - 日志文本多一个 `[sub]` 段（见〈日志〉）——**只影响日志，不影响 JSON 契约**。
- 每次加契约键都会推动两前端同构那个绝对数；**数法与逐轮数字的唯一出处是 `test/README.md` 的 `SameCheck` 那行**，本文件不复述（2026-12-27 起矩阵多了"差分一轮"，数法已换，旧数只跟同数法的历史比）。

## 两发之差怎么配对（2026-12-27：CLI `--watch` ＋ MCP `diff`）
- **比较器只有 Core 的 `SnapshotDiff.Compare` 一份**，两前端都调它、`DiffReport` 走同一套 `CaptureJson` options（D3），所以同形是被判据钉住的而非巧合：SameCheck 除 8 发矩阵外多跑一轮差分（CLI `--watch --watch-count 2`／MCP capture×2＋`diff`），**两边都真跑到才算数**——"两边都没有"比"两边都有且相同"更容易发生。（这答掉了 2026-12-25 挂在〈待决问题〉的"是否共用一个比较器"。）
- **配对键全是身份、不是位置**：编辑器 `Hwnd`（没句柄的配不上对、只比条数，绝不按出现顺序硬凑）；表 `Fingerprint`@第一个 `Owners[].Hwnd`；窗体 **类型＋站点名＋标题**——标题必须在键里，否则现网"同类窗体又关了一个"整个被吞（变化靶实测：计数档报了 `forms 1→2`、增删档一条没有）。⚠ 代价：中途改标题会被读成"一消失一新出现"，按"同名同类同时开几份更常见"取此舍彼。
- **不比几何**（矩形随窗口动），也 **不是回归判据**：静态靶两拍之间实测 `threads 7→8`。⇒ 回归仍走"同一发两遍逐帧比"（D5），差分只给人看趋势；正因如此它一个字段都不进 `CaptureReport`。
- **凡是丢东西都要留痕**：每档封顶 200 并写 `truncated`（目标在动时一秒能变出几百条，全倒出来等于没 diff）；`Fingerprint` 是 schema 键（D22），所以"表名＋列名＋第一个归属句柄都相同"的两张表必然同键、后写覆盖前写——默认靶每次 **2 处**，这是**真实的信息损失**，必须报出来，不能让人以为"这几张表比过了"。
- **跨进程的差一律不发**：同一 host 可先后采两个 pid（甚至活进程与 dump），而跨进程的差长得完全正常 ⇒ `--watch` 第一拍后**锁 pid**不再按名重解；MCP `diff` 直接 `isError`（同名不同 pid 也拒）；Core 另留一句"两发不是同一个进程"给直接调 Core 的人。会话环只留 10 发、状态归前端（同 D1），被挤出的比不了——"查不到 runId"那发必须连着报"现在环里有哪几发、已挤出几发"。
- **差分 counters 含 `pathCheck` 三数（D35，2026-12-27）**：`counters` 增 `anchored`／`viaHandle`／`notInUia`（标签写明含义）——实测中途最小化主窗那一拍只看得见 `uiaNodes 142→87`，现在「1 条改走 `FromHandle` 补回」在差里直接看得见。`pathCheck` 只在同时开了 `--values` 与 `--uia` 时才有：任一侧没开时两侧都 null ⇒ 不落条目，**不拿 0 冒充「配上过 0 条」**。
- **CLI 与 MCP 撞 D38 互斥闸后的行为不同（各自语义）**：MCP host 里超时后 worker 未退 ⇒ 新 capture 立即 `isError`（见〈三条采集路〉D38 那条）；CLI `--watch` 是同进程连续采，所以每拍采集前先 `WaitPreviousUiaDrain` 等上一发的 UIA worker 真退（上限 30 s；等到了就继续、等不到按失败退 **1**，不许用「目标正常退了」的 0 收场）。⚠ 慢靶 `--slow-uia 5000`（每元素在途调用回不来）30 s 都收不到手 ⇒ 退 1；`--slow-uia 1500` 等 1.4 s 后第 2 拍照常采、rc 0。
- **同构检查对差分文档只比到 `X[]` 这一层**（2026-12-27 改数法）：差分文档里「只有数组元素里才存在」的键（`Counters[].Key` 这类）不参与两前端比对——CLI 与 MCP 各自独立采两拍，一侧恰好无变化、另一侧恰好线程数漂一个，多出来的就是那 4 条键，而它不是形状问题（改前实测三遍里两遍 318/314；改后连跑 5 遍 314/314、rc=0）。数组本身在不在照比，所以「某一档整个没了」仍然抓得住。
- `--watch` 的 stdout 是 **NDJSON**（`CaptureJson` 因此多一个 `indented` 参数，**不另写一份 options**）；`--dump`／`--referrers`／`--list` 与 `--watch` 一律按"收了参数却不做事"来拒（退出码 2），位数不匹配直接以 **4** 收场，不满速空转。`diff` 不打扰目标，所以**不进 host 的 capture 互斥闸**，环本身每发在锁里进出（host 是长活进程，`diff` 与 `capture` 可能不同线程）。

## 日志
- 三条流分死：结果→stdout；运行日志→stderr（+可选文件）；未来的审计→独立通道、独立保留策略。
- 级别 Error/Warn/Info/Debug，默认 Info（关键决策都要在：目标解析到哪个 pid、位数、走了哪条读取档、各子系统耗时与计数）；`--quiet` 只 Warn 以上，`--verbose` 出 Debug。
- 格式 `[HH:mm:ss.fff LV] [run] [sub] 正文`（`[sub]` 是 2026-12-26 加的子系统段：`core/target/clr/win32/uia/values/resolver/referrer/path/cli/mcp`；没有这一段的行退 `[-]`）；`--log-json` 出 JSONL（`sub` 跟着进属性）；`--log-file` 按天滚动、默认不落文件。runId 每次采集一个，同时进结果与日志。
- **自述只走 `Trace` 一处**（2026-12-26）：`Trace.Warn(清单, sub, 句子)` 一次同写"结果里那串句子"（`Warnings`／`_meta.*.truncated`）与日志，`Trace.Unread(r, sub, tokens…)` 同理；只写日志的走 Info/Debug。**为什么必须收**：从前"进结果"与"进日志"是两次手写，同一件事一句有一句没有（UIA 超时那一路从前只在结果里留话，worker 到底收没收手日志查无一句）。**代价与边界**：结果里的文本**一个字节不加前缀**——那些句子是靶头注释与 `test/README.md` 的回归 oracle，加前缀等于把整套期望值重排，换来的只有好看。
- 坑：把拼出来的句子当**模板**传给 Serilog 会有两副面孔——① 用 `{Message}` 收文本时，Serilog 给字符串属性**加引号**，整行日志被引号包住（要 `:l` 才按字面量渲染）；② 文本里带花括号（`DataMember="…"`、`数组元素 +0x20` 这类）会被当占位符去认。两处都只出现在日志侧，结果 JSON 不受影响。
- stderr 汇自写：console sink 的重定向参数各版本签名不稳。
- 坑：模板里 `{Level:u3}` 会走 `Enum.TryFormat`（枚举不认 `u3`）抛异常并被 sink 吞掉 → 级别字符串手动映射。
- 坑：重定向后 .NET 写控制台用系统 ANSI 码页，机器侧按 UTF-8 解全成乱码。开关只有 `Console.OutputEncoding`（没有单独管 stderr 的），定 UTF-8 时**必须 `new UTF8Encoding(false)` 显式不要 BOM**——BOM 落在 stdout 开头会把结果 JSON 和 MCP 首帧弄脏。定 UTF-8 对**结果 JSON 同样是必要的**：`CaptureJson` 已去转义，中文原样出 UTF-8（见〈输出契约〉"中文不转义"），消费方不按 UTF-8 解就成了乱码（旧：结果 JSON 默认转义、输出全 ASCII，2026-12-24 改判）。JSONL 那一路的转义行为本轮未验。

## MCP 前端
- 不常驻：每个目标起一个 host、位数与目标一致，会话结束退。会话内多次快照与 `diff` 在进程内做。
- 工具失败要 `isError=true` 并给可操作信息（位数不匹配就点名该换哪个产物），**不能崩 host**；参数类型不对要报错并附收到的原文，别静默当缺省。
- 共用的说明走 server instructions，不在每个工具描述里复述。

## 待决问题
- （2026-12-27 已裁空；原三项与其余等裁项都落了决策，见 `plan.md`「已做决策」：袋里 key→值 对号＝D40 **做**、差分报 `pathCheck` 三数＝D35 **做**、`ui-portrait`＝D42 **暂排后**（开工主键用 HWND）；另 D36 off-screen 裁剪只做显式开关、D37 `--slow-uia` 收进靶、D38 互斥闸跟 worker 走、D39 dump 不开 `ignoreMismatch`、D41 计时归因提级 `Information`。）
- （**2026-12-27 复核后挂着的四项也已全裁并落完**：①建了 `test/CtlTarget48/` 常驻 4.8 靶＝D46（产物 11→12；net48 产物打真 4.8 活进程就此可天天复跑，见〈位数与框架〉）；②CLI `--watch` 撞闸保持「等 ≤30 s 继续、等不到退 1」＝D44；③`SameCheck` 差分档不比元素级键＝D45（②③见〈两发之差〉）；④现网又扫了一发 `--referrers`，实证见〈反查引用链〉。另：值层排序键补成全序＝D43（现网抓到、靶抓不到，见〈值层〉）。）
- **`entries` 那一档现网仍未撞上**（2026-12-27 又扫一屏还是没有）：要一个有未绑定原生 ListBox、或 `TreeListLookUpEdit` 展开后下拉宿主里那棵真 TreeList 的画面，得现场的人开——工具不驱动界面。判据照旧写死可证伪：`_meta.values.fields.entries` 给出 `["_entries"]` 或 `["entries"]` 才算过，只出 `["(未命中)"]` 不算。
