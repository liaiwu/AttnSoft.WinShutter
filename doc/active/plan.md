# 任务计划：values-gap-closeout

任务队列见 `doc/task.md`。

## 当前进度怎么读
- 当前任务：`values-gap-closeout`（值层现网缺口收口）；结论与现值不在本文件
- 当前值：`doc/active/progress.md` 顶部〈仍然成立〉块 → `grep -n '^## ' doc/active/progress.md | head -2` 拿块首，读到 `## 历史节` 为止
- 最近过程：`grep -n '^# [0-9]' doc/active/progress.md` 一发就是目录（每节标题自己就是一句话），从 `tail -1` 那行读起即可。**本节不抄末节标题、也不排历史**——抄过两轮都漂（写这条时末节是（续 13）"标题机制"）。提交状态一律现取（`git status --porcelain`、`git log --oneline`），本文档不记
- 已完成任务：`doc/archive/2026-12-24-*/归档.md`（蒸馏）与同目录 `流水.md`（原文）——冷启动不读，别从归档恢复上下文
- 跨任务追溯：`grep -rn -e "<关键词>" doc/active/ doc/archive/`
- ⚠ 不要整篇 Read `progress.md`，分段读

## 当前任务
- **Slug:** values-gap-closeout
- **状态:** 在跑。Law 2026-12-27 把复核后挂着的四项**全部点头，且都办完并实测**：建 4.8 常驻靶（D46）、SameCheck 差分档数法（D45）、`--watch` 撞闸语义定案（D44）、现网再扫 `--referrers`。Todo **49 完成 / 0 未完成**（另 1 条 `uia-walk-subprocess` 已移出 Todo、单列 `## Dormant` 挂起等触发线，不算未完项；12-27 最后一格 `editors[].windowThread` 也已落完并实测，见下）：`read-from-dump`（#5）由另一路办完并实测（本机同构建 dac 那关根本不是拦路石，见 `progress.md` 续 6）；`entries` 那格现网第一发就撞上（原判据的键名写错，见续 7），并顺带抓到一条真缺陷——**未绑定原生列表框把条目数组的容量当条数**，已修（D47）。**工作区未提交**（tip 一律现取，本文件不再抄哈希——抄过两轮都漂了）
- **上一任务:** `wire-list-controls` —— 用户 2026-12-25 裁定 **complete**（按技能规矩落成 **complete with warnings**，两条 warning 见 `archive/2026-12-25-wire-list-controls/归档.md`）；**已归档并推送**

## 目标
把现网实测暴露出来的值层缺口逐条收掉：**界面上有的要看得见、数出来的要对、说不清的必须明说**。不新增机制，不为可测性造形状。

## 范围
- In：`currencymanager` 措辞降格、原生 `TreeView` 接入、`typed-dataset-derive`（认派生表/派生行）、UIA 超时后停止标志 ＋ MCP host 互斥
- Out：`uia-walk-subprocess`（子进程隔离——唯一能保证"真停止压目标"的做法，但要单独评估代价；现单列 `## Dormant`）、绑定列名（`read-binding-member`）、采样对比（`sample-and-diff`）、双位数发布、任何写操作

