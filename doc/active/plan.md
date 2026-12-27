# 任务计划：values-gap-closeout

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`values-gap-closeout`（值层现网缺口收口）；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md | tail -1` → 从该行读起（末节＝**2026-12-27（续）：已提交推送 `9c6dca9`；待裁项裁完（D35–D42）**；往前一节是 2026-12-27 绑定列名＋两发之差落地、复核修完 11 处、本地判据全部重跑；再往前是 12-26（续）采现网定树那案，再往前是 net48 双目标／MetaProbe／`Trace`／双位数发布。提交状态一律现取（`git status --porcelain`、`git log --oneline`），本文档不记；已提交的最早一刀是 UIA 取消＋打包＋归属 `8112116`）
- 已完成任务：`doc/archive/2026-12-24-*/归档.md`（蒸馏）与同目录 `流水.md`（原文）——冷启动不读，别从归档恢复上下文
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** values-gap-closeout
- **状态:** 在跑。①② 已提交；12-27 这一批（绑定列名、两发之差、双位数 golden、⑮ 掉出树的成因、复核 11 处、慢 provider 上第一次跑通超时那一刀与计时归因）**已提交推送 `9c6dca9`**。待裁项 2026-12-27 已裁完（D35–D42，见「已做决策」与 `progress.md` 2026-12-27（续）节），Todo 只剩两类：**已裁待开工**——D35 差分报回溯键三数、D36 off-screen 子树裁剪（只做显式开关）、D37 `--slow-uia` 收进靶、D38 host 互斥闸跟 worker 走、D40 属性袋按 key 对号读 Name／标题、D41 计时归因提级 `Information`，外加 `uia-roundtrip-baseline-invalid`；**挂现网**——`uia-cached-onsite-verify`、`read-from-dump`（D39 不开 `ignoreMismatch`，等同构建 4.8 dac）、`currencymanager` 补候选名、`entries` 命中。`ui-portrait` 按 D42 暂排后。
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
- [x] **口径残留清洗第二轮（六处，只动注释与 Markdown）** —— 全读源码带出的，都是上轮清洗漏的：契约 XML 注释两处仍把内部虚拟根写成 `TreeNode+CollectionNode`（D19 已推翻它，而这两处会被 IDE Hover／文档工具直接读出去）、`DataBases` 注释里那条"TreeView 白名单里没有它"的 `todo(claude):` 已过期（读法正是同一个文件已实现的）、`ClrLayout` 树那四档"还没在活进程上钉过"与 net10 靶已钉冲突、靶头注释把已接入的树写成"完全看不见"（靶头是回归 oracle）、`test/README.md` 把已被 A/B 否掉的"前台/可见性"归因当现值写。逻辑零改动 ｜ 状态: 完成（已提交 `7e1fb2e`）｜ 验证表见 `progress.md` 同日节
- [x] **口径残留清洗**（六处，只动注释与 Markdown）—— 现网推翻的「4.8 有明面 `nameValue`」还剩 5 处未清（含**靶头注释两处**，那是回归 oracle）；「双 Path 互校」这个词与实现不符（等长不做后代码里从没比过）；`.gitignore` 还叫使用者 `--redact`；「输出全 ASCII」两处；`Kind` 的 `tableNotScanned` 与 README 的 `nofield` 两份清单没跟着代码走 ｜ 状态: 完成，**已提交推送 `d325434`**，详情与验证表见 `progress.md` 同日节
- [x] **把原生 `TreeView` 接进值层**（现网实测暴露的漏）—— 落地为**独立一根** `_meta.values.treeViews[]`（身份四件套 ＋ `TopLevelNodes`/`NodesOnHeap`/`Texts`/`TextsTruncated`/`Note`）＋ 四个计数，不进 `tables[]`/`unresolved[]`、不计入 `GridsFound`；`TreeNode` 走与 `DataRow` 同一条堆枚举归组（net10 实测 `_treeView`/`_parent`/`_text`/`_root` 全命中）。节点 text 按用户裁定**报**。判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal==TreeNodesSeen`（靶 5+1+2==8），**32/32 断言全中** ｜ 状态: 完成，**已提交推送 `9cd5779`**｜ 遗留：4.8 那档四个字段名未验（靠命中回显证伪，认不出时退 `parent==0` 并在 note 里说明）；`VirtualMode` 与未 Databind 的层没有 TreeNode 实例，`NodesOnHeap` 只是下限
- [x] **`currencymanager` 断言降格**（前半件）—— `SafeFirst` 把"这条类型链上没这个字段"与"字段在、值为空"折成同一个 `IsNull`，现网那一发于是拿**没读到**当**确认为空**。改成 `lay.Find` 拿字段本身、按三态各说各话 ｜ 状态: 完成（**已提交推送 `9cd5779`**）
- [x] **`read-binding-member`** —— **完成并实测（2026-12-27）**：`ClrLayout` 新增属性袋槽位与 `EditValueBindingOf`，`editors[].bindingMember` ＋ `bindingPath`（原始路径一起报）、`_meta.values.bindingBagsUnread` 分"没解出来"与"确实没绑"。**关键取舍：不按袋的 key 号码找**——`PropertyStore.CreateKey()` 就是 `s_currentKey++`，号码由静态字段声明顺序决定、跨 BCL 版本必漂；改成"按类型找到 `ControlBindingsCollection` ＋ 让它自己的 `_control` 回认归属"，条目下降复用 `CollectionOf`（modern 是 `_list:List<Binding>`、4.8 是 `items`，同一条路）。实测：靶 `CODE`/`""`、`K`/`明细A`、反面（绑 Text）缺席、`bagsUnread=0`；**真 4.8 活进程（自建临时靶）x64 与 x86 两发都对**。⚠ 袋里的 **Name 没做**（要按 key 下标走 `Dictionary` 的 `Entry[]`，已裁 D40 做、另立 Todo），`todo(claude):` 留在 ClrLayout
- [ ] **属性袋按 key 对号读 Name／关窗标题（已裁：做，D40）** —— 目标：modern 档 `Control.Name` 与"关掉的窗体标题"两格（`Slot.CtlName`/`Slot.CtlText` 现在拿不到属性袋里的字符串）；做法：读**目标进程自己的**静态 key 字段取号码（不写死号码、不假设声明顺序），再在袋的条目数组按 key 对号取 `_object`（4.8 是 `objEntries` 的 `Key`＋`Value1`，modern 是 `Dictionary<int,Value>._entries` 按 `key`）；取不到／结构不符照旧字段缺席，**不得报成空串**；期望先钉进靶头（modern＋4.8 各一正一反）｜ 状态: 已裁（D40），待开工
- [x] **`sample-and-diff`（#3）** —— **完成并实测（2026-12-27）**：独立文档 `DiffReport`（不进 `CaptureReport`）＋ Core `SnapshotDiff` 与 `SnapshotDiff.Ring`（带锁）；CLI `--watch <秒> [--watch-count n]` → **stdout 变 NDJSON**（一行一份，--help 里写明），MCP 加第三个工具 **`diff`**（默认比最近两发，可按 runId）；配对键：编辑器 `Hwnd`、表 `Fingerprint@ownerHwnd`、窗体 类型＋站点名＋**标题**。差分一轮进了 SameCheck（`RunMcp` 加 Tool 维度、diff 不注入 pid、**ok 条件要求差分两侧都在**——"两边都没有"也算过的话这检查就是假的）。实测：静态靶 diff 全空（正确）、变化靶值变 2／新增 11／`forms 1→2`、`closedButAliveTopForms 0→1`、`窗体 +` 出现。修掉一个真缺陷：`FormKey` 只按 类型＋站点名 ⇒ 同类无站点的窗体增删完全看不见
- [x] **`uia-dropout-cause`** —— **成因钉住（2026-12-27）**：条件是**目标主窗被最小化**——最小化后从根走的 **ControlView 与 RawView 两棵树同时**不再枚举该窗口的子窗口（本靶 30→23 个 HWND），而 `IsControlElement` 仍是 T、每个 HWND 用 `FromHandle` 都拿得到 ⇒ **结构漏接**，不是"被判非控件"，也不是可见性/遮挡。对照实测：正常实例 12/12 一条不掉，最小化实例 3/3 各掉 1 条（`Anchored 15→14`、`ViaHandle 0→1`、`HandleFailed 0`）。这条把旧记录里三件怪事一次解释干净：同一实例 6 发全掉（那个实例当时是最小化的）、另一实例 14 发全不掉、"拿第二个实例挡在前面反而不掉"（遮挡≠最小化）。复现法：**手工把靶主窗最小化**（`ShowWindow(h, SW_MINIMIZE)` 后回读 `IsIconic=True` 再采）——本轮已用这法在仓库靶上复现，期望钉进靶头 **⑮**；昨日那个临时探针在仓库外、已不在盘上，**不进仓库**。按 D5 不为它加专用靶形（`--hidden` 已钉住另一条件）
- [ ] **`currencymanager` 补候选名**（后半件）—— 现网装的 DX 版本这个字段到底叫什么仍无活进程证据，**不猜名字**；要用 `test/FieldProbe` 在有 `nullListSource` 的那个视图类上钉出来再登记 ｜ 状态: 排队（要挂现网）
- [x] **`typed-dataset-derive`：认派生表与派生行**（`findings.md`〈值层〉记着的静默缺陷）—— ADO 那几类按类型全名精确比，typed DataSet 的派生类型一律不认；**判点实为 6 处**（表侧 3＋行侧 1＋`Classify` 的 `dataView`/`dataSetTable`），清单与一发 grep 在 `findings.md`〈值层〉第一条（行号会漂，别再抄进本文件）。改成走 `ClrLayout.DerivesFrom`（现成、带缓存），靶补派生假表/假行一正一反 ｜ 状态: 完成（2026-12-25：六处判点走 `ClrLayout.AdoOf`，靶 81/81 两发，新基线 **32/14/16**、`TablesSeen 17`、`RowsSeen 34`）｜ ⚠ 三条硬约束：①**表侧与行侧必须同批改**，只改表侧会把今天诚实的 `unresolved` 换成 `rowCount` 假 0；②补靶后**先在未改代码上跑一发**，钉今天到底报 `unresolved` 还是把列数当条数报成 `objectList`；③认派生类后 `TablesSeen` 会变，**28/12/15 基线与靶期望要重跑**
- [x] **`meta-closed-but-alive-forms`** —— `_meta.values.closedButAliveTopForms`（＝`forms` 里 `Hwnd==0` 的个数，**截断前按全量数**）｜ 状态: 完成｜ 实测：默认靶 `forms 5 / 这一档 4`；`--many-forms 65` → **69**（`forms` 仍只报 60，两数不同域）；`--hidden` → `forms 6` 而这一档**仍 4**（藏起来≠无句柄）。期望钉进靶头 **⑫**，net10 与 net48 两份产物各打一发都对
- [x] **table-column-fingerprint（含多网格归属）** —— complete（2026-12-25，靶 31/31、两前端同构 282/282）｜`tables[].Fingerprint`＝表名＋列名（**schema 键，不是实例键**——第一发只喂列名，靶上七张单列都叫 `K` 的表撞成一个键）＋ `tables[].Owners[]` 按控件各带一份归属 ｜ 见 `findings.md`〈窗体归属与标题〉与 `progress.md` 同日节
- [ ] **差分没报回溯键那三个数**：`SnapshotDiff.DiffCounters` 不列 `pathCheck` 的 `Anchored`／`ViaHandle`／`NotInUia`——2026-12-27 实测中途最小化主窗那一拍，差里只看得见 `uiaNodes 142→87`，"1 条改走 `FromHandle` 补回"完全看不见，而它属于 `DiffCounters` 注释自己写的"覆盖率漂移最该看见"那一类。加三行即可 ｜ 状态: **已裁（D35）：做**——就报 `anchored`／`viaHandle`／`notInUia` 三数（两发或任一发没开 `--uia`／`pathCheck` 缺席时不报，不造数），待开工；改完把 SameCheck 实测数按 `test/README.md` 那行重登
- [x] **`dual-bitness-release`（#4）** —— complete（代码 12-26、golden 回归 12-27）：`Properties/PublishProfiles/win-{x86,x64}.pubxml`（self-contained、**目录**产物）＋ `src/WinShutter.Launcher/`（net48：问位数→原样转发，输出**字节直拷**）＋ `tools\publish-both.cmd` ｜ 实测：`publish\` 三件套成型；x64 靶→x64、`SysWOW64` 起的 32 位进程→x86（`ToolBitness` 两向都对）；与直跑的差异只有实时字段（`UserObjects`、靶线程数、UIA 用时）｜ **golden 回归已跑（2026-12-27）**：`tools\publish-both.cmd` 重出后，同一活靶上 直跑／`publish\x64`／launcher 三份**键路径 264/264、双向差集 0**，值层抹掉耗时字段后**逐字节等**；x86 那一路第一次拿**真 32 位托管进程**（WoW64 powershell）复跑：launcher 自选 x86（`ToolBitness=x86`、16 线程读得到）、`publish\x86` 同数、`publish\x64` 打它 **exit 4** ｜ complete（跑法在 `tools\publish-both.cmd` 与 `test/README.md`，逐条数据在 `progress.md` 2026-12-27 节）｜ 旧：同一天早些时候那份用的是**自建 net48 `PlatformTarget=x86` 临时靶**（`publish\x86` 与 launcher 41/41、x64 打它 exit 4），那靶在仓库外、已不在盘上，**同一批判据本轮换 WoW64 powershell 重跑过**
- [ ] read-from-dump（#5）: 值层接到 dump ｜ 状态: 排队 → **这一刀的拦路石已钉住（2026-12-27）**：真 4.8 x86 全量 dump 里 runtime 认得出，**DAC 过不去**（本机那份 `mscordacwks.dll` 与 dump 里的 4.8.10008.0 构建不匹配，`CreateDacInstance 0x80131c30`）⇒ 要么拿到同构建 dac、要么开 `ignoreMismatch` 硬读——**已裁（D39）：不开**，只认同构建 dac（`--dac` 指定或符号服务器拿到对应 mscordacwks）；拿不到就如实报错。另一条现场事实：`comsvcs.dll MiniDump` 造的 dump ACL 只给 SYSTEM/Administrators，工具读不了 ⇒ 造 dump 得用 dbghelp 自己那条路。值层在 net10 dump 上首跑本来就读得出来（editors 4／tables 12／树 2 棵 8 节点，与活体同数），UIA 那两个回溯键给不了、位数靠 `--arch` 告知
- [ ] ui-portrait（#6）: 单 JSON 画像 ｜ 状态: **已裁（D42）：暂排后**（排在「已裁待开工」那串之后）；将来开工主键用 **HWND**（与 `editors[].Hwnd`／`Owners[].Hwnd`／`UiNode.Hwnd` 同一把钥匙），装哪些子系统到开工时再定
- [x] **`add-net48-target`** —— Core 与 Cli 都是 `net10.0-windows;net48` ｜ 状态: 完成｜ net48 侧手写 `WindowsBase`/`UIAutomationClient`/`UIAutomationTypes` ＋ `System.Text.Json`（10.0.16：下界被 ClrMD→Azure.Core 顶到 10.0.3，而那发带两条 NU1903）；缺的 BCL 成员补在 `Polyfills/Downlevel.cs`（**只补同名同语义的**），改调用点的只有 6 处。**实测**：net48 产物打 net10 活靶三路全通（`UiaNodes 139`、`pathCheck` 三等式闭合、值层账与 net10 逐项相同）⇒ "4.8 的托管 UIA 客户端可能没有带 `CacheRequest` 的导航重载"这句担心被证伪。**仍未验**：它打真 4.8 活进程
- [x] **`unify-log-emit`** —— 新增 `Core/Logging/Trace.cs`：Core 46 处 `Log.*` ＋ 24 处 `Warnings.Add` ＋ Unread/Truncated 全改走一处；`StderrSink` 多一个 `[sub]` 段 ｜ 状态: 完成｜ **前提**：结果里的 `Warnings`/`gridNotes` 文本一个字节不动（那是靶头与 README 的 oracle），子系统段只加在日志侧。实测落点 `[values] 18 [core] 7 [uia] 2 [path] 1 [cli] 1`。⚠ 中途把文本改结构化属性时用了 `{Message}`，Serilog 给字符串加引号 ⇒ 整行被引号包住，改 `{Message:l}` 才对
- [x] **`keep-partial-uia-on-timeout`** —— **complete（2026-12-27 慢 provider 第一次真跑）**：超时只输出**已采完的顶层窗口**、`unread` 记 `uia.ui.partialWindows`，一个都没采完才退化成整次作废记 `uia.ui`；CLI 与 MCP 两侧都验到，worker 在节点边界留 `Information` 收手 ｜ ⚠ 已知后果不变：部分树会让没走到的窗口里的控件落到 `ViaHandle`/`HandleFailed`，等式仍闭合、绝对值要连着"树不完整"那句一起读
- [x] **`uia-walk-cancel`** —— complete（2026-12-25，实测在 MCP host ＋ 慢 provider 上跑通；已提交 `8112116`）｜节点边界停止标志 ＋ `PathPairing` 的 `gaveUp` ＋ MCP host 互斥都做完并验穿；两处修正记在 `findings.md`〈三条采集路〉（取消那一路必须留 `Information` 级痕迹；`Walk` 从循环静默退出来，事后要补一次 `ThrowIfCancellationRequested`）
- [x] **`uia-property-packing`** —— complete（2026-12-25；已提交 `8112116`）｜走 `TreeWalker` 的 `CacheRequest` 重载 ＋ 读 `Cached`（参照 FlaUI 的 UIA2 路线，没新增 COM 互操作）；靶上形状逐字段全等、收益只有 **−8.6%** ⇒ 证据说明单价不在属性个数上，剩下的力气归下面那条裁节点 ｜ 见 `progress.md`/`findings.md` 同日
- [ ] uia-trim-offscreen-subtree: **不再往 off-screen 子树里下探**——按外部实测"provider 每元素固定 0.4~0.5 ms、请求几个属性几乎不影响"，这是唯一能砍单价的一刀（靶上 53/139 节点屏外、现网约 56% 是菜单/面板/表头/文本/分隔条这类低信息节点）。**但它改输出形状**：树里少节点、`Path` 的 `#序号` 与 `ChildCount` 跟着变、README「能看到菜单项与列头」那句承诺要改 ⇒ 已裁（D36）：**做，但只作为显式开关、默认关**——CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`；只裁"节点自身 `IsOffscreen=true` 的子树"（该节点自己照报、子节点不下探）；开启时必须在输出里留自述（裁掉几棵子树／几个节点，`Warnings` 或专用计数），不许静默少节点；README「能看到菜单项与列头」改成"默认能；开了裁剪后屏外菜单／列头不在"；provider 的 `IsOffscreen` 不可信时可能误裁，开关自担。默认行为与 139 节点／308 等同构数一律不动 ｜ 状态: 已裁（D36），待开工
- [ ] uia-cached-onsite-verify: 现网一发比对 **`Cached` 读法与旧采集件**——provider 可以整体忽略缓存请求，那时读到的是类型默认值（`Name=""`／`IsOffscreen=false`／`NativeWindowHandle=0`），正是本仓库反复栽的"没读到伪装成确实没有"。验法：同目标同画面，比节点数、比这几格的分布，与 `Fields`/`Warnings` 一起看 ｜ 状态: 排队（**挂现网要单独点头**）
- [ ] uia-walk-subprocess: 把 UIA 遍历放**子进程、超时即终止**——目前唯一能保证"真停止压目标"的做法，代价（apartment、序列化、启动开销）要单独评估再动 ｜ 状态: 排队，**性价比判断已经有数了（2026-12-27 基线修好后）**：一次裸往返 ≈0.5 ms，而慢靶每元素 45 ms、现网 46~74 ms 都花在 **provider 侧固定成本** ⇒ 子进程**省不了单价**，它买到的只有"能真停"；而"真停"这一格 D38 修完闸跟 worker 走之后也补上了一半。⚠ 顺带：`mcp-mutex-gap-after-timeout` 那个洞正是"worker 只能等它自己在节点边界收手、杀不掉"的直接后果，两条该一起评
- [x] **`uia-perf-attribution`** —— **complete（2026-12-27 出数）**：慢 provider 上 `60003 ms ＝ FindAll 70 ＋ 导航 41230（50 次、单均 824.6 ms）＋ 缓存属性读 1.0 ＋ 其余 18702` ⇒ 单价不在属性个数上。**D41 也已做（2026-12-27）**：这行汇总从 `Debug` **提级 `Information`**（每发 `--uia` 一行、不进 JSON 契约；`--quiet` 起仍没有），host 里从此看得见；两条尾巴（基线假 0、host 看不见）都已收掉
- [x] **`uia-roundtrip-baseline-invalid`** —— **已修并跑出真数（2026-12-27）**：探针从 `GetRuntimeId()`（客户端必缓存 ⇒ 假 0）换成读**不在打包清单里的 `IsEnabled`**，并紧跟一发**对照**＝读已缓存的 `Name`——没有对照，"基线 0.5 ms"仍分不清是往返便宜还是根本没出进程。实测：默认靶 `裸往返 0.477 ms ／ 对照 0.0011 ms`、`导航单均 0.831 ms`；`--slow-uia 40` 靶 `0.870 ms ／ 0.0008 ms`、`导航单均 45.3 ms` ⇒ **一次裸往返 ≈0.5 ms，每节点的钱花在 provider 侧固定成本上，不在往返次数上**
- [ ] **`mcp-mutex-gap-after-timeout`** —— **host 互斥在"超时之后"这一格漏了**：`inFlight` 归主线程那一路，主线程 60 s 放弃就放闸，而 worker 还在压目标。实测第二发 capture **0.1 s 内被接受**（`08:51:16.023`），前一发的 worker `08:51:17.679` 才在节点边界收手 ⇒ **两发在同一目标的 UI 线程上重叠 1.7 s**；provider 更慢或卡死时窗口不设上限，且**每超时一发就多留一个 worker**，连点几发会叠出一串并发遍历 ｜ 状态: **已裁（D38）：闸的生命周期跟 worker 走**——主线程超时返回时不释放 `inFlight`，worker 真正退出时（`finally`，含取消／异常路径）才放闸；未退期间新发 capture 立即 `isError`（文案说"上一发 UIA 遍历仍在收手"），不排队。代价：provider 真卡死时该 host 从此拒收直到重启——比并发叠遍历压同一目标安全；`ServerInstructions` 写明 ｜ 待开工
- [x] **慢 provider 收进 `test/`：`CtlTarget --slow-uia [毫秒]`（D37）** —— 已落地（2026-12-27）：6 窗 × 12 个 `SlowControl`（基类是 `Label`，**只改耗时不改形状**）在 `WM_GETOBJECT` 上睡 N ms，默认 200、默认关 ⇒ 33/14/16 与 142 节点那套基线一个数都不动；消息泵走 `Application.Run`（这条栽过两次）；**不进 SameCheck 矩阵**。实测：`--slow-uia 40` → 256 节点、导航单均 **45.3 ms**、缓存属性读 3.0 ms ⇒ 睡眠确实压在每元素上。期望与跑法：靶头 **⑯** ＋ `test/README.md`（两档：`uia.ui.partialWindows` / 一个窗口都没采完退化 `uia.ui`）
- [x] **`meta-tool-into-test`** —— 落成 `test/MetaProbe/`（PEReader 直读 TypeDef＋FieldDef、不加载程序集；给两份同名程序集并排读只出差异）｜ 状态: 完成｜ ⚠ **原件已不在盘上**（全盘只剩文档提到它），所以按 `findings.md`〈通用解析层〉那条记的规格**重写**，不是搬——"清本机路径"因此天然满足；正式 CLI 参数与 `test/README.md` 跑法都补了，进 `.slnx` 后产物数变成 **11 行**（只数 `.dll` 会漏 net48 那两份 exe）｜ 冒烟：读自己那份 net48 产物，引用面 `mscorlib 4.0.0.0 + UIAutomationClient + System.Text.Json` 正确
- [x] **`name-visible-window-filter`** —— CLR 那层筛完还剩多个，再按 `Process.MainWindowHandle` 筛一层，筛后唯一才认；筛不出就把"有可见主窗的是哪几个 pid"摊进报错 ｜ 状态: 完成｜ 实测：真靶＋**同名无窗托管件**（把 `ThreadTarget.exe` 改名成 `CtlTarget.exe`、留着 `ThreadTarget.dll` 造出来的干扰项）→ 选中真靶并记 `[target] …再按有无可见主窗筛后唯一`；两个都有窗 → 仍拒绝。`unknown` 非空时不许靠这层定案（沿用旧口径）
- [x] **`net48-tree-toplevel`：4.8 现场那棵树"命中了却读错"——已结（2026-12-26，不用等谁给数据，自己采到并定案）** ｜ 状态: 完成｜ 真因三条叠加、**都不是字段名**：① 分组那道 `Contains("TreeNode")` 预筛把类名不含 "TreeNode" 的派生节点整批丢掉；② 留下来的恰好是应用为画"＋"号塞的**占位子节点**（文本天然空），条数与真节点只差 1 ⇒ 数字上看不出漏；③ 派生类声明私有 `root` 遮蔽 BCL 同名字段（4.8 同名才咬，modern 是 `_root`）。**修法**：分组只按 `DerivesFrom`；新增 `ClrLayout.FindDeclaredOn` 把 root/owner/parent/text 四个槽位锁到声明层；`treeViews[].nodeTypes` 按类型记账；`texts` 排序改成空文本最后。靶形 `--custom-tree` A/B/C ＋ 靶头 **⑬** 钉死（A 改前实测 `0/0/[]` 无 note）。⚠ 我在这案上错过两次推论（先猜"认不出 `_root`"，后拿旧构建数字反推"遮蔽没咬到"），教训写进 findings〈界面上的树〉。
- [x] **靶头注释两处自相矛盾**（回归 oracle 自己错，下一个人会误判成工具回归）：① UID 那列按设计报 «不会解»，原注释把表里躺的值当期望输出写；② `--many-forms 65` 的窗体账漏了两个幽灵窗体（实测 70 个、`bulkForm` 到 0055）｜ 状态: 完成，**已提交推送**；顺带把 decimal 尾零（`3000.50` 不是 `3000.5`）也钉进注释
- [x] **临时靶收进 `test/`**（用户裁定"需要就收"）：收——typed DataSet 四形状（随 `typed-dataset-derive` 直接进靶）、`CtlTarget --hidden`（回溯键第二条路与 `Notes` 的确定触发器）、`CtlTarget --gates`（表/列/行/树/text 五道闸一次到顶）、`test/SameCheck/`（8 发同构矩阵，**不含期望值**、不引用 Core）。不收——81 条断言器（期望已在靶头注释，抄第二份必然漂移）、net48 持锁探针（`LockCount` 已结案，代码本身不算它）｜ 状态: 完成（新两个开关默认关，不动基线；期望写进靶头 ⑨⑩）

## 验收标准（当前任务 values-gap-closeout）
> agent 自拟，**逐条待用户确认**；勾＝我实测到的状态，不是完工判定。实测详情见 `progress.md` 2026-12-25 各节的验证表（末节＝本轮全本地验证）。

- [x] MUST（待确认）：**树不进那三根**——`TreeView` 不出现在 `tables[]`、不出现在 `unresolved[]`、不计入 `GridsFound`，只在 `treeViews[]`；同时原有判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 不因接入而破 —— **实测过**：当前基线 33/14/16/16 与 editors 4 全部不变（树接入当时是 28/12/15/15，其后经 typed DataSet 与共表控件各长过一次）
- [x] MUST（待确认）：**节点账不能静默丢**——`sum(NodesOnHeap) + TreeNodesUnowned + TreeNodesInternal == TreeNodesSeen` 成立（**前提：树没被截**；`MaxTreeViews` 截过后内部根按全部树累计、`NodesOnHeap` 只算报出的那些棵，等式不同域，见 `findings.md`〈界面上的树〉），虚拟根与游离节点各有名字 —— **实测过**：靶 `5 + 1 + 2 == 8`，两发 full 各验一遍
- [x] MUST（待确认）：`currencyManager` 那一档**不再拿"没读到"当"确认为空"**——`(未命中)` 时措辞必须说"没能据此判断 BindingContext" —— **实测过**：靶两条 `nullListSource` 的 note 都改了口径，`fields.currencymanager` 仍如实 `(未命中)`
- [x] MUST（待确认）：值层仍然可复现 —— **实测过，但判据口径今天改了**：纯 `--values` 两发**值层部分**（`Editors`／`Tables`／`_meta.Values`）逐字节等；**整份逐字节等已不再成立**——唯一差异是线程栈里同一个 Ip 的帧文本随分层 JIT 的内联决定变（与值层无关，栈那块代码没动）。七工程 0 警告 0 错误
- [x] MUST（待确认）：两前端仍然同构 —— **钉死了**（2026-12-25 补）：固定 8 发矩阵（threads／ui／uia／values／values+ui+uia／attach+values／referrers ＋ 一发隐藏窗体专靶）→ **2026-12-27 起矩阵多了"差分一轮"，数法已换：现值 CLI 308／MCP 308、差集 0/0、rc=0**（逐轮数字的唯一出处是 `test/README.md`；更早那版 282/282 是仓库件 `test/SameCheck/` 第一次真跑出来的数，279/279 出自临时件）；`--dump` 那一发另比也是 139/139。缺的那条 `PathCheck.Notes[]` 靠"窗体 `Show()` 后置 `Visible=false`"稳定触发，两侧都在（旧：217/216 差这一条，因为 MCP 14 发没撞上触发条件；换数法就不可比，只跟同矩阵的历史比）
- [x] MUST（待确认）：**绑定列名不许把"袋没解出来"报成"没绑"**——`_meta.values.bindingBagsUnread==0` 时"这条没有 `bindingMember`"才成立；反面形状（绑 `Text` 而不是 `EditValue`）两个键必须**缺席** —— **实测过**（靶 ⑭：`CODE`/`""`、`K`/`明细A`、`bagsUnread=0`；net48 产物打同一活靶同数）
- [x] MUST（待确认）：**两发之差不得静默截、不得跨进程发差、不得当回归判据**——超上限与表身份键撞车都要落进 `truncated`；`--watch` 第一拍后锁 pid；MCP `diff` 对"只有一发／`prev`=`cur`／未知参数／跨进程"四条全部 `isError` —— **实测过**（数据见 `progress.md` 2026-12-27 节；⚠ 已知没做到的是 Todo「差分没报回溯键那三个数」）
- [x] MUST（待确认）：**UIA 属性打包不得改变输出形状**——树、`Path` 的 `#序号`、`ChildCount`、四态与属性失败计数都按"打包前"那份走 —— **实测过**：临时副本里只把 `UiaWalker.cs` 退回 HEAD 编出改前版，同一靶实例上 `UiA` 子树**逐字段全等**（139/139，双向各一次）。⚠ **现网未验**，挂 `uia-cached-onsite-verify`
- [x] MUST（待确认）：**UIA 超时后不许继续压目标，且收手要看得见** —— **实测过**（MCP host ＋ 只在 `WM_GETOBJECT` 上磨 400 ms 的慢靶）：主线程 60.9 s 返回、worker 64.0 s 留一句 `Information` 日志收手（该靶整树约 70 分钟 ⇒ 省掉约 69 分钟），同 host 第二发 0.5 s 被拒。⚠ 在途那一次与卡死的 provider 仍拦不住（托管路线根本没有连接／事务超时，只有原生 COM 的 `IUIAutomation2` 有）
- [x] MUST（待确认）：树这一路在 **.NET Framework 4.8 活进程**上至少命中一次 —— **命中了**（2026-12-25 现网：`treeViews` 1 棵 6 节点，`treeviewroot`/`treenodetext` 都算命中）。⚠ 但**读错了**：`topLevelNodes=0`、6 条 text 全空串 ⇒ 这条只能算"字段名对上了"，读数不合格，另立 `net48-tree-toplevel` 收尾（我原先推的"认不出 `_root` 就退 `parent==0`、`Texts` 混进虚拟根"被现场**推翻**——现场 `root` 是命中的）
- [x] SHOULD（待确认）：**文本四态各长得不一样**——真文本／空串（确实没有）／空集合（确实没有节点）／字段缺席（那档没认出来），差额写进 `note` —— **实测过**：靶 `treeEmpty` 给 `[]`、`treeNative` 给 5 条 Ordinal
- [x] MAY（待确认）：`MaxTreeViews`/`MaxTreeTexts` 两道截断 —— **仓库靶 `--gates` 可复跑**（41 棵→40、250 条 text→200，逐树 `TextsTruncated` 与 `_meta` 两处都写；期望写死在靶头 ⑩）。⚠ 截断那发同时暴露等式不同域（`288+41+1=330 ≠ 335`），见 `findings.md`〈界面上的树〉——这条不是新缺陷，但"等式每发都成立"那句话要加前提"树没被截"

