# 进度日志：wire-list-controls

## 仍然成立（当前值 · 上次核对 2026-12-25）
- 六工程 `dotnet build -c Release` 必须 0 警告 0 错误；解决方案是手写 `.slnx`——SDK 11 的 `dotnet sln add` 会写出空文件而构建仍报成功，**构建绿了要核对真编了几个工程**
- 值层已落地并实测：`--values`（MCP `values`）读编辑器值与网格数据表；靶上 4 个编辑器（装箱 DateTime/String/Int32 ＋ 确认空 null）与假网格逐格对写死数据
- **通用数据源解析已接完列表控件**（ComboBox/ListBox 走 ListControl 基类、ListView、DX TreeList、DX BaseListBoxControl），四条缺口都补了：`BindingSource` 解包（可嵌套，hops≤3）、GridControl 经 `mainView→dataController→listSource` 的回跳、自有条目集合（`_itemsCollection`/`nodes`→`nodesCore`）、计数不再借列上限（独立上限 1000，到顶报「≥」）。**4.8 活进程已命中 `ownitems=["itemsCollection"]`（裸名档对）**，而 `owncount`/`mainview`/`datacontroller` 在现网显式 `["(未命中)"]`——现网那批网格类**没有** DX 的 `mainView`/`dataController` 这一串，靠 `dataSource` 直连，所以缺口①的"经主视图回退"对它们不适用；`listItemsArray`/`itemCount`/`entries` 这三档现网画面上没有对应控件，仍未验；坑：ListBox 的 `_itemsCount` 名字像条数、实测 4 条读回 0（是"排版后可见项数"那一类），**故意没收**——字段名对≠语义对。缺口清单见 `findings.md`〈通用解析层：四条已接〉
- 私有字段名按 **(Flavor, 版本) 两维**选档，且两档都在活进程上实测过（4.8 与 net10）；命中情况回显在 `_meta.values.fields`（槽位→字段名数组，`["(未命中)"]` 才是证伪过的）
- 空单元格两副面孔：引用类型看元素本身，值类型列的真空在 `DataStorage._dbNullBits` 位图；**位图字宽按数组元素类型定**（4.8 是 `Int32[]` 32 位一字，net10 是 `Byte[]` 8 位一字），漏读就把 NULL 报成 0
- 值 ↔ 界面树的连接键是 HWND（Win32 那侧的 `Hwnd` 是 `"0x…"` **字符串**，UIA 与值层是整数，配时要换算）；值层每个控件带两条：**人读定位** `path`（`顶层窗体标题/容器/本控件/`，走 `_parent` 链，段名 站点名→`Slot.CtlName`→类型全名；⚠ `fields.ctlname` **两档都 `(未命中)`**——"4.8 有明面 `nameValue`"那句是我猜错的，两档的 Name 都在属性袋里，段名基本只剩 站点名/类型名，带真名的定位只能走 UIA `AutomationId`）＋**机走回溯键** `uiaPath`／`automationId`（UIA 树算，段=AutomationId，同父撞车加 `[i]`，无 id 用 `Name#ControlType[i]`）。唯一性看 `_meta.values.pathCheck` 的 `DuplicatePaths`/`DuplicateIds`（靶实测均 0）。**两条路拿键**：跟 UIA 树走 ＋ 树里没有的按 `FromHandle` 补——现网实测 25 条窗口"句柄有效但被未激活停靠页挡住（真可见=false）"，只走树会整批发 `Anchored=0`。**纯数字 AutomationId 不算真名**（WinForms 拿 HWND 顶的，跨启动就变）。**没原生句柄两个键都字段缺席——回溯不了，不是没读到**（dump 全如此）。两条只管逻辑归属不管几何；`path` 顶段是窗体标题、`uiaPath` 顶段是 AutomationId，是同一条链的两个视图
- `editors[]` 已无 `fieldName`（那不是绑定来源）；"这编辑器绑哪一列"要等新 Todo `read-binding-member`，契约键已定名 `editors[].bindingMember`，且**要连原始路径一起报**（数据源给 DataSet 时绑定常写 `Table.SP_NO`）
- 表归属能追到窗体（`owner`/`ownerTitle`/`forms`/`repeatedForms`）；**关掉的窗体接不回父链是设计**（`Form.Close()`→Dispose 清 `parent`），工具如实退化而不是硬凑
- **窗体标题按两档读**：活句柄走系统侧 `GetWindowText`，拿不到再退托管存文字段 `Slot.CtlText = ["text","_text"]`。4.8 **兑现**（已关、无句柄的窗体也能报出它最后一次设的标题，现网实测）；modern .NET 的 `_text` 字段在但**是空壳**（Find 命中、ReadString 回 null），标题实存在 `PropertyStore` 属性袋——那侧关掉的窗体仍报不出，要等 `read-binding-member` 那台机器。**判"窗体已关"从此只认 `Hwnd==0`／`OwnerHasHandle==false`，别再拿"标题缺席"当证据**
- 值层三个清单（编辑器／表／顶层窗体）都是**收齐→排序→再截**；`forms` 的排序使有句柄的活窗体排在最后，超 60 个时先被截掉的是活窗体
- 多网格共用一张表时 `Owner`/`GridHwnd` 只取排序后第一个——本任务若要"按网格各带一份归属"需改契约，与"列名指纹"一并做
- `--referrers` 现语义：`hops` 只列对象之间的边（**0 跳合法**＝根直接持有）、`rootsSwept` 在超时／抛异常／每个目标取满链三种情形都为 false、取目标按 本体→嵌套→编译器生成 排完再截、数组目标不报 `size`；**改判前的采集件跳数一律 −1 读**
- 两前端同构（CLI vs MCP 键路径）基线是 96/96；本轮契约加了 `nestedSeen`/`compilerGeneratedSeen`/`isNested`/`isCompilerGenerated`，**下次跑同构要把键数重新对齐**
- 结果 JSON 的中文**不再转义**成 `\uXXXX`（`CaptureJson` 用 `UnsafeRelaxedJsonEscaping`，两前端共用这一个出口）；代价是文件必须按 UTF-8 解（两个前端都已定 UTF-8 无 BOM）且 `< > &` 不转义，把结果 JSON 嵌进 HTML 要自己防。⚠ **契约键始终是 PascalCase**（`RowCount`／`OwnerTitle`／`LockCount`）——三件套里写 `gridNotes`、`_meta.values.fields` 那种 camelCase 只是行文，按它去取 JSON 会取到空（本轮我自己踩了一次，还把取空当成了现场结论）
- 位数：`src/WinShutter.Cli/bin/Release/net10.0-windows/win-x86/publish/` 那份 x86 产物是 12:31 编的，**没有此后的任何改动（含标题两档与去转义）**，要打现网先重新 publish
- 未验范围：`--dump`、`--attach`、`net48`；装箱枚举只给底层整数；`listsize` 在 4.8 未命中。`LockCount` 已在 4.8 现场给过**真值**（非 -1 哨兵、出现非 0），但**"0＝没持锁"仍未证伪**——缺一个已知持锁的样本
- 口径（已定死，别复活）：工具不做任何掩码，`--redact` 已删除——抓到什么报什么；红线只在"写进文件／工单／仓库"那一刻
- 操作顺序照做：**`touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag` → `dotnet build` → 起靶**；停靶只用哨兵，不用 kill
- 已完成任务的现值与流水都在 `doc/archive/2026-12-24-*/`（`归档.md` 是蒸馏、`流水.md` 是原文）——**冷启动不要从归档恢复上下文**，要恢复就读本块＋`plan.md`
- ⚠ 本块上限 20 条。压不下去是切分信号（见技能〈膨胀控制〉），**不许靠删条目来凑数**