## Todo
- [x] split-core-cli-mcp（#1） —— complete｜ 见 `archive/2026-12-24-split-core-cli-mcp/归档.md`（MAY 的 golden 回归移交 `dual-bitness-release`）
- [x] discover-targets ／ one-line-permission-hint ／ fix-arch-precheck ／ fix-lockcount-sentinel —— complete（已提交）
- [x] read-control-values（#2） —— complete｜ 见 `archive/2026-12-24-read-control-values/归档.md`（含 `--help` 与撤 `fieldName`）
- [x] resolve-datasource-generic（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-resolve-datasource-generic/归档.md`
- [x] forms-ownership（#2 的延伸） —— complete｜ 见 `archive/2026-12-24-forms-ownership/归档.md`
- [x] find-referrers —— complete｜ 见 `archive/2026-12-24-find-referrers/归档.md`（含取目标的嵌套类型口径与另一条复核线的 5 处修复）
- [x] read-form-caption ＋ 结果 JSON 去转义 —— complete（已提交）｜ 窗体标题按两档读（4.8 兑现、modern .NET 的 `_text` 是空壳）；中文不再转义成 `\uXXXX`
- [x] **wire-list-controls** —— complete with warnings（用户 2026-12-25 裁定 complete，同日归档）｜ 见 `archive/2026-12-25-wire-list-controls/归档.md`（蒸馏）与同目录 `流水.md`（原文）｜ 两条 warning：`entries` 现网从未命中（已挪下面待办）、「≥N」分支按 D5 不造靶永久未验
- [x] **`entries` 一档的现网命中**（从 wire-list-controls 挪出来）—— **判过（2026-12-27 现网三发之第一发就撞上）**，但**原判据的键名是我写错的**：`fields.entries` 这个键从来不存在，条目数组那格叫 `fields.listitems`。按实质判据 `fields.listitems ∋ {"_entries","entries"}` 已命中，链是 `itemsCollection→ListBox+ObjectCollection→ItemArray.entries`；同一发还当场抓到下一条那个真缺陷 ｜ 状态: 完成（措辞与三路证据见 `progress.md` 2026-12-27（续 7））
- [x] **未绑定原生列表框把条目数组的容量当条数（2026-12-27 现网抓到并修）** —— `Slot.ListSize` 原只收 `_size`/`size`，4.8 的 `ListBox+ItemArray` 计数在 **`count`** ⇒ 第二步落空、降到 `entries` 后按数组长度报，**现网真 3522 条报成 4096**。补候选名 `count`（排最后，不惊动已有档）；三路独立对上 3522（改后复采＝同发 UIA 那个 List 枚举出 3522 个 ListItem＝同进程另一棵树的表节点数）。靶形进 4.8 常驻靶 **⑤**：加 130 删最前 100 ⇒ **真 30、容量 256**，改前 256／改后 30 同实例 A/B；net10 靶基线 33/14/16 与三等式、`WithKey 15`、同构 314/314 全不动 ｜ 状态: 完成（未提交）
- [x] **`nullListSource` 被自有条目档盖掉**（复核改动带出来的假 0 路）—— 已修（2026-12-25，复核方就地改 `DataSourceResolver.cs`）：控制器失败分软/硬两类，只有「载体字段本身为空」的软失败才让 OwnItems 说话；`nullListSource` 与「基类链上没有 listSource」这两类硬失败优先返回。靶补 `DevExpress.XtraEditors.BaseListBoxControl` 假类一正一反（`dxListOwn`→3 条；`dxListNull`→`nullListSource`），net10 实测通过
- [x] **gridNotes 换成结构化 `unresolved[]`**（现网实测暴露，2026-12-25 已实施）：每条带 `Type`／`SiteName`／`Hwnd`／`Owner`／`OwnerHasHandle`／`Kind`／`Via`／`Note`，与 `tables[]` 同一套身份口径，能按 Hwnd 落回 UIA/Win32 树——现在三条注记前缀全同、两条逐字节相同，指认不了任何一个。连带：判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)`、靶补了"容器有站点、控件无站点"的 `comboPath`、两前端同构键数 72→**81 对齐**（CLI/MCP 差集为空）。契约加键但**不跳号**（未发布、无旧消费方） ｜ 状态: 完成，已提交 `d325434`
- [x] **界面位置给两条串（用户口径）** —— 落地为「人读的 `path`（`_parent` 链，段名 顶端窗体标题→站点名→`Slot.CtlName`→类型全名；第三档**两档运行时都 `(未命中)`**）＋机走的 `uiaPath`/`automationId`（UIA 树算）」；与上一条 `unresolved[]` 并成一件事做完。**等长双链按用户决定不做**——`pathCheck` 实测 `DuplicatePaths=0`/`DuplicateIds=0`，一条串已唯一；两条串之间**也没有互校**（旧口径：句柄链＋名字链等长、空段 `?` 占位、逐层互校、对不上停在第几层，2026-12-25 改判，原文见 `findings.md`〈输出契约〉那条括注） ｜ 状态: 完成（已提交 `d325434`），现网三发实测 `DuplicatePaths=0` / `DuplicateIds=0`
- [x] **口径残留清洗第二轮（六处，只动注释与 Markdown）** —— 全读源码带出的，都是上轮清洗漏的：契约 XML 注释两处仍把内部虚拟根写成 `TreeNode+CollectionNode`（D19 已推翻它，而这两处会被 IDE Hover／文档工具直接读出去）、`DataBases` 注释里那条"TreeView 白名单里没有它"的 `todo(claude):` 已过期（读法正是同一个文件已实现的）、`ClrLayout` 树那四档"还没在活进程上钉过"与 net10 靶已钉冲突、靶头注释把已接入的树写成"完全看不见"（靶头是回归 oracle）、`test/README.md` 把已被 A/B 否掉的"前台/可见性"归因当现值写。逻辑零改动 ｜ 状态: 完成（已提交 `7e1fb2e`）｜ 验证表见 `progress.md` 同日节
- [x] **口径残留清洗**（六处，只动注释与 Markdown）—— 现网推翻的「4.8 有明面 `nameValue`」还剩 5 处未清（含**靶头注释两处**，那是回归 oracle）；「双 Path 互校」这个词与实现不符（等长不做后代码里从没比过）；`.gitignore` 还叫使用者 `--redact`；「输出全 ASCII」两处；`Kind` 的 `tableNotScanned` 与 README 的 `nofield` 两份清单没跟着代码走 ｜ 状态: 完成，**已提交推送 `d325434`**，详情与验证表见 `progress.md` 同日节
- [x] **把原生 `TreeView` 接进值层**（现网实测暴露的漏）—— 落地为**独立一根** `_meta.values.treeViews[]`（身份四件套 ＋ `TopLevelNodes`/`NodesOnHeap`/`Texts`/`TextsTruncated`/`Note`）＋ 四个计数，不进 `tables[]`/`unresolved[]`、不计入 `GridsFound`；`TreeNode` 走与 `DataRow` 同一条堆枚举归组（net10 实测 `_treeView`/`_parent`/`_text`/`_root` 全命中）。节点 text 按用户裁定**报**。判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal==TreeNodesSeen`（靶 5+1+2==8），**32/32 断言全中** ｜ 状态: 完成，**已提交推送 `9cd5779`**｜ 遗留：4.8 那档四个字段名未验（靠命中回显证伪，认不出时退 `parent==0` 并在 note 里说明）；`VirtualMode` 与未 Databind 的层没有 TreeNode 实例，`NodesOnHeap` 只是下限
- [x] **`currencymanager` 断言降格**（前半件）—— `SafeFirst` 把"这条类型链上没这个字段"与"字段在、值为空"折成同一个 `IsNull`，现网那一发于是拿**没读到**当**确认为空**。改成 `lay.Find` 拿字段本身、按三态各说各话 ｜ 状态: 完成（**已提交推送 `9cd5779`**）
- [x] **`read-binding-member`** —— **完成并实测（2026-12-27）**：`ClrLayout` 新增属性袋槽位与 `EditValueBindingOf`，`editors[].bindingMember` ＋ `bindingPath`（原始路径一起报）、`_meta.values.bindingBagsUnread` 分"没解出来"与"确实没绑"。**关键取舍：不按袋的 key 号码找**——`PropertyStore.CreateKey()` 就是 `s_currentKey++`，号码由静态字段声明顺序决定、跨 BCL 版本必漂；改成"按类型找到 `ControlBindingsCollection` ＋ 让它自己的 `_control` 回认归属"，条目下降复用 `CollectionOf`（modern 是 `_list:List<Binding>`、4.8 是 `items`，同一条路）。实测：靶 `CODE`/`""`、`K`/`明细A`、反面（绑 Text）缺席、`bagsUnread=0`；**真 4.8 活进程（自建临时靶）x64 与 x86 两发都对**。⚠ 袋里的 **Name 没做**（要按 key 下标走 `Dictionary` 的 `Entry[]`，已裁 D40 做、另立 Todo），`todo(claude):` 留在 ClrLayout
- [x] **属性袋按 key 对号读 `Control.Name`（D40）** —— **完成并实测（2026-12-27，未提交；"关窗标题"那半被实测否掉）**：`ClrLayout.PropertyBagString` 读**目标进程自己的**静态 key 字段取号（modern `s_namePropertyProperty`、4.8 `PropName`，不写死号码），modern 走 `_values`(Dictionary<int,Value>)→`_entries`(Entry[]：`hashCode`/`key`/`value`)→`value._object`（合法 key 可为 0、删过的 `hashCode<0` 跳过、只看 `_count` 以内）、4.8 走 `propertyStore`→`objEntries`(ObjectEntry.Key Int16／Value1)；取不到／结构不符 → path 该段退类型全名，不报空串。`ValueReader.PathOf` 的 Name 段与窗体顶层标题改用它/仍用 `TitleOf`。**实测（net10 靶）**：`fields.bagnamekey=["s_namePropertyProperty"]`＋`bagdictcount/bagdictentryhash/bagdictentrykey/bagdictentryvalue/bagvalueobject` 全命中；`editA→对照窗体/panel1/editA/`、`editBound→对照窗体/editBound/`、`comboPath`（没设 Name）仍类型全名；`fields.ctlname` 仍 `["(未命中)"]`；`--many 2050` 仍 2057、耗时可接受；期望进靶头 **⑰** 并同步 ⑥。⚠ **关窗标题不在袋里**：两档 Control/Form 没有 text 的静态 key 字段，modern 已关窗体（PickForm/GhostHeldForm）袋里只有 Size/整数条目、无任何字符串标题，`_text` 句柄关后为空 ⇒ modern 关窗标题仍缺席（事实，不是漏解）；4.8 由 `text` 字段兑现；⚠ 4.8 侧只有元数据级证据（MetaProbe 字段全对上），本轮**未跑 4.8 活进程**
- [x] **值层排序键补成全序（2026-12-27 现网抓到并修）** —— `ValueReader.editors.Sort` 原键只有 `Hwnd→SiteName→ValueType→Value`，现网 29 条里 11 条并列（Hwnd=0＋无站点＋null），`List.Sort` 不稳定 ⇒ 两发集合同、顺序不同，超 2000 截断留哪批也漂。补 `ValueState→Path→Type→BindingMember→BindingPath→ValueNote`（复核再补后两键，覆盖排序时点全部出网字段）；A/B 同一现网进程改前两发不等、改后逐字节等；靶永远抓不到（每条值都不同、键碰巧唯一）。同族 `grids`／`TableOwner`／`treeViews` 并列键也补齐（`forms` 本就覆盖全部 4 字段）
- [x] **`sample-and-diff`（#3）** —— **完成并实测（2026-12-27）**：独立文档 `DiffReport`（不进 `CaptureReport`）＋ Core `SnapshotDiff` 与 `SnapshotDiff.Ring`（带锁）；CLI `--watch <秒> [--watch-count n]` → **stdout 变 NDJSON**（一行一份，--help 里写明），MCP 加第三个工具 **`diff`**（默认比最近两发，可按 runId）；配对键：编辑器 `Hwnd`、表 `Fingerprint@ownerHwnd`、窗体 类型＋站点名＋**标题**。差分一轮进了 SameCheck（`RunMcp` 加 Tool 维度、diff 不注入 pid、**ok 条件要求差分两侧都在**——"两边都没有"也算过的话这检查就是假的）。实测：静态靶 diff 全空（正确）、变化靶值变 2／新增 11／`forms 1→2`、`closedButAliveTopForms 0→1`、`窗体 +` 出现。修掉一个真缺陷：`FormKey` 只按 类型＋站点名 ⇒ 同类无站点的窗体增删完全看不见
- [x] **`uia-dropout-cause`** —— **成因钉住（2026-12-27）**：条件是**目标主窗被最小化**——最小化后从根走的 **ControlView 与 RawView 两棵树同时**不再枚举该窗口的子窗口（本靶 30→23 个 HWND），而 `IsControlElement` 仍是 T、每个 HWND 用 `FromHandle` 都拿得到 ⇒ **结构漏接**，不是"被判非控件"，也不是可见性/遮挡。对照实测：正常实例 12/12 一条不掉，最小化实例 3/3 各掉 1 条（`Anchored 15→14`、`ViaHandle 0→1`、`HandleFailed 0`）。这条把旧记录里三件怪事一次解释干净：同一实例 6 发全掉（那个实例当时是最小化的）、另一实例 14 发全不掉、"拿第二个实例挡在前面反而不掉"（遮挡≠最小化）。复现法：**手工把靶主窗最小化**（`ShowWindow(h, SW_MINIMIZE)` 后回读 `IsIconic=True` 再采）——本轮已用这法在仓库靶上复现，期望钉进靶头 **⑮**；昨日那个临时探针在仓库外、已不在盘上，**不进仓库**。按 D5 不为它加专用靶形（`--hidden` 已钉住另一条件）
- [x] **`currencymanager` 补候选名**（后半件）—— **结案：不用补名（2026-12-27 现网真 4.8 活进程 `test/FieldProbe` 钉出）**：装的那版 DX 把该字段声明在控制器类型自身上、名字正是候选第一条 `currencyManager`（旁边 `bindingContext`／`listSource`），2026-12-25 那发 `(未命中)` 是链上类型层取错，现 `Find` 传的就是控制器类型；`DataSourceResolver` 那条 `todo(claude)` 已销 ｜ 状态: 完成
- [x] **`typed-dataset-derive`：认派生表与派生行**（`findings.md`〈值层〉记着的静默缺陷）—— ADO 那几类按类型全名精确比，typed DataSet 的派生类型一律不认；**判点实为 6 处**（表侧 3＋行侧 1＋`Classify` 的 `dataView`/`dataSetTable`），清单与一发 grep 在 `findings.md`〈值层〉第一条（行号会漂，别再抄进本文件）。改成走 `ClrLayout.DerivesFrom`（现成、带缓存），靶补派生假表/假行一正一反 ｜ 状态: 完成（2026-12-25：六处判点走 `ClrLayout.AdoOf`，靶 81/81 两发，新基线 **32/14/16**、`TablesSeen 17`、`RowsSeen 34`）｜ ⚠ 三条硬约束：①**表侧与行侧必须同批改**，只改表侧会把今天诚实的 `unresolved` 换成 `rowCount` 假 0；②补靶后**先在未改代码上跑一发**，钉今天到底报 `unresolved` 还是把列数当条数报成 `objectList`；③认派生类后 `TablesSeen` 会变，**28/12/15 基线与靶期望要重跑**
- [x] **`meta-closed-but-alive-forms`** —— `_meta.values.closedButAliveTopForms`（＝`forms` 里 `Hwnd==0` 的个数，**截断前按全量数**）｜ 状态: 完成｜ 实测：默认靶 `forms 5 / 这一档 4`；`--many-forms 65` → **69**（`forms` 仍只报 60，两数不同域）；`--hidden` → `forms 6` 而这一档**仍 4**（藏起来≠无句柄）。期望钉进靶头 **⑫**，net10 与 net48 两份产物各打一发都对
- [x] **table-column-fingerprint（含多网格归属）** —— complete（2026-12-25，靶 31/31、两前端同构 282/282）｜`tables[].Fingerprint`＝表名＋列名（**schema 键，不是实例键**——第一发只喂列名，靶上七张单列都叫 `K` 的表撞成一个键）＋ `tables[].Owners[]` 按控件各带一份归属 ｜ 见 `findings.md`〈窗体归属与标题〉与 `progress.md` 同日节
- [x] **差分没报回溯键那三个数（D35）** —— **完成（2026-12-27，未提交）**：`SnapshotDiff.DiffCounters` 加 `anchored`／`viaHandle`／`notInUia` 三数，标签写明含义；`pathCheck` 只在同时开 `--values` 与 `--uia` 时有 ⇒ 任一侧没开时两侧都是 null、**不落条目、不拿 0 冒充**。改完同构仍 **314/314 差集 0/0**（不进矩阵：默认档 pathCheck 缺席）
- [x] **`dual-bitness-release`（#4）** —— complete（代码 12-26、golden 回归 12-27）：`Properties/PublishProfiles/win-{x86,x64}.pubxml`（self-contained、**目录**产物）＋ `src/WinShutter.Launcher/`（net48：问位数→原样转发，输出**字节直拷**）＋ `tools\publish-both.cmd` ｜ 实测：`publish\` 三件套成型；x64 靶→x64、`SysWOW64` 起的 32 位进程→x86（`ToolBitness` 两向都对）；与直跑的差异只有实时字段（`UserObjects`、靶线程数、UIA 用时）｜ **golden 回归已跑（2026-12-27）**：`tools\publish-both.cmd` 重出后，同一活靶上 直跑／`publish\x64`／launcher 三份**键路径 264/264、双向差集 0**，值层抹掉耗时字段后**逐字节等**；x86 那一路第一次拿**真 32 位托管进程**（WoW64 powershell）复跑：launcher 自选 x86（`ToolBitness=x86`、16 线程读得到）、`publish\x86` 同数、`publish\x64` 打它 **exit 4** ｜ complete（跑法在 `tools\publish-both.cmd` 与 `test/README.md`，逐条数据在 `progress.md` 2026-12-27 节）｜ 旧：同一天早些时候那份用的是**自建 net48 `PlatformTarget=x86` 临时靶**（`publish\x86` 与 launcher 41/41、x64 打它 exit 4），那靶在仓库外、已不在盘上，**同一批判据本轮换 WoW64 powershell 重跑过**
- [x] read-from-dump（#5）: 值层接到 dump —— **完成并实测（2026-12-27，本地 4.8 x64 dump）**：本机 `4.8.10008.0` 同机造的 dump 与 `Framework64\v4.0.30319\mscordacwks.dll` 天然同构建——`--dac` 显式或 `auto` 都读通（`Desktop 4.8.10008.0 → Framework`）；活体 vs 同一靶 dump 逐字段对账值层全等（`editors 4`／`forms 4`／`closedButAliveTopForms 3`／`treeViews 1`（4 节点）／`unresolved 1`），不一致只有 UIA 派生的 `uiaPath`/`automationId`/`pathCheck`、Win32/GDI 与 run 级字段（清单与原因见 `progress.md` 2026-12-27（续 6））；dump 自述：`notApplicable` 标 3 项（2026-12-27 加 `values.windowThread` 后是 **4 项**）、Warnings 3 句、`ui`/`uia`/`UiNodes`/`GdiObjects` 缺席不报 0。net10 与 net48 两份产物读同一 dump 只差耗时/RunId。造 dump 收成 `tools/make-dump.cs`（单文件，`dotnet run` 跑，不进解决方案）。顺手修：`--attach`+dump 不再打「attach 模式没停住目标」假警告（CLI/MCP 也拒 `--arch`+活目标与 `--attach`+dump）；缺文件/坏 dump 改一句可操作报错（不再甩堆栈与本机源码路径）。**未做/待裁**：`--arch` 那句「ClrMD 拿不到位数」被推翻（`DataReader.Architecture` 拿得到），改成可省/可校验影响面见 `findings.md`〈位数与框架〉，等 Law 点头；x86 4.8 dump 本轮未重验（x86 工具产物没起）
- [x] ui-portrait（#6）: **整份画像裁掉，只做 `editors[].windowThread` 一格** —— **完成并实测（2026-12-27，未提交）**：`GetWindowThreadProcessId` 一跳拿到**窗口归属线程**（OS tid，语义不是"此刻正在为它服务"）；`Hwnd==0` 退最近一个有句柄的祖先问（条数 `windowThreadViaAncestor`）；**dump 档整档闸掉**＋`_meta.notApplicable` 点名 `values.windowThread`（dump 里 `Hwnd` 是当年快照的真句柄值，不设闸就会安静报回一个毫不相干的 tid）；tid 在 `Threads[]` 里对不上的条数 `windowThreadUnmatched`；排序键紧跟 `Hwnd` 补一级（D43 对它同样成立）。实测：net10 靶 7 条／4.8 活靶 4 条全等于**同一个 tid**，而那个 tid 在 `threads[]` 里栈顶就是 `WaitMessage`＝消息泵线程（**另一子系统独立对上**）；net10 与 net48 两份产物打同一实例逐条相同；`--many 2050` 上 2050 条无句柄一律缺席（态③）；同一靶的 dump 里 4 条 `Hwnd` 全是真句柄数值而 `windowThread` 一个都没出、两个计数也缺席；加键后两发值层逐字节等重验过；两前端同构 **317/317、差集 0/0**。形状全文（含四态与两个闸）落在 `findings.md`〈控件的值〉。⚠ **未验**：借祖先那条分支靶上不可达（现有靶形里没句柄的控件往上走到头也没句柄），按 D17 先例只留分支 ｜ 旧：单 JSON 画像把身份＋值＋坐标＋线程拼齐（D42 暂排后，2026-12-27 改判见 D42；那两个硬前提已由 Law 2026-12-27「开工」放行并照做）
- [x] **`add-net48-target`** —— Core 与 Cli 都是 `net10.0-windows;net48` ｜ 状态: 完成｜ net48 侧手写 `WindowsBase`/`UIAutomationClient`/`UIAutomationTypes` ＋ `System.Text.Json`（10.0.16：下界被 ClrMD→Azure.Core 顶到 10.0.3，而那发带两条 NU1903）；缺的 BCL 成员补在 `Polyfills/Downlevel.cs`（**只补同名同语义的**），改调用点的只有 6 处。**实测**：net48 产物打 net10 活靶三路全通（`UiaNodes 139`、`pathCheck` 三等式闭合、值层账与 net10 逐项相同）⇒ "4.8 的托管 UIA 客户端可能没有带 `CacheRequest` 的导航重载"这句担心被证伪。**仍未验**：它打真 4.8 活进程
- [x] **`unify-log-emit`** —— 新增 `Core/Logging/Trace.cs`：Core 46 处 `Log.*` ＋ 24 处 `Warnings.Add` ＋ Unread/Truncated 全改走一处；`StderrSink` 多一个 `[sub]` 段 ｜ 状态: 完成｜ **前提**：结果里的 `Warnings`/`gridNotes` 文本一个字节不动（那是靶头与 README 的 oracle），子系统段只加在日志侧。实测落点 `[values] 18 [core] 7 [uia] 2 [path] 1 [cli] 1`。⚠ 中途把文本改结构化属性时用了 `{Message}`，Serilog 给字符串加引号 ⇒ 整行被引号包住，改 `{Message:l}` 才对
- [x] **`keep-partial-uia-on-timeout`** —— **complete（2026-12-27 慢 provider 第一次真跑）**：超时只输出**已采完的顶层窗口**、`unread` 记 `uia.ui.partialWindows`，一个都没采完才退化成整次作废记 `uia.ui`；CLI 与 MCP 两侧都验到，worker 在节点边界留 `Information` 收手 ｜ ⚠ 已知后果不变：部分树会让没走到的窗口里的控件落到 `ViaHandle`/`HandleFailed`，等式仍闭合、绝对值要连着"树不完整"那句一起读
- [x] **`uia-walk-cancel`** —— complete（2026-12-25，实测在 MCP host ＋ 慢 provider 上跑通；已提交 `8112116`）｜节点边界停止标志 ＋ `PathPairing` 的 `gaveUp` ＋ MCP host 互斥都做完并验穿；两处修正记在 `findings.md`〈三条采集路〉（取消那一路必须留 `Information` 级痕迹；`Walk` 从循环静默退出来，事后要补一次 `ThrowIfCancellationRequested`）
- [x] **`uia-property-packing`** —— complete（2026-12-25；已提交 `8112116`）｜走 `TreeWalker` 的 `CacheRequest` 重载 ＋ 读 `Cached`（参照 FlaUI 的 UIA2 路线，没新增 COM 互操作）；靶上形状逐字段全等、收益只有 **−8.6%** ⇒ 证据说明单价不在属性个数上，剩下的力气归下面那条裁节点 ｜ 见 `progress.md`/`findings.md` 同日
- [x] uia-trim-offscreen-subtree（D36） —— **完成并实测（2026-12-27，未提交）**：CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`（默认关；没配 `--uia`、或在 `--list`／`--dump` 下出现一律退 2）。只裁“节点自身 `IsOffscreen=true` 的子树”：节点自身照报，被裁节点带 `ChildrenTrimmed=true`（`bool?`，不开时字段缺席 ⇒ 默认档输出逐字节不变）、`Warnings` 每次自述裁了几棵并写明“下面节点数给不出”；靶实测默认 **143 节点**（屏外 53）→ 裁剪 **125 节点**（35 个 trimmed、全自身屏外且 `ChildCount=0`），被裁含表头 `PRICE/QTY/FLAG/TS/UID` 与 DataItem 单元格 ⇒ README「能看到菜单与列头」只在默认档成立；`--values --ui --uia` 两档 `WithKey 15／Anchored 15／ViaHandle 0／NotInUia 0` 不变（“可能升”在靶上没发生）。期望进靶头 **⑱**；两份 README 已补该开关与口径
- [x] **4.8 常驻靶 `test/CtlTarget48/`（D46，Law 2026-12-27 点头建）** —— 完成并实测：net48 WinExe ＋ `Prefer32Bit=false`（不关就跑成 32 位 ⇒ x64 产物读不到托管那层，而它要验的正是这层）＋ `LangVersion=latest`（net48 单目标默认是 C# 7.3）。覆盖属性袋 Name（`PropName`→`propertyStore`→`objEntries`／`Key`＋`Value1`）、关掉窗体的 `text` 标题（**泵前 Show/Close 的读不回、泵后关的与从没显示的读得出**——这条是靶实测推翻的想当然）、原生树 4.8 档（`4＝堆上 3＋无主 0＋内部根 1`、顶层 `parent==0`）、`fEditValue` 这条编辑器判据；两发值层逐字节等。**顺带把挂了很久的「net48 产物打真 4.8 活进程」验穿**（同一实例、两个产物各打一发，值层＋两棵树掩掉句柄/矩形/耗时后全等）。产物 **11 → 12**、工程 8 → 9｜ 期望写死在靶头，跑法在 `test/README.md`
- [x] **`SameCheck` 差分轮偶发假失败（D45，Law 点头改）** —— 完成并实测：差分文档里「只有数组元素里才存在」的键（`Counters[].Key` 这类）不参与两前端比对，数组本身 `X[]` 照比——改的是检查器（一个 `ElementShape` 过滤），不动被测方、也不用重试掩盖。改前同对靶三跑两跑 318/314，改后**连跑 5 遍 314/314、差集 0/0、rc=0**
- [x] uia-cached-onsite-verify —— **完成（2026-12-27 现网真 4.8 一发）**：缓存确实生效——判据 `Anchored=16／ViaHandle=0／HandleFailed=0`（这 16 条靠缓存里的 `NativeWindowHandle` 配进 UIA 树；provider 若整体忽略缓存那格读回 0，一条都配不上），另有属性读取失败 0、屏外 22 非全 false、带 Name 205/253 ｜ 状态: 完成
- [x] **`uia-perf-attribution`** —— **complete（2026-12-27 出数）**：慢 provider 上 `60003 ms ＝ FindAll 70 ＋ 导航 41230（50 次、单均 824.6 ms）＋ 缓存属性读 1.0 ＋ 其余 18702` ⇒ 单价不在属性个数上。**D41 也已做（2026-12-27）**：这行汇总从 `Debug` **提级 `Information`**（每发 `--uia` 一行、不进 JSON 契约；`--quiet` 起仍没有），host 里从此看得见；两条尾巴（基线假 0、host 看不见）都已收掉
- [x] **`uia-roundtrip-baseline-invalid`** —— **已修并跑出真数（2026-12-27）**：探针从 `GetRuntimeId()`（客户端必缓存 ⇒ 假 0）换成读**不在打包清单里的 `IsEnabled`**，并紧跟一发**对照**＝读已缓存的 `Name`——没有对照，"基线 0.5 ms"仍分不清是往返便宜还是根本没出进程。实测：默认靶 `裸往返 0.477 ms ／ 对照 0.0011 ms`、`导航单均 0.831 ms`；`--slow-uia 40` 靶 `0.870 ms ／ 0.0008 ms`、`导航单均 45.3 ms` ⇒ **一次裸往返 ≈0.5 ms，每节点的钱花在 provider 侧固定成本上，不在往返次数上**
- [x] **`mcp-mutex-gap-after-timeout`** —— **完成并实测（D38，2026-12-27）**：闸的生命周期跟 worker 走——`UiaWalker._activeWorker` 在 Start 前 claim、worker 的 `finally` 清槽（含取消／异常路径），Core 在旧 worker 未退时拒再起第二发（`InvalidOperationException`，直接调 Core 也不叠）；`CaptureEngine.ActiveUiaWorker` 给前端看；`CaptureTool` 的 `inFlight` 三态（0 空闲／1 采集中／2 等 worker 收手）：超时返回时若 worker 还活就置 2 不放、后台线程 `worker.Join()` 到真退才清 0，期间新 capture 立即 `isError`（"上一发 UIA 遍历还在收手"）不排队；`ServerInstructions` 补一句（provider 卡死需重启 host）。**实测**（`--slow-uia 1000`）：主线程 60.3 s 返回 partialWindows（1/7 窗、142 节点）；+0.0 s／+1.0 s 两发被拒不排队；worker 61.54 s 节点边界收手留日志，随后自动放行、0.07 s 成功。代价照旧：真卡死则该 host 拒收直到重启——接受。（**2026-12-27 实测推翻这半句**：最狠的可造形状下 worker 约 120.1 s 自退、闸自动放开，host 不需要重启；实录见 `progress.md`（续 9），六处用户可见文案已按此改口径，见（续 10））**CLI `--watch`（claudecode 2026-12-27 补）**：同进程连续采会撞同一道 Core 闸（原来第二拍被拒→整场终止且退出码 0），改成每拍前 `WaitPreviousUiaDrain` 等上一发 worker 真退（≤30 s）；`--slow-uia 1500` 等 1404 ms 后继续、rc 0，`--slow-uia 5000` 等满 30 s 报错退 1
- [x] **慢 provider 收进 `test/`：`CtlTarget --slow-uia [毫秒]`（D37）** —— 已落地（2026-12-27）：6 窗 × 12 个 `SlowControl`（基类是 `Label`，**只改耗时不改形状**）在 `WM_GETOBJECT` 上睡 N ms，默认 200、默认关 ⇒ 33/14/16 与 142 节点那套基线一个数都不动；消息泵走 `Application.Run`（这条栽过两次）；**不进 SameCheck 矩阵**。实测：`--slow-uia 40` → 256 节点、导航单均 **45.3 ms**、缓存属性读 3.0 ms ⇒ 睡眠确实压在每元素上。期望与跑法：靶头 **⑯** ＋ `test/README.md`（两档：`uia.ui.partialWindows` / 一个窗口都没采完退化 `uia.ui`）
- [x] **`meta-tool-into-test`** —— 落成 `test/MetaProbe/`（PEReader 直读 TypeDef＋FieldDef、不加载程序集；给两份同名程序集并排读只出差异）｜ 状态: 完成｜ ⚠ **原件已不在盘上**（全盘只剩文档提到它），所以按 `findings.md`〈通用解析层〉那条记的规格**重写**，不是搬——"清本机路径"因此天然满足；正式 CLI 参数与 `test/README.md` 跑法都补了，进 `.slnx` 后产物数变成 **11 行**（只数 `.dll` 会漏 net48 那两份 exe）｜ 冒烟：读自己那份 net48 产物，引用面 `mscorlib 4.0.0.0 + UIAutomationClient + System.Text.Json` 正确
- [x] **`name-visible-window-filter`** —— CLR 那层筛完还剩多个，再按 `Process.MainWindowHandle` 筛一层，筛后唯一才认；筛不出就把"有可见主窗的是哪几个 pid"摊进报错 ｜ 状态: 完成｜ 实测：真靶＋**同名无窗托管件**（把 `ThreadTarget.exe` 改名成 `CtlTarget.exe`、留着 `ThreadTarget.dll` 造出来的干扰项）→ 选中真靶并记 `[target] …再按有无可见主窗筛后唯一`；两个都有窗 → 仍拒绝。`unknown` 非空时不许靠这层定案（沿用旧口径）
- [x] **`net48-tree-toplevel`：4.8 现场那棵树"命中了却读错"——已结（2026-12-26，不用等谁给数据，自己采到并定案）** ｜ 状态: 完成｜ 真因三条叠加、**都不是字段名**：① 分组那道 `Contains("TreeNode")` 预筛把类名不含 "TreeNode" 的派生节点整批丢掉；② 留下来的恰好是应用为画"＋"号塞的**占位子节点**（文本天然空），条数与真节点只差 1 ⇒ 数字上看不出漏；③ 派生类声明私有 `root` 遮蔽 BCL 同名字段（4.8 同名才咬，modern 是 `_root`）。**修法**：分组只按 `DerivesFrom`；新增 `ClrLayout.FindDeclaredOn` 把 root/owner/parent/text 四个槽位锁到声明层；`treeViews[].nodeTypes` 按类型记账；`texts` 排序改成空文本最后。靶形 `--custom-tree` A/B/C ＋ 靶头 **⑬** 钉死（A 改前实测 `0/0/[]` 无 note）。⚠ 我在这案上错过两次推论（先猜"认不出 `_root`"，后拿旧构建数字反推"遮蔽没咬到"），教训写进 findings〈界面上的树〉。
- [x] **靶头注释两处自相矛盾**（回归 oracle 自己错，下一个人会误判成工具回归）：① UID 那列按设计报 «不会解»，原注释把表里躺的值当期望输出写；② `--many-forms 65` 的窗体账漏了两个幽灵窗体（实测 70 个、`bulkForm` 到 0055）｜ 状态: 完成，**已提交推送**；顺带把 decimal 尾零（`3000.50` 不是 `3000.5`）也钉进注释
- [x] **临时靶收进 `test/`**（用户裁定"需要就收"）：收——typed DataSet 四形状（随 `typed-dataset-derive` 直接进靶）、`CtlTarget --hidden`（回溯键第二条路与 `Notes` 的确定触发器）、`CtlTarget --gates`（表/列/行/树/text 五道闸一次到顶）、`test/SameCheck/`（8 发同构矩阵，**不含期望值**、不引用 Core）。不收——81 条断言器（期望已在靶头注释，抄第二份必然漂移）、net48 持锁探针（`LockCount` 已结案，代码本身不算它）｜ 状态: 完成（新两个开关默认关，不动基线；期望写进靶头 ⑨⑩）

