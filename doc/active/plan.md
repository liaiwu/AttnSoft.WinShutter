# 任务计划：wire-list-controls

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`wire-list-controls`；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md | tail -1` → 从该行读起（2026-12-25 那节＝本任务的实现与验证表，含两处"字段名像、语义不是"的实测坑）
- 已完成任务：`doc/archive/2026-12-24-*/归档.md`（蒸馏）与同目录 `流水.md`（原文）——冷启动不读，别从归档恢复上下文
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** wire-list-controls
- **状态:** **实现完成、靶实测通过（2026-12-25），复核方另两轮就地改动都已复测**：①自有条目档加 `src` 为空门槛；②控制器失败分软/硬两类，硬失败（`nullListSource`／链上没有 `listSource`）优先于自有条目——这条是我复核第一轮提出来、复核方第二轮改的，靶补了假 `DevExpress.XtraEditors.BaseListBoxControl` 一正一反（`dxListOwn`→3 条、`dxListNull`→`nullListSource`）。**复测 26/26 全中、两发值层子树逐字节全等、六工程 0 警告 0 错误**，跑的含全部改动。**已提交并推送：`939f894`**（10 个文件，红线三类扫过）。还差的只有验收第 3 条：4.8 那档新字段名的活进程回显（挂现网要单独点头）
- **上一任务:** `read-form-caption` ＋ 结果 JSON 去转义（已提交）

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
- [x] **wire-list-controls: 上述四条缺口** —— 实现完成，net10 靶一正一反全中，**已提交推送 `939f894`**（2026-12-25）｜ 状态: 不判 complete，收尾差验收第 3 条（4.8 现网回显）← 当前
- [~] wire-list-controls 的收尾：**4.8 活进程命中回显** —— **已跑两发**（`ownitems=["itemsCollection"]` 命中；`owncount`/`mainview`/`datacontroller` 显式 `(未命中)`，现网那批网格没有 `mainView`/`dataController` 这一串，属不适用；gridNotes 实测 0/3 条 → **限流不加**）。**剩**：`listItemsArray`／`itemCount`／`entries` 三档现网没有对应控件、仍未命中——要等用 ListView／ListBox 的画面，或 `TreeListLookUpEdit` 展开后那棵真 TreeList ｜ 状态: 半开（要用户同意再挂目标）
- [x] **`nullListSource` 被自有条目档盖掉**（复核改动带出来的假 0 路）—— 已修（2026-12-25，复核方就地改 `DataSourceResolver.cs`）：控制器失败分软/硬两类，只有「载体字段本身为空」的软失败才让 OwnItems 说话；`nullListSource` 与「基类链上没有 listSource」这两类硬失败优先返回。靶补 `DevExpress.XtraEditors.BaseListBoxControl` 假类一正一反（`dxListOwn`→3 条；`dxListNull`→`nullListSource`），net10 实测通过
- [x] **gridNotes 换成结构化 `unresolved[]`**（现网实测暴露，2026-12-25 已实施）：每条带 `Type`／`SiteName`／`Hwnd`／`Owner`／`OwnerHasHandle`／`Kind`／`Via`／`Note`，与 `tables[]` 同一套身份口径，能按 Hwnd 落回 UIA/Win32 树——现在三条注记前缀全同、两条逐字节相同，指认不了任何一个。连带：判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)`、靶补了"容器有站点、控件无站点"的 `comboPath`、两前端同构键数 72→**81 对齐**（CLI/MCP 差集为空）。契约加键但**不跳号**（未发布、无旧消费方） ｜ 状态: 完成，**未提交**
- [x] **界面位置给两条串（用户口径）** —— 落地为「人读的 `path`（`_parent` 链，段名 顶端窗体标题→站点名→`Slot.CtlName`→类型全名；第三档**两档运行时都 `(未命中)`**）＋机走的 `uiaPath`/`automationId`（UIA 树算）」；与上一条 `unresolved[]` 并成一件事做完。**等长双链按用户决定不做**——`pathCheck` 实测 `DuplicatePaths=0`/`DuplicateIds=0`，一条串已唯一；两条串之间**也没有互校**（旧口径：句柄链＋名字链等长、空段 `?` 占位、逐层互校、对不上停在第几层，2026-12-25 改判，原文见 `findings.md`〈输出契约〉那条括注） ｜ 状态: 完成（**未提交**），待现网复测这两个重复数（同种弹窗开两份可能撞）
- [x] **口径残留清洗**（六处，只动注释与 Markdown）—— 现网推翻的「4.8 有明面 `nameValue`」还剩 5 处未清（含**靶头注释两处**，那是回归 oracle）；「双 Path 互校」这个词与实现不符（等长不做后代码里从没比过）；`.gitignore` 还叫使用者 `--redact`；「输出全 ASCII」两处；`Kind` 的 `tableNotScanned` 与 README 的 `nofield` 两份清单没跟着代码走 ｜ 状态: 完成（**未提交**），详情与验证表见 `progress.md` 同日节
- [ ] **把原生 `TreeView` 接进数据控件白名单**（现网实测暴露的漏）：界面上那个"数据库浏览器"树就是 `System.Windows.Forms.TreeView`，白名单没有它 ⇒ **这棵树在结果里完全消失**。字段两档已钉好：`TreeView.nodes`(4.8)/`_nodes`(net10) : `TreeNodeCollection`，但**集合本体不装数组**——节点真躺在 `TreeNode.children : TreeNode[]`（4.8）里，现有 `CollectionOf` 那条下降路走不通。对路的读法仿 `DataRow`：**堆上枚举 `TreeNode`、按 `treeView` 字段归组**，报「N 个节点、顶层 M 个、`children` 为空≠没有节点（懒填充）」；节点 `text` 要不要报是另一个决定（那棵树里就是服务器名与库名） ｜ 状态: 排队
- [ ] **`currencymanager` 补档**：现网 4.8 那条 `nullListSource` 由 DX 一个视图类报出，它的 currencyManager 不在现有三个候选名里 ⇒ 要么补名字，要么把"currencyManager 也为空＝BindingContext 缺失"降格成"控制器在、行集合为空"——**现在这句话的根据比它说的弱** ｜ 状态: 排队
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