## 阶段（当前任务）

**当前阶段:** Phase 1–5 已完成并提交推送（12-27 批 `9c6dca9`）。待裁项 2026-12-27 已裁完（D35–D42）：剩两类——**已裁待开工**（D35 差分报回溯键三数、D36 off-screen 子树只做显式开关、D37 `--slow-uia` 收进 `test/`、D38 host 互斥闸跟 worker 走、D40 属性袋按 key 对号读 Name／标题、D41 计时归因提级 `Information`，外加修 `uia-roundtrip-baseline-invalid`）；**挂现网**（`uia-cached-onsite-verify`、`read-from-dump` 要同构建 4.8 dac、`currencymanager` 补候选名、`entries` 命中）。`ui-portrait` 按 D42 暂排后。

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
- [x] 改判点走 `AdoOf`（**表侧与行侧同批**）→ 靶补派生假表/假行一正一反 → 基线与两前端同构都重跑过（靶 32/14/16 → 加共表控件后 33/14/16；同构 282/282）
- [x] 查 GitHub 权威实现（打包这一刀的硬门槛）→ **参照：`FlaUI/FlaUI` 的 `src/FlaUI.UIA2/…` 做法是「托管 `CacheRequest` ＋ `Push/Activate` ＋ 普通 `FindAll`/导航」，并用 `[TestFixture(UIA2)]/[TestFixture(UIA3)]` 两条腿同时测缓存**；`microsoft/axe-windows` 走原生 COM（`CreateCacheRequest`→`AddProperty`→`BuildUpdatedCache`→逐 `Marshal.ReleaseComObject`）。⇒ 结论：**托管路线可行、不必新增 COM 互操作**，但两个硬缺口记在 `findings.md`〈三条采集路〉——没有连接/事务超时、provider 可整体忽略缓存而读回类型默认值
- [x] 反例先读再做：一次 `TreeScope.Subtree` 整树请求在慢 WinForms 上实测 **0.44~0.99x（更慢）**、成本地板是"provider 每元素 0.4~0.5 ms 与属性个数无关"、并有"驱动放弃后 provider 还在建树"的事故报告 ⇒ 刻意**不**走整树请求（D21）