## 历史节（只增不改结构；与〈仍然成立〉冲突时以块为准并当场改节）
> 上一批任务的日期节已随归档搬至 `doc/archive/2026-12-24-<slug>/流水.md`。

# 2026-12-24 归档与瘦身：五个已完成任务搬出，文档去除现场标识

### 做了什么
- 彻查全部文档（含新生成的归档件）：删掉别的项目的诊断结论与现场标识——现场类名、业务专名、现场对象地址、本机路径、趋势诊断的具体数字；工具侧事实与实测一律改中性说法。保留的"速查表/缓存表"是靶里的假表名，不指认任何现场
- 归档五个已完成任务到 `doc/archive/2026-12-24-{split-core-cli-mcp,read-control-values,resolve-datasource-generic,forms-ownership,find-referrers}/`，各含 `归档.md`（蒸馏：为什么做／做了什么／如何验证／决策／遗留）＋ `流水.md`（日期节原文）
- 重建三件套：`progress.md` 从 60 KB 瘦到只剩〈仍然成立〉块 **18 条**（预算 20）；`plan.md` 当前任务换成 `wire-list-controls`（排队），完成项降为一行并指路归档、关键决策只留"否了什么"的 14 条指针；`doc/task.md` 队列同步（`find-referrers` 补完成行、`wire-list-controls` 标"下一个"）
- ⚠ 归档件同样入库，所以清洗必须发生在搬之前；本轮两处是清洗**之后**我自己写进去的（一处现场类名、一处本机临时路径），复扫才抓到——**新写的每一段都要重扫，不能只扫原文**
- 已推送历史里 3 个提交含本机临时路径（`033b14d`／`26b6ade`／`3687fcc`）：用户裁定不重写历史，今后不得再写入

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 提交前红线复扫 | 过 ｜ 现场类名／进程名与部署路径／本机临时目录／现场对象地址／客户词表／私有符号 **各 0 命中**（私有符号仅 `.gitignore:2` 一条公开历史旧账，未动） | 词表变化或新增文档未扫 |
| 六工程编译 | 过 ｜ `dotnet build -c Release` 0 警告 0 错误 | 本轮只动文档，代码未改 |
| 块预算 | 过 ｜ 18 条 ≤ 20 | 下次追加现值时 |
| 归档结构 | 过 ｜ 5 个目录各含 `归档.md`＋`流水.md`；`progress.md` 无已完成任务的日期节残留 | 有人往 active 里再写旧任务流水 |
| 三件套唯一性 | 过 ｜ 仓库内无第二份交接；`doc/archive/` 只到完结任务 | 新建"内部备忘"类文件 |

