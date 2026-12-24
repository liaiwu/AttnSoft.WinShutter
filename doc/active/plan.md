# 任务计划：wire-list-controls

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`wire-list-controls`；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md | tail -1` → 从该行读起；**本任务还没有日期节**（块就是全部现值）
- 已完成任务：`doc/archive/2026-12-24-*/归档.md`（蒸馏）与同目录 `流水.md`（原文）——冷启动不读，别从归档恢复上下文
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** wire-list-controls
- **状态:** 排队（未开工）
- **上一任务:** `split-core-cli-mcp`（#1）complete，已归档

## 目标
把"通用数据源解析"从两类网格扩到**现场真正在用的那些控件**，并且不再有一种解不出来被报成"表是空的"。

## 范围
- In：ComboBox／ListBox／ListView／TreeList 接线（含 TreeList 自有的行集合）、GridControl 的 `mainView → dataController` 回退一跳、`BindingSource` 解包、无计数字段的长列表条数不被列上限截
- Out：绑定列名（`read-binding-member`）、采样对比（`sample-and-diff`）、双位数发布、任何写操作

## Todo
- [x] split-core-cli-mcp（#1） —— complete｜ 见 `archive/2026-12-24-split-core-cli-mcp/归档.md`（MAY 的 golden 回归移交 `dual-bitness-release`）
- [x] discover-targets ／ one-line-permission-hint ／ fix-arch-precheck ／ fix-lockcount-sentinel —— complete（已提交）
- [x] read-control-values（#2） —— complete｜ 见 `archive/2026-12-24-read-control-values/归档.md`（含 `--help` 与撤 `fieldName`）
- [x] resolve-datasource-generic（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-resolve-datasource-generic/归档.md`
- [x] forms-ownership（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-forms-ownership/归档.md`
- [x] find-referrers —— complete｜ 见 `archive/2026-12-24-find-referrers/归档.md`（含取目标的嵌套类型口径与另一条复核线的 5 处修复）
- [x] read-form-caption ＋ 结果 JSON 去转义 —— complete（已提交）｜ 窗体标题按两档读（4.8 兑现、modern .NET 的 `_text` 是空壳）；中文不再转义成 `\uXXXX`
- [ ] **wire-list-controls: 上述四条缺口** ｜ 状态: 排队 ← 当前
- [ ] meta-closed-but-alive-forms: `_meta.values.closedButAliveTopForms`——顶层且无句柄的窗体计数，现在靠人工数 ｜ 状态: 排队
- [ ] table-column-fingerprint: 表的**列名指纹**——现场结果表 `TableName` 常为空串，跨快照只能按行列数认；与"多网格共一张表时 owner 只取第一个"一并做（见 `findings.md`〈窗体归属与标题〉） ｜ 状态: 排队
- [ ] read-binding-member: 解 `Control` 的 PropertyStore 属性袋，从 `DataBindings` 里 `PropertyName=="EditValue"` 那条取 `BindingMemberInfo.BindingField`；契约键已定 `editors[].bindingMember`，**要连原始路径一起报** ｜ 状态: 排队
- [ ] sample-and-diff（#3）: `--watch` 前台 ring ＋ MCP 会话内 `diff` ｜ 状态: 排队
- [ ] dual-bitness-release（#4）: x86/x64 自包含发布 ＋ 位数 launcher ＋ golden 回归 ｜ 状态: 排队
- [ ] read-from-dump（#5）: 值层接到 dump ｜ 状态: 排队
- [ ] ui-portrait（#6）: 单 JSON 画像 ｜ 状态: 排队 ｜ Blocked by: dual-bitness-release
- [ ] add-net48-target: Core/Cli 加 `net48`（免装运行时，UIA 原生） ｜ 状态: 排队
- [ ] unify-log-emit: 一处写两汇（日志＋`Warnings`/`_meta`），格式补子系统段 ｜ 状态: 排队
- [ ] keep-partial-uia-on-timeout: UIA 超时时保留"已采完的顶层窗口"子树 ｜ 状态: 排队
- [ ] uia-perf-attribution: 给 UIA 遍历加分项计时 ＋ `GetRuntimeId()` 往返基线探针（只写 `--verbose` 日志，不动契约），据数字定"属性打包"还是"去 `IsOffscreen`"；同一刀带上**超时后 worker 不取消**那条缺陷（按实测均值推算还要再压目标约 310 s）｜ 状态: 排队
- [ ] name-visible-window-filter: `--name` 消歧时用"有无可见主窗"再筛一层 ｜ 状态: 排队

## 验收标准
> 以下由 agent 自拟，**逐条待用户确认**；未确认前不得当作完工依据。

- [ ] MUST（待确认）：四条缺口各有靶形，且靶的答案写死在 `test/CtlTarget` 注释里（新增类型不许用 `file` 修饰，会被编译器改名）
- [ ] MUST（待确认）：解不出来的仍然进 `gridNotes` 分种，**没有任何一种被报成 0 行**（含空列表报"读到 0 条"）
- [ ] MUST（待确认）：`_meta.values.fields` 能证伪——新槽位在两档运行时各命中一次，未命中的显式给 `["(未命中)"]`
- [ ] MUST（待确认）：值层子树同一进程两发逐字节全等（去句柄与计时）；六工程 0 警告 0 错误
- [ ] SHOULD（待确认）：TreeList 自有行集合与 ComboBox 的取值走的是同一条 `CollectionOf`，没有新增特例分支
- [ ] MAY（待确认）：长列表条数超上限时输出 `≥N` 而不是 `N`

## 阶段

**当前阶段:** 未开工；开工前先做 Phase 0

### Phase 0: 先查现成答案（本任务硬门槛）
- [ ] 查本仓 `DataSourceResolver`／`CollectionOf` 现路径，确认接四种控件要新增哪几个槽位
- [ ] 查权威实现（DevExpress 侧控件的 listSource／controller 层次与 TreeList 自有集合），记录"哪条链在哪个版本成立"
- [ ] 靶形设计先定：每种控件的正例＋"解不出"的反例各一个

### Phase 1: 接线
- [ ] ComboBox／ListBox／ListView
- [ ] TreeList（含自有行集合）
- [ ] GridControl 的 `mainView→dataController` 回退
- [ ] `BindingSource` 解包

### Phase 2: 长列表计数
- [ ] 无 `_size` 时的条数不再共用列上限（300），单独上限或输出 `≥N`

## 已做决策
> 一行一个，只留"否了什么"；理由、代价、翻案条件在 `archive/*/归档.md` 与 `findings.md`。

- D1：Core 不解析参数、不写 stdout、不配 sink
- D2：不依赖 console sink 的重定向参数（stderr 汇自写）
- D3：不在前端各写一套序列化 options
- D4：不为 `net48` 提前双目标
- D5：不写自造单测当回归（改跑"同一目标两发逐帧比"）
- D6：靶与元工具进解决方案（不让它们烂掉）
- D7：`LockCount` 取不出不报 -1 哨兵（按未读）
- D8：位数不匹配不整体失败（只跳托管那层）
- D9：工具不自己决定抹什么（`--redact` 整体删除，红线移到写文件那一刻）
- D10：链头不当一跳（`hops` 只列对象之间的边，0 跳合法）
- D11：不按地址直接取前 N 个目标（先按 本体→嵌套→编译器生成 排完再截）
- D12：不用 `IsDisposed` 判窗体死活性（改报 parent／句柄／是否在界面树）
- D13：不把 `fieldName` 当绑定来源（整列撤，列名等新契约键 `bindingMember`）
- D14：不为"文件小"切分 progress（读取量与体积解耦才是判据）

## 遇到的错误与阻塞
- SDK 11 下 `dotnet sln add` 报成功却写空文件 → 手写 `.slnx`；**构建绿了要核对真编了几个工程**
- 靶占着自己的 exe 时编译报 MSB3021/MSB3027，会白跑一发旧二进制 → 顺序固定 `stop.flag → build → 起靶`
- 无阻塞

## 下次会话交接
> 覆盖重写，上限 15 行。写于 2026-12-24：当时为真，动手前先核对分支与未提交改动（`git status --porcelain`、`git log --oneline -3` 现取，别信本文档）。

1. **当前任务 `wire-list-controls`（排队，未开工）**；开工先做 Phase 0（查现成答案：本仓 `DataSourceResolver`/`CollectionOf` 现路径 ＋ 权威实现里各控件的 listSource/controller 层次），别直接写解析分支。上一批任务全部归档在 `doc/archive/2026-12-24-*/`。
2. 现值只有一处：`progress.md`〈仍然成立〉块（本轮已补进"窗体标题两档""结果 JSON 不转义中文"）。块与任何节冲突时以块为准，并**当场改掉节里那句**。
3. `wire-list-controls` 的验收标准 6 条是 agent 自拟的、**全标"待确认"**——用户逐条认可之前不得据此判 complete，也不得说"验收已过"。
4. **两份 UIA 讨论稿按用户明确要求不入库**：`doc/uia-walk-cost.md`、`doc/external-tools.md` 留在工作区未跟踪——别提交、别在三件套里建指向（本轮待办已去掉那处指向）；要把结论留下来就写进 `findings.md`。
5. **提交前的固定动作**：跑红线扫描（命令在记忆 `winshutter-pii-redline`，要含未跟踪文件与归档件）。**清洗之后新写的每一段都得重扫**——两处历史漏网都是清洗后自己写进去的。扫不过就不提交。
6. **本机绝对路径（临时目录、家目录、部署盘符）一律不写进本仓**：要指"存在某个本机基线件"就用中性说法。已推送历史里那 3 个提交含本机路径，用户裁定不重写，别再提重写历史。
7. 工作树里另一个工具留下的记忆目录：用户裁定放着不删，且已被忽略规则挡住不会入库，别再提议删。
8. **链语义变过一次**：`hops` 只列对象之间的边（跳数比旧采集件少 1）、`rootsSwept` 三种情形为 false、数组目标不报 `size`。比对旧件一律按 −1 读，别拿"链变短"当修好的证据。
9. **要用 x86 产物打现网必须先重新 publish**：CLI 的 `win-x86/publish/` 那份产物是今天 12:31 编的，**没有此后的任何改动（含本轮的标题与去转义）**。
10. 别的项目的诊断结论（含上一轮那个"关窗不释放"的三处根）**不进本仓**，需要时读本地记忆；仓库里不建任何"内部备忘"文件。
11. 当前不应继续做的：不动 `--redact`（已删，别复活）；不为体积切分文档；不往 `plan.md` 追加流水（它是每次全读的队列文件）；不主动改现网代码——那属另一个仓，要用户单独点头。
12. **值层已在 .NET Framework 4.8 活进程上跑通**（本轮第一次）：`--list` 认目标 → `--values --ui --uia` → `--referrers` 一条龙，Framework 那档私有字段名全部命中并回显到 `_meta.values.fields`；`progress.md`〈仍然成立〉里 Framework／`LockCount` 那句"未验"已相应改写，别再当完全未知。
13. **本轮的方法论教训（已写进 findings）**：拿一档实测给两档下口径，后果是那个字段连 `ClrLayout` 槽位表都没进，因此既不命中也不报 `(未命中)`，静默。新加读取档前先问"另一档我钉过吗"；没钉过就留候选名让 `fields` 回显，**不要改道走系统 API 绕开回显**。