- [x] **现网再扫一发 `--referrers`** —— 完成（2026-12-27）：一个已关、句柄已销毁的顶层窗体被追到两条根——一条从 `StrongHandle/Timer` 经 `字段 onTimer → _target`（29 跳）、一条从 `StrongHandle/Object[]` 经活动 sender（31 跳），且 `rootsSwept=true`（所以「只报出这两条」这句成立）。「关了还活着」第一次有机制级证据而不是猜。实证与中性措辞见 `findings.md`〈反查引用链〉；现场类名与字段名只留在会话里，不进仓库

## Dormant（挂起等触发条件；**不计入 Todo 的完成／未完成**）
> 这一条**不是待办**：不往里投时间，只有触发线满足才开。别把它数进 Todo，也别为它造靶形／建机制。

- **`uia-walk-subprocess`**（把 UIA 遍历放**子进程、超时即终止**——唯一能保证"真停止压目标"的做法；代价＝apartment、序列化、启动开销，要单独评估）：**状态 dormant（2026-12-27 关账）**。一次裸往返 ≈0.5 ms，而慢靶每元素 45 ms、现网 46~74 ms 全花在 **provider 侧固定成本** ⇒ 子进程**省不了单价**，它只买到"卡死也能杀"；D38 之后 worker 在节点边界能收手、互斥闸跟着 worker 走，剩下只有"provider 在途那次请求永不回"这一种。**触发线（满足任一条才开）**：① 现网实录"worker 超时后仍不退出、host 必须重启才能继续采"；② 同一目标连续 2 次 UIA 超时后互斥闸一直关到重启。在那之前不投入——第一个 UIA worker 就是为"以防万一"建的，成本最后落在没人能复现的分支上。**触发线① 2026-12-27 已试造过一次、造不出来**：最狠的可造形状（慢靶每次 `WM_GETOBJECT` 睡 600 s）下 worker 在 +120.1 s 自收手、互斥闸自动放开、host 不重启即续采（三发实录与复跑配方在 `progress.md`（续 9））⇒ **继续 dormant**，要开只能等真实现场证据。