### Phase 3: `uia-walk-cancel`（节点边界标志 ＋ MCP host 互斥）—— 已完成并实测
- [x] 超时后到底还在发多少请求：**没按 74 ms/节点推算，改用慢 provider 实测**——`Join` 60 s 超时后 worker 在 64.0 s 于节点边界收手并留日志；同靶整树要 ~70 分钟
- [x] 取消那一路的可见性：`Log.Debug` 在 MCP host 里根本不显示（host 下限是 Information）⇒ 提级为 `Information`；`Walk` 里循环是"看标志就退出"，不抛 ⇒ 事后补 `ThrowIfCancellationRequested`，否则既无痕迹又发布半棵树
- [x] MCP host 互斥：`Interlocked` 拒而不排队，第二发 0.5 s 拿到 `isError`；`ServerInstructions` 补一句

### Phase 4: 归属按控件各带一份 ＋ 列名指纹 —— 已完成并实测
- [x] `tables[].Owners[]`（新契约类 `TableOwner`）替掉五个标量与 `Grids` 标签串；不按 Label 去重
- [x] `tables[].Fingerprint`＝表名＋列名 FNV-1a-64（**schema 键**），列被截时尾带 `+`；靶加 `gridShared` 共表控件，靶头 tables 段与 ⑪ 同步
- [x] A/B 手法留一份可复用：**临时副本里只把要对比的那个文件退回 HEAD 再编**（`tar --exclude=bin --exclude=obj` ＋ `git show HEAD:<path>`），同一个靶实例上比输出——比"跑两发比时间"可信得多