# 2026-12-24 值层：窗体标题两档 ＋ 结果 JSON 去转义（值层首跑 .NET Framework 4.8 活进程）

### 做了什么
- **补上"窗体标题"这一档**（此前 `ClrLayout.Slot` 里根本没有这一项）：新增 `Slot.CtlText = ["text","_text"]`，`ValueReader` 加 `TitleOf()`——活句柄先走 `GetWindowText`，拿不到退托管存文字段；`forms[].Text` 与 `tables[].ownerTitle` 都改用它
- **结果 JSON 不再转义中文**（`CaptureJson` 加 `UnsafeRelaxedJsonEscaping`）：`"速查"`、列名、界面文字原样出，两前端共用同一出口
- 两档字段名**分别钉过**：4.8 在现网活进程上 `FieldProbe` 看到 `Control` 链上裸名 `text`；net10 在本仓靶上看到 `_text`——但 net10 那档**字段在、值是空壳**，标题实存在 `PropertyStore`（已写进代码注释与〈仍然成立〉，别再当对称的一档）
- 值层第一次整体打在 .NET Framework 4.8 活进程上：`--list` 认目标 → `--values --ui --uia` → `--referrers` 一条龙跑通，Framework 那档私有字段名全部命中回显；`--referrers` 现场判"关了的是持有还是等回收"跑出一正一背两条（开着的那个有根、链点名宿主的 `activeWorkbenchWindow`／`activeControl`；关掉的 0 链且 `rootsSwept=true`），并用 CLR 性能计数器（连采三次 `# Gen 2 Collections` 恒定）证成"空闲进程没跑 GC ⇒ 关了不降是没回收"

### 这发暴露的一处方法论错误（已认账、已写进 findings）
- 当年"modern .NET 的 `_text` 读不出来"这句**只在一档上验过**，却被写成"窗口标题不靠托管字段、统一走系统侧"⇒ 另一档因此从没进槽位表，既不命中也不报 `(未命中)`，**静默**；随后的验收又把"已关窗体标题缺席"记成**通过**，缺口就此固化成设计。本地靶（关窗动作发生在 net10 上）与那句结论互相印证，怎么跑都对，只有打 4.8 现网才露出来
- 同类静默还在两处只报告未修：`SiteOf` 在 `site` 值为 null 时提前 return，`sitename` 这一档因此永不进 `fields`；表的类型名是**精确匹配** `System.Data.DataTable`/`DataRow`，typed DataSet 的派生表与派生行认不出，后果是 `rowCount` 报 0 而长得像"确实是空表"（**现网这一发没出现**，11 张表都带行）

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ `dotnet build -c Release` 0 警告 0 错误，**逐条数过确实编了 6 个工程** | 有人只读"已成功生成" |
| 4.8 现网·关窗标题 | 过 ｜ 已关、无句柄的窗体报出标题（3 个），`fields.ctltext = ["text"]` | 换 DevExpress/BCL 大版本 |
| 4.8 现网·活窗标题 | 过 ｜ 与改前一致（系统侧优先，活窗行为未变） | 改成"托管优先"就会变 |
| net10 靶·活窗标题 | 过 ｜ 「对照窗体」照旧 | — |
| net10 靶·关窗标题 | **不过（如实记）** ｜ `ctltext` 命中 `_text` 但四个已关窗体仍无标题 ⇒ 这档在 modern .NET 不兑现 | 做完 PropertyStore 解袋 |
| 去转义 | 过 ｜ 结果 JSON 中文原样；两前端共用同一序列化出口 | 有人另写 options |
| 提交前红线扫描 | 过 ｜ 客户词表／私有符号／本机落点 **各 0 命中**（私有符号仅 `.gitignore:2` 一条公开历史旧账） | 新写的段落未重扫 |
| 判据换口 | 过 ｜ "窗体已关"改认 `Hwnd==0`／`OwnerHasHandle==false`，不再靠标题缺席 | 有人拿旧采集件按标题判活死 |