## 验收标准（当前任务 values-gap-closeout）
> agent 自拟，**逐条待用户确认**；勾＝我实测到的状态，不是完工判定。实测详情见 `progress.md` 2026-12-25 各节的验证表（末节＝本轮全本地验证）。

- [x] MUST（待确认）：**树不进那三根**——`TreeView` 不出现在 `tables[]`、不出现在 `unresolved[]`、不计入 `GridsFound`，只在 `treeViews[]`；同时原有判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)` 不因接入而破 —— **实测过**：当前基线 33/14/16/16 与 editors 4 全部不变（树接入当时是 28/12/15/15，其后经 typed DataSet 与共表控件各长过一次）
- [x] MUST（待确认）：**节点账不能静默丢**——`sum(NodesOnHeap) + TreeNodesUnowned + TreeNodesInternal == TreeNodesSeen` 成立（**前提：树没被截**；`MaxTreeViews` 截过后内部根按全部树累计、`NodesOnHeap` 只算报出的那些棵，等式不同域，见 `findings.md`〈界面上的树〉），虚拟根与游离节点各有名字 —— **实测过**：靶 `5 + 1 + 2 == 8`，两发 full 各验一遍
- [x] MUST（待确认）：`currencyManager` 那一档**不再拿"没读到"当"确认为空"**——`(未命中)` 时措辞必须说"没能据此判断 BindingContext" —— **实测过**：靶两条 `nullListSource` 的 note 都改了口径，`fields.currencymanager` 仍如实 `(未命中)`
- [x] MUST（待确认）：值层仍然可复现 —— **靶上实测过，但现网推翻过它一次（2026-12-27）**：纯 `--values` 两发值层部分逐字节等，原判据口径是"去 RunId 与两处 ElapsedMs 后整份逐字节等；线程栈里同一个 Ip 的帧文本随分层 JIT 内联变"；**现网暴露的是另一个因**——`editors` 排序键不是全序，29 条里 11 条并列、`List.Sort` 不稳定 ⇒ 两发集合同顺序不同、截断留哪批也漂。已补成全序并 A/B（改前不等→改后逐字节等）。⚠ 靶上永远证明不了这条（那条 7 条与 `--many 2050` 键碰巧唯一）⇒ 同类 MUST 要看"是否存在并列键"
- [x] MUST（待确认）：两前端仍然同构 —— **钉死了**（2026-12-25 补）：固定 8 发矩阵（threads／ui／uia／values／values+ui+uia／attach+values／referrers ＋ 一发隐藏窗体专靶）→ **2026-12-27 起矩阵多了"差分一轮"，数法已换：现值 CLI 317／MCP 317、差集 0/0、rc=0**（314→317＝`editors[].windowThread` ＋ 两个自述计数，见 Todo `ui-portrait` 那条）（D40 添了 6 个 `fields` 槽位键；差分轮的偶发假失败见〈待决问题〉）（逐轮数字的唯一出处是 `test/README.md`；更早那版 282/282 是仓库件 `test/SameCheck/` 第一次真跑出来的数，279/279 出自临时件）；`--dump` 那一发另比也是 139/139。缺的那条 `PathCheck.Notes[]` 靠"窗体 `Show()` 后置 `Visible=false`"稳定触发，两侧都在（旧：217/216 差这一条，因为 MCP 14 发没撞上触发条件；换数法就不可比，只跟同矩阵的历史比）
- [x] MUST（待确认）：**绑定列名不许把"袋没解出来"报成"没绑"**——`_meta.values.bindingBagsUnread==0` 时"这条没有 `bindingMember`"才成立；反面形状（绑 `Text` 而不是 `EditValue`）两个键必须**缺席** —— **实测过**（靶 ⑭：`CODE`/`""`、`K`/`明细A`、`bagsUnread=0`；net48 产物打同一活靶同数）
- [x] MUST（待确认）：**两发之差不得静默截、不得跨进程发差、不得当回归判据**——超上限与表身份键撞车都要落进 `truncated`；`--watch` 第一拍后锁 pid；MCP `diff` 对"只有一发／`prev`=`cur`／未知参数／跨进程"四条全部 `isError` —— **实测过**（数据见 `progress.md` 2026-12-27 节；⚠ 已知没做到的是 Todo「差分没报回溯键那三个数」）
- [x] MUST（待确认）：**UIA 属性打包不得改变输出形状**——树、`Path` 的 `#序号`、`ChildCount`、四态与属性失败计数都按"打包前"那份走 —— **靶上实测过**（139/139 逐字段全等）；**现网已验（2026-12-27 真 4.8 一发）**：`Anchored=16／ViaHandle=0／HandleFailed=0`（16 条靠缓存 `NativeWindowHandle` 配进树；provider 忽略缓存则读回 0 一条都配不上）、属性失败 0、带 Name 205/253
- [x] MUST（待确认）：**UIA 超时后不许继续压目标，且收手要看得见** —— **实测过**（MCP host ＋ 只在 `WM_GETOBJECT` 上磨 400 ms 的慢靶）：主线程 60.9 s 返回、worker 64.0 s 留一句 `Information` 日志收手（该靶整树约 70 分钟 ⇒ 省掉约 69 分钟），同 host 第二发 0.5 s 被拒。⚠ 在途那一次仍拦不住，但**不是无限期**（旧写"在途那一次与卡死的 provider 仍拦不住"）：实测最狠的慢 provider 形状下 worker 总寿命约 **120.1 s** 后自收手、host 自愈；托管路线根本没有连接／事务超时，只有原生 COM 的 `IUIAutomation2` 有）
- [x] MUST（待确认）：树这一路在 **.NET Framework 4.8 活进程**上至少命中一次 —— **命中了**（2026-12-25 现网：`treeViews` 1 棵 6 节点，`treeviewroot`/`treenodetext` 都算命中）。⚠ 但**读错了**：`topLevelNodes=0`、6 条 text 全空串 ⇒ 这条只能算"字段名对上了"，读数不合格，另立 `net48-tree-toplevel` 收尾（我原先推的"认不出 `_root` 就退 `parent==0`、`Texts` 混进虚拟根"被现场**推翻**——现场 `root` 是命中的）
- [x] MUST（待确认）：**列表类控件报的条数必须是条数，不是条目数组的容量**——未绑定原生 ListBox 在 4.8 靶上真 30 条必须报 30（容量 256）；现网那一发改前 4096、改后 3522，且 3522 要能与同发 UIA 树里那个 List 的子节点数对上 —— **实测过**（靶 A/B 同实例、现网 A/B 同目标；数据见 `progress.md` 续 7）；失效于 `ClrLayout.cs` 的 `Slot.ListSize` ＋ 4.8 靶 ⑤
- [x] MUST（待确认）：**窗口归属线程只说系统给得起的那一份**——活目标上 `editors[].windowThread` 必须与 `threads[]` 里**正在跑消息泵**的那条对上（靶判据：net10 7 条／4.8 4 条全等于同一个 tid，且该 tid 栈顶是 `WaitMessage`）；`windowThreadUnmatched==0` 时"每个控件都归 `Threads` 里某条线程"这句话才成立；**dump 档这一格整档缺席**、`notApplicable` 点名 `values.windowThread`、两个计数也缺席（写成 0 就是冒充"全对上"）⚠ 借祖先句柄那条分支靶上不可达＝**未验**（D17 同类） —— **实测过**（数据见 `progress.md` 2026-12-27（续 11））；失效于 `Win32Ui.WindowThreadId` ＋ `ValueReader.FillWindowThreads` ＋ 靶头 **⑲**
- [x] SHOULD（待确认）：**文本四态各长得不一样**——真文本／空串（确实没有）／空集合（确实没有节点）／字段缺席（那档没认出来），差额写进 `note` —— **实测过**：靶 `treeEmpty` 给 `[]`、`treeNative` 给 5 条 Ordinal
- [x] MAY（待确认）：`MaxTreeViews`/`MaxTreeTexts` 两道截断 —— **仓库靶 `--gates` 可复跑**（41 棵→40、250 条 text→200，逐树 `TextsTruncated` 与 `_meta` 两处都写；期望写死在靶头 ⑩）。⚠ 截断那发同时暴露等式不同域（`288+41+1=330 ≠ 335`），见 `findings.md`〈界面上的树〉——这条不是新缺陷，但"等式每发都成立"那句话要加前提"树没被截"

