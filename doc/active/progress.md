# 进度日志：wire-list-controls

## 仍然成立（当前值 · 上次核对 2026-12-25）
- 六工程 `dotnet build -c Release` 必须 0 警告 0 错误；解决方案是手写 `.slnx`——SDK 11 的 `dotnet sln add` 会写出空文件而构建仍报成功，**构建绿了要核对真编了几个工程**
- 值层已落地并实测：`--values`（MCP `values`）读编辑器值与网格数据表；靶上 4 个编辑器（装箱 DateTime/String/Int32 ＋ 确认空 null）与假网格逐格对写死数据
- **通用数据源解析已接完列表控件**（ComboBox/ListBox 走 ListControl 基类、ListView、DX TreeList、DX BaseListBoxControl），四条缺口都补了：`BindingSource` 解包（可嵌套，hops≤3）、GridControl 经 `mainView→dataController→listSource` 的回跳、自有条目集合（`_itemsCollection`/`nodes`→`nodesCore`）、计数不再借列上限（独立上限 1000，到顶报「≥」）。**⚠ 新档全部只在 net10 靶命中过，4.8 那档（`itemsCollection`/`listItemsArray`/`itemCount`/`entries`）尚未在活进程上验**；坑：ListBox 的 `_itemsCount` 名字像条数、实测 4 条读回 0（是"排版后可见项数"那一类），**故意没收**——字段名对≠语义对。缺口清单见 `findings.md`〈通用解析层：四条已接〉
- 私有字段名按 **(Flavor, 版本) 两维**选档，且两档都在活进程上实测过（4.8 与 net10）；命中情况回显在 `_meta.values.fields`（槽位→字段名数组，`["(未命中)"]` 才是证伪过的）
- 空单元格两副面孔：引用类型看元素本身，值类型列的真空在 `DataStorage._dbNullBits` 位图；**位图字宽按数组元素类型定**（4.8 是 `Int32[]` 32 位一字，net10 是 `Byte[]` 8 位一字），漏读就把 NULL 报成 0
- 值 ↔ 界面树的连接键是 HWND；Win32 那侧的 `Hwnd` 是 `"0x…"` **字符串**，UIA 与值层是整数，配时要换算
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

# 2026-12-25 通用解析接列表控件：四条缺口一次做完（net10 靶实测，4.8 未跑）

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
| 值层子树两发全等 | 过 ｜ 同进程连采两发（终版二进制），去句柄/计时/对象地址后逐字节相同（字符数随剔除口径浮动，只当结构可比对的证据） | 任何按堆枚举顺序输出的改动 |
| 两前端键路径同构 | 过 ｜ 值层子树 CLI 72 vs MCP 72，差集为空（**本次没新增契约键**，基线口径从"整份报告"改成"值层子树"） | 有人另写序列化 options |
| 旧期望未回归 | 过 ｜ 样例表 3×6、过滤表 4 行＋RowFilter 提示、明细A `tables[0]`、dxWrong 摊出现有表名、editors 4 条全中 | — |
| `fields` 能证伪 | 部分 ｜ net10 命中 `mainview`/`ownitems`/`owncount`/`collist`(含 `_innerList`,`nodesCore`)/`listitems`(含 `_entries`)；**4.8 那一档一次都没跑** | 见遗留 |

### 复核后的就地修改（另一工具改的，已独立复测）
- **自有条目档加了门槛**：只有 `src` 为空才走 OwnItems——否则"控件有数据源但认不出"（DataMember 写错、未知源）会被报成「控件自有条目集合…读到 0 条」，把失败原因吞掉
- **控制器载体不再一遇空字段就收摊**：失败先记下、继续试下一个载体（DX 列表框未绑定时 `dataAdapter` 为空，而手工项就在自有集合里），全部落空才由自有集合或那条失败说话
- **硬失败优先于自有条目（假 0 路已堵）**：控制器失败分两类——软失败＝载体字段本身为空（`dataAdapter` 没建），可让 OwnItems 说话；硬失败＝`listSource` 空或控制器类型链上没有 `listSource` 这一档，它说的是"**可能有你看不到的行**"，必须在 OwnItems 之前直接返回。补了 `DevExpress.XtraEditors.BaseListBoxControl` 假类一对靶：`dxListOwn`（dataAdapter 空＋items 3 项）→ `objectList` 读到 3 条；`dxListNull`（dataAdapter 在、listSource 空、items 空）→ `nullListSource`，不给报成 0 条
- **复测**：数据控件 27 → 出表 12 ＋ gridNotes 14（`GridsUnresolved==len(GridNotes)`）、DX 列表框两条都中、同进程两发值层子树逐字节全等、六工程 0 警告 0 错误——**跑的就是含这些改动的二进制**

### 遗留
- **4.8 现网一次都没验**：新槽位的 4.8 候选名（`itemsCollection`/`listItemsArray`/`itemCount`/`entries`）只钉到程序集元数据这一层，按硬纪律必须看 `_meta.values.fields` 的命中回显才算数；`_listViewItems` 那类"字段在、值为空"的形状在 4.8 可能反过来
- 快照模式下没跑过 `--dump`／`--attach`（这条老账仍在）
- **gridNotes 会变长**：接进 ListControl 后，现网那种"几十个没绑数据源的下拉框"每个都会进一条注记。现在没有种类级合并或上限，先观察现网一发再决定要不要限流（别提前加机制）
- "≥N" 这一档**只有代码没有靶**：真实形状里能降到的都降到了（305 条走 `_size`），要构造一个"只能逐个元素数到 1000"的东西就得自造类型，那是为了让分支可测而造形状——按 D5（不写自造单测）不做，**这一分支目前未验**
- 离线读程序集元数据那件一次性工具留在临时目录，**没进仓库**；按 D6（元工具进解决方案）该不该收进 `test/` 待用户定