### 遗留
- 两份 UIA 讨论稿（成本归因、外部工具对照）按用户要求**留在本地未入库**，其中可复用的结论已摘进 `findings.md` 与 `plan.md` 的待办 `uia-perf-attribution`
- 待办新增 `uia-perf-attribution`（含一条真缺陷：UIA 超时后 worker 线程**没有取消**，会一直按 `MaxNodes` 走下去继续压目标；按实测均值推算超时后还要拖约 310 s）

# 2026-12-25 通用解析接列表控件：四条缺口一次做完（net10 靶实测 ＋ 现网 4.8 两发）

### 做了什么
- **接线扩到列表控件**：`ValueReader` 的白名单由 2 类网格扩到 6 类数据承载控件（＋ DX `BaseListBoxControl`、DX `TreeList`、`ListControl`、`ListView`），全部走同一条 `DataSourceResolver`，没为任何一种控件开解析特例
- **`mainView` 回跳**（缺口①）：新增 `Slot.MainView`，控制器回退的载体从"只有控件自身"改为 **自己 → 主视图** 两档；GridControl 的 `dataSource` 为空/异形时现在能经 `mainView→dataController→listSource` 拿到行
- **`BindingSource` 解包**（缺口②）：按 `dataSource`→（空则）`_innerList` 再跳一层，DataMember 在控件那一侧为空时从中间人身上采用；可嵌套，hops≤3 防自引用
- **自有条目集合**（缺口③）：新增 `Slot.OwnItems`（两档 BCL 名＋`nodes`）与 `Slot.OwnCount`（`_itemCount`/`itemCount`），不绑数据源的下拉框/列表框/ListView/TreeList 从此报 `objectList`＋条数，而不是"表是空的"
- **计数独立上限**（缺口④）：`CountOf` 改为四步（数组长度→计数字段→往集合本体降一层再走前两步→才逐个元素数），返回 `(Count, Exact)`，只能逐个元素数时到 `MaxListElements=1000` 就停并报 **「≥1000」**；`CollectionOf` 加了带 cap 的重载，**列上限不再兼任条数上限**
- 靶形一正一反各补齐（见 `test/CtlTarget` 注释〈2026-12-25 四条缺口的靶形〉），假 DX 类按真全名与真字段分层（`TreeList.nodes`→`TreeListNodes.nodesCore`、`GridView.dataController`→`DataControllerBase.listSource`）
- **字段名一律先钉再登记**：这一批候选名来自**离线读程序集元数据**（PEReader 直读，不加载程序集、不挂任何进程）——DevExpress 25.2 的 Framework/NetCore 两份 ＋ BCL 两档（现代桌面运行时与 4.0.30319），再用 `FieldProbe` 在 net10 靶活进程上复核