## 阶段（当前任务）

**当前阶段:** Phase 1–6 都已完成（#6 只剩的那一格 `editors[].windowThread` 2026-12-27 落地并实测）；本地这一批（D35／D36／D38／D40／D43／D44／D45／D46／D47 ＋ 现网四扫 ＋ 另一路的 dump 那一刀 ＋ windowThread 这一格）**全部完成、判据全过、未提交**。Todo 已无未完成项（`uia-walk-subprocess` 单列 `## Dormant`、按两条触发线挂起，不是待办），要往前推只剩两件：**Law 授权提交**，以及**裁另一路交回来的 `--arch` 那一句**（"dump 的位数 ClrMD 拿不到"已被实测推翻，改成可省／可校验的影响面在 `findings.md`〈位数与框架〉）。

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
- D36：**off-screen 子树裁剪做，但只做显式开关、默认关**——CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`，只裁"节点自身 `IsOffscreen=true` 的子树"（节点自身仍报），开启时必须留自述（裁了几棵／几节点）不许静默少节点（否的是"默认裁掉省 92%"——它改输出形状，`Path` 的 `#序号`/`ChildCount` 全变，且 provider 的 `IsOffscreen` 可能是假的；也否掉"整棵不做"——现网 92% 屏外的证据值得留这一刀。**2026-12-27 补一刀（Law 定）**：根窗口**自身**报屏外时那一棵**整棵不裁、`trimOffscreen` 不下发**（否的是"根也照裁"——最小化时整棵树会在根上被裁光，剩下的 1 个节点跟"那扇窗没有控件"分不开；也只否掉"只豁免根自己"，因为子节点会各自再成为裁剪点，回来的只是根＋一层）。代价：**目标最小化时这一刀省不下时间**。判据 4.8 靶头 **⑨**，实测矩阵在 `progress.md`（续 15）。
- D37：慢 provider 收进 `test/`，做成 **`CtlTarget --slow-uia [毫秒]`**（默认关、不进 SameCheck 默认矩阵）（否的是"探针留仓库外每次现写"——一次性证据随临时盘消失，而超时部分输出、计时归因、D38 的修复都要靠它复跑）
- D38：host 互斥闸**跟 worker 走**——主线程超时返回不放闸，worker 真退出（`finally`）才放；未退期间新发立即 `isError` 不排队（否的是"主线程等 worker 收手"——把 60 s 超时变成无上限等待；也否掉"不修，反正它自己会收手"——provider 卡死时窗口不设上限、每超时一发多叠一个 worker。代价：卡死后该 host 拒收直到重启，接受）
- D39：`read-from-dump` **不开 `ignoreMismatch`**，只认与目标同构建的 dac（`--dac` 或符号服务器拿到对应 `mscordacwks.dll`）；拿不到就如实报错（否的是"先读出来看总比读不到强"——不匹配 dac 可能静默读错，与"没读到不许装成读到了"相冲）
- D40：属性袋**按 key 对号读 Name──做**：读目标进程自己的静态 key 字段取号码（不写死号码、不假设声明顺序），再在条目数组按 key 对号取 `_object`（4.8 `objEntries.Key`＋`Value1`，modern `Dictionary<int,Value>._entries` 的 `key`）；取不到照旧字段缺席、不报空串（否的是"袋里字符串分不开就永远不读"——现代档 Name 一直空着）。⚠ **落盘后实测修正（2026-12-27）**：原裁项里的"关窗标题"那半**兑现不了**——两档 Control/Form 都没有 text 的静态 key 字段，modern 已关窗体的属性袋里也没有标题字符串（只有 Size／整数），`_text` 关后为空 ⇒ modern 关窗标题仍缺席，4.8 由 `text` 字段兑现；标题那半撤回，不造候选 key。**同批复核修（claudecode）**：静态 key 号码的读取**域跟着控件自己的类型走**（`Control.Module.AppDomain`），缓存按槽位存但带「读时的域」、域变了重读；类型问不出域才退运行时首域并留 Debug——防止多域进程里拿错域的 key 计数器号码（最坏撞中另一个字符串属性＝静默读错）
- D41：UIA 计时归因日志**从 Debug 提级到 `Information`**（每发 uia 只出一行汇总、不进 JSON 契约）（否的是"留 Debug、CLI `--verbose` 看"——MCP host 下限是 Information，最需要它的场合零痕迹；与取消收手那句同一先例）
- D42：`ui-portrait` **整份不做，只留 `editors[].windowThread` 一格**（旧：2026-12-27 早些时候裁"整份画像暂排后、开工主键用 HWND"，同日 2026-12-27 改判；原文见本节与 `progress.md` 续 8）——身份/值/矩形/三棵树同一份结果里都有，再拼一份文档不增信息、只把默认档体积翻倍；真有增量的只有"谁拥有这个窗口"，而它一跳 Win32 就拿得到（`GetWindowThreadProcessId` → OS tid → 对上 `Threads[].OsThreadId`），犯不着为它造一份新文档。同时否掉"控件↔线程只能从栈里的窗口过程帧推断"这句（我说的，被另一路纠正——那是系统自己的账，不是推断）。**已落地并实测（2026-12-27）**：形状与四态、两个自述计数、dump 闸门见 `findings.md`〈控件的值〉最后那条；靶头 net10 **⑲** ＋ 4.8 靶期望各钉一处
- D43：**值层排序键必须是全序**——键要覆盖该时点**全部出网字段**（`editors`：Hwnd→WindowThread→SiteName→ValueType→Value→ValueState→Path→Type→BindingMember→BindingPath→ValueNote；同族 `grids`/`TableOwner`/`treeViews` 同理）；否的是"前几级够区分就行"——现网 29 条里 11 条在前四级并列，`List.Sort` 不稳定 ⇒ 顺序与截断都随堆枚举漂，而靶每条值都不同、永远抓不到