> 勾＝**我实测到的状态**，不是完工判定；判定要用户逐条认可。实测详情见 `progress.md` 2026-12-25 那节的验证表。

- [x] MUST（待确认）：四条缺口各有靶形，且靶的答案写死在 `test/CtlTarget` 注释里（新增类型不许用 `file` 修饰，会被编译器改名）—— **实测过**：①②③④各一正一反，假 DX 类按真全名分层
- [x] MUST（待确认）：解不出来的仍然进 `gridNotes` 分种，**没有任何一种被报成 0 行**（含空列表报"读到 0 条"）—— **实测过**：数据控件 27 → 出表 12 ＋ 注记 14，`GridsUnresolved==len(GridNotes)`，14 条里无一条被报成"表是空的"
- [ ] MUST（待确认）：`_meta.values.fields` 能证伪——新槽位在两档运行时各命中一次，未命中的显式给 `["(未命中)"]` —— **只做了一半**：net10 靶命中 `mainview`/`ownitems`/`owncount`/`collist`/`listitems`，**4.8 那档一次没跑**（要挂现网）
- [x] MUST（待确认）：值层子树同一进程两发逐字节全等（去句柄与计时）；六工程 0 警告 0 错误 —— **实测过**：两发值层子树逐字节全等（去句柄/计时/对象地址；字符数随剔除口径浮动，不当判据），6 个工程逐个核过
- [x] SHOULD（待确认）：TreeList 自有行集合与 ComboBox 的取值走的是同一条 `CollectionOf`，没有新增特例分支 —— **实测过**：`nodesCore` 进 `ColList` 候选，`CollectionOf`/`CountOf` 都没按控件类型分叉
- [ ] MAY（待确认）：长列表条数超上限时输出 `≥N` 而不是 `N` —— **代码有、靶没有**：真实形状都能降到计数字段，造假形状才能命中这条分支（见 D5），**该分支未验**

## 阶段

**当前阶段:** 三个 Phase 都做完（net10 靶实测）；剩 Phase 3 现网回显