### 这发实测到的两处"看着像、其实不是"
- **`_itemsCount` 不是条数**：4 条项的 ListBox 那里读回 **0**。它是"排版后可见项数"那一类东西（具体是哪一档没查证）。已经从这个槽位里**撤掉**，注释里点名不留候选——收了它等于用一个像样的字段名造出一个假 0
- **ListView 的条数只在 `_itemCount` 上**：net10 的集合字段 `_listViewItems` 实测为空（12 项照样空），按集合数会报 0 条。所以 `OwnCount` 排在集合本体之前；靶 `listViewOwn` 特意做成"12 项塞 20px 高的框"，报 12 才算读到总条数

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ 0 警告 0 错误，核对确实编了 6 个工程 | 有人只读"已成功生成" |
| 缺口① mainView 回跳 | 过 ｜ 靶出表「控制器表」2×1，via=`mainView→dataController→listSource`；反例 gridNoRows → `nullListSource`，没报成 0 行 | DX 改视图挂载方式 |
| 缺口② BindingSource | 过 ｜ 「源表」经 `dataSource→BindingSource.dataSource`（BS 套 BS 连跳两层也到），「子表二」via 含 `tables[子表二]`；反例 gridBsDead → `objectList` 读到 0 条 | BCL 改字段名 |
| 缺口③ 列表控件 | 过 ｜ comboBound→「组合表」、treeBound→「树表」（`tables[树表]`）、comboOwn 3／listOwn 4／listViewOwn 12／treeOwn 2 条；反例 comboEmpty → **读到 0 条**；DX 列表框一正一反：dxListOwn（dataAdapter 空＋items 3）→ 读到 3 条、dxListNull（dataAdapter 在、listSource 空、items 空）→ `nullListSource` | 同上 |
| 缺口④ 长列表计数 | 过 ｜ comboLong 305 条报 **305**（旧写法在这里被列上限截成 300） | 有人把 cap 参数又并回 MaxColumns |
| 没有一种结局被报成"表是空的" | 过 ｜ 数据控件 27 → 出表 12 ＋ gridNotes 14，`GridsUnresolved==len(GridNotes)`；14 条里无一条被报成"表是空的" | 新增结局种类时忘了分种 |
| 值层子树两发全等 | 过 ｜ 纯 `--values` 下逐字节全等；带 `--uia` 时 UIA 节点数因瞬时元素 117↔118 变，比对需剔除 `PathCheck.UiaNodes` 与 UIA 树 | 任何按堆枚举顺序输出的改动；把 --uia 的瞬时量算进全等判据 |
| 两前端键路径同构 | 过 ｜ 值层子树 CLI vs MCP 差集为空（72→81；再加 uiaPath/automationId/pathCheck 后纯 `--values` 下仍 81/81，因为 pathCheck 只在开了 `--uia` 时出现） | 有人另写序列化 options |
| 旧期望未回归 | 过 ｜ 样例表 3×6、过滤表 4 行＋RowFilter 提示、明细A `tables[0]`、dxWrong 摊出现有表名、editors 4 条全中 | — |
| `fields` 能证伪 | 部分 ｜ net10 命中 `mainview`/`ownitems`/`owncount`/`collist`(含 `_innerList`,`nodesCore`)/`listitems`(含 `_entries`)；**4.8 那一档一次都没跑** | 见遗留 |

### 复核后的就地修改（另一工具改的，已独立复测）
- **自有条目档加了门槛**：只有 `src` 为空才走 OwnItems——否则"控件有数据源但认不出"（DataMember 写错、未知源）会被报成「控件自有条目集合…读到 0 条」，把失败原因吞掉
- **控制器载体不再一遇空字段就收摊**：失败先记下、继续试下一个载体（DX 列表框未绑定时 `dataAdapter` 为空，而手工项就在自有集合里），全部落空才由自有集合或那条失败说话
- **硬失败优先于自有条目（假 0 路已堵）**：控制器失败分两类——软失败＝载体字段本身为空（`dataAdapter` 没建），可让 OwnItems 说话；硬失败＝`listSource` 空或控制器类型链上没有 `listSource` 这一档，它说的是"**可能有你看不到的行**"，必须在 OwnItems 之前直接返回。补了 `DevExpress.XtraEditors.BaseListBoxControl` 假类一对靶：`dxListOwn`（dataAdapter 空＋items 3 项）→ `objectList` 读到 3 条；`dxListNull`（dataAdapter 在、listSource 空、items 空）→ `nullListSource`，不给报成 0 条
- **复测**：数据控件 27 → 出表 12 ＋ gridNotes 14（`GridsUnresolved==len(GridNotes)`）、DX 列表框两条都中、同进程两发值层子树逐字节全等、六工程 0 警告 0 错误——**跑的就是含这些改动的二进制**