### Phase 5: 12-27 —— 绑定列名、两发之差、双位数 golden、掉出树的成因，＋慢 provider 上补跑超时那一刀 —— 已完成
- [x] 两条硬门槛都查过现成答案：属性袋读法参照 `dotnet/winforms` 的 `PropertyStore.cs` ＋ 本仓 `CollectionOf` 那条老路（⇒ **不按 key 号码找**，D33）；差分先定"配得上对吗"再写，三个键全用身份，且刻意**不进 `CaptureReport`**（⇒ **不是回归判据、跨进程不发差**，D34）
- [x] 两件"编译过没跑过"用**仓库外自建慢 provider** 跑通（`--slow-uia` 因此没成为阻塞）；顺带查出两条新账（往返基线无效、host 互斥超时后有洞）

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
- D16：`_meta.values` 的 grids 键名不改（语义变宽由 gridNotes／`tables[].Owners[].Label` 带的类型名自证；改名要连带两前端与文档，收益只有好听）
- D17：不为「≥N」那条计数分支造专用靶形（真实形状都能降到计数字段；分支保留并标未验）
- D18：树节点的 `text` **照报**（否的是"那棵树里是服务器名与库名，所以值层别取"——不掩码是已定死口径，摘要归写文件那一步）
- D19：内部虚拟根**按 `TreeView._root` 的地址扣**（否的是第一版按类型名 `+CollectionNode` 筛：实测它是普通 TreeNode，筛不掉，导致节点数与顶层数一起错）
- D20：树**不塞进** `tables[]`/`unresolved[]`/`GridsFound`（否的是"接到现成的两根上少写点代码"——那等于假报"这里本该有一张表"，还让那条判据等式背不该背的事）
- D21：**不用** `TreeScope.Subtree` ＋ 一次 `FindAll` 取回整棵子树（否的是"托管既然支持、一发拿完最省往返"——一次不可取消的请求把"最多卡多久"交给 provider，`MaxNodes` 与停止标志在那一发内部全够不着；代价是每节点仍要一次导航）
- D22：`Fingerprint` **不当表实例身份**（否的是"跨快照配表就靠这一个键"——它是 schema 键，表名与列名都一样的两张表必然同键；实例还得配 `Owners[].Hwnd`）；同时否掉"只喂列名"的第一版（靶上七张单列都叫 `K` 的表撞成一个键）
- D23：这一刀**不换原生 COM**（否的是"既然要超时能力就一步到位上 `IUIAutomation2`"——多一套 interop 依赖与全套 `Marshal.ReleaseComObject`，而超时能力该和 `uia-walk-subprocess` 一起评估，别拆开付两次代价）
- D24：指向同一张表的控件条目**不按 Label 去重**（否的是"同名两条看起来像重复"——一趟堆枚举每个控件只进一次，条数本身就是信息；去重等于把"这里真有两个控件"抹掉）
- D25：`Trace` 的子系统段 `[uia]` **只加在日志侧**，结果里的 `Warnings`/`gridNotes` 一个字节不加前缀（否的是"两边都带前缀才好对齐着查"——那些句子是靶头注释与 README 的回归 oracle，加前缀等于重排整套期望值，换来的只有整齐）
- D26：net48 缺的 BCL 成员一律补成**与 BCL 同名同语义**的扩展（`Polyfills/Downlevel.cs`），调用点不动；只有补不动的（`Index`/`Range` 截断、`Split(char,选项)`、`Marshal.Set/GetLastPInvokeError`、单参 `Zip`）才改调用点（否的是"全部就地改写、一个 polyfill 都不留"——判据是哪种做法留下的**两档差异**更少，不是哪边行数少）
- D27：位数 launcher **不复制任何"该采谁"的判断**，只问位数再转发；判不出就退 x64（否的是"launcher 顺手把 `--name` 也解析了，用户少等一个进程"——判断写两处必然漂移，本仓库已为此清过两轮口径）
- D28：双位数产物发**目录**、不发单文件（否的是 README 原本写的"self-contained 单文件"——不是知道它会坏，而是 ClrMD 找 dac 在解开临时目录后没验过，未验的形态不当结论）
- D29：超时那一路发**"已采完的顶层窗口"快照**（每采完一个窗口换一次引用），不做周期性整树快照、也不再整次作废（否的是"要么竞争要么全丢"——子树建完不再改，拷一层列表就既无竞争又留得住）
- D30：`MetaProbe` 按 `findings.md` 记的规格**重写**（否的是"去 git 历史或临时目录里翻原件"——它从没进过这个仓库，全盘只剩文档提到；重写顺带满足了"不原样拷进来、清掉本机路径"）
- D31：**省代价的名字预筛不得当判据**（否的是"留着 `Contains(\"TreeNode\")` 省几百次基类链查询"——现场代价是整批派生节点漏读，而占位节点条数只差 1，数字上完全隐形；`DerivesFrom` 本就有类型级缓存）。同时否掉"只补一个计数就完事"：账要能当场揭穿错配才叫自述
- D32：语义属于 BCL 那一层的字段一律走 `FindDeclaredOn`（否的是"先派生后基类、命中即返回就够了"——派生类可与 private 基类字段同名且编译器不报 CS0108，命中同名的派生字段是**静默读错**；声明层读不出就当没认出来，绝不退回派生层）
- D33：`PropertyStore` 的属性**不按 key 号码取**（否的是"按 key→值 对号最直接，Name／绑定都躺在袋里，读出号码就能分"——`CreateKey()` 就是 `s_currentKey++`，号码由静态字段的声明顺序决定、跨 BCL 版本必漂；改成按类型找到那个集合、再让它自己的 `_control` 回认归属，身份由两端互证。代价与未做的半件见 `findings.md`〈控件的值〉）
- D34：两发之差**不当回归判据**，跨进程的两发一律不发差（否的是"有了 `diff` 就能替掉 D5 那条'同一发两遍逐帧比'，顺手也支持比两个 pid"——目标在动时线程数与栈文本本来就会飘（实测静态靶两拍之间 `threads 7→8`），而跨进程的差长得完全正常；`--watch` 第一拍后锁 pid，MCP 侧同名不同 pid 也拒）
- D35：差分把 `pathCheck` 的 **`anchored`／`viaHandle`／`notInUia`** 三数计进 `counters`（否的是"有 `uiaNodes` 就够"——最小化主窗那一拍只看得出节点 142→87，看不见 1 条改走 `FromHandle`；这正是覆盖率漂移最该看见的一类。缺 `pathCheck` 的发按缺席／不报，不造数；加完 SameCheck 实测数按 `test/README.md` 重登）
- D36：**off-screen 子树裁剪做，但只做显式开关、默认关**——CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`，只裁"节点自身 `IsOffscreen=true` 的子树"（节点自身仍报），开启时必须留自述（裁了几棵／几节点）不许静默少节点（否的是"默认裁掉省 92%"——它改输出形状，`Path` 的 `#序号`/`ChildCount` 全变，且 provider 的 `IsOffscreen` 可能是假的；也否掉"整棵不做"——现网 92% 屏外的证据值得留这一刀）
- D37：慢 provider 收进 `test/`，做成 **`CtlTarget --slow-uia [毫秒]`**（默认关、不进 SameCheck 默认矩阵）（否的是"探针留仓库外每次现写"——一次性证据随临时盘消失，而超时部分输出、计时归因、D38 的修复都要靠它复跑）
- D38：host 互斥闸**跟 worker 走**——主线程超时返回不放闸，worker 真退出（`finally`）才放；未退期间新发立即 `isError` 不排队（否的是"主线程等 worker 收手"——把 60 s 超时变成无上限等待；也否掉"不修，反正它自己会收手"——provider 卡死时窗口不设上限、每超时一发多叠一个 worker。代价：卡死后该 host 拒收直到重启，接受）
- D39：`read-from-dump` **不开 `ignoreMismatch`**，只认与目标同构建的 dac（`--dac` 或符号服务器拿到对应 `mscordacwks.dll`）；拿不到就如实报错（否的是"先读出来看总比读不到强"——不匹配 dac 可能静默读错，与"没读到不许装成读到了"相冲）
- D40：属性袋**按 key 对号读 Name／关窗标题——做**：读目标进程自己的静态 key 字段取号码（不写死号码、不假设声明顺序），再在条目数组按 key 对号取 `_object`（4.8 `objEntries.Key`＋`Value1`，modern `Dictionary<int,Value>._entries` 的 `key`）；取不到照旧字段缺席、不报空串（否的是"袋里字符串分不开就永远不读"——现代档 Name 与关窗标题两格一直空着；范围只限这两格，不扩到别的属性）
- D41：UIA 计时归因日志**从 Debug 提级到 `Information`**（每发 uia 只出一行汇总、不进 JSON 契约）（否的是"留 Debug、CLI `--verbose` 看"——MCP host 下限是 Information，最需要它的场合零痕迹；与取消收手那句同一先例）
- D42：`ui-portrait` **暂排后**；将来开工主键用 **HWND**（与 `editors[].Hwnd`／`Owners[].Hwnd`／`UiNode.Hwnd` 同一把钥匙），装哪些子系统到开工时再定（否的是"现在就造画像"——形状没核过，也不是当前价值最大的一刀）