### Phase 0: 先查现成答案（本任务硬门槛）
- [x] 查本仓 `DataSourceResolver`／`CollectionOf` 现路径 → 要新增 `MainView`／`OwnItems`／`OwnCount` 三个槽位，并给 `ColList` 补 `_innerList`,`nodesCore`、给 `ListItems` 补 `_entries`,`entries`
- [x] 查权威实现 → **离线读程序集元数据**（DevExpress 25.2 的 Framework＋NetCore 两份、BCL 两档）钉出 `GridControl.mainView/defaultView`、`BaseView.dataController`、`DataControllerBase.listSource`、`TreeList.dataSource/nodes`、`TreeListNodes.nodesCore`、`BaseListBoxControl.dataSource/dataAdapter/items`；再用 `FieldProbe` 在 net10 靶活进程复核
- [x] 靶形设计：每种控件一正一反（反例分别是 `gridNoRows`/`gridBsDead`/`comboEmpty`/`listViewOwn` 的"12 项塞 20px 框"）

### Phase 1: 接线
- [x] ComboBox／ListBox／ListView（走 `ListControl`＋`ListView` 两个基类，自有条目经 `OwnItems`）
- [x] TreeList（含自有行集合 `nodes→nodesCore`；绑表时与网格同一档）
- [x] GridControl 的 `mainView→dataController→listSource` 回退（载体改成 自己→主视图 两档）
- [x] `BindingSource` 解包（`dataSource`→空则 `_innerList`；DataMember 从中间人采用；hops≤3）

### Phase 2: 长列表计数
- [x] `CountOf` 返回 `(Count, Exact)`，四步取数、独立上限 `MaxListElements=1000`，到顶报「≥N」；`CollectionOf` 加带 cap 的重载，列上限不再兼任条数上限

### Phase 3: 现网回显（已跑两发，剩三档没有靶面）
- [x] 4.8 活进程两发：`fields.ownitems=["itemsCollection"]` 命中；`owncount`/`mainview`/`datacontroller`/`gridwrap` 显式 `["(未命中)"]`；`listsource`/`currencymanager`/`listsize` 仍"没用上"（这批网格 `dataSource` 直连，压根没查控制器）
- [x] gridNotes 实际长度：现网两发 **0 条 / 3 条** → 淹屏的担心不成立，**限流不加**
- [ ] `listItemsArray`／`itemCount`／`entries` 三档：现网这画面没有 ListView／ListBox／真 TreeList，得等一个有的界面（或 `TreeListLookUpEdit` 展开后那棵真树）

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

## 遇到的错误与阻塞
- SDK 11 下 `dotnet sln add` 报成功却写空文件 → 手写 `.slnx`；**构建绿了要核对真编了几个工程**
- 靶占着自己的 exe 时编译报 MSB3021/MSB3027，会白跑一发旧二进制 → 顺序固定 `stop.flag → build → 起靶`
- 无阻塞

## 下次会话交接
> 覆盖重写，上限 15 行。写于 2026-12-25（本轮末）：当时为真，动手前先核 `git status --porcelain`、`git log --oneline -3` 现取，别信本文档。