### 界面 Path 落地（2026-12-25，用户点名要的"看一眼就知道位置"）
- `ValueReader.PathOf()`：沿 `_parent` 链拼 `顶层窗体标题/容器/本控件/`，段名依次 顶端窗体标题 → 站点名 → `Slot.CtlName` → 类型全名（⚠ `CtlName` **两档都 `(未命中)`**，Name 在两档都在 `PropertyStore` 属性袋里；旧：4.8 存在明面 `nameValue`、只有 modern .NET 没有，2026-12-25 现网改判），顶端优先窗口标题，分段走与两棵树同一个 `NodePath` 约定
- 挂到 `editors[].path` 与新的 `_meta.values.unresolved[]` 上；未解析控件同时结构化（Type／SiteName／Hwnd／Path／Kind／Via／Note），**`gridNotes` 改为由它生成文本视图**（两根同源，判据 `GridsUnresolved==len(Unresolved)==len(GridNotes)`）
- 实测形状：`对照窗体/editSited/`（站点名段对上）、`对照窗体/pnlSited/System.Windows.Forms.ComboBox/`（容器有站点、控件没有）、`对照窗体/comboEmpty/`；假网格不挂窗体 ⇒ `dxListNull/` 一段（＝不在界面上）
- 靶加 `pnlSited`＋`comboPath`（无站点、运行时创建）；数据控件 25→**28**、注记 12→**15**、`fields.ctlname` 在 net10 显式 `(未命中)`
- 复测：24/24 期望全中、两发值层子树逐字节全等、六工程 0 警告 0 错误、两前端同构 72→**81/81**
- **回溯键（同批，答"只靠 AutomationId 够不够"）**：`editors[].uiaPath`／`unresolved[].uiaPath` ＋ `.automationId` 由 UIA 树算（段=AutomationId，同父撞车才 `[i]`，无 id 用 `Name#ControlType[i]`）；`_meta.values.pathCheck` 给实测唯一性。靶（`--values --ui --uia`）实测：**Anchored 10、NoHandle 9/19、Ambiguous 0、DuplicatePaths 0、DuplicateIds 0** ⇒ 靶内"只靠 AutomationId 一条串就能唯一指到控件"成立。
- ⚠ 修掉自己刚写的一个 bug：同父撞车判定原本"匹配到就算"，忘了把自己算进去 ⇒ 每段都被贴 `[0]`（`editSited[0]`）。改成数到 >1 才对——**这类 bug 只有把真实形状打出来才露**，所以路径这种东西先打样再定契约。
- **等长双链按用户决定不做了**：一条串已唯一（dup=0）就不必维护两条串的段号对齐；层级互参留着等真出现重复再说。
- **判据分两种（新事实）**：带 `--uia` 时 UIA 节点数会随瞬时元素变（实测 117↔118），所以"值层子树两发全等"只在**纯 `--values`** 下成立；带 `--uia` 的比对要剔除 `PathCheck.UiaNodes` 与 UIA 树本身

### 回溯键补上第二条路（A 自述 ＋ B 按句柄补），现网实测 25/25
- **A（自述）**：`pathCheck` 加 `ViaHandle`／`HandleFailed`／`HandleTimeout`／`WithKey`／`NotInUia`。起因是现网出现"25 条控件有句柄、`Anchored` 却归零"——**那 25 条在结果里凭空蒸发**，读的人只会以为工具坏了
- **先判死活**：拿同发的 Win32 树一比，25/25 都在树里、全部 `自身 WS_VISIBLE=True` 而 `真可见=False`（挂在深度 9，被未激活的停靠页/tab 挡住）⇒ **不是关闭，是被挡住**；UIA ControlView 不枚举不可见子树，所以只跟树走会随"当前哪一页在前台"起伏
- **B（第二条路）**：树里没有的改走 `AutomationElement.FromHandle(hwnd)` 往上爬拼路径。现网实测 **25 条全补上、`HandleFailed=0`、无超时**；靶上 `NotInUia=0`（都可见，第二条路用不上）——两条都得有，缺一条就在现网归零
- ⚠ **纯数字的 AutomationId 不是真名**（WinForms 拿 HWND 顶的，现网 63 个）：不判就补出 `…/919888/68524/控件真名` 这种路径——**HWND 每次启动都变，等于"当场能用、跨启动全废"**，而跨启动正是回溯唯一的用途。改成与 `UiaWalker.IsRealName` 同一条判据
- ⚠ **兄弟序号只算末段**：每层都问一次 `FindAll` 实测把 8s 预算打满（25 条只补到 19，剩 6 条靠 `HandleTimeout` 明说没补）。上层段是上下文，唯一性靠末段真名 ＋ `DuplicatePaths`/`DuplicateIds` 兜
- **两发全等口径**：靶纯 `--values` 全等 ✓；现网带 `--uia` 剔除 `UiaNodes` 后全等 ✓，且那 25 条 `uiaPath` 两发集合一致
- 六工程 0 警告 0 错误；靶回归 14/14；MCP/CLI 值层子树键路径 81/81