## 遇到的错误与阻塞
- SDK 11 下 `dotnet sln add` 报成功却写空文件 → 手写 `.slnx`；**构建绿了要核对真编了几个工程**
- 靶占着自己的 exe 时编译报 MSB3021/MSB3027，会白跑一发旧二进制 → 顺序固定 `stop.flag → build → 起靶`
- 树这一路连踩两次四态合并（虚拟根按类型名猜不中、空树的 `[]` 被折成字段缺席）——都是**先把形状打出来才发现的**，见 `progress.md` 2026-12-25 最后一节
- 「靶上 `ViaHandle` 必须为 0」这条旧口径被实测推翻（`comboPath` 真会掉出 ControlView 树）→ 靶上钉等式，不钉单个数。⚠ **但"为什么掉"我第一版归因成"前台/可见性"，A/B 实验把它否了**（挡住时 8/8 不掉、另一个实例 6/6 都掉、再一个 14/14 都不掉）→ 归因收回，进 `findings.md`〈待决问题〉与下面这条待办
- `dotnet build -c Debug` 第一次在 `test/FieldProbe` 上报过 `NETSDK1047`（"指定的 framework 为 net10.0-android"），单工程与整解决方案重跑都是 6 工程 0 警告 0 错误、**未复现**，也没动任何配置——真撞上时先重跑一次再说，别按 android 去查 csproj
- 本机造 dump：共享运行时（`Microsoft.NETCore.App/*/createdump.exe`）那份**已不接受 pid 参数**（报 "The pid argument is no longer supported"），Windows Performance Toolkit 那份接受——下次造 dump 直接用 WPT 那份
- 停自己起的无窗口进程：`taskkill /PID` 不加 `/F` 停不掉（阻塞在 `Sleep` 的 console 程序没有消息循环、收不到关闭请求）；且在 Git Bash 里要写 `//PID`，单斜杠会被 MSYS 当路径转走
- **自己的探针证伪证错了对象**：不带 `CacheRequest` 形参去调 `GetFirstChild` 再读 `Cached`，抛异常就下结论"托管做不到打包"——真实原因是**没用重载**。证伪之前先确认自己打的是不是要走的那条路（本轮靠查权威实现翻回来）
- `test/SameCheck/` 两处自卡（都是它自己的毛病，不是被测方）：CLI 腿把 pid 当**裸参数**传 ⇒ 八发全部空返回；`Start()` 里同步 `StandardError.ReadToEnd()` ⇒ host 活着时 stderr 永不关闭，MCP 腿起进程就挂住（实测 25 分钟无输出）。⇒ **子进程两条流都要异步抽干**，同步读一条就等于把整个检查押在它的关闭上
- 用 python `subprocess.run(capture_output=True)` 驱动长流程检查件时，**进度在退出前一个字都看不到**（stdout/stderr 全进管道块缓冲）⇒ 要么 `-u` ＋ 逐行流式，要么先把 stderr 落成文件
- 「靶上 UIA 74 ms/节点」这个印象是错的：74 与 46 都是现网的数，靶是 **2.4 ms/节点** ⇒ 本地验不出 UIA 性能收益，只能验形状；要量收益得自建慢 provider 或经同意打现网
- 阻塞（2026-12-27 裁决后，方案悬案清零）：**已裁待开工**（本地可做）——D35／D36／D37／D38／D40／D41 与 `uia-roundtrip-baseline-invalid`（建议序：D37 → D38 → D35 → D41 → D40 → D36）；**挂现网**——`uia-cached-onsite-verify`、`read-from-dump` 收尾（D39 已裁不开 `ignoreMismatch`，缺同构建 4.8 dac）、`currencymanager` 补候选名、`entries` 命中（挂现网采集仍要 Law 同意，那是操作同意不是悬案）。
- **`.cmd` 里不能写 UTF-8 中文注释**：cmd.exe 按 OEM 代码页读文件，中文吃成乱码并**连后面的命令一起吞掉**（三条 dotnet 一条没跑）。批处理里只放 ASCII，说明放回 `.pubxml`/README。
- **`.pubxml` 注释里出现 `--` 会让 MSBuild 直接拒载**（MSB4024）——我写的是 `--dac`。这类"配置写好了但整条不生效"的形状，跟空 `.slnx` 是同一族。
- **`.NET Framework` 的 AnyCPU 可执行文件默认 `Prefer32Bit=true`**（64 位系统上跑成 32 位）：net48 那份不显式关掉，就静默变成"只能读 x86 目标"的工具，正好是它要解决的问题的反面。
- **NuGet 审计默认只查直接引用**：`System.Text.Json` 一直是 ClrMD 的传递依赖所以没人响，我把它升成 `PackageReference` 立刻冒出两条高危 NU1903（10.0.3）。版本下界不是自己定的——ClrMD→Azure.Identity→Azure.Core 顶到 ≥10.0.3，只能在同一条 10.0.x 上取已修的那发。
- ⚠ **我把现场内部类名／文件名／行号写进了仓库注释**（靶与 `ValueReader` 各一处），被对方抓回后才清——这类红线**不该靠别人提醒**：凡是现网看到的具体符号名，进仓库前先换成中性描述（"派生节点类名不含 `TreeNode`"这种），原始名只留在会话与记忆。以后写完带"现网"字样的注释，先 `grep` 一遍现场标识再交。
- **同一案里我连着两次推错成因**：先推"`_root` 认不出→退 `parent==0`"（被现场否），后拿**旧构建**的读数反推"遮蔽没咬到"（也被否——遮蔽是真的，只是它的后果在新构建才显形）。教训：错位可能多个源头并存，**用旧版本的数字去否定新机制的怀疑，本身就是一种没验的推断**。
- **"测试自己空跑"本轮撞上五种**：① `cp` 撞上子目录返回非零，把后面 `&& mv` 整条链短路——"跑过了"其实是没跑；② SameCheck 第一跑 266（该是 283），因为那个改名件被当成默认靶，**先怀疑验证手段**再报回归；③ `cp` 把旧 `stop.flag` 一起搬过去、mtime 变成"刚刚"，改名件起来就自杀 ⇒ 复制完用 `touch -d` 把它改旧（**不用删**，删除在红线内）。**2026-12-27 又添两种同族**：④ 探针根本没执行却拿它的结果下结论——第一次"最小化后一条没掉"，真因是我那句 `sed 's/…/…/'` **不带 `/g`**，只改了同一行里的第一处参数下标，`len(sys.argv)>3` 没跟着改 ⇒ `ShowWindow` 一次没跑；回读 `IsIconic=True` 之后 ⑮ 立刻按期望复现；⑤ bash `case` 只在 `A)` 支给变量赋值，B、C 两支执行的是裸命令 ⇒ "直跑／`publish\x64`／launcher 三方逐字节等"其实是把 A 跑了三遍（能认出来的信号：三份 `ToolBitness` 一样、B/C 的 stdout 其实是帮助文本）。
- **仓库外的临时靶＝一次性的证据**：临时目录重启即清空，所以"在临时靶上实测过"这句话**随磁盘一起蒸发**（本轮就撞上：昨日那发真 4.8 活进程 x64/x86 与 ⑮ 的 `drop` 探针都不在盘上了）。⇒ 要留得住的期望一律收进 `test/`，收不进的必须在 `progress.md` 里写清"这一发不可复跑、要重验怎么造"。驱动 MCP/子进程时，**`python -I` 会连 `PYTHONIOENCODING` 一起忽略**（`-I` 含 `-E`），GBK 控制台上打印含 `«»` 的文案直接 `UnicodeEncodeError`——那看起来像被测方崩了，其实是打印崩了。
- 日志里把文本改结构化属性时，Serilog 的 `{Message}` 会给字符串**加引号**，整行被引号包住；要 `:l` 才按字面量渲染。这一发只在日志侧，结果 JSON 不受影响。

