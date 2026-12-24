# 任务计划：split-core-cli-mcp

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`split-core-cli-mcp`；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md | tail -1` → 从该行读起
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- 已归档流水在 `doc/archive/*/流水.md`，不在 `progress.md`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** split-core-cli-mcp
- **状态:** complete（2026-12-24 判，细节见 Todo 第 1 条与〈下次会话交接〉第 3 条）
- **下一刀:** `wire-list-controls`

## 目标
引擎做成无入口的 `WinShutter.Core`，CLI 与 MCP 两个前端共用它和同一份 JSON 契约。

## 范围
- In：三个工程 + 解决方案 + 中央包管理；`SchemaVersion`；假数据靶与元工具入 `test/`
- Out：`net48` 目标、双位数发布、控件值、采样对比、任何写操作

## Todo
- [x] split-core-cli-mcp（#1）—— complete｜ 三层骨架＋两个前端共用同一份契约；〈验收标准〉7 个 `[x]` 已逐条核过（2026-12-24，用户授权按另一条复核线的核对结果判定），MAY 的 golden 回归留 `dual-bitness-release`；要重开就把这行改回 `[ ]`
- [x] resolve-datasource-generic（#2 的延伸）—— complete（已提交 `897b3c5`）｜ 网格归属改成通用解析（via/notes/gridNotes），net10 靶六种形状 + 4.8 现网活进程双实测
- [x] read-control-values（#2）—— complete｜ 值层实测见 `progress.md` 2026-12-24 节
- [x] forms-ownership（#2 的延伸）—— complete｜ 表归属到窗体（owner/ownerTitle/forms/repeatedForms）＋ `--redact` 整体移除（破坏性口径变更，细节见〈下次会话交接〉第 1 条）
- [ ] wire-list-controls: 把通用解析接到 ComboBox/ListView/TreeList（含 TreeList 自有 list）、补 GridControl 的 mainView→dataController 回退、解包 BindingSource、长列表条数不被列上限截 ｜ 状态: 排队
- [ ] read-binding-member: 解 `Control` 的 PropertyStore 属性袋，从 `DataBindings` 里 `PropertyName=="EditValue"` 那条取 `BindingMemberInfo.BindingField`——"这编辑器绑的是哪一列"的唯一正路（原先那档 `fieldName` 读的是自家控件库一个编辑器基类接口的明面属性、不是绑定来源，2026-12-24 已撤，见 `findings.md`〈控件的值〉）｜ **名字已定（用户 2026-12-24）：契约键 `editors[].bindingMember`**；现场的实际写法是 `edit.DataBindings.Add("EditValue", ds, "SP_NO")`，`BindingMemberInfo` 会把路径拆开，**要连原始路径一起报**（数据源是 DataSet 时绑定常写 `Table.SP_NO`，只报解析后的列名会让人以为列名就叫这个）；四态给法：解到属性袋且无 EditValue 绑定＝字段缺席＋计数，属性袋解不出＝进 `unread` ｜ 状态: 排队
- [ ] sample-and-diff（#3）: `--watch` 前台 ring ＋ MCP 会话内 `diff` ｜ 状态: 排队
- [ ] dual-bitness-release（#4）: x86/x64 自包含发布 ＋ 位数 launcher ＋ golden 回归 ｜ 状态: 排队 ｜ Blocked by: split-core-cli-mcp
- [ ] read-from-dump（#5）: 值层接到 dump ｜ 状态: 排队
- [ ] ui-portrait（#6）: 单 JSON 画像 ｜ 状态: 排队 ｜ Blocked by: dual-bitness-release
- [ ] add-net48-target: Core/Cli 加 `net48`（免装运行时，UIA 原生）｜ 状态: 排队 ｜ Blocked by: split-core-cli-mcp
- [x] fix-arch-precheck —— complete（已提交 `47557bf`）
- [x] fix-lockcount-sentinel —— complete（已提交 `47557bf`）
- [x] fix-log-encoding —— complete（已提交 `47557bf`）
- [ ] unify-log-emit: 一处写两汇（日志＋`Warnings`/`_meta`），格式补子系统段 ｜ 状态: 排队
- [ ] keep-partial-uia-on-timeout: UIA 超时时保留"已采完的顶层窗口"子树（要周期性发布快照才不竞争）｜ 状态: 排队 ｜ 当前取舍见 `findings.md`〈三条采集路〉
- [ ] name-visible-window-filter: `--name` 消歧时用"有无可见主窗"再筛一层（现在可见性只在 `--list` 里供人看）｜ 状态: 排队
- [x] discover-targets —— complete（CLI `--list` ＋ MCP `targets`，已提交 `daa46a3`）
- [x] one-line-permission-hint —— complete（拒绝访问不再甩堆栈，已提交 `daa46a3`）

## 验收标准
- [x] MUST: `dotnet build -c Release` 0 警告 0 错误（六个工程）
- [x] MUST: Core 无入口，被两个前端共用
- [x] MUST: CLI 与 MCP 输出同一份 JSON 契约（键路径逐条比）
- [x] MUST: stdout 只有结果 JSON／协议帧，日志只在 stderr
- [x] MUST: 同一目标两发的结果可比对——两棵树的节点路径序列与线程栈逐帧一致
- [x] SHOULD: runId 同进结果 `_meta` 与每行日志；`--log-json` 逐行可解析；`--log-file` 按天滚动
- [x] SHOULD: `--help`（四种写法都出用法到 stdout、exit 0）
- [ ] MAY: 靶进程的期望输出固化成 golden 件 ｜ 归 `dual-bitness-release`

## 阶段

**当前阶段:** 本任务已 complete（2026-12-24）；下一刀 `wire-list-controls`，见〈下次会话交接〉

### Phase 1: 骨架 + 引擎
- [x] Core（引擎、两棵树、模型、序列化、stderr 汇）
- [x] Cli：参数解析、日志配置、stdout
- [x] `Directory.Build.props` / `Directory.Packages.props`
- [x] `AttnSoft.WinShutter.slnx`，构建绿
### Phase 2: MCP 前端
- [x] stdio host ＋ `capture` 工具；失败返回 `isError` 不崩
### Phase 3: 验证
- [x] 逐帧比对基线各存一发（托管目标与 native 目标）
- [x] 两个前端同构
- [x] 日志档位与 runId 贯穿
- [x] 真实业务进程上验 ｜ 2026-12-24 非管理员读通现网 4.8 活进程：控件 400／编辑器 69（读到值 45）／网格 5→表 3 解析成功，四种假空结局各就各位；更早的 `--list` 也已认出目标（x86、有窗、工作集正常）

## 已做决策
- D1: Core 不解析参数、不写 stdout、不配 sink，只用日志门面
- D2: stderr 汇自写，不依赖 console sink 的重定向参数
- D3: 序列化收进 `CaptureJson`，两个前端不许各写一套 options
- D4: 先单目标跑绿，`net48` 独立排队
- D5: 回归靠"同一目标两发逐帧比"，不写自造单测
- D6: 靶进程与元工具一起进解决方案，防它们烂掉
- D7: `LockCount` 取不出＝字段缺席＋`_meta.unread`，沿用契约里既有的"缺席＝未读"约定，不跳 `SchemaVersion`
- D8: 位数不匹配只跳托管那层——句柄数与两棵控件树是系统级 API，跨位数照常交付

## 遇到的错误与阻塞
- SDK 11 下 `dotnet sln add` 报成功却写空文件，`dotnet build` 仍报成功 → 手写 `.slnx`。**构建绿了要核对真编了几个工程**
- 控件靶缺消息泵（`new Form` 后堵在 `ManualResetEventSlim`），界面层根本没建立：UIA 0 节点。改 `Application.Run(form)` 后同一发拿到窗口 14／UIA 13
- `Console.Error` 上没有 `OutputEncoding`（那是 `Console` 的静态属性）；且设 UTF8 必须显式不带 BOM，否则脏了 stdout 开头
- 无阻塞

## 下次会话交接
> 覆盖重写，上限 15 行。写于 2026-12-24：当时为真，动手前先核对分支与未提交改动。

1. **开工第一件事：本批已提交并推送**（`git log -1` 就是它）。一个 commit 装了五件事：① 移除 `--redact`（**破坏性**：CLI 参数、MCP schema、`_meta.redacted` 一起没了）② 表归属追到窗体（`tables[].owner`/`ownerTitle`/`gridHwnd` ＋ `_meta.values.forms`/`repeatedForms`，新槽位 `CtlParent`，标题走 `Win32Ui.WindowTitle`）③ `ReadString` 读不到返回 null ④ `forms` 改成收齐→排序→再截 ＋ 靶 `--many-forms` ⑤ 三处"为空"的孤儿注释。**SchemaVersion 刻意不跳号**：`git tag -l` 为空、v1 从未发布，没有按旧形状写死的消费方；形状变更只记在 `findings.md`〈输出契约〉。
2. 现值看 `progress.md`〈仍然成立〉；新事实看 `findings.md`〈窗体归属与标题〉〈通用解析层现在还不能说「接完」〉；最近两轮验证表在 `progress.md` 最末三节。
3. `split-core-cli-mcp`（#1）**已判 complete**（2026-12-24，用户授权按另一条复核线的逐条核对结果判定；MAY 的 golden 回归归 `dual-bitness-release`）。真实业务进程那一发也已闭环（现网 4.8 活进程、非管理员可读）。**本文件现在整个是"下一刀"的开头**，`doc/task.md` 的任务队列同步把 #1 挪到已完成。
4. **下一刀第一件：速查窗体的"关窗不释放"趋势验证**——需要用户配合：关掉所有速查 → 连开连关 5 次 → 采一发 → 再来 5 次 → 再采一发，比 `repeatedForms` 计数、`GdiObjects`/`UserObjects`、工作集是否单调不回落。**单发快照不能定论**：堆上存在已关闭的窗体实例只说明"这一刻还没被 GC 回收"。现网单发实测到的是：速查宿主窗体类型 5 个实例、其中 4 个各拖一份 740×4 结果表、四个全无句柄；同时主窗上的单据明细 4×65 与派车 1×24 有标题有句柄（两类一屏分开）。
5. 同一刀里顺手补两个小东西：`_meta.values.closedButAliveTopForms`（顶层且无句柄的计数，就是第 4 条要盯的指标，现在得人工数）；表的**列名指纹**（现网结果表 `TableName` 全是空串，现在只能按行列数认，跨快照对不齐）。
6. **多网格共一张表时 `Owner`/`GridHwnd` 只取排序后第一个网格**（`ValueReader` 的 `ownersMeta` 只在首次见这张表时记）——现在的字段形状决定的。趋势采集要靠 owner 链分"哪份结果表属于哪次开合"时先记住这条；拆成按网格各带一份归属要改契约，与第 5 条一并做。
7. **要用 x86 产物打现网，先重新 publish**：`src/WinShutter.Cli/bin/Release/net10.0-windows/win-x86/publish/` 那份是 2026-12-23 14:12 编的，**没有 `--values`、还收 `--redact`**，拿它走值层必报"无法识别的参数"。
8. 未做的短板不重复列：`wire-list-controls` 四条（缺 `mainView→dataController` 回退、`BindingSource` 未解包、ComboBox/ListView/TreeList 未接线、无计数字段的长列表条数被列上限截到 300）在 `findings.md`；`read-binding-member`（解 `Control` 的属性袋、从 `DataBindings` 取绑定列名）是新加的 Todo，也是 `fieldName` 撤档后拿"这编辑器绑哪一列"的唯一正路；其余小短板在代码 `todo(claude):` 标着。
9. 口径（已定死，别复活）：**工具不做任何掩码，`--redact` 已删除**；窗口标题、控件显示名、编辑器值、表格单元格一律照原样报告，红线只在"写进文件/工单/仓库"那一刻，由我跑三段扫描（客户词表、本机路径、业务真值）并逐字核对。停靶只用 `stop.flag` 哨兵，不用 kill。
10. 操作顺序会坑人，照做：**`touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag` → `dotnet build` → 起靶**。靶占着 exe 时编译报 MSB3021/MSB3027，会白跑一发旧二进制（本会话踩过两次）。判断文件状态只认 `git diff` 与编译结果，单次 Read/Grep 的回显本会话出过串档。
11. 内部上下文（现网源码路径、速查宿主窗体类型名、列名与 SQL、内部框架类型）**只在记忆里**（见记忆 `winshutter-internal-sources`），仓库里一律写"现网目标／速查宿主窗体类型"这种中性说法——任何一次提交前都照例再扫一遍。
12. 残留：`CtlTarget.exe` pid 12876（36K）在本会话开始前就在，哨兵对它无效，未动。`R:\claude-tmp\formsfix\` 存着这次改前/改后/65 窗体的 6 份基线 JSON，要删由用户点名。
