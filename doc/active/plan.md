# 任务计划：values-gap-closeout

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`values-gap-closeout`（值层现网缺口收口）；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md | tail -1` → 从该行读起（末节＝**源码全读**带出的 6 处口径残留已清；往前一节是原生 TreeView 接入 ＋ currencyManager 降格，32/32 实测）
- 已完成任务：`doc/archive/2026-12-24-*/归档.md`（蒸馏）与同目录 `流水.md`（原文）——冷启动不读，别从归档恢复上下文
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** values-gap-closeout
- **状态:** 在跑。前两刀（①`currencyManager` 断言按三态降格 ②原生 `TreeView` 接入，新契约一根 `treeViews[]`）已 net10 靶实测 32/32 并**已提交推送**；2026-12-25 另把 `src/`＋`test/` 全读一遍，清掉 6 处口径残留（只动注释与 Markdown，**未提交**）。下一刀按用户裁定的顺序是 `typed-dataset-derive`
- **上一任务:** `wire-list-controls` —— 用户 2026-12-25 裁定 **complete**（按技能规矩落成 **complete with warnings**，两条 warning 见 `archive/2026-12-25-wire-list-controls/归档.md`）；**已归档并推送**

## 目标
把现网实测暴露出来的值层缺口逐条收掉：**界面上有的要看得见、数出来的要对、说不清的必须明说**。不新增机制，不为可测性造形状。

## 范围
- In：`currencymanager` 措辞降格、原生 `TreeView` 接入、`typed-dataset-derive`（认派生表/派生行）、UIA 超时后停止标志 ＋ MCP host 互斥
- Out：`uia-walk-subprocess`（子进程隔离——唯一能保证"真停止压目标"的做法，但要单独评估代价）、绑定列名（`read-binding-member`）、采样对比（`sample-and-diff`）、双位数发布、任何写操作

## Todo
- [x] split-core-cli-mcp（#1） —— complete｜ 见 `archive/2026-12-24-split-core-cli-mcp/归档.md`（MAY 的 golden 回归移交 `dual-bitness-release`）
- [x] discover-targets ／ one-line-permission-hint ／ fix-arch-precheck ／ fix-lockcount-sentinel —— complete（已提交）
- [x] read-control-values（#2） —— complete｜ 见 `archive/2026-12-24-read-control-values/归档.md`（含 `--help` 与撤 `fieldName`）
- [x] resolve-datasource-generic（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-resolve-datasource-generic/归档.md`
- [x] forms-ownership（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-forms-ownership/归档.md`
- [x] find-referrers —— complete｜ 见 `archive/2026-12-24-find-referrers/归档.md`（含取目标的嵌套类型口径与另一条复核线的 5 处修复）
- [x] read-form-caption ＋ 结果 JSON 去转义 —— complete（已提交）｜ 窗体标题按两档读（4.8 兑现、modern .NET 的 `_text` 是空壳）；中文不再转义成 `\uXXXX`
- [x] **wire-list-controls** —— complete with warnings（用户 2026-12-25 裁定 complete，同日归档）｜ 见 `archive/2026-12-25-wire-list-controls/归档.md`（蒸馏）与同目录 `流水.md`（原文）｜ 两条 warning：`entries` 现网从未命中（已挪下面待办）、「≥N」分支按 D5 不造靶永久未验
- [ ] **`entries` 一档的现网命中**（从 wire-list-controls 挪出来，别把整件任务吊着）：判据写死可证伪——现网某一发 `_meta.values.fields.entries` 给出 `["_entries"]` 或 `["entries"]` 才算过；只出现 `["(未命中)"]` 不算。等一个有未绑定原生 ListBox 的画面，或 `TreeListLookUpEdit` 展开后下拉宿主里那棵真 TreeList ｜ 状态: 排队（要用户同意才挂现网）
- [x] **`nullListSource` 被自有条目档盖掉**（复核改动带出来的假 0 路）—— 已修（2026-12-25，复核方就地改 `DataSourceResolver.cs`）：控制器失败分软/硬两类，只有「载体字段本身为空」的软失败才让 OwnItems 说话；`nullListSource` 与「基类链上没有 listSource」这两类硬失败优先返回。靶补 `DevExpress.XtraEditors.BaseListBoxControl` 假类一正一反（`dxListOwn`→3 条；`dxListNull`→`nullListSource`），net10 实测通过
- [x] **gridNotes 换成结构化 `unresolved[]`**（现网实测暴露，2026-12-25 已实施）：每条带 `Type`／`SiteName`／`Hwnd`／`Owner`／`OwnerHasHandle`／`Kind`／`Via`／`Note`，与 `tables[]` 同一套身份口径，能按 Hwnd 落回 UIA/Win32 树——现在三条注记前缀全同、两条逐字节相同，指认不了任何一个。连带：判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)`、靶补了"容器有站点、控件无站点"的 `comboPath`、两前端同构键数 72→**81 对齐**（CLI/MCP 差集为空）。契约加键但**不跳号**（未发布、无旧消费方） ｜ 状态: 完成，已提交 `d325434`
- [x] **界面位置给两条串（用户口径）** —— 落地为「人读的 `path`（`_parent` 链，段名 顶端窗体标题→站点名→`Slot.CtlName`→类型全名；第三档**两档运行时都 `(未命中)`**）＋机走的 `uiaPath`/`automationId`（UIA 树算）」；与上一条 `unresolved[]` 并成一件事做完。**等长双链按用户决定不做**——`pathCheck` 实测 `DuplicatePaths=0`/`DuplicateIds=0`，一条串已唯一；两条串之间**也没有互校**（旧口径：句柄链＋名字链等长、空段 `?` 占位、逐层互校、对不上停在第几层，2026-12-25 改判，原文见 `findings.md`〈输出契约〉那条括注） ｜ 状态: 完成（已提交 `d325434`），现网三发实测 `DuplicatePaths=0` / `DuplicateIds=0`
- [x] **口径残留清洗第二轮（六处，只动注释与 Markdown）** —— 全读源码带出的，都是上轮清洗漏的：契约 XML 注释两处仍把内部虚拟根写成 `TreeNode+CollectionNode`（D19 已推翻它，而这两处会被 IDE Hover／文档工具直接读出去）、`DataBases` 注释里那条"TreeView 白名单里没有它"的 `todo(claude):` 已过期（读法正是同一个文件已实现的）、`ClrLayout` 树那四档"还没在活进程上钉过"与 net10 靶已钉冲突、靶头注释把已接入的树写成"完全看不见"（靶头是回归 oracle）、`test/README.md` 把已被 A/B 否掉的"前台/可见性"归因当现值写。逻辑零改动 ｜ 状态: 完成（**未提交**）｜ 验证表见 `progress.md` 同日节
- [x] **口径残留清洗**（六处，只动注释与 Markdown）—— 现网推翻的「4.8 有明面 `nameValue`」还剩 5 处未清（含**靶头注释两处**，那是回归 oracle）；「双 Path 互校」这个词与实现不符（等长不做后代码里从没比过）；`.gitignore` 还叫使用者 `--redact`；「输出全 ASCII」两处；`Kind` 的 `tableNotScanned` 与 README 的 `nofield` 两份清单没跟着代码走 ｜ 状态: 完成，**已提交推送 `d325434`**，详情与验证表见 `progress.md` 同日节
- [x] **把原生 `TreeView` 接进值层**（现网实测暴露的漏）—— 落地为**独立一根** `_meta.values.treeViews[]`（身份四件套 ＋ `TopLevelNodes`/`NodesOnHeap`/`Texts`/`TextsTruncated`/`Note`）＋ 四个计数，不进 `tables[]`/`unresolved[]`、不计入 `GridsFound`；`TreeNode` 走与 `DataRow` 同一条堆枚举归组（net10 实测 `_treeView`/`_parent`/`_text`/`_root` 全命中）。节点 text 按用户裁定**报**。判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal==TreeNodesSeen`（靶 5+1+2==8），**32/32 断言全中** ｜ 状态: 完成，**已提交推送 `9cd5779`**｜ 遗留：4.8 那档四个字段名未验（靠命中回显证伪，认不出时退 `parent==0` 并在 note 里说明）；`VirtualMode` 与未 Databind 的层没有 TreeNode 实例，`NodesOnHeap` 只是下限
- [x] **`currencymanager` 断言降格**（前半件）—— `SafeFirst` 把"这条类型链上没这个字段"与"字段在、值为空"折成同一个 `IsNull`，现网那一发于是拿**没读到**当**确认为空**。改成 `lay.Find` 拿字段本身、按三态各说各话 ｜ 状态: 完成（**已提交推送 `9cd5779`**）
- [ ] **`currencymanager` 补候选名**（后半件）—— 现网装的 DX 版本这个字段到底叫什么仍无活进程证据，**不猜名字**；要用 `test/FieldProbe` 在有 `nullListSource` 的那个视图类上钉出来再登记 ｜ 状态: 排队（要挂现网）
- [ ] **`typed-dataset-derive`：认派生表与派生行**（`findings.md`〈值层〉记着的静默缺陷）—— ADO 那几类按类型全名精确比，typed DataSet 的派生类型一律不认；**判点实为 6 处**（表侧 3＋行侧 1＋`Classify` 的 `dataView`/`dataSetTable`），清单与一发 grep 在 `findings.md`〈值层〉第一条（行号会漂，别再抄进本文件）。改成走 `ClrLayout.DerivesFrom`（现成、带缓存），靶补派生假表/假行一正一反 ｜ 状态: 排队 ｜ ⚠ 三条硬约束：①**表侧与行侧必须同批改**，只改表侧会把今天诚实的 `unresolved` 换成 `rowCount` 假 0；②补靶后**先在未改代码上跑一发**，钉今天到底报 `unresolved` 还是把列数当条数报成 `objectList`；③认派生类后 `TablesSeen` 会变，**28/12/15 基线与靶期望要重跑**
- [ ] meta-closed-but-alive-forms: `_meta.values.closedButAliveTopForms`——顶层且无句柄的窗体计数，现在靠人工数 ｜ 状态: 排队
- [ ] table-column-fingerprint: 表的**列名指纹**——现场结果表 `TableName` 常为空串，跨快照只能按行列数认；与"多网格共一张表时 owner 只取第一个"一并做（见 `findings.md`〈窗体归属与标题〉） ｜ 状态: 排队
- [ ] read-binding-member: 解 `Control` 的 PropertyStore 属性袋，从 `DataBindings` 里 `PropertyName=="EditValue"` 那条取 `BindingMemberInfo.BindingField`；契约键已定 `editors[].bindingMember`，**要连原始路径一起报** ｜ 状态: 排队
- [ ] sample-and-diff（#3）: `--watch` 前台 ring ＋ MCP 会话内 `diff` ｜ 状态: 排队 ｜ Blocked by: table-column-fingerprint
- [ ] dual-bitness-release（#4）: x86/x64 自包含发布 ＋ 位数 launcher ＋ golden 回归 ｜ 状态: 排队
- [ ] read-from-dump（#5）: 值层接到 dump ｜ 状态: 排队 → **待重判，这一刀可能不用写代码**（2026-12-25 首跑 dump：值层本来就读得出来——editors 4／tables 12／TablesSeen 15／树 2 棵 8 节点，与同一进程的活体那一发同数；给不了的只有 UIA 那两个回溯键，位数要靠 `--arch` 告知）。剩下的要紧事是拿一份**真实现场的 x86 ＋ 4.8 转储**复核一遍再判 complete，而不是新增机制
- [ ] ui-portrait（#6）: 单 JSON 画像 ｜ 状态: 排队 ｜ Blocked by: dual-bitness-release
- [ ] add-net48-target: Core/Cli 加 `net48`（免装运行时，UIA 原生） ｜ 状态: 排队
- [ ] unify-log-emit: 一处写两汇（日志＋`Warnings`/`_meta`），格式补子系统段 ｜ 状态: 排队
- [ ] keep-partial-uia-on-timeout: UIA 超时时保留"已采完的顶层窗口"子树 ｜ 状态: 排队
- [ ] uia-walk-cancel: **超时后 worker 不取消**——从 `uia-perf-attribution` 拆出来单独先做（用户裁定）。⚠ 别按"加个 volatile 标志即可"做：`findings.md`〈三条采集路〉那条调研已写明标志只在节点边界生效、**拦不住在途请求与卡死的 provider**，托管包装 `System.Windows.Automation` 也不暴露连接/事务超时。这一刀只做能做的部分：节点边界停止标志（把撞满 `MaxNodes=5000` 的约 310 s 压到"当前这一次调用返回"）＋ **MCP host 互斥**（上一发没结束就拒下一发，防长活进程里两发叠着压目标）。`PathPairing` 的 `FromHandle` worker 是同一条缺陷的第二处，一起带上 ｜ 状态: 排队
- [ ] uia-walk-subprocess: 把 UIA 遍历放**子进程、超时即终止**——目前唯一能保证"真停止压目标"的做法，代价（apartment、序列化、启动开销）要单独评估再动 ｜ 状态: 排队 ｜ Blocked by: uia-walk-cancel
- [ ] uia-perf-attribution: 给 UIA 遍历加分项计时 ＋ `GetRuntimeId()` 往返基线探针（只写 `--verbose` 日志，不动契约），据数字定"属性打包"还是"去 `IsOffscreen`" ｜ 状态: 排队
- [ ] uia-dropout-cause: **什么条件下控件会从 UIA ControlView 树里消失**——靶上 `comboPath` 在一个实例 6 发全掉、另一个 14 发全不掉，"被挡住"这条解释已被 A/B 否掉；定不住就只能靠 `pathCheck` 三条等式自证，`Anchored` 的绝对值不能拿来下结论 ｜ 状态: 排队（**2026-12-25 前进一小步**：临时靶实测「祖先窗体 `Visible=false` ⇒ 必掉、`FromHandle` 能补回」是硬条件；但靶上 `comboPath` 是在**可见**主窗里掉的，不是同一个条件，所以仍未定住。`Notes` 那条同构已另法钉死）
- [ ] meta-tool-into-test: 离线读程序集元数据那件工具（PEReader 直读 TypeDef＋FieldDef，当初钉 `mainView`/`nodes`/`nodesCore`/`_entries` 的名字）按 D6 收进 `test/`（用户 2026-12-25 定了方向，改过上次"不收"的意见）。**搬之前先清掉里面的本机路径、补正式 CLI 参数与 `test/README.md` 跑法**，不原样拷进去；进 `.slnx` 后要核对确实编了 7 个工程 ｜ 状态: 排队
- [ ] name-visible-window-filter: `--name` 消歧时用"有无可见主窗"再筛一层 ｜ 状态: 排队
- [ ] **靶头注释两处自相矛盾**（回归 oracle 自己错，下一个人会误判成工具回归）：① 22-25 行把表里躺的 GUID 值当**期望输出**写，实际那列按设计报 «不会解»；② `--many-forms 65` 期望「识别到 68 个」实测 **70**（`GhostHeldForm`／`GhostFreeForm` 两个幽灵窗体没算进账），报出的 `bulkForm` 因此到 **0055** 而非 0057 ｜ 状态: 排队（只改注释，不碰逻辑）
- [ ] **本轮三个临时靶要不要收进 `test/`**：typed DataSet 形状（派生表／派生行／派生 DataSet）、越六道上限的形状（45 表／320 列／250 行／46 树／250 text）、隐藏窗体那一发（`Show()` 后 `Visible=false`，稳定触发 `PathCheck.Notes`）。D6 说靶进解决方案防烂掉，D5 说不为分支可测造假形状——隐藏窗体那一发价值最高（把同构检查从"等现网撞"变成可复跑），另两个偏分支覆盖 ｜ 状态: 等用户裁定

## 验收标准（当前任务 values-gap-closeout）
> agent 自拟，**逐条待用户确认**；勾＝我实测到的状态，不是完工判定。实测详情见 `progress.md` 2026-12-25 各节的验证表（末节＝本轮全本地验证）。

- [x] MUST（待确认）：**树不进那三根**——`TreeView` 不出现在 `tables[]`、不出现在 `unresolved[]`、不计入 `GridsFound`，只在 `treeViews[]`；同时原有判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 不因接入而破 —— **实测过**：靶 28/12/15/15 与 editors 4 全部不变
- [x] MUST（待确认）：**节点账不能静默丢**——`sum(NodesOnHeap) + TreeNodesUnowned + TreeNodesInternal == TreeNodesSeen` 成立（**前提：树没被截**；`MaxTreeViews` 截过后内部根按全部树累计、`NodesOnHeap` 只算报出的那些棵，等式不同域，见 `findings.md`〈界面上的树〉），虚拟根与游离节点各有名字 —— **实测过**：靶 `5 + 1 + 2 == 8`，两发 full 各验一遍
- [x] MUST（待确认）：`currencyManager` 那一档**不再拿"没读到"当"确认为空"**——`(未命中)` 时措辞必须说"没能据此判断 BindingContext" —— **实测过**：靶两条 `nullListSource` 的 note 都改了口径，`fields.currencymanager` 仍如实 `(未命中)`
- [x] MUST（待确认）：值层仍然可复现 —— **实测过**：纯 `--values` 两发去 `RunId`/计时后逐字节等；六工程 0 警告 0 错误
- [x] MUST（待确认）：两前端仍然同构 —— **钉死了**（2026-12-25 补）：固定 8 发矩阵（threads／ui／uia／values／values+ui+uia／attach+values／referrers ＋ 一发隐藏窗体专靶）→ CLI **279**／MCP **279**，差集 **0/0**；`--dump` 那一发另比也是 139/139。缺的那条 `PathCheck.Notes[]` 靠"窗体 `Show()` 后置 `Visible=false`"稳定触发，两侧都在（旧：217/216 差这一条，因为 MCP 14 发没撞上触发条件；换数法就不可比，只跟同矩阵的历史比）
- [ ] MUST（待确认）：树这一路在 **.NET Framework 4.8 活进程**上至少命中一次（`_root`/`treeView`/`parent`/`text` 四档的裸名档）—— **没跑**，要挂现网（单独点头）；那一发还要顺带钉 `root` 认不出时退 `parent==0` 会不会把虚拟根那条文本一起报进 `Texts`（`findings.md`〈界面上的树〉倒数第二条，代码读出来的形状、未实测）
- [x] SHOULD（待确认）：**文本四态各长得不一样**——真文本／空串（确实没有）／空集合（确实没有节点）／字段缺席（那档没认出来），差额写进 `note` —— **实测过**：靶 `treeEmpty` 给 `[]`、`treeNative` 给 5 条 Ordinal
- [x] MAY（待确认）：`MaxTreeViews`/`MaxTreeTexts` 两道截断 —— **临时靶验到顶**（46 棵→40、250 条 text→200，逐树 `TextsTruncated` 与 `_meta` 两处都写）；仓库靶仍不覆盖，按 D5 不为分支可测改仓库靶形 ⇒ **不可复跑**。⚠ 截断那发同时暴露等式不同域（`80+46+0 ≠ 386`），见 `findings.md`〈界面上的树〉——这条不是新缺陷，但"等式每发都成立"那句话要加前提"树没被截"

## 阶段（当前任务）

**当前阶段:** Phase 1 已做完、net10 靶实测 32/32、**已提交推送 `9cd5779`**；下一刀 Phase 2

### Phase 0: 先查现成答案（本任务硬门槛）
- [x] 查本仓另一侧 → `TreeNode` 归组照抄 `ValueReader.cs` 的 `DataRow`（堆枚举 + 按字段归组，不要求树先被扫到）；`DerivesFrom` 已现成带缓存
- [x] 查活进程 → `test/FieldProbe` 在 net10 靶钉出 `TreeNode` 的 `_treeView`/`_parent`/`_text`（`children:TreeNode[]` 也钉到了，但**没用**：节点数从归组来、不从 children 数，所以这档没登记），并钉出 **`TreeView._root` 与 `TreeNodeCollection._owner` 同指一个普通 TreeNode**（这一步推翻了"按 `+CollectionNode` 类型名筛"的第一版做法）
- [x] 靶形一正一反 ＋ 边界：`treeNative`（3 顶层、其中 1 个带 2 子）／`treeEmpty`（空树）／`orphan`（new 出来没 Add）

### Phase 1: 措辞降格 ＋ 树接入 —— 已完成（net10 靶 32/32）
- [x] `currencymanager` 三态降格（补名那半件挪回队列）
- [x] `treeViews[]` 一根 ＋ 四个计数 ＋ 等式；树进回溯键认领（`ValueItems` 口径含树）
- [x] 节点 text 按用户裁定报；上限只卡条数

### Phase 2: `typed-dataset-derive`
- [x] 列全判点 → **6 处**（表侧 3＋行侧 1＋`Classify` 的 `dataView`/`dataSetTable`），清单与 grep 在 `findings.md`〈值层〉；同条改判：假 0 是半改之后的形状
- [x] 在**未改代码**上先跑派生靶一发（2026-12-25，用的仓库外临时靶，不是补进 `test/` 的靶形）：两条都报 `unresolved`，**不是** `objectList`——`CountOf` 落空，因为 `_columnCollection` 不在 `ColList` 候选名里。结论与复跑手段见 `findings.md`〈值层〉与 `progress.md` 同日节
- [ ] 改 `DerivesFrom`（**表侧与行侧同批**）→ 靶补派生假表/假行一正一反 → **重跑 28/12/15 基线与两前端同构**

### Phase 3: `uia-walk-cancel`（节点边界标志 ＋ MCP host 互斥）
- [ ] 先测：超时后到底还在发多少跨进程请求（别只按 74 ms/节点推算）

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
- D15：不把 ListBox 的 `_itemsCount` 收进条数档（实测 4 条项读回 0，它是"排版后可见项数"那一类）
- D16：`_meta.values` 的 grids 键名不改（语义变宽由 gridNotes／`tables[].Grids` 带的类型名自证；改名要连带两前端与文档，收益只有好听）
- D17：不为「≥N」那条计数分支造专用靶形（真实形状都能降到计数字段；分支保留并标未验）
- D18：树节点的 `text` **照报**（否的是"那棵树里是服务器名与库名，所以值层别取"——不掩码是已定死口径，摘要归写文件那一步）
- D19：内部虚拟根**按 `TreeView._root` 的地址扣**（否的是第一版按类型名 `+CollectionNode` 筛：实测它是普通 TreeNode，筛不掉，导致节点数与顶层数一起错）
- D20：树**不塞进** `tables[]`/`unresolved[]`/`GridsFound`（否的是"接到现成的两根上少写点代码"——那等于假报"这里本该有一张表"，还让那条判据等式背不该背的事）

## 遇到的错误与阻塞
- SDK 11 下 `dotnet sln add` 报成功却写空文件 → 手写 `.slnx`；**构建绿了要核对真编了几个工程**
- 靶占着自己的 exe 时编译报 MSB3021/MSB3027，会白跑一发旧二进制 → 顺序固定 `stop.flag → build → 起靶`
- 树这一路连踩两次四态合并（虚拟根按类型名猜不中、空树的 `[]` 被折成字段缺席）——都是**先把形状打出来才发现的**，见 `progress.md` 2026-12-25 最后一节
- 「靶上 `ViaHandle` 必须为 0」这条旧口径被实测推翻（`comboPath` 真会掉出 ControlView 树）→ 靶上钉等式，不钉单个数。⚠ **但"为什么掉"我第一版归因成"前台/可见性"，A/B 实验把它否了**（挡住时 8/8 不掉、另一个实例 6/6 都掉、再一个 14/14 都不掉）→ 归因收回，进 `findings.md`〈待决问题〉与下面这条待办
- `dotnet build -c Debug` 第一次在 `test/FieldProbe` 上报过 `NETSDK1047`（"指定的 framework 为 net10.0-android"），单工程与整解决方案重跑都是 6 工程 0 警告 0 错误、**未复现**，也没动任何配置——真撞上时先重跑一次再说，别按 android 去查 csproj
- 本机造 dump：共享运行时（`Microsoft.NETCore.App/*/createdump.exe`）那份**已不接受 pid 参数**（报 "The pid argument is no longer supported"），Windows Performance Toolkit 那份接受——下次造 dump 直接用 WPT 那份
- 停自己起的无窗口进程：`taskkill /PID` 不加 `/F` 停不掉（阻塞在 `Sleep` 的 console 程序没有消息循环、收不到关闭请求）；且在 Git Bash 里要写 `//PID`，单斜杠会被 MSYS 当路径转走
- 无阻塞

## 下次会话交接
> 覆盖重写，上限 15 行。写于 2026-12-25（本轮末）：当时为真，动手前先核 `git status --porcelain`、`git log --oneline -3` 现取，别信本文档。
1. **git 定性**：前两刀与 6 处口径修复都已提交推送（哈希现取 `git log --oneline -3`）。本轮"把本地能验的一次验完"只往三件套写，**没有改一行代码**，这批文档改动还没提交——提交前照旧跑红线扫描（命令与词表在记忆 `winshutter-pii-redline`，含未跟踪文件与刚写的每一段），扫不过就不提交；**本机绝对路径一律不写进本仓**（已推送历史里含它的那几个提交，用户裁定不重写，别再提）。
2. **有意不入库的两项**：`doc/uia-walk-cost.md`、`doc/external-tools.md` 两份讨论稿别提交、也别在三件套里建指向；另一工具留下的记忆目录放着不删。那件离线读程序集元数据的一次性工具**已定收进 `test/`**（Todo `meta-tool-into-test`），搬之前先清掉里面的本机路径、补正式 CLI 与 README。
3. **下一刀 `typed-dataset-derive` 的入口**：读 `findings.md`〈值层〉倒数两条——判点 **6 处**与那发 grep 在前一条，后一条是顺序硬约束（**别只改表侧**，那会把今天诚实的 `unresolved` 换成 `rowCount` 假 0）。"先在未改代码上跑一发钉现状"**已做完**（临时靶：派生表与派生 DataSet 直绑都报 `unresolved`，不是假 0；`CountOf` 不会把列数当条数，因为 `_columnCollection` 不在 `ColList` 候选名里）⇒ 直接进改代码那步，改完重跑靶基线（`TablesSeen` 会变）与那 8 发同构矩阵。
4. **当前不应继续做的**：别猜 `currencyManager` 候选名（没有活进程证据就不猜）；别擅自挂现网——快照要挂起目标几百毫秒到几秒，**每次单独同意**，且先 `dotnet publish` 重出 x86 产物，结果 JSON 只落本机临时目录；`Anchored`/`ViaHandle` 的**绝对值**不能拿来下结论（成因未定，待办 `uia-dropout-cause`）。
5. **仓库外的临时件**（本轮新增，一概没进仓库）：靶期望断言器（71 条）、两前端同构矩阵驱动、三个临时靶（typed DataSet 形状／越六道上限的形状／隐藏窗体触发器）、net48 持锁探针、一份带堆转储。要不要按 D6 收进 `test/` 已列成待办等裁定——**在裁定之前这些都不可复跑**，`progress.md` 同日节是它们唯一的记录。
6. **顺序（用户裁定）**：`typed-dataset-derive` → `uia-walk-cancel`（节点边界标志＋MCP host 互斥，**别按"加个 volatile 即可"做**，见 `findings.md`〈三条采集路〉）→ `table-column-fingerprint` → 才开 `sample-and-diff`；`uia-walk-subprocess` 单独评估。**写阶段（点击/改值）另立任务，权限模型要用户定。**
7. **其余现值一律回 `progress.md`〈仍然成立〉块查，本文件不复述**：靶基线、回溯键三条等式、两前端同构差额、跑法与停靶哨兵顺序、口径不变项都在块里；代码里 `todo(claude):` 挂在哪几处用 `grep -rn "todo(claude):" src test` 现取。块 **20 条已到上限**，再加先合并同类，不许删条目凑数；块与任何节冲突时以块为准，并当场改掉节里那句。