- D44：`--watch` 撞上互斥闸时**等而不终止**——每拍前等上一发 UIA worker 真退（≤30 s），等到继续采、等不到按失败退 **1**（否的是"撞闸就结束整场 watch 却返回 0"：慢 provider 恰恰是最需要连续采的场合，而 0 在脚本眼里等于跑完了；也否掉"跳过一拍"——那要在 CLI 里再发明一套节拍语义。实测两档：`--slow-uia 1500` 等 1.4 s 后第 2 拍照常采；`--slow-uia 5000` 等满 30 s 退 1）。⚠ 30 s 上限**短于** worker 的自愈点（实测约 120.1 s），这是有意的——不让 watch 陪它空等两分钟；所以慢 provider 下第二拍必退 1，别当 bug（`progress.md`（续 9））
- D45：`SameCheck` 对**差分文档不比元素级键**（否的是"所有键路径一视同仁"——两条流各自独立采两拍，一侧恰好无变化、另一侧恰好漂一个计数器，差集就不是形状问题；数组本身在不在照比，"某一档整个没了"仍抓得住）
- D47：**条数不许按条目数组的长度报，计数候选名要收全**——`Slot.ListSize` 补 `count`（4.8 `ItemArray` 的计数字段），且新名排在 `_size`/`size` 之后（否的是"降到集合本体后按数组长度数就够了"——那一格是**容量**，现网真 3522 报成 4096；也否掉"为 4.8 这一档单开一个特例槽位"：候选名列表本就是干这个的）。代价：`count` 是个常见字段名，只在"已经认定它是集合"的对象上生效，靠 net10/4.8 两靶基线＋现网 A/B 兜住没有抢错
- D48：**dump 的位数由工具自己读，`--arch` 降为"可省的断言"**（否的是"继续要调用方告知位数"——minidump 头里就有，2026-12-27 实测；也否掉我自己第一版的"与头对不上就报错停下"——那条流记的是**造 dump 那一侧**的视角，WoW64 场景里人给的比头准，报错等于把对的一方拦在门外，改成以 `--arch` 为准并在 `Warnings` 记一句不一致）。代价两条：这一步必须走在位数闸**之前**（不挪就会把"拿错产物"报成"缺 dac"）；而**跨位数写手造的 dump 仍读不动**（dac 照头校验），所以文档里"可省"必须带这个前提
- D46：**建 4.8 常驻靶**（否的是"4.8 那几档靠现网正好开着碰运气"——现网一关就没，而现网采集件本就不该当常驻判据；代价：产物 11→12、多一个靶要维护，且它只有 `Prefer32Bit=false` 才有意义）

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
- 阻塞（2026-12-27 收尾）：**本地实现清零**（复核后待裁四项 Law 已全部点头并办完）。剩下三样都不是代码的事：①**提交授权**（本轮只写到工作区）；②`entries` 那一档要现场开一个有未绑定原生 ListBox 或 `TreeListLookUpEdit` 展开的画面——工具不驱动界面；③`read-from-dump` 缺与目标同构建的 4.8 dac（D39 裁定不开 `ignoreMismatch`）。
- **`.cmd` 里不能写 UTF-8 中文注释**：cmd.exe 按 OEM 代码页读文件，中文吃成乱码并**连后面的命令一起吞掉**（三条 dotnet 一条没跑）。批处理里只放 ASCII，说明放回 `.pubxml`/README。
- **`.pubxml` 注释里出现 `--` 会让 MSBuild 直接拒载**（MSB4024）——我写的是 `--dac`。这类"配置写好了但整条不生效"的形状，跟空 `.slnx` 是同一族。
- **`.NET Framework` 的 AnyCPU 可执行文件默认 `Prefer32Bit=true`**（64 位系统上跑成 32 位）：net48 那份不显式关掉，就静默变成"只能读 x86 目标"的工具，正好是它要解决的问题的反面。
- **两路并行改同一个工作树：另一路的在途编辑会把整解决方案编断**（2026-12-27 一次，`CaptureEngine.cs` 少一行 using，`error CS0103` 看起来像全局回归）⇒ 编不过先 `git status --porcelain` ＋ 看文件时间戳分清是谁的笔，别按自己的改动去查；跨路的靶更要紧的是**别碰哨兵**（一次 `stop.flag` 放倒当时所有活实例，会连对方正在跑的靶一起放倒），停自己的一律按 PID。**同一族还有一种表现**：`error MSB6006 "csc.exe"已退出，代码为 5`（两档同时报、`0 个警告`，没有任何 CS 错）——`tasklist` 挂着十几个 MSBuild.exe 节点时 Roslyn 编译器服务器连不上，**不是语法错，别去查自己刚写的那几行**；解法是 `dotnet build ... -nodeReuse:false -m:1 -p:UseSharedCompilation=false`（单加 `-p:UseSharedCompilation=false` 不解决）。
- **`SameCheck` 撞上 host 互斥拒收时是崩栈、不是报"这一发没跑到"**（2026-12-27 一次）：矩阵把上一发遗留的"上一发 capture 还在跑"文案当结果 JSON 去 `JsonDocument.Parse`，抛 `0xE4 is an invalid start of a value` 后整场退出——**"没跑到"与"跑过但不同构"在它眼里长得一样**。当次重跑两次都 314/314、rc=0 ⇒ 偶发；缓解是起靶后多等几秒再跑（我那次只等了 4 s）。既有毛病，与本次改动无关，只记不修。
- **NuGet 审计默认只查直接引用**：`System.Text.Json` 一直是 ClrMD 的传递依赖所以没人响，我把它升成 `PackageReference` 立刻冒出两条高危 NU1903（10.0.3）。版本下界不是自己定的——ClrMD→Azure.Identity→Azure.Core 顶到 ≥10.0.3，只能在同一条 10.0.x 上取已修的那发。
- ⚠ **我把现场内部类名／文件名／行号写进了仓库注释**（靶与 `ValueReader` 各一处），被对方抓回后才清——这类红线**不该靠别人提醒**：凡是现网看到的具体符号名，进仓库前先换成中性描述（"派生节点类名不含 `TreeNode`"这种），原始名只留在会话与记忆。以后写完带"现网"字样的注释，先 `grep` 一遍现场标识再交。
- **PII 扫描还有第二种"假 0 命中"**：`git ls-files` 默认 `core.quotepath=true`，中文文件名（`归档.md`／`流水.md`）被转成 `"…\345\275\222…"` 交给 grep ⇒ 它只回一句 `No such file or directory`，**那批文件整批没扫**，其余全干净时结果照样打印"0 命中"。⇒ 扫描一律 `git -c core.quotepath=false ls-files`，并且**grep 有报错行就不许把这次当扫过**（与漏 `-z` 同一族：看不见不等于干净）。
- **同一案里我连着两次推错成因**：先推"`_root` 认不出→退 `parent==0`"（被现场否），后拿**旧构建**的读数反推"遮蔽没咬到"（也被否——遮蔽是真的，只是它的后果在新构建才显形）。教训：错位可能多个源头并存，**用旧版本的数字去否定新机制的怀疑，本身就是一种没验的推断**。
- **"测试自己空跑"本轮撞上五种**：① `cp` 撞上子目录返回非零，把后面 `&& mv` 整条链短路——"跑过了"其实是没跑；② SameCheck 第一跑 266（该是 283），因为那个改名件被当成默认靶，**先怀疑验证手段**再报回归；③ `cp` 把旧 `stop.flag` 一起搬过去、mtime 变成"刚刚"，改名件起来就自杀 ⇒ 复制完用 `touch -d` 把它改旧（**不用删**，删除在红线内）。**2026-12-27 又添两种同族**：④ 探针根本没执行却拿它的结果下结论——第一次"最小化后一条没掉"，真因是我那句 `sed 's/…/…/'` **不带 `/g`**，只改了同一行里的第一处参数下标，`len(sys.argv)>3` 没跟着改 ⇒ `ShowWindow` 一次没跑；回读 `IsIconic=True` 之后 ⑮ 立刻按期望复现；⑤ bash `case` 只在 `A)` 支给变量赋值，B、C 两支执行的是裸命令 ⇒ "直跑／`publish\x64`／launcher 三方逐字节等"其实是把 A 跑了三遍（能认出来的信号：三份 `ToolBitness` 一样、B/C 的 stdout 其实是帮助文本）。
- **仓库外的临时靶＝一次性的证据**：临时目录重启即清空，所以"在临时靶上实测过"这句话**随磁盘一起蒸发**（本轮就撞上：昨日那发真 4.8 活进程 x64/x86 与 ⑮ 的 `drop` 探针都不在盘上了）。⇒ 要留得住的期望一律收进 `test/`，收不进的必须在 `progress.md` 里写清"这一发不可复跑、要重验怎么造"。驱动 MCP/子进程时，**`python -I` 会连 `PYTHONIOENCODING` 一起忽略**（`-I` 含 `-E`），GBK 控制台上打印含 `«»` 的文案直接 `UnicodeEncodeError`——那看起来像被测方崩了，其实是打印崩了。
- 日志里把文本改结构化属性时，Serilog 的 `{Message}` 会给字符串**加引号**，整行被引号包住；要 `:l` 才按字面量渲染。这一发只在日志侧，结果 JSON 不受影响。