### 现网 4.8 第三发（换画面）：ListView 命中两档，TreeList 堆上零实例
- `ownitems=["itemsCollection","listItemsArray"]`、`owncount=["itemCount"]` —— 挂着的三档命中两档；那个 ListView 的 `via=listItemsArray→itemCount` 读到 **3 条**（真值，且 `AutomationId` 配上、hwnd 有值）⇒ **只剩 `entries` 未命中**
- `datacontroller=["dataAdapter"]`、`listsource=["listSource"]` 同发命中（一个 DX 内置弹层的类型链上 `dataAdapter→listSource` → `nullListSource`）⇒ DX 那条链在现网 4.8 真走通，不再只有 25.2 元数据当证据；`mainview` 仍 `(未命中)`
- ⚠ **`ctlname` 两档都 `(未命中)`：我原先"4.8 的 Control.Name 存在明面 `nameValue`"是错的**，两档都在属性袋里 ⇒ `path` 段名在现网基本只剩 站点名/类型全名；**`read-binding-member` 的解袋不再是 modern .NET 专属，两档都要**（`ClrLayout` 那条注释已改成实测口径）
- ⚠ **`currencymanager` `(未命中)`**：那条 `nullListSource` 是 DX 一个视图类报的，它的 currencyManager 不在候选名里 ⇒ 要么补档，要么别让那句注记断言"currencyManager 也为空"——现在这句话的根据比它说的弱
- ⚠ **TreeList 与 BaseListBoxControl 现网堆上一个实例都没有**（FieldProbe 扫 543,360 个对象，连类型名含 TreeList 的都没有；BaseListBoxControl 只剩引用它的委托/泛型）⇒ `nodes`→`nodesCore` 那两档**没机会验**，DX 树形控件是打开弹层那一刻才 new 的，要人现场开一个树形界面
- 回溯键现网实数：UIA 节点 323；值层条目 94 —— 配到 **26**、没句柄回溯不了 **68**（多是已关窗体里的控件与没建句柄的编辑器），`Ambiguous=0`、`DuplicatePaths=0`、`DuplicateIds=0` ⇒ "只靠 AutomationId 一条串"在这屏成立，**代价是覆盖 26/94**
- 已关窗体那侧的 `path` 顶段自动退化成**类型全名**（标题随句柄一起没了，`TitleOf` 读不到就退类型名）——这是正确行为，别读成"窗体改名了"；同一批发出来的 `via=itemsCollection` 那几条 hwnd=0，就是这些已关窗体里的控件
- 两发的 UIA 树本身（去句柄/计时/地址）逐字节全等；靶上那个 117↔118 的瞬时漂在这屏没复现。`GridsUnresolved==len(Unresolved)==len(GridNotes)` 在现网也成立（16 → 8 出表 ＋ 8 未解析）

### 现网 .NET Framework 4.8 两发（验收第 3 条的这一半补上了）
- 第一发：330 控件 / 51 编辑器 / **数据控件 6 → 出表 6、注记 0**；第二发（现场打开一个带原生下拉框的画面后）：**数据控件 9 → 出表 6、注记 3**，两次 elapsed 801/822 ms
- **`fields.ownitems = ["itemsCollection"]` 命中**——4.8 那一档的裸名候选对上了（net10 是 `_itemsCollection`）。这是本批唯一在 4.8 上被查询到的新档
- `owncount`／`mainview`／`datacontroller` 全是显式 `["(未命中)"]`，读法站得住：现网那批网格类**没有** `mainView`/`dataController` 这一串，`dataSource` 直连就解出来 ⇒ 缺口①的"经主视图回退"对它们是**不适用**，不是字段名错
- 实测到一条精确计数：ComboBox 绑一个枚举数组 → `objectList` 读到 **5 条**（数组长度那条路在 4.8 也对，没借列上限）
- 之前担心的 gridNotes 淹屏**没发生**（0 条 / 3 条）→ **限流不加**
- ⚠ **那两个未绑定 ComboBox 我指不出来**：两条「读到 0 条」的注记逐字节相同，且注记里没有 Hwnd／父链——现网这些控件是运行时创建的、没有站点，前缀只能是类型名。所以"请人看一眼"那句话根本没法答，要修的是**契约**（结构化 `unresolved[]`，见 `plan.md` 待办），不是再采一发
- ⚠ **靶把这件事盖住了**：靶里这些列表控件我都挂了站点名，所以"没身份"在靶上永远不暴露——靶形要留一个"运行时创建、无站点"的形状
- 详情与中性表述见 `findings.md`〈现网 .NET Framework 4.8 实测〉