1. **下一步第一件：用户点头后提交这批**（脏项清单现取 `git status --porcelain`，别抄本文档）。这批是三件事叠在一起：①`PathPairing` 回溯键的第二条路（`FromHandle` 补键 ＋ `PathCheck` 五个新数）；②现网实测带出的注释订正（`ctlname` 两档都 `(未命中)`、`currencymanager` 那句断言太弱、原生 `TreeView` 漏在数据控件白名单外——后两条已落 `todo(claude):`）；③2026-12-25 的口径残留清洗（六处，**只动注释与 Markdown、逻辑零改动，但包含公开库的 `.gitignore` 与两份 README**）。已推送两笔：`939f894`（列表控件接线＋复核方三处修复）、`2a8b3d7`（`path`／`uiaPath`／`unresolved[]`）。提交前照第 11 条扫红线。
2. 已实测的基线：靶 `--values` 数据控件 **28** → 出表 **12** ＋ `unresolved` **15**，不变式 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 成立；editors 4；六工程 **0 警告 0 错误**；靶纯 `--values` 两发值层子树逐字节全等；MCP/CLI 值层子树键路径 **81/81**。
3. 回溯键实测数：靶 `Anchored=10 / ViaHandle=0 / NotInUia=0 / HandleFailed=0 / dup=0`；现网（4.8，窗体被未激活停靠页挡住那一发）`Anchored=0 → NotInUia=25 → ViaHandle=25/25`、无超时，两发的 25 条 `uiaPath` 集合一致。
4. 现网 4.8 的字段账：`itemsCollection`／`listItemsArray`／`itemCount`／`dataAdapter`／`listSource` **已命中**；`entries` **仍未命中**；`mainview`／`currencymanager`／`ctlname` 显式 `(未命中)` ⇒ 验收第 3 条只差 `entries`（要一个未绑定的原生 ListBox）与"两档各命中一次"的形式核对。
5. 跑法与期望在 `test/README.md` ＋ 靶头注释：起靶 → `WinShutter.exe --pid <pid> --values [--ui --uia]`；停靶**只放哨兵** `touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag`（禁 kill），顺序固定 stop.flag → build → 起靶；钉字段名用 `test/FieldProbe`（`<pid> <类型子串>`）。
6. 代码里挂着 `todo(claude):` 的三块短板：①原生 **`TreeView` 未接进白名单**——界面上那棵树形库浏览面板在结果里**完全看不见**，且 `TreeNodeCollection` 自己不装数组（节点躺在 `TreeNode.children`），得仿 `DataRow` 堆上枚举 `TreeNode` 按 `treeView` 归组；②`currencyManager` 现网未命中却断言"也为空"（要么补档要么降格措辞）；③`PropertyStore` 解袋（`read-binding-member`）——**两档都没有明面 Name 字段，这条不再是 modern .NET 专属**。
7. 三条坑：①**字段名像≠语义对**——`_itemsCount` 是"排版后可见项数"，4 条读回 0，故意不收（D15）；②**纯数字 `AutomationId` 不是真名**（WinForms 拿 HWND 顶的），写进回溯键就是当场能用、跨启动全废；③**UIA 树只枚举此刻可见的界面**——判"关了还是被挡住"拿**同发的 Win32 树比句柄**（关了句柄归 0，被挡住照旧在树里）。
8. 不变的口径：契约键是 **PascalCase**（三件套里的 camelCase 只是行文，照它取 JSON 会取到空）；`hops` 只列对象之间的边，**旧采集件跳数一律 −1 读**；`--redact` 已删别复活；工具不掩码，红线只在"写进文件／工单／仓库"那一刻。
9. 打现网的规矩：先 `dotnet publish` 重出 x86 产物（`win-x86/publish/` 那份是 2026-12-24 12:31 的，没有此后任何改动）；快照挂起目标几百毫秒到几秒，**每次都要用户单独同意**；结果 JSON 只落本机临时目录，**绝不进仓库**（里面有服务器名、库名、窗体标题）。
10. **本机绝对路径（临时目录、家目录、部署盘符）一律不写进本仓**；已推送历史里那 3 个提交含本机路径，用户裁定不重写，别再提重写历史。
11. **提交前的固定动作**：跑红线扫描（命令与词表在记忆 `winshutter-pii-redline`，要含未跟踪文件与刚写的每一段）。本轮就是它抓到我自己把现网控件名与窗体类名片段写进了代码注释——**清洗之后新写的每一段都得重扫**，扫不过就不提交。
12. 两份 UIA 讨论稿（`doc/uia-walk-cost.md`、`doc/external-tools.md`）按用户要求**不入库**：别提交、别在三件套里建指向；工作树里另一工具留下的记忆目录放着不删。离线读程序集元数据那件一次性工具留在临时目录，按 D6 该不该收进 `test/` 待用户定，**别自己搬**。
13. 别的项目的诊断结论不进本仓（要时读本地记忆），仓库里不建任何"内部备忘"文件；当前不应继续做的：不为体积切分文档、不往 `plan.md` 追加流水（它是每次全读的队列文件）、不主动改现网代码。
14. 顺序建议（大方向已与用户认同）：提交本批 → `TreeView` 接线 → `currencymanager` 补档或降格 → 把 UIA「超时后 worker 不取消」从 `uia-perf-attribution` **单拆先做** → `table-column-fingerprint` → 才开 `sample-and-diff`（现场结果表常无名，没指纹它的 diff 不可信）。**写阶段（点击/改值）另立任务，权限模型要用户定**；`pathCheck` 的 `DuplicatePaths`/`DuplicateIds` 就是"要不要把层级互参加回来"的触发器。
15. 现值只有一处：`progress.md`〈仍然成立〉块（**20 条已到上限**，再加就得先合并同类，不许删条目凑数）；块与任何节冲突时以块为准，并当场改掉节里那句。