## 下次会话交接
> 覆盖重写。写于 2026-12-27 收工（`editors[].windowThread` 这一格落地并实测之后）：当时为真；动手前先 `git status --porcelain`、`git log --oneline -3`、`git log origin/main..HEAD --oneline` 现取，别信本文档。
1. **仓库状态**：`values-gap-closeout` 在跑（提交与推送状态一律现取，本节不记——上一版在这里写"已推送"结果差一笔，这就是不记的理由）。工作树另有 3 个未跟踪文件等 Law 裁：`claude.md`、`doc/external-tools.md`、`doc/uia-walk-cost.md`（后两份与 `findings.md`〈三条采集路〉〈位数与框架〉内容重叠，入库要先定"哪一行归它"）。
2. **Todo 49 完成／0 未完成**：最后一条 `uia-walk-subprocess` 已移出 Todo、单列 `## Dormant`（触发线两条写死在那儿；①已造过、造不出来，三发实录与复跑配方在 `progress.md`（续 9）），**不算待办**——别再为它建靶形。**#6 已收完**：`ui-portrait` 整份不做、只落 `editors[].windowThread`（D42），形状与那两个硬前提的落点见 `findings.md`〈控件的值〉最后那条。
3. **现值**：9 工程／**12 产物、0 警告**；同构 **317/317、差集 0/0**；net10 靶 33/14/16·editors 7·`WithKey 15`·树 5+1+2==8·靶头 **⑲**（windowThread）；4.8 靶 ①–⑤ ＋ 期望段里那条 dump 闸门；`--watch` 的 30 s 等待上限**短于** ~120 s 自愈是有意的（别当 bug 改，D44 有注）。
4. **新格子的读法红线**（进 README 与靶头了，别在结论里越过）：`windowThreadUnmatched` 非 0 时**别拿 `windowThread` 与 `threads[]` 互相印证**；dump 上这一格**整档缺席**（`notApplicable` 现在 4 项）；"借最近有句柄的祖先"那条分支**已验**（两档靶各有默认关开关 `--dropped-handle`：net10 靶头 **⑳**／4.8 靶头 **⑥**，实测 `windowThreadViaAncestor 1`、那条 tid 与同发其余条目相同）。
5. **待 Law 定夺的只剩一件**：那 3 个未跟踪文档要不要入库、哪一行归它（见第 1 条）。另两件已裁并落地：**最小化 × 屏外裁剪**选了"改采集"（顶层窗口自身报屏外 ⇒ 那一棵整棵不裁、标志不下发；4.8 靶最小化那发 1 → 51 节点，判据 4.8 靶头 **⑨**，矩阵在 `progress.md`（续 15），代价"目标最小化时这一刀省不下来"已写进两份 README）；`--arch` 那句按 D48 改完。
6. **复核补过的既有毛病**（2026-12-27）：`ValueReader` 里 `todo(claude): read-binding-member` 与 `ClrLayout` 里"袋里的 Name 这条没做"两条过期注释已清；net10 靶头排序简写改成十一级键；**dump 档 `TitleOf` 已加同一道闸**（不再拿快照里的句柄问 `GetWindowText`；见 `findings.md` dump 那条与 `progress.md` 续 12）；`Win32Ui.WindowThreadId` 加目标 pid 校验（句柄值已被回收给别的进程时当"问不出来"，不报别人家的 tid）。**"4.8 关掉不一定报得出标题"已查到机制**（`progress.md`（续 13）：窗口建起来时标题交出去、`WmCreate` 清空托管字段 ⇒ 带活句柄的窗体字段必空，活体只能问 `GetWindowText`；句柄销毁时按"不在 Dispose 链中"搬回，modern 搬回时读的是同一个空字段所以永远空壳）⇒ 现网 dump 上"当时活着的窗体没标题"是**预期**；只剩"泵未起时为何不搬回"那一格未证，别当已证因果。另两处口径残留注释（`ValueReader` 的 `PathOf` 与 `forms[].Text` 调用点没跟上 dump 只认托管字段）同轮补上。
7. **不应继续做**：不擅自提交／推送；未经同意不打现网；不动 dormant 那条；不给 `diff`、画像加未裁的形状；**别把现场类名、私有协作件名、本机落点写进仓库**（PII 红线；写完带"现网"字样的段落，先扫一遍再交）。