### 遗留
- **4.8 只验到一部分**：`itemsCollection` 命中了；`listItemsArray`／`itemCount`／`entries` 三档现网画面上没有对应控件，**仍未命中过**（要等一个用 ListView／ListBox 的界面，或 `TreeListLookUpEdit` 展开后下拉宿主里那棵真 TreeList）；`_listViewItems` 那类"字段在、值为空"的形状在 4.8 可能反过来
- 快照模式下没跑过 `--dump`／`--attach`（这条老账仍在）
- "≥N" 这一档**只有代码没有靶**：真实形状里能降到的都降到了（305 条走 `_size`），要构造一个"只能逐个元素数到 1000"的东西就得自造类型，那是为了让分支可测而造形状——按 D5（不写自造单测）不做，**这一分支目前未验**
- 离线读程序集元数据那件一次性工具留在临时目录，**没进仓库**；按 D6（元工具进解决方案）该不该收进 `test/` 待用户定

# 2026-12-25 口径残留清洗（只动注释与 Markdown，逻辑零改动）

### 做了什么
- **现网推翻的「4.8 的 `Control.Name` 存在明面 `nameValue`」这句话还剩 5 处**，全部改到实测口径：`CaptureReport.cs` 的 `EditorInfo.Path` 契约注释、靶 `test/CtlTarget/Program.cs` 两处、`findings.md`〈输出契约〉、本文件本日节；`ClrLayout`／`ValueReader.PathOf`／`PathPairing` 上一轮已改对。**靶那两处最要紧**——头注释就是回归 oracle，留着会把下一个跑靶的人带去照错的期望判靶
- **「双 Path 互校」这个词名不副实**：`CaptureReport.cs`（`PathCheck` 的说明 ＋ `Path` 的尾句）、`ValueReader.PathOf()` 注释、`CaptureEngine` 收尾注释都写着「互校」，但等长双链已按用户决定不做，代码里没有任何一处拿 `path` 与 `uiaPath` 比过。统一改成「并列给人比对，工具自己不互校；`pathCheck` 只量 `uiaPath` 这一条串的覆盖率与唯一性」
- **`.gitignore` 末尾叫使用者 `WinShutter --redact`**：该开关 2026-12-24 已删，而这是公开库文件——等于给外部人一条不存在的命令；改成「工具不掩码，外发前人工摘要」
- **「输出全 ASCII」两处**（`Cli/Program.cs` 的控制台编码注释、`findings.md`〈日志〉）：改成「结果 JSON 是原样 UTF-8，消费方必须按 UTF-8 解」。JSONL 那一路的转义行为**本轮没验**，据实标未验，没顺手断言
- **第 6 处不在批准清单内**（同属"契约值清单没跟着代码走"，一并做了）：`UnresolvedInfo.Kind` 实际会产出 `tableNotScanned`（`ValueReader.cs`），而契约注释、`findings.md`、两份 README 都没登记 → 补上；顺带清掉两份 README 的 `valueState` 清单里那个**已随 `fieldName` 一起撤掉的 `nofield`**

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 本轮改动只在注释与 Markdown | 过 ｜ 四个 `.cs` 文件逐行过滤"非注释改动行"全为空；`CaptureReport.cs` 里唯一的非注释改动是上一轮那 5 个 `PathCheck*` 属性 | 有人随后在同一批文件里动了代码 |
| 六工程编译 | 过 ｜ `dotnet build -c Release` 0 警告 0 错误，逐条数过确实编了 6 个工程 | 只读"已成功生成"这句话 |
| 旧串清零 | 过 ｜ 跟踪＋未跟踪全量 grep 五串（`nameValue`／`全 ASCII`／`nofield`／`--redact`／`互校`），残留只剩三类：带日期的改判括注、`Slot.SiteName` 的候选名 `nameValue`（那是**站点对象**的 name 字段，与 `Control.Name` 无关）、`ClrLayout` 里解释"这条假设已被推翻"的注释 | 新写段落时照旧口径抄一遍 |
| 提交前红线扫描 | 过 ｜ 现场词表 **0**、本机落点 **0**、私有符号仅 `.gitignore:2` 一条公开历史旧账；扫到 52 份文件（含 10 份归档件与两份未跟踪讨论稿） | 新写的每一段没重扫 |
| 靶回归 | **没跑** ｜ 逻辑零改动，但靶的期望注释改了措辞——下次按 `test/README.md` 跑靶时顺手确认新的 `ctlname`／`pathCheck` 措辞与实测一致 | 有人把这次的措辞改动当成了实测 |