## 下次会话交接
> 覆盖重写，上限 15 行。写于 2026-12-27（当日之末）：当时为真；动手前先 `git status --porcelain`、`git log --oneline -3` 现取，别信本文档。
1. **现状**：`values-gap-closeout` 在跑；12-27 批（绑定列名、两发之差、双位数 golden、⑮、复核 11 处、慢 provider 跑通超时与归因）**已提交推送 `9c6dca9`**。待裁项已裁完（D35–D42）；Todo **33 完成 / 12 未完成**：已裁待开工六件（D35/D36/D37/D38/D40/D41）＋ 修往返基线，其余挂现网。
2. **磁盘定性**（脏项清单现取，别在这里维护）：`doc/external-tools.md`、`doc/uia-walk-cost.md` 是**有意不入库**——未跟踪就是状态，别顺手 `add`；根目录 `claude.md`（三件套入口指令）**裁定不入库**（D 注：本地协作件，保持未跟踪）。
3. **现值与数据在哪**：只读 `progress.md`〈仍然成立〉块；本轮重跑的逐条数据在 `# 2026-12-27 …` 那节的验证表（跑法在 `test/README.md`，不在此复述）。基线：靶 editors **7**／表 `33/14/16`／树 `8/1/2` 等式闭合／`forms 5 / closedAlive 4`、`--hidden` editors 8、`--many 2050` → `EditorValuesSeen 2057`、同构 **308/308 差集 0/0**（⚠ 数法含"差分一轮"，别跟 285/283 那两版比；`nodeTypes` 的键是类型名 ⇒ 绝对数绑靶形，**主判据只有差集**）。
4. **新落地的两格怎么读**：`editors[].bindingMember`／`bindingPath` 的"缺席"必须靠 `_meta.values.bindingBagsUnread` 分辨（为 0 才是"确实没绑"）；`--watch` 的 stdout 是 **NDJSON**（一行一份，不能整份当单个 JSON），`diff` 只比身份与计数、**不是回归判据**、跨进程一律拒；⑮ 的复现法是**手工最小化靶主窗**（`ShowWindow` 后回读 `IsIconic` 确认，别信第一次"没掉"）。**挂现网采集需 Law 同意。**
5. **坑不再在这里复述**：全部集中在〈遇到的错误与阻塞〉一节（含 12-27 新增的两种"验证手段自己空跑"，以及"仓库外的临时靶＝一次性证据"这条）。**动手前先扫那一节。**
6. **已知短板**（代码里都有 `todo(claude):`）：袋里的 **`Name` 与关窗标题**已裁做（D40，待开工）；`treeViews[].nodeTypes` 没有上限；`FindDeclaredOn` 只锁得住 BCL 声明层，第三方树自有的 `root` 语义仍只能靠 note；4.8 那半条**绑定链只有元数据级证据**（MetaProbe 两档并排钉名全中），真 4.8 活进程那两发**已不可复跑**——引用时别当"随时可验"。
7. **下一步第一件事**：提交已完成（`9c6dca9` 已推送）。照裁决把**已裁待开工**六件做掉——建议序 **D37（`--slow-uia` 收进靶）→ D38（互斥闸跟 worker 走，靠 D37 复跑）→ D35（差分报回溯键三数）→ D41（归因提级）→ D40（属性袋按 key 对号读 Name／标题）→ D36（off-screen 裁剪显式开关）**；每件实跑后按 `test/README.md` 重登数，进包前跑 PII 扫描。不做 `uia-walk-subprocess`，先把往返基线（`uia-roundtrip-baseline-invalid`）修对再评。
8. **仍在等人点头**：只剩**挂现网**四项——`uia-cached-onsite-verify` 全等对照、`read-from-dump` 收尾（D39 已裁不开 `ignoreMismatch`，缺同构建 4.8 dac 与真 x86 dump）、`currencymanager` 补候选名（要现网那版 DX 活进程钉名）、`entries` 现网命中（要未绑定原生 ListBox 或 `TreeListLookUpEdit` 展开的画面）。**方案悬案清零**；挂现网采集要 Law 同意（操作同意）。
9. **当前不应继续做**：不擅自提交、不推送；未经同意不打现网；`ui-portrait` 按 D42 暂排后；`uia-walk-subprocess` 先不动（等基线修对）；`diff` 除 D35 那三数外不再加未裁的新形状。
