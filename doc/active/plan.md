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
- **状态:** 在跑（代码与验证都完成，待认可验收标准）

## 目标
引擎做成无入口的 `WinShutter.Core`，CLI 与 MCP 两个前端共用它和同一份 JSON 契约。

## 范围
- In：三个工程 + 解决方案 + 中央包管理；`SchemaVersion`；假数据靶与元工具入 `test/`
- Out：`net48` 目标、双位数发布、控件值、采样对比、任何写操作

## Todo
- [ ] split-core-cli-mcp（#1）: 三层骨架——Core 引擎库 ＋ CLI ＋ MCP ｜ 状态: 在跑
- [ ] read-control-values（#2）: 读编辑器值与网格数据，写进 Core ｜ 状态: 排队 ｜ Blocked by: split-core-cli-mcp
- [ ] sample-and-diff（#3）: `--watch` 前台 ring ＋ MCP 会话内 `diff` ｜ 状态: 排队 ｜ Blocked by: read-control-values
- [ ] dual-bitness-release（#4）: x86/x64 自包含发布 ＋ 位数 launcher ＋ golden 回归 ｜ 状态: 排队 ｜ Blocked by: split-core-cli-mcp
- [ ] read-from-dump（#5）: 值层接到 dump ｜ 状态: 排队 ｜ Blocked by: read-control-values
- [ ] ui-portrait（#6）: 单 JSON 画像 ｜ 状态: 排队 ｜ Blocked by: read-control-values, dual-bitness-release
- [ ] add-net48-target: Core/Cli 加 `net48`（免装运行时，UIA 原生）｜ 状态: 排队 ｜ Blocked by: split-core-cli-mcp
- [x] fix-arch-precheck —— complete（改动在工作区，未提交）
- [x] fix-lockcount-sentinel —— complete（改动在工作区，未提交）
- [x] fix-log-encoding —— complete（改动在工作区，未提交）
- [ ] unify-log-emit: 一处写两汇（日志＋`Warnings`/`_meta`），格式补子系统段 ｜ 状态: 排队
- [ ] keep-partial-uia-on-timeout: UIA 超时时保留"已采完的顶层窗口"子树（要周期性发布快照才不竞争）｜ 状态: 排队 ｜ 当前取舍见 `findings.md`〈三条采集路〉

## 验收标准
- [x] MUST: `dotnet build -c Release` 0 警告 0 错误（六个工程）
- [x] MUST: Core 无入口，被两个前端共用
- [x] MUST: CLI 与 MCP 输出同一份 JSON 契约（键路径逐条比）
- [x] MUST: stdout 只有结果 JSON／协议帧，日志只在 stderr
- [x] MUST: 同一目标两发的结果可比对——两棵树的节点路径序列与线程栈逐帧一致
- [x] SHOULD: runId 同进结果 `_meta` 与每行日志；`--log-json` 逐行可解析；`--log-file` 按天滚动
- [ ] SHOULD: `--help`（现在无参数才出用法）
- [ ] MAY: 靶进程的期望输出固化成 golden 件 ｜ 归 `dual-bitness-release`

## 阶段

**当前阶段:** 完成，待验收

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
- [ ] 真实业务进程上验 ｜ 需单独获准，归 `dual-bitness-release`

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
> 覆盖重写，上限 15 行。写于 2026-12-23：当时为真，动手前先核对分支与未提交改动。

1. 从 `doc/active/progress.md` 的〈仍然成立〉块接手，别翻历史节找现值。
2. 下一步：`read-control-values`（值层直接写进 Core）。三条 `fix-*` 小债已做完，别再找它们。
3. `47557bf` 已提交上一批小债；工作区现有本轮代码复核的未提交改动（Core/Cli/Mcp ＋ 三个 test 靶），提交需用户点头。
4. 现在不该做的：写操作、把 `net48` 掺进别的事。
5. 改 `ThreadInfo.LockCount` 或 `_meta` 语义前，先读 `findings.md`〈输出契约〉那两条——契约的约定是"字段缺席＝没读到"。
