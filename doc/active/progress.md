# 进度日志：values-gap-closeout

## 仍然成立（当前值 · 上次核对 2026-12-27）
- **9 工程 / 12 产物**（2026-12-27 起多一个 4.8 常驻靶 `test/CtlTarget48/`，它必须 `Prefer32Bit=false` 才跑在 x64；（2026-12-26 起：Core 与 Cli 都是 `net10.0-windows;net48` 双目标，又多了 `test/MetaProbe/` 与 `src/WinShutter.Launcher/`）`dotnet build -c Release` 必须 0 警告 0 错误；解决方案是手写 `.slnx`——SDK 11 的 `dotnet sln add` 会写出空文件而构建仍报成功，**构建绿了要核对真编了几个工程**（数法：`dotnet build -c Release --nologo -v m 2>&1 | grep -cE ' -> .*[.](dll|exe)'`——⚠ 双目标之后只数 `.dll` 会漏掉 net48 那两份 exe）。⚠ 靶/探针进程活着会锁住自己的 exe，编译只报 MSB3021/MSB3027 而**代码其实过了**——先停进程再判"编译失败"；操作顺序因此固定 **`touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag` → `dotnet build` → 起靶**，停靶只用哨兵、不用 kill
- 值层已落地并实测：`--values`（MCP `values`）读编辑器值与网格数据表；靶上 7 个编辑器（装箱 DateTime/String/Int32 ＋ 确认空 null ＋ 绑定列名那三条形状，见靶头 ⑭）与假网格逐格对写死数据。**原生 `TreeView` 单列一根 `_meta.values.treeViews`**（节点不是表，所以不进 `tables`／`unresolved`／`GridsFound`）：堆上枚举 `TreeNode` 按 `_treeView` 归组，判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal == TreeNodesSeen`（靶 5+1+2==8）；⚠ 现代 WinForms 每棵树垫一个**普通 TreeNode 的虚拟根**（`TreeView._root` 指着它，按类型名筛不掉），顶层判据因此两档不同（modern `parent==_root`／4.8 `parent==0`），`NodesOnHeap` 还只是下限（`VirtualMode` 与未 Databind 的层没有实例）。详见 `findings.md`〈界面上的树〉。**2026-12-26 这一路的判据重做过**（现网一棵业务树把三处错位同时暴露了）：分组只认 `DerivesFrom(TreeNode)`——原来那道 `Contains("TreeNode")` 预筛把三千多条类名不含 "TreeNode" 的派生节点整批漏掉，而留下来的恰好是条数只差 1 的占位节点，**看数字根本发现不了**；`root`／`owner`／`parent`／`text` 四个槽位改走 `ClrLayout.FindDeclaredOn` 锁 BCL 声明层（现场有派生类声明同名私有 `root` 遮蔽基类，编译器不报 CS0108）；`treeViews[].nodeTypes`＝按类型的节点账，是"归进来的不是同一批"唯一的当场证据；`texts` 排序改成**空文本排最后**（否则条数上限被"确实没有文本"那批占满——现场那 200 条全空就是这么来的）
- 数据源解析**只有 `DataSourceResolver.Resolve` 一个入口**：6 类数据承载控件（网格＋列表类＋树之外全都在这条链上）共用它，**控件类型只决定从哪一栏进、不决定解析规则**；数不出来的每种结局都有名字，没有一种被报成"表是空的"（假空种类清单在 `findings.md`〈通用解析层〉）。**ADO 那几类现在认派生类**（typed DataSet 的派生表/行/集/视图；六处判点口径收在 `ClrLayout.AdoOf` 一处，**不按名字里含 `DataTable` 蒙**）⇒ 靶基线 2026-12-25 起是 **33 → 14 出表 ＋ 16 unresolved**（旧 28/12/15 → 认派生后 32/14/16 → 归属那一刀给靶加一个共表控件后 33/14/16），`TablesSeen 17`、`RowsSeen 34`、`ValueItems 22`、`NoHandle 10`（**键名一律 PascalCase**，按 `valueItems` 去取会取到空）。已归档的 `wire-list-controls` 的现值（四条缺口、现网 4.8 三发命中账）在 `archive/2026-12-25-wire-list-controls/`——本块只留两件还会咬人的：**`entries` 那一档 2026-12-27 现网已命中**（旧口径"`entries` 至今没命中过"作废：那条 Todo 的判据写的键名 `fields.entries` 从不存在，条目数组归 `fields.listitems`，链是 `itemsCollection→ListBox+ObjectCollection→ItemArray.entries`），以及"字段名对≠语义对"这条纪律（`_itemsCount` 名字像条数、4 条读回 0，故意不收，D15；**同族的反向一格 2026-12-27 补上**：4.8 的 `ItemArray` 计数叫 `count`，候选名没收它就把 `entries` 数组的**容量**当条数报——现网真 3522 条报成 4096，`Slot.ListSize` 补 `count` 后报 3522，常驻判据在 4.8 靶 **⑤**（真 30、容量 256，两个数故意不同）；**4.8 现场那棵树刚又栽过一次**，见待办 `net48-tree-toplevel`）
- 私有字段名按 **(Flavor, 版本) 两维**选档，且两档都在活进程上实测过（4.8 与 net10）；命中情况回显在 `_meta.values.fields`（槽位→字段名数组，`["(未命中)"]` 才是证伪过的）
- 空单元格两副面孔：引用类型看元素本身，值类型列的真空在 `DataStorage._dbNullBits` 位图；**位图字宽按数组元素类型定**（4.8 是 `Int32[]` 32 位一字，net10 是 `Byte[]` 8 位一字），漏读就把 NULL 报成 0
- 值 ↔ 界面树的连接键是 HWND（Win32 那侧的 `Hwnd` 是 `"0x…"` **字符串**，UIA 与值层是整数，配时要换算）；值层每个控件带两条：**人读定位** `path`（`顶层窗体标题/容器/本控件/`，走 `_parent` 链，段名 站点名→`Control.Name`→类型全名；⚠ `fields.ctlname` **两档都 `(未命中)`**（明面字段确实没有；"4.8 有明面 `nameValue`"那句是我猜错的），但 **D40（2026-12-27）起 Name 从属性袋按 key 对号读出来**（`fields.bagnamekey`：modern `s_namePropertyProperty`／4.8 `PropName`；key 号码按**控件自己类型的 AppDomain** 读目标静态字段——静态字段按域各存一份；多域未实测），设了 Name 的控件段名出真名（如 `对照窗体/panel1/editA/`）、没设才退类型全名；带真名的定位仍可走 UIA `AutomationId`）＋**机走回溯键** `uiaPath`／`automationId`（UIA 树算，段=AutomationId，同父撞车加 `[i]`，无 id 用 `Name#ControlType[i]`）。唯一性看 `_meta.values.pathCheck` 的 `DuplicatePaths`/`DuplicateIds`（靶实测均 0）。**两条路拿键**：跟 UIA 树走 ＋ 树里没有的按 `FromHandle` 补——现网实测 25 条窗口"句柄有效但被未激活停靠页挡住（真可见=false）"，只走树会整批发 `Anchored=0`。**纯数字 AutomationId 不算真名**（WinForms 拿 HWND 顶的，跨启动就变）。**没原生句柄两个键都字段缺席——回溯不了，不是没读到**（dump 全如此）。**两条只管逻辑归属不管几何；`path` 顶段是窗体标题、`uiaPath` 顶段是 AutomationId，是同一条链的两个视图。⚠ 第二条路的触发条件**已钉住：目标主窗被最小化**（2026-12-27 同一靶实例 `ShowWindow(SW_MINIMIZE)` 前后各采一发 `--values --ui --uia`：`Anchored 15→14`、`ViaHandle 0→1`、`NotInUia 0→1`、`HandleFailed 0`、`WithKey` 仍 **15**，UIA 节点 143→**87**、Win32 47→**38**；掉的是无站点运行时创建的 `comboPath`）⇒ 这是**结构漏接**（根那一层不再枚举被最小化窗口的子窗口），不是"被判非控件"、也不是遮挡；旧归因"前台/可见性"2026-12-25 已被否并收回，期望进靶头 **⑮**，读法见 `findings.md`〈输出契约〉那条；旧口径"靶上 ViaHandle/NotInUia 必须都是 0"作废 ⇒ 靶上只钉**等式**：`Anchored+ViaHandle+HandleFailed+NoHandle == ValueItems`、`WithKey == Anchored+ViaHandle`、`NotInUia == ViaHandle+HandleFailed`（28 发里全成立）
- `editors[]` 已无 `fieldName`（那不是绑定来源）；**"这编辑器绑哪一列"已落地并实测（2026-12-27）**：`editors[].bindingMember` ＋ `bindingPath`（原始路径一起报，数据源给 DataSet 时常写 `Table.SP_NO`），读法在 `ClrLayout.EditValueBindingOf`（解 `Control` 的 PropertyStore 属性袋；**不按 key 号码找**——`CreateKey()` 是 `s_currentKey++`，号码随静态字段声明顺序漂，改成按类型找 `ControlBindingsCollection` ＋ 让它自己的 `_control` 回认归属）。**三态**：`_meta.values.bindingBagsUnread==0` 时缺席＝确实没绑（手工赋值的编辑器正是这一格），不为 0 时那些缺席一律按"不知道有没有绑"读。靶形一正一反：`editBound`→`CODE`/`""`、`editBoundPath`→`K`/`明细A`、`editBoundOther` 绑 `Text` ⇒ 两键都**缺席**（专抓"从袋里随便捞一条报出去"），期望进靶头 **⑭**。**`editors[].windowThread`（D42 缩到只剩的一格，2026-12-27 落地并实测）＝这个控件的窗口归哪条线程**（`GetWindowThreadProcessId` 给的 OS tid；语义是"谁创建了这条窗口"，**不是**"此刻谁在为它服务"）：靶判据是 net10 7 条／4.8 活靶 4 条**全等于同一个 tid**，而那个 tid 在 `threads[]` 里栈顶就是 `WaitMessage`＝消息泵线程（**ClrMD 的栈独立对上**，不是自己跟自己比）；`Hwnd==0` 时退最近一个有句柄的祖先问（条数 `windowThreadViaAncestor`，⚠ 这一分支**靶上不可达＝未验**），tid 在 `Threads[]` 里找不到的条数 `windowThreadUnmatched`（**非 0 时别拿这两处互相印证**）；**dump 档整档闸掉**＋`_meta.notApplicable` 点名 `values.windowThread`（现共 4 项——dump 里 `Hwnd` 是当年快照的真句柄数值，不设闸就会拿它问今天的系统、安静报回一个毫不相干的 tid）；排序键紧跟 `Hwnd` 补一级（D43 那条纪律对它同样成立）。形状全文在 `findings.md`〈控件的值〉，期望在 net10 靶头 **⑲** 与 4.8 靶期望段
- 表归属能追到窗体（`tables[].Owners[]`／`forms`／`repeatedForms`）；**关掉的窗体接不回父链是设计**（`Form.Close()`→Dispose 清 `parent`），工具如实退化而不是硬凑
- **窗体标题按两档读**：活句柄走系统侧 `GetWindowText`，拿不到再退托管存文字段 `Slot.CtlText = ["text","_text"]`。4.8 **兑现**（已关、无句柄的窗体也能报出它最后一次设的标题，现网实测）；modern .NET 的 `_text` 字段在但**是空壳**（Find 命中、ReadString 回 null）；**D40（2026-12-27）实测**：modern 已关窗体（PickForm/GhostHeldForm）的 `PropertyStore` 属性袋逐条只有 Size／整数键、**没有任何字符串标题**，两档 Control/Form 也没有 text 的静态 key 字段 ⇒ modern 关窗标题**仍报不出是事实**（不是没解对 key）；4.8 由 `text` 字段兑现。**机制 2026-12-27（续 13）已对上**：窗口一建起来标题就交出去、`WmCreate` 把托管字段清空 ⇒ **带活句柄的窗体字段必空**，活体那一路"先问 `GetWindowText`"不是偏好而是**唯一读得到的路**；句柄销毁时按"不在 Dispose 链中"搬回字段（4.8 晚关那条读得出就是这个），modern 搬回时读的是同一个空字段 ⇒ 永远空壳；四条规律与**还剩的那一格未证**（泵未起时为何不搬回）都在 `findings.md`〈窗体归属与标题〉。⇒ dump 档加闸后带句柄窗体的标题**注定缺席**，读成预期。**判"窗体已关"从此只认 `Hwnd==0`／`OwnerHasHandle==false`，别再拿"标题缺席"当证据**。⚠ 这一档 2026-12-26 起有计数键 **`_meta.values.closedButAliveTopForms`**（＝`forms` 里 `Hwnd==0` 的个数，**在截断之前按全量数**：靶 `--many-forms 65` 上 `forms` 报 60、它报 **69**，两个数不该互相对）。它只说"此刻没有原生句柄"——**关掉后 Dispose 掉了** 与 **这个 Form 从没 Show 过** 在堆上分不出 ⇒ **不等于"泄漏了几个窗体"**，坐实要配 `--referrers`；`Visible=false` 藏起来的**不进**这一档（句柄还在：靶 `--hidden` 实测 `forms 6 / 这一档仍 4`）。期望写死在靶头 **⑫**
- 值层四个清单（编辑器／表／顶层窗体／树）都是**收齐→排序→再截**；`forms` 的排序使有句柄的活窗体排在最后，超 60 个时先被截掉的是活窗体。⚠ **排序键必须是全序**（2026-12-27 现网抓到的真缺陷）：`editors` 原四级键（Hwnd→SiteName→ValueType→Value）在现网 29 条里 **11 条并列**（Hwnd=0＋无站点＋null），`List.Sort` 不稳定 ⇒ 两发集合同、顺序不同、截断留哪批也跟着漂；已补到 `ValueState→Path→Type→BindingMember→BindingPath→ValueNote`（覆盖该时点全部出网字段），改后同进程两发逐字节等；**（续 11）windowThread 进契约后，排序键再紧跟 Hwnd 加一级**——同一条纪律对新字段同样成立。**靶永远抓不到**（7 条与 `--many 2050` 每条值都不同、键碰巧唯一）；同族并列键（grids／TableOwner／treeViews）也已补齐
- 多网格共用一张表**已按控件各带一份归属**（`tables[].Owners[]`，不按 Label 去重——同名两条就是两个控件，条数是信息）；配套 `tables[].Fingerprint`＝表名＋列名的 FNV-1a-64，**是 schema 键不是实例键**（靶上七张单列且列名同为 `K` 的表就是同一个键），落到哪张界面要配 `Owners[].Hwnd`；列被截过时键尾带 `+`。（旧：`Owner`/`GridHwnd` 只取排序后第一个，其余整条消失，2026-12-25 改）
- `--referrers` 现语义：`hops` 只列对象之间的边（**0 跳合法**＝根直接持有）、`rootsSwept` 在超时／抛异常／每个目标取满链三种情形都为 false、取目标按 本体→嵌套→编译器生成 排完再截、数组目标不报 `size`；**改判前的采集件跳数一律 −1 读**
- 两前端同构（CLI vs MCP 键路径）：**已钉死**（2026-12-25）——固定 **8 发矩阵**（threads／ui／uia／values／values+ui+uia／attach+values／referrers ＋ 一发"隐藏窗体"专靶）→ **2026-12-27 起矩阵多了"差分一轮"（CLI `--watch --watch-count 2`／MCP capture×2＋`diff`，两边都真跑到才算数），数法已换，现值 CLI 317（**差分档只比到 `X[]` 这一层**，元素级键不参与——改后这个绝对数不再随目标内容漂，D45）／MCP 317、差集 0/0（314→317＝D42 那一格 `Editors[].WindowThread` ＋ 两个自述计数；更早 308→314 是 D40 给 `fields` 添的 6 个槽位键）**，`PathCheck.Notes` 与差分文档两侧都在（逐轮数字的唯一出处是 `test/README.md` 的 `SameCheck` 那行，本块不复述）。同一天里 282→283（`closedButAliveTopForms`）→285（`treeViews[].nodeTypes`，字典的键是类型名，所以绝对数**跟靶形里有几种节点类型绑住**）⇒ ⚠ 主判据只能是差集 0/0，绝对数只跟同一套靶形的历史比；再往前 279/279 差的是归属那一刀的净增 3 条键路径；`--dump` 那一发单独比也是 139/139。⚠ **这 282 是仓库里的 `test/SameCheck/` 第一次真跑出来的**：它先前有两处自己把检查卡死的毛病（CLI 腿把 pid 当裸参数传、`Start()` 里同步 `ReadToEnd()` 抽 stderr 于是 MCP 腿起进程就挂 25 分钟），2026-12-25 都修了；**昨天的 279/279 出自仓库外的临时件，不是这个工具**。**数法换了就不可比**：旧数 217/216（差 `Notes` 一条）、96/96、81/81 各是当时那套矩阵，只跟同矩阵的历史比，否则每次都在跟自己的口径打架（旧：217/216 差 `Notes[]` 一条没钉死，因 MCP 侧 14 发都没撞上触发条件，2026-12-25 用隐藏窗体把触发手段钉死后补上）
- 结果 JSON 的中文**不再转义**成 `\uXXXX`（`CaptureJson` 用 `UnsafeRelaxedJsonEscaping`，两前端共用这一个出口）；代价是文件必须按 UTF-8 解（两个前端都已定 UTF-8 无 BOM）且 `< > &` 不转义，把结果 JSON 嵌进 HTML 要自己防。⚠ **契约键始终是 PascalCase**（`RowCount`／`OwnerTitle`／`LockCount`）——三件套里写 `gridNotes`、`_meta.values.fields` 那种 camelCase 只是行文，按它去取 JSON 会取到空（本轮我自己踩了一次，还把取空当成了现场结论）。**自述只走 `Trace` 一处**（2026-12-26）：`Trace.Warn(清单, 子系统, 句子)`／`Trace.Unread(r, …)` 一次同写"结果里的那串句子"与日志，日志行由此多了子系统段（`[core] [target] [clr] [win32] [uia] [values] [resolver] [referrer] [path] [cli] [mcp]`），而**结果里的 `Warnings`／`gridNotes` 文本一个字节没动**——那是靶头注释与 README 的回归 oracle，加前缀等于重排整套期望。只写日志的那批走 Info/Debug；`Debug` 在 MCP host 里等于不存在（下限是 Information）——UIA 计时归因因此由 D41 提级到 `Information`（已落地，每发一行、不进契约）
- 位数：`tools\publish-both.cmd` 一条命令出 `publish\`＝位数 launcher ＋ `x86\`/`x64\` 两份 self-contained（net10 档；⚠ 目录产物，不是单文件——ClrMD 找 dac 在解开临时目录后没验过，未验的形态不当结论），2026-12-27 又重出一次（含差分与属性袋这两刀的源码），旧的 `bin/…/win-x86/publish/` 作废。launcher 两向都对：x64 靶→x64，`SysWOW64` 起的 32 位进程→x86（`ToolBitness` 实测）；stdout **字节直拷**，与直跑唯一差异是实时字段（`UserObjects`、靶线程数、UIA 用时）。判不出位数（`--help`、同名多实例）一律退 x64，"我不认"由引擎说，launcher 不替工具拿主意。**dump 的位数现在不用告知**（D48）：ClrMD 从 minidump 头的 SystemInfo 流给得出（`DataReader.Architecture`），不给 `--arch` 也读通（`TargetBitness` 对、`ArchitectureMatch=true`）；给了 `--arch` **以它为准**并在 `Warnings` 里记一句它与头不一致。⚠ **但那条流记的是"造 dump 那一侧"的视角**——64 位写手给 32 位进程造的 dump 头里写 x64，这种**读不动**：`--arch x86` 与 `--dac` 指对 x86 那份都救不回来（dac 照头校验，报 `0x80131c30`），64 位写手跨位数造全量 dump 还会撞 `ERROR_PARTIAL_COPY(299)` ⇒ **32 位目标要用同位数写手**：`dotnet run tools\make-dump.cs -a x86 -- <pid> <out>`（该文件已加自检，位数不匹配会先告警再照写，因为 WinDbg 还读得动）
- 未验范围（2026-12-27 再收窄；细节见 `findings.md`〈位数与框架〉〈三条采集路〉〈界面上的树〉）：装箱枚举只给底层整数（`listsize` 在 4.8 未命中这句**已作废**——D47 补 `count` 后 4.8 命中，见上条与本文件续 7）；`--dump` 已在 4.8 与 net10 两边跑通（另一路＋我各验一发），**`--attach` 也已打真 4.8 活进程**（2026-12-27（续 14）：snapshot／attach×net10 产物／attach×net48 产物三发，计数无一项差、值层四根逐字段等，唯一差别是 `Mode` 与那句 attach 自述）；**64 位写手造的 32 位进程 dump 这一格是读不动的死路**（见上条，不是没验，是验出来不行）；**原生树**与 **4.8 绑定链（属性袋）**都已进常驻靶 `test/CtlTarget48/` 实测（此前只有 net10 靶＋4.8 元数据级证据）（**D40 的 4.8 活进程已兑现**：`fields.bagnamekey=["PropName"]`、`ctlbag=["propertyStore"]`、15 条袋 Name 与 UIA `AutomationId` 逐条全等；`net48` 产物打真 4.8 活进程也已验穿（同一实例两个产物各打一发，值层＋两棵树掩掉句柄/矩形/耗时后全等），且从此有常驻靶可复跑）；**UIA 属性打包现网已验**（`Anchored 16／ViaHandle 0／HandleFailed 0` 证缓存里的 `NativeWindowHandle` 生效、属性失败 0、带 Name 205/253）。`.NET Framework` 的 `LockCount` 已结案（报持有数；CoreCLR 给 −1）。⚠ 未验清单 2026-12-27（续 14）后**只剩两样**：多域 AppDomain 只证到"跨域走通、不串域"（4.8 靶 `--twodomain`＝⑧），**"两域 key 号码不同"这一格做不出来**（同机两域同一版 WinForms，号码由声明顺序决定必然相同）；`--slow-uia` 仍不进同构矩阵。已收掉的三样：`windowThread` 借祖先那条分支（两档靶各有默认关开关 `--dropped-handle`，实测 `viaAncestor 1`、tid 与同发其余条目相同＝net10 靶头 **⑳**／4.8 靶头 **⑥**）、`--uia-trim-offscreen`"一棵没裁"那句（4.8 靶 `--empty-list`＝⑦，屏外归零、开与不开节点数都 15）、`--attach` 打真 4.8（见上）。另记一条**没处理的实测后果**：目标主窗被最小化时每个节点都 `IsOffscreen=true`，开着裁剪会在根上把整棵树裁光（51→1 节点）⇒ 要不要把这句并进裁剪自述（那是进结果 JSON 的契约文本，连带靶头 ⑱ 与两份 README）等 Law 定。
- **两发之差已落地并实测（2026-12-27）**：比较器只有 Core 的 `SnapshotDiff.Compare` 一份，CLI `--watch <秒> [--watch-count n]`（**stdout 变 NDJSON**：第一行快照，之后每拍"快照＋差"）与 MCP 第三个工具 `diff`（host 会话环 10 发，可按 `_meta.runId` 指定）都调它，`DiffReport` 是**独立文档、不进 `CaptureReport`**。配对键全是身份：编辑器 `Hwnd`／表 `Fingerprint`@第一个 `Owners[].Hwnd`／窗体 **类型＋站点名＋标题**（标题必须在键里，否则"又关了一个"被吞）；不比几何；**不是回归判据**（静态靶两拍之间 `threads 7→8`）。每档封顶 200 并写 `truncated`，表身份键撞车也如实报（默认靶每次 **2 处**，这是真的信息损失）；跨进程那对 runId 一律拒（`--watch` 第一拍后锁 pid；MCP 同名不同 pid 也拒），实测四条拒收路径全部 `isError`。细节见 `findings.md`〈两发之差怎么配对〉。`counters` 已含 `pathCheck` 三数 `anchored`／`viaHandle`／`notInUia`（D35，缺 `pathCheck` 时两侧 null 不发、不造数）；CLI `--watch` 每拍前等上一发 UIA worker 真退（≤30 s，等不到退 **1** 不是 0）——D38 在 CLI 的落点；**闸放开不需要重启 host**——worker 自愈实测总寿命约 **120.1 s**（最狠的慢 provider 形状，两发独立复跑 120138／120132 ms），比 CLI 那 30 s 上限长 ⇒ 慢 provider 下 watch 第二拍必退 1 是设计不是漏（实录与复跑配方见本文件（续 9））；⚠ `SameCheck` 差分轮会偶发假失败（某条会漂的 counter 在 MCP 两发间变了一条 ⇒ 多出 `Counters[].Cur/Key/Label/Prev` 四个键，重跑即恢复；见 `findings.md`〈待决问题〉）
- 口径（已定死，别复活）：工具不做任何掩码，`--redact` 已删除——抓到什么报什么；红线只在"写进文件／工单／仓库"那一刻；已完成任务的现值与流水在 `doc/archive/2026-12-24-*/`（`归档.md` 蒸馏、`流水.md` 原文）——**冷启动不要从归档恢复上下文**，要恢复就读本块＋`plan.md`
- **UIA 屏外子树裁剪（D36，2026-12-27，默认关）**：CLI `--uia-trim-offscreen`／MCP `trimOffscreen:true`——自身 `IsOffscreen=true` 的节点照报、不再下探其子树；被裁节点带 `ChildrenTrimmed=true`（不开裁剪时字段缺席，默认档逐字节不变）、`Warnings` 自述裁了几棵（下面节点数给不出）。靶实测默认 **143 节点**（屏外 53）→ 裁剪 **125 节点**（35 个 trimmed，全部自身屏外且 `ChildCount=0`）；被裁含表头与 DataItem 单元格 ⇒ **README「能看到菜单与列头」只在默认档成立**；`--values --ui --uia` 两档 `WithKey 15／Anchored 15／ViaHandle 0／NotInUia 0` 不变（不符合「会升」的预期）。`--uia-trim-offscreen` 没配 `--uia` 或用在 `--list`/`--dump` 下 ⇒ 退 2。**现网一发**：253 节点里屏外仅 **22（8.7%）**（靶 37%，另发 92%）⇒ 这刀省多少随画面剧烈变化；69 个有句柄节点 `IsOffscreen` 与 Win32 真可见性 **0 矛盾**，但 184 个无句柄（自绘单元格/列头）查不了 ⇒ 误裁风险既未证伪也未证实；同发 33.8 ms/节点。**2026-12-27 落了一条顶层豁免**（`progress.md` 续 15）：根窗口**自身**报屏外（多半被最小化或整扇藏起来）时那一棵**整棵不裁、`trimOffscreen` 不下发**，自述多出第三分支点名有几个 ⇒ 4.8 靶最小化那发从 **1 节点回到 51 节点**；正常档一字不差（net10 142→124／裁 35、4.8 裁 15），net10 靶最小化时根不报屏外所以那一档不该出现（也不出现）。代价照实写进两份 README：**目标最小化时这一刀省不下时间**。判据钉在 4.8 靶头 **⑨**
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

# 2026-12-25 接入原生 TreeView ＋ currencyManager 断言按三态降格（顺序按用户裁定：先措辞、再树）

### 做了什么
- **`currencymanager` 降格**（半件）：旧写法 `SafeFirst` 把"这条类型链上根本没有这个字段"与"字段在、值确实为空"折成同一个 `IsNull`，于是现网那一发（`currencymanager=["(未命中)"]`）被报成"currencyManager 也为空＝BindingContext 缺失"。改成 `lay.Find` 拿字段本身、按三态各说各话；**补候选名那半件没做**（无活进程证据不猜），代码里留 `todo(claude):`
- **原生 `System.Windows.Forms.TreeView` 接入**：`ValueReader` 在控件那一支收树（**不计入 `GridsFound`**），`TreeNode` 走与 `DataRow` 同一条堆枚举归组路（net10 实测 `_treeView`）；新契约一根 `_meta.values.treeViews[]`（身份四件套 ＋ `TopLevelNodes`／`NodesOnHeap`／`Texts`／`TextsTruncated`／`Note`）＋ 四个计数；树同时进 `PathPairing` 的回溯键认领（`ValueItems` 口径含树）
- **节点 `text` 报**（用户定）：不掩码口径已定死，摘要归"写文件"那一步；体积只卡条数 `MaxTreeTexts=200`，单条不截
- 靶补三个形状（`treeNative` 3 顶层其中 1 个带 2 子、`treeEmpty` 空树、`orphan` 游离节点），并新增判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal == TreeNodesSeen`

### 这一发被实测纠正的三次（前两次已写进代码注释）
- **虚拟根不是派生类**：第一发按类型名 `+CollectionNode` 筛，结果 `treeNodesInternal=0`、每棵树多半一个节点、`topLevelNodes` 从 3 掉成 1——真顶层的 `parent` 指的是它。`FieldProbe` 钉出现代档是 `TreeView._root` 指着**一个普通 TreeNode**（`TreeNodeCollection._owner` 同指一个对象），改成按地址扣
- **空树不能给字段缺席**：第一发把"text 读出的条数"当条件，一棵空树的 `[]` 被折成缺席——正是"读了确实没有"与"没去读"又被折一起。现在空集合＝确实没有节点，字段缺席只留给 text 那档一个都没认出来
- ⚠ **顺带推翻一条旧靶口径，又推翻我自己的解释**：「靶上 `ViaHandle`/`NotInUia` 必须都是 0」不成立——`comboPath` 那个无站点运行时 ComboBox 真会掉出 ControlView 树。但我第一版归因成"前台/可见性起伏"，**A/B 实验把它否了**：同一实例连采 6 发全掉（`11+1`）、另一实例连采 14 发全不掉（`12+0`）、再拿第二个靶实例挡在前面采 8 发**反而全不掉**。⇒ 归因收回、进 `findings.md`〈待决问题〉＋新待办 `uia-dropout-cause`；能留下的结论只有"第二条路在靶上出现过，以前只能靠现网验"，以及"靶上钉等式、不钉单个数"
- ⚠ **两前端同构这一发没做到 0 差集**：217/216，差的那条 `PathCheck.Notes[]` 需要"掉出树"的状态才出现，MCP 侧 14 发都没赶上 ⇒ 记**未钉死**，不写"过"

### 复核后的就地修改（另一工具改的，我已独立复测）
- **靶头注释的节点账自相矛盾——抓的是我自己写下的错**：我写的是 `treeNodesSeen 6` 与等式 `5+1==6`，同一段后面又写 `TreeNodesInternal 2`。实际 `TreeNodesSeen` 含两棵树的虚拟根，是 **8**，等式 **5+1+2==8**。已改（`README`／`findings`／`progress`／`plan` 原本写的就是 8，所以只有靶这一处错——而靶才是判靶的东西）
- **`TextsTruncated` 没进统一自述**：只写进单棵树的字段，没调 `Cut`，所以 `_meta.values.truncated` 与 `Warnings` 里看不到——而我在 `EngineLimits` 那条注释里自己写过"超了写进 `TextsTruncated` **与** `_meta`"。现在两处都写（单棵树的字段保留，便于逐树读）
- **只有树、没有编辑器也没有网格的进程会被误报**：空结果告警的条件原来只有 `editors==0 && GridsFound==0`，会在这种进程上喊"读取档对不上"并把 `values.editors`/`values.tables` 标未读。条件补上 `TreeViewsFound==0`，文案改成"编辑器、网格与树都没认出来"
- **复测**：`dotnet build -c Release` 0 警告 0 错误（6 个工程逐个核过）；起靶重跑四发，**32/32 断言再次全中**（这一发 `Anchored 12 + ViaHandle 0`，即"不掉出树"的那种状态，等式照样成立），`Truncated` 为空（靶没触发文本截断，那条分支仍属未验）

### 验证结果
| 验证项 | 结果 | 失效于 |
|--------|------|--------|
| 六工程编译 | 过 ｜ `dotnet build -c Release` 0 警告 0 错误，逐条数过确实编了 6 个工程 | 只读"已成功生成" |
| 靶树期望 | 过 ｜ net10 靶 **32/32 条断言全中**（复核改动后重跑四发再验一遍；两发 full 各跑一遍）：`treeViewsFound 2`、`treeNative 3/5`、texts Ordinal `丙 乙 子一 子二 甲`、`treeEmpty 0/0/[]`、等式 `5+1+2==8`、`treeNodesInternal 2` | 换 DevExpress/BCL 大版本；**4.8 那档四个字段名都未验**，只靠命中回显证伪 |
| 靶基线未回归 | 过 ｜ `GridsFound 28`、出表 12、`unresolved`/`gridNotes` 15、editors 4、`GridsUnresolved==len(Unresolved)==len(GridNotes)` | 有人把树混进 `GridsFound` |
| 回溯键等式 | 过 ｜ `ValueItems 21`、`WithKey 12`、`NoHandle 9`、`Ambiguous 0`、`DuplicatePaths/Ids 0`；三条等式在**"掉出树"（`11+1`）与"不掉出树"（`12+0`）两种状态下都成立**，含复核改动后的重跑 | `Anchored`/`ViaHandle` 的**分配**会变（成因未定，见 `uia-dropout-cause`），等式不变 |
| 两前端键路径同构 | **未过（差一条）** ｜ CLI 12 发 vs MCP 14 发并集 **217 / 216**，差 `_meta.Values.PathCheck.Notes[]`——该键只在"控件掉出 ControlView 树"时出现，MCP 那 14 发一次都没赶上 ⇒ 记**未钉死**，不是形状不同构；值层子树 118 条（树新增 14 条） | 单发数法与并集数法混用（旧 96/96、81/81 是单发）；`uia-dropout-cause` 查清后要么复跑要么换触发手段 |
| 纯 `--values` 两发全等 | 过 ｜ 去 `RunId` 与两处 `ElapsedMs` 后逐字节等（原始差异就这 3 对） | 任何按堆枚举顺序输出的改动 |
| currencyManager 降格 | 过 ｜ 靶上两条 `nullListSource` 的 note 都改成"这一发没能据此判断 BindingContext"，`fields.currencymanager` 仍如实 `["(未命中)"]` | 有人又把它折回一个 IsNull |
| 现网回显（树 + `entries`） | **没跑** ｜ 挂现网要单独点头；`--referrers` 本轮未跑（没动那块代码） | 4.8 档 `_root`/`treeView`/`_parent`/`_text` 对不上时 |

# 2026-12-25 全读源码复核 ＋ 口径残留清洗第二轮（6 处，只动注释与 Markdown）

### 做了什么
- 按 `plan.md`〈当前进度怎么读〉的入口读完三件套后，把 `src/` 22 个文件 ＋ `test/` 7 个（约 5000 行，含 csproj 与 `test/README.md`）全读一遍逐条对文档：一条快门的四段、6 类数据承载控件共用 `DataSourceResolver.Resolve`、四态在 `ShowValue`/`ReadCell`/`ReadString` 三处分死、节点的等式与两把回溯键——**都在文档说的位置上，没读出行为层面的偏差**。
- 清掉 6 处口径残留，全部是文字，逻辑零改动：

| # | 位置 | 原来写着 | 现在 |
|---|---|---|---|
| 1 | `CaptureReport.cs` 的 `TreeViewInfo.TopLevelNodes` 注释 | 虚拟根是 `TreeNode+CollectionNode` | 普通 `TreeNode`、按 `TreeView._root` 的地址认；补"4.8 那档还没验" |
| 2 | 同文件 `TreeNodesInternal` 注释 | 同上 | 同上，并写清第一版按类型名猜会报 0、不剔它顶层数会掉成 1 |
| 3 | `ValueReader.cs` 的 `DataBases` 注释里那条 `todo(claude):` | "TreeView 白名单里没有它 ⇒ 结果里完全看不见" | 删过期 todo，换成一句"原生树刻意不在这一栏，另走 `treeViews` 一根" |
| 4 | `ClrLayout.cs` 树那四档的注释 | "这四档都还没在活进程上钉过" | "四档都只在 net10 靶上钉过，**4.8 一次都没钉过**" |
| 5 | `test/CtlTarget/Program.cs` 树那一节节头 | "界面上那棵树在结果里完全看不见" | 改成"以前完全看不见 → 2026-12-25 接上；期望见头注释 ⑦"（靶头注释是判靶的东西，不能留现在时态的旧漏） |
| 6 | `test/README.md` 的 `CtlTarget` 行 | "`comboPath` 会**因前台/可见性**掉出 ControlView 树" | 掉是实测事实、**为什么掉没定住**；旧归因已被 A/B 否掉，指路 `findings.md`〈待决问题〉与待办 `uia-dropout-cause` |

- `findings.md`〈值层〉补两条（读源码带出的，不是本轮改出来的）：① ADO 判点**是 6 处不是 4 处**（表侧 3＋行侧 1＋`Classify` 的 `dataView`/`dataSetTable`），附一发 grep 钉位置；② **表侧与行侧必须同批改**——只改表侧会把今天诚实的 `unresolved` 换成 `rowCount` 假 0。同条记下"今天到底报哪种"**还没实测**：`Slot.ColList` 候选名里有 `columns`/`_columns`，若它顺到 DataTable 自己的列集合字段，`CountOf` 会把**列数当条数**报成 `objectList`。
- `plan.md`〈下次会话交接〉按技能〈plan.md〉的规矩从 15 条压到 7 条：块里已有的基线数字、回溯键三条等式、同构差额、跑法、坑、口径改成指路。**这条是可回退的**，不接受就照 `git diff` 还原那一节。

### 验证结果
| 验证项 | 结果 | 失效于 |
|---|---|---|
| 六工程编译（注释改动后） | 过 ｜ `dotnet build -c Release` 6 工程、0 警告 0 错误（数法 `dotnet build -c Release --nologo -v m 2>&1 \| grep -cE ' \-> .*\.dll'`）；`-c Debug` 同 | 注释里写 `<see cref="…">` 指到 internal 成员会报 CS1574（本轮先写了 `TreeViewRoot`，已退回普通代码体） |
| 旧口径串已清 | 过 ｜ `CollectionNode` 在 `src`＋`test` 只剩 2 处"第一版就是按它猜"的改判叙述；`漏一类`／`看不见这棵树`／`因前台` 三串在 `src`＋`test` 已归零 | 新写的注释复活旧口径 |
| 判点 grep 可复跑 | 过 ｜ `findings.md`〈值层〉那条 grep 恰好 6 行命中 | 有人改了判型写法——那条 findings 要跟着改 |
| 三件套格式 | 过 ｜ `grep -n '^# [0-9]' doc/active/progress.md` 一发拿到目录；〈仍然成立〉块**仍 20 条**（第 19 条就地改，没加行） | 块加到 21 条 |
| 靶行为未回归 | **没跑** ｜ 逻辑零改动，靶没起；下一刀 `typed-dataset-derive` 本来就要重跑 32/32 与基线，届时一并覆盖 | 若注释改动其实动了代码，只有重跑才看得见 |
| 红线扫描 | **待提交前跑** ｜ 本轮新写的每一段（含上面两张表）都归入词表扫描集 | 提交前没扫就算不上验过 |

# 2026-12-25 把本地能验的一次验完（靶回归 ＋ dump ＋ 两前端同构 ＋ 六道上限 ＋ LockCount）

### 做了什么
- 起靶（pid 现取）跑回归：新写一发断言器（临时件，**没进仓库**）按靶头 ①–⑦ 逐条核，**两发 full 各 71/71**。首跑未过的 6 条全是**我自己写错期望**（Guid 那列按设计就是 «不会解»、decimal 尾零是 `3000.50`、BindingSource 的字段实为 `_dataSource`、treeOwn 的 via 记类型名而不是 `nodesCore`），改期望后全中——工具零改动。
- 顺带发现**靶头注释两处自相矛盾**（回归 oracle 自己错，下一个人会误判成工具回归）：① 22-25 行把表里躺的 GUID 值当期望输出写，实际那列按设计报 «不会解»；② `--many-forms 65` 那节期望「识别到 68 个」，实测 **70**（`GhostHeldForm`／`GhostFreeForm` 两个幽灵窗体没算进账），报出的 `bulkForm` 因此只到 **0055** 而非 0057。
- **首跑 `--attach`**（net10 靶）：Mode=attach、两句该响的告警都响（锁计数不一致／值层前后不同刻），值层照常 4 编辑器 12 表 2 树，`pathCheck` 记进 unread。
- **首跑 `--dump`**：`createdump` 造 27.8 MB 带堆转储（⚠ 共享运行时那份已不吃 pid 参数，WPT 那份吃），打它 → 值层在 dump 上**给得出**：editors 4／tables 12／TablesSeen 15／树 2 棵 8 节点／unresolved 15，与同进程活体那一发同数；`NotApplicable` 三条齐、`pathCheck` 缺席并记 unread；硬开 `--ui --uia` 不崩，各出一句"dump 拿不到"。⚠ 顺带纠正一条旧措辞：dump 里托管侧句柄**读得出非 0**，`uiaPath`/`automationId` 缺席是因为没有活 UIA 可配，不是因为控件没句柄。
- **六道上限全部首次跑到顶**：`MaxEditors 2000`（仓库靶 `--many 2050`，两发序列全等）、`MaxForms 60`（`--many-forms 65`，两发序列全等）、`MaxTables 40`（49→40）、`MaxColumns 300`（320 列的表）、`MaxRowsPerTable 200`（250 行的表——`RowCount` 仍报真实 250，没被截断骗小）、`MaxTreeViews 40` 与 `MaxTreeTexts 200`（46 棵／250 条）。后四道在**仓库外的临时靶**上验（独立小工程，不进仓库、不进构建；落点按规矩只留在本机记忆里），仓库靶仍不覆盖，按 D5 不为此改仓库靶形。
- **两前端同构钉死了**：固定矩阵 8 发（7 发同参数 ＋ 1 发专门靶）→ CLI **279**／MCP **279**，差集 **0/0**，`PathCheck.Notes` 两侧都在。上一轮的 217/216 是另一套矩阵，**两个数不可比**——以后就按这 8 发数。
- **找到 `PathCheck.Notes` 的确定触发手段**：窗体 `Show()` 之后置 `Visible=false`（句柄已创建且保留）⇒ 该窗体上的控件必掉出 ControlView 树，第二条路 `FromHandle` 补回。这条也给 `uia-dropout-cause` 添了一个数据点：**祖先不可见 → 必掉**；但靶上 `comboPath` 是在可见主窗里掉的，所以仍不是同一个条件，成因还没定住。
- **typed DataSet 的现状钉死**（Phase 2 的第一步）：派生表直绑、派生 DataSet 直绑两条都报 `unresolved`（note「不是 DataTable/DataView/DataSet/Type，也没读出条数」），`TablesSeen` 连计都不计，`RowsSeen` 只数裸表行 ⇒ **今天不是假 0**，是"看不见"。我从代码推的"可能把列数当条数报成 objectList"**没发生**——DataTable 的列集合字段是 `_columnCollection`，不在 `ColList` 候选名里，`CountOf` 落空。
- **`LockCount` 结案**：本机造一个 net48 探针（`4.8.10008.0`，与现网同一版本号），三条线程身份事先写死 → 已知持 1 把的报 **1**、嵌套持 2 把的报 **2**、一把不持的报 **0**，`_meta.unread` 空。⇒ Framework 档的 0 可以读成"此刻没有持有 monitor"，而且报的是**持有数**不是布尔。（本机自造样本，不是现网；同版本号。）

### 顺手逮到、按规矩只报不改
- 截断叠加时等式两边不同域：46 棵树被 `MaxTreeViews` 截到 40 时，`sum(NodesOnHeap 报出的 40 棵) 80 + TreeNodesInternal 46 + Unowned 0 = 126 ≠ TreeNodesSeen 386`。文档已注明"报出的那些棵之和自然小于总数"，但**缺一个"全部树的 NodesOnHeap 合计"**，截短发上这条等式没法闭合自证。
- 两条路补出来的路径字符串形状不同：跟树走顶端段是 `AutomationId`，按句柄补的隐藏窗体那一发是 `隐藏窗体#Window/editHidden`（顶端段 `Name#ControlType`，且不带 `[i]`）——同一控件在两种状态下拿到的整串不一样，跨发比对路径会误报漂移（上层段只作上下文这条口径管住了大部分后果，但值得记下来）。

### 验证结果
| 验证项 | 结果 | 失效于 |
|---|---|---|
| 靶 full 回归（断言器 71 条） | 过 ｜ 同一靶两发各 71/71：editors 4 四态、样例表 3×6 逐格、`GridsFound 28`→出表 12＋`unresolved`/`gridNotes` 15 三者相等、树 2/8/1/2 等式 `5+1+2==8`、回溯键三条等式与 `Duplicate*=0` | 换 DX/BCL 大版本；靶头注释那两处自相矛盾修掉后期望要跟着挪 |
| 纯 `--values` 两发可复现 | 过 ｜ 去 `RunId` 与两处 `ElapsedMs` 后逐字节相同；原始差异 6 行＝3 对，与基线一致 | 任何按堆枚举顺序输出的改动 |
| `--many 2050` 编辑器截断 | 过 ｜ editors 恰 2000、`EditorValuesSeen 2054`、两发编辑器序列完全相同 | 有人把截断挪回堆枚举里 |
| `--many-forms 65` 窗体截断 | 过 ｜ Forms 恰 60、两发序列相同、活窗体（Hwnd 非 0）先被截；**总数 70 与靶头期望 68 不符**（幽灵窗体两个没入账） | 靶头注释改过之后；有人把排序键换掉 |
| `--referrers Ghost` | 过 ｜ `GhostHeldForm` 出 3 链（最短 6 跳、edge 点名字段与数组元素）、`GhostFreeForm` 0 链且 `RootsSwept=true`、`List<…>` 那条 **0 跳合法**、数组目标 `Size` 缺席、`Truncated` 两条齐 | 上一轮已提的 ClrMD 版本行为变化 |
| `--attach`（net10 靶） | 过 ｜ 首次实跑：模式、两句告警、值层 4/12/树 2、unread 记 `values.pathCheck` 都对 | attach 语义改动；**4.8 档仍未跑** |
| `--dump`（本机造的转储） | 过 ｜ 首次实跑：值层在 dump 上与活体同数（4/12/15），`NotApplicable` 三条、`pathCheck` 缺席、硬开 `--ui --uia` 不崩只各说一句 | 造 dump 的手段（WPT `createdump`）；换大版本 CLR 的 dump 格式 |
| 六道上限到顶 | 过 ｜ 见上「做了什么」；后四道是**临时靶**给的形状，仓库靶不覆盖 | 有人改了上限值又不改期望；临时靶没进仓库 ⇒ 这条不可复跑，只能照「做了什么」重造形状 |
| 两前端键路径同构 | **过（本轮补上）** ｜ 固定 8 发矩阵：CLI 279／MCP 279，差集 0/0，`PathCheck.Notes` 两侧都在 | 矩阵换了数法就与旧 217/216、96/96、81/81 不可比——**只跟同矩阵的历史比** |
| `LockCount` 的 0 怎么读 | **结案** ｜ net48 探针 1/2/0 三条全对（4.8.10008.0，`unread` 空） | CoreCLR 档给不了（-1 哨兵，已记）；换 Framework 小版本要重跑一发 |
| typed DataSet 现状 | 过（钉的是**改之前**的账）｜ 派生表/派生 DataSet 直绑均 `unresolved`，`TablesSeen` 不计派生表，`RowsSeen` 只数裸表行 | `typed-dataset-derive` 落地后这条要改写成"新形状" |

# 2026-12-25（本轮末，**全部未提交**）typed-dataset-derive 落地 ＋ 临时靶收编 ＋ UIA 取消半截

### 做了什么
- **`typed-dataset-derive` 落地**：`ClrLayout` 新增 `AdoOf(ClrType)`（一次问齐表/行/集/视图四个标记、按类型名缓存）；六处判点全改成认派生（`ValueReader` 扫表与扫行、`DataSourceResolver.HasTable`、`Classify` 的 `dataTable`/`dataView`/`dataSetTable`）。**不做"名字含 DataTable 就预选"**——会把用户自己起名的派生类静默漏掉。连带 `HasTable` 从属性变方法（要拿 `ClrLayout`）；它旁边那个 `Ok` **本来就没有调用方**，只加 `todo(claude):` 说明、没删。
- 靶补 `DerivedTable`/`DerivedRow`/`DerivedDataSet`/`DerivedDataView` ＋ 反面 `NotDataTable`（名字带 DataTable 其实不派生，必须仍 `unresolved`）。靶头新增 **⑧⑨⑩**。
- **临时靶收编（用户裁定"需要就收"）**：收 `CtlTarget --hidden`（回溯键第二条路与 `Notes` 的确定触发器）、`CtlTarget --gates`（表/列/行/树/text 五道闸一次到顶）、`test/SameCheck/`（8 发同构矩阵，不含期望值、不引用 Core，已进手写 `.slnx`）。**不收** 81 条断言器（期望已在靶头，抄第二份必漂）与 net48 持锁探针（`LockCount` 已结案）。
- **UIA 取消（第一半）写了代码**：`UiaWalker` 加 `CancellationTokenSource`——主线程 `Join` 超时即 `Cancel()`，`Walk`/`Build` 在**节点边界** `ThrowIfCancellationRequested`，worker 被取消时不发布结果、只写 Debug 日志；`PathPairing` 的 `FromHandle` worker 加 `gaveUp` 标志（`Volatile` 读写），主线程不等了就叫它别再发起新调用；MCP `CaptureTool` 加 **host 内互斥**（`Interlocked` 一次只接一发，拒而不排队，`ServerInstructions` 补一句）。
- 用户改了后续顺序（现场试用报告为据）：**① UIA 取消＋属性打包 ② 列名指纹/多网格归属 ③ 4.8 树顶层判据**。

### 新基线（本轮实测，认派生之后）
数据控件 **33** → 出表 **14** ＋ `unresolved`/`gridNotes` **16**；`TablesSeen 17`、`RowsSeen 34`、editors 4、树 2/8/1/2（等式 `5+1+2==8` 不变）；`valueItems 22`、`NoHandle 10`、`WithKey 12`。`--hidden` 那一发：editors **5**、`Anchored 12 + ViaHandle 1`、`Notes` 出现、三条等式闭合。`--gates` 那一发：数据控件 80、出表 40／`TablesSeen 64`、树 41 棵报 40、五句 `Truncated` 齐、`RowCount` 250 而 `Rows` 200。

### 验证结果
| 验证项 | 结果 | 失效于 |
|---|---|---|
| Core 编译 | 过 ｜ `dotnet build src/WinShutter.Core -c Release` 0 警告 0 错误 | — |
| **Mcp／Cli／靶的产物** | **没更新** ｜ 编译阶段无 CS 错误，但产物复制被卡死的旧进程锁住（`WinShutter.Mcp.exe` pid 32576 锁着 `WinShutter.Core.dll`、`SameCheck.exe` pid 19188 锁着自己、2 个 `CtlTarget` 锁着靶 exe） | 进程没停就宣称"全解决方案 0/0"——**这句现在不成立** |
| 靶回归（改判点之后） | 过 ｜ 新断言器 **81 条**，同一靶两发 full 各 81/81；纯 `--values` 两发逐字节相同；`--referrers Ghost` 一正一反仍对；`--attach` 仍自述 | 只跑了 net10 靶；4.8 侧未跑 |
| 派生形状正反 | 过 ｜ 「派生明细」3 行 × 2 列逐格对（`甲-01/3`、`乙-02/0`、`丙-03/-5`），`via` 同时含直绑与 `dataSource→table`；`NotDataTable` 仍 `unresolved` | 有人把判型改成按名字含 `DataTable` 蒙——那条反面就是抓它的 |
| UIA 取消／host 互斥 | **没跑** ｜ 代码写完、Core 编译过，但**产物没更新就跑不了**，且没设计过验证手段 | 见下方「下一刀先做什么」 |
| SameCheck（收进仓库那版） | **未定** ｜ 第一版直接 `ReadLine()` 干等 host 回帧 → 实测挂死；已改成"后台线程抽 stdout ＋ 按 id 限时等 ＋ 每发进度写 stderr"，改好的版本编到临时目录在跑，**结果还没拿到**就被本轮打断 | 结论没落地之前，别把它当"可用的回归件"宣传 |

### 下一刀先做什么（重启后照这个顺序）
1. **先清进程**：`taskkill /PID 19188`、`/PID 32576`（我这边被自动检查拦下，绕不过），靶用哨兵停（`touch test/CtlTarget/bin/Release/net10.0-windows/stop.flag`）。然后 `dotnet build -c Release` 全解决方案，**数 `-> *.dll` 是否 7 行**。
2. 补完 UIA 这一刀：跑一发带 `--uia` 的采集确认取消路径不打挂正常路径；再验 MCP 互斥（同 host 连发两发，第二发应拿到 `isError` 那句）。
3. **UIA 属性打包：先调研再写**——按硬门槛，`System.Windows.Automation` 的 `CacheRequest`/批量取属性必须先看权威实现（FlaUI、Microsoft AccessibilityInsights）怎么绕开每节点六次往返，我**一行参照都还没查**，不许自己发明。
4. `table-column-fingerprint`（现场 9 张表 8 张无名）；再 `net48-tree-toplevel`（要先拿到那一发实际命中的字段名与 `treeNodesInternal`）。

# 2026-12-25（本轮末）UIA 取消＋打包做完、归属改成按控件各带一份，两前端同构第一次由仓库件跑通

### 做了什么
- **清进程 → 全解决方案编译 7 工程 0 警告 0 错误**，Mcp／靶／SameCheck 产物都更新到位（先前锁住产物的四个进程已不在）。
- **`uia-walk-cancel` 做完**：`CancellationTokenSource` 在 `Join` 超时即 `Cancel`，`Walk`/`Build` 节点边界收手，取消那一路**不发布结果**；`PathPairing` 的 `FromHandle` worker 用 `gaveUp`（`Volatile`）；MCP `CaptureTool` 的 host 内互斥（`Interlocked`，拒而不排队）＋ `ServerInstructions` 一句。
- **UIA 属性打包**：改成 `TreeWalker.GetFirstChild/GetNextSibling` 的 **`CacheRequest` 重载** ＋ 读 `element.Cached.*`（参照 FlaUI 的 UIA2 路线，无新增依赖）。刻意**不做** `TreeScope.Subtree` 一次取回整棵子树——见 `findings.md`〈三条采集路〉那条红线。
- **`table-column-fingerprint` ＋ 多网格归属**：`tables[].Owners[]`（一个指向者一条，不按 Label 去重）替掉旧的五个标量与 `Grids` 标签串；新增 `tables[].Fingerprint`＝表名＋列名 FNV-1a-64，截过列的尾带 `+`。靶加 `gridShared`（与假网格共用「三方表」），靶头 tables 段与 ⑪ 一起写。
- **`test/SameCheck/` 修好两处自卡**：CLI 腿把 pid 当裸参数传（八发全空返回）、`Start()` 同步 `ReadToEnd()` 抽 stderr（MCP 腿起进程就挂死，实测 25 分钟）。修完第一次真跑通。
- 顺手把 4.8 那档树 note 补一句「`Texts` 也剔不掉虚拟根」（本轮读代码核实、仍未实测）。

### 测的时候被推翻/纠正的三句（都是我自己的）
- **「托管包装做不到属性打包」是错的**：我拿不带 request 的 `GetFirstChild` ＋ `Cached` 试，抛 `Cannot request a property that is not cached` 就下了结论——**错在没用重载**，`TreeWalker` 那五个导航函数都有收 `CacheRequest` 的重载。教训：证伪之前先确认自己打的是不是那条路。
- **「靶上 UIA 74 ms/节点」不成立**：74 与 46 都是**现网**的数（且非线性），同一工具打靶是 **139 节点 / 339 ms ≈ 2.4 ms/节点**。⇒ 本地验不出 UIA 性能收益，只能验形状；要量收益得自建慢 provider（本轮用只在 `WM_GETOBJECT` 上睡 400 ms 的临时靶）或经同意打现网。
- **「纯 `--values` 两发逐字节等」今天不再成立**：唯一差异是线程栈里**同一个 Ip** 的帧文本两次解出不同符号（`Thread.Sleep` ↔ `List+Enumerator.MoveNext`），是分层 JIT 内联随运行变，与值层无关（栈那块代码本轮没动）。判据改认「`Editors`／`Tables`／`_meta.Values` 逐字节等」，整份比对要连 `Threads` 一起去掉。

### 验证结果
| 验证项 | 结果 | 失效于 |
|---|---|---|
| 全解决方案编译 | 过 ｜ 7 个 `-> *.dll`，0 警告 0 错误（`dotnet build AttnSoft.WinShutter.slnx -c Release --nologo -v m`） | 只读"已成功生成"；靶/host 活着时产物复制会报 MSB3021/MSB3027 |
| 靶回归（临时断言器 31 条） | 过 ｜ `GridsFound 33`→出表 14＋`Unresolved`/`GridNotes` 16 三者相等、editors 4、树 2/8/1/2 等式 `5+1+2==8`、回溯键三等式、`Duplicate*=0`、样例表 3×6 逐格含 `3000.50`、派生明细 3 行、`NotDataTable` 仍 `unresolved` | 换 DX/BCL 大版本；**断言器是仓库外临时件，仓库不覆盖 ⇒ 这条不可复跑**，跑法照本节写的那几条重造 |
| 新形状 Owners | 过 ｜「三方表」`Owners` 恰两条且标签不同（假网格＋真 `DataGridView`），表仍只报**一张**，每条都带得到父链 | 有人按 Label 去重（同名两条就是两个控件） |
| 新键 Fingerprint | 过 ｜ 两发同表同键；列名同为 `K` 而表名不同的三张表键互不相同；同键者表名也相同；`--gates` 上 `A_宽表` 键尾带 `+` | 换成 `string.GetHashCode()`（按进程随机化）；或把列名以外的东西喂进哈希 |
| UIA 形状没变 | 过 ｜ 临时副本里只把 `UiaWalker.cs` 退回 HEAD 编一份**改前版**，同一靶实例上 `UiA` 子树**逐字段全等**（139/139，双向各测一次），`Tables`/`Editors` 也全等，`属性读取失败 0` | 现网未验（`Cached` 默认值那一类假空）；靶换形 |
| UIA 收益 | **测得出但很小** ｜ 交替六轮中位 289.5 → 264.5 ms（**−8.6%**，抖动 5/14 ms） ⇒ 与外部"provider 每元素固定 0.4~0.5 ms、属性个数几乎不影响"一致，**大头不在属性个数** | 现网单价不同；想再快只能少访问元素（裁 off-screen 子树，需用户点头） |
| 超时取消（MCP host ＋ 慢 provider） | 过 ｜ 主线程 60.9 s 返回（`Unread: uia.ui`＋warning），worker **64.0 s** 收手并留日志「已走 10 个节点…后收手」；该靶约 6 s/节点，整树 ~70 分钟 ⇒ 省掉 ~69 分钟压目标 | 在途那一次与卡死的 provider 仍拦不住（托管无超时）；`Log.Information` 被降到 Debug 就没痕迹 |
| MCP host 互斥 | 过 ｜ 第一发在跑时第二发 **0.5 s** 被拒、`isError=true`、给的就是那句"不排队" | 有人改成排队；或 host 的 tools/call 变成串行派发（那样这道闸根本走不到） |
| 两前端同构 | 过 ｜ 固定 8 发矩阵 **CLI 282 / MCP 282**，差集 **0/0**，`PathCheck.Notes` 两侧都在 | 换矩阵就是换数法（279/279、217/216、96/96、81/81 都只跟同矩阵的历史比） |
| 靶头 ⑨（隐藏窗体那发） | 过 ｜ `ValueItems 23`、`Anchored 12 + ViaHandle 1`、`WithKey 13`、`Notes` 在、editors 5，三条等式闭合 ⇒ 加了共表控件**不影响这一发的账**（它解析出表，不进 `ValueItems`） | 有人把 `ValueItems` 口径改成"含所有数据控件" |
| 提交前红线扫描 | **待提交前跑** ｜ 本轮新写的每一段（含上面三处纠正与两张表）都归入扫描集 | 提交前没扫就算不上验过 |

### 顺手逮到、按规矩只报不改
- MCP host 的日志下限是 `Information`，所以**任何"只有 Debug 才看得见"的自述在 host 里等于不存在**——本轮那句收手日志就是靠这条才发现要提级；今后加自述先想清楚落在哪一级。
- 靶头 ⑨ 期望里 `Anchored` 的绝对值仍不能当判据（`uia-dropout-cause` 未定），本轮只是复算等式。

# 2026-12-26 双目标 net48、MetaProbe 进仓库、自述收成 `Trace` 一处、双位数发布＋launcher（顺带把上轮欠的两项实测补齐）

### 做了什么
- **`add-net48-target`**：Core 与 Cli 改 `net10.0-windows;net48`。net48 侧手写 `WindowsBase`/`UIAutomationClient`/`UIAutomationTypes` 引用＋`System.Text.Json` 包（4.8 框架里没有）；`ImplicitUsings` 与 `LangVersion=latest` 两档共用同一份源码。
- **`meta-tool-into-test`**：那件离线元数据工具的**原件已不在盘上**（全盘只有文档提到它），所以按 `findings.md`〈通用解析层〉那条记的规格重写为 `test/MetaProbe/`：PEReader 直读 TypeDef＋FieldDef、不加载程序集、给两份并排读只出差异；无本机路径，参数是正式 CLI。
- **`unify-log-emit`**：新增 `Core/Logging/Trace.cs`，Core 46 处 `Log.*`＋24 处 `Warnings.Add`＋Unread/Truncated 全部改走一处；`StderrSink` 的文本行多一个子系统段。**结果里的句子文本一字未改**（oracle 不动是这一件的前提）。
- **`dual-bitness-release`（代码部分）**：`Properties/PublishProfiles/win-{x86,x64}.pubxml`（self-contained、目录产物）＋ `src/WinShutter.Launcher/`（net48，问位数→转发）＋ `tools\publish-both.cmd`。golden 回归归到测试阶段。
- 上轮已写但没跑的 B（`--name` 二层筛：有无可见主窗）与 A（`closedButAliveTopForms`）本轮都实测完，并给靶头补了 **⑫**。

### 测的时候被推翻/纠正的（四条都是我自己的）
- **"4.8 的托管 UIA 客户端可能没有带 `CacheRequest` 的导航重载"——没这回事**：net48 产物打 net10 靶，UIA 那一路正常出 139 节点、等式闭合。这条担心原本足以让 net48 档退化成"只能取栈"。
- **`Warn` 里用 `{Message}` 让每一句日志都长出错引号**（Serilog 默认按字面量给字符串属性加引号）⇒ 改 `{Message:l}`。上一轮把文本改结构化属性时没看出这个。
- **"数 `-> *.dll` 是不是 7 行"这条自检作废**：双目标后是 **11** 行，而且 net48 那两份是 `.exe`，只 grep `.dll` 会漏两条。
- **README 那句"self-contained 单文件发布"不是决定，是没验过的默认**：dac 在解开临时目录之后没验过，所以发目录；措辞已按"未验不当结论"改掉（两份 README 都改了）。

### 验证结果
| 验证项 | 结果 | 失效于 |
|---|---|---|
| 全解决方案编译 | 过 ｜ 11 个产物、0 警告 0 错误（两 TFM） | 只数 `.dll`；只看"已成功生成" |
| net48 打 net10 活靶 | 过 ｜ win32/uia/values 三路全通：`UiaNodes 139`、`UiNodes 39`、`pathCheck` 三等式闭合、`Duplicate*=0`，值层账与 net10 逐项相同（editors 4／grids 33／unres 16／tables 14/17／rows 34／tree 2-8-1-2／forms 5／closedAlive 4） | 真 4.8 活进程（未验）；换 DX/BCL 大版本 |
| Item A `closedButAliveTopForms` | 过 ｜ 默认靶 `forms 5 / 这一档 4`；`--many-forms 65` → **69**（`forms` 仍报 60、`Truncated` 说 70）；`--hidden` → `forms 6` 而这一档**仍是 4**（藏起来≠无句柄） | 有人把计数挪到截断之后；拿 60 核 69 |
| Item B `--name` 二层筛 | 过 ｜ 两同名都有窗 → 仍拒绝，报错摊出"有可见主窗的 2 个（pid: …）"；一有窗＋一同名无窗（改名件）→ `[target] …再按有无可见主窗筛后唯一 → pid=<真靶>`，采到的确是真靶靶形 | 改成"有窗优先"而不拒绝（就是不猜那条被改掉）；`MainWindowHandle` 读不到的进程被当"确认无窗" |
| 两前端同构 | 过 ｜ **CLI 283 / MCP 283、差集 0/0**、`Notes` 两侧都在、rc=0（+1 正是新键） | 换矩阵＝换数法 |
| 可复现性 | 过 ｜ 两发 `--values` 值层部分只差 `_meta.Values.ElapsedMs`（134/136 ms） | 有人把耗时挪进被比对的段 |
| 双位数发布＋launcher | 过 ｜ `publish\`＝launcher＋`x86\`＋`x64\`；x64 靶→x64、`SysWOW64` 32 位进程→x86（`ToolBitness` 两向都对）；stdout 与直跑**字节级同一份内容**（差异只有实时字段 `UserObjects`、靶线程数、UIA 用时） | 单文件形态；launcher 自己开始"猜"该采谁 |
| 日志一处写两汇 | 过 ｜ 同一发里子系统段落点：`[values] 18 [core] 7 [uia] 2 [path] 1 [cli] 1`；`Warnings` 文本与靶头 oracle 对得上 | 谁把 `[sub]` 前缀也加进 `Warnings`（那是 oracle 重排） |
| 提交前红线扫描 | **待提交前跑** | 没扫就不算验过 |

### 顺手逮到、按规矩只报不改
- **测试自己空跑的三种样子，本轮撞全了**：① `cp` 撞上子目录返回非零，把后面 `&& mv` 整条链短路掉——"跑过了"其实是没跑；② 改名件（`cp` 顺带搬过去的旧 `stop.flag`，mtime 变成"刚刚"）会起来就自杀 ⇒ 复制完用 `touch -d` 把哨兵改旧，**不用删**；③ SameCheck 第一跑 266，是因为那个改名件被当成默认靶——数字掉了先怀疑**验证手段**，别先报"工具回归"。
- `.cmd` 里的 UTF-8 中文注释会被 cmd 的 OEM 代码页吃成乱码并**连吃掉后面的命令行**；`pubxml` 注释里出现 `--`（我写的是 `--dac`）会让 MSBuild 报 MSB4024 拒载。两个都是"配置写好了但整条不生效"的静默形状。
- `net48` 的 AnyCPU **可执行文件**默认 `Prefer32Bit=true`：不显式关掉，net48 那份就静默变成只能读 x86 目标的工具。已显式写 `false` 并留在 csproj 注释里。
- 直接引用包才会被 NuGet 审计（传递依赖默认 `direct` 模式不审）：`System.Text.Json` 一旦从传递升为直接引用，10.0.3 自带两条高危 NU1903 就冒出来——版本下界是 ClrMD→Azure.Core 那条链顶的，取 10.0.16 是为了既不低于下界又 0 警告。
- net48 API 缺口这次一次性清完（补在 `Polyfills/Downlevel.cs`，只补与 BCL 同名同语义的：`Contains(StringComparison)`、`GetValueOrDefault` 两重载、`KeyValuePair.Deconstruct`、`IsExternalInit`），改调用点的只有 6 处：`[..8]`/`[15..]`/`[^1]` 之类换 `Substring`/`Count-1`（补 `Index`/`Range` 比这五行更重）、`Split(char,选项)`、`Marshal.Set/GetLastPInvokeError`→kernel32 `SetLastError`＋`GetLastWin32Error`、单参 `Zip`→三参。

# 2026-12-26（续）采了现网：树那案三因定齐并修完，双位数产物第一次在现网跑通

### 采了什么
- 目标是一个 .NET Framework **4.8.10008.0 / x64** 的业务进程，经**位数 launcher** 采全档 `--values --ui --uia`，11.8 s，`unread` 为空。结果只落本机临时目录，**不进仓库**（工具不掩码，红线在写文件那一刻）。
- 现网实数（内部类名/路径不进仓库）：Win32 树 111 节点 / 17 ms；UIA 3923 节点 / **10 833 ms ≈ 2.8 ms/节点**、**屏外 3604（92%）**、带 Name 3875、属性读取失败 0；回溯键 `31 = 16 + 0 + 0 + 15`、`dup 0/0`；`forms 8 / closedButAliveTopForms 7`。⇒ 那个刚加的窗体计数键第一次上现网就数出"关了还挂着 7 个顶层窗体"。

### 树那案的定案（三个因叠在一起，都不是字段名）
1. **预筛漏读**：分组那道 `Contains("TreeNode")` 把类名里不含 "TreeNode" 的派生节点整批丢掉——现场那棵树的真节点**一条都没进**。
2. **留下的那批是占位**：交叉确认它们是应用为了"节点初始就画出＋号"塞进去的子节点，文本天然为空；条数与真节点**只差 1**，于是形成"看见节点、text 全空"的假象。
3. **同名字段遮蔽**：`TreeView` 的派生类自己声明了一个私有 `root`，遮蔽 BCL 那个（4.8 里两者同名，modern 是 `_root`，**同名才咬得住**）。两个 root 地址实测不同；拿错的后果是三处静默错位——真顶层被当虚拟根扣（`internal +1`）、顶层数成"真顶层的孩子"那一层、最上面那条文本消失，而 `fields` 回显照样写"命中"。
- 定案手段两条，都不碰业务代码：MetaProbe 在两份 BCL 程序集里钉 `root`／`_root` 的归属；本机临时目录里的一份临时 TreePeek 按类型数活堆并打 `parent` 指向（**不进仓库**）。
- 对方读源码给的解释与实测对上了，只有一条被我们的 parent 数据钉得更准：占位是 **3656 ＋ 19**（有一类分类根的占位被展开清掉了），另一个普通 `TreeNode` 是**隐藏根**（`parent==null`），合计 3676。

### 改了什么
`ValueReader` 分组只按 `DerivesFrom`；新增 `ClrLayout.FindDeclaredOn`，树的 root／owner／parent／text 四个槽位都锁 BCL 声明层；`treeViews[].nodeTypes`（`SortedDictionary`，含虚拟根那一条）＝按类型的节点账；`texts` 排序改成**空文本最后 → Ordinal → 地址兜底**；`topLevelNodes=0` 那条 note 不再猜成因，只报事实并指向 `nodeTypes`。靶形 `--custom-tree` 加 A/B/C 三棵树，期望写进靶头 **⑬**。

### 验证
| 验证项 | 结果 |
|---|---|
| 默认靶基线 | 未动 ｜ `33/14/16`、editors 4、树 `2 / 8 / 1 / 2`、等式成立、`forms 5 / closedAlive 4` |
| `--custom-tree` | 过 ｜ A `3/1/3`（**改前实测 `0/0/[]` 且无 note**——报 0 不等于没有）、B `3/1/3`（对照组，证明锁声明层没把本来对的那档碰坏）、C `5/5/5` ＋ `nodeTypes {TreeNode:3, DbxNodeTable:2, DbxNodeView:1}` |
| 两前端同构 | 过 ｜ **285/285、差集 0/0**、rc=0（+2 来自 `nodeTypes` 的键 ⇒ 绝对数从此跟靶形绑住） |
| 编译 | 过 ｜ 11 产物 0 警告 0 错误 |
| 红线自查 | 过 ｜ **我把现场内部类名/文件名/行号写进了仓库注释**，被对方抓回后全部中性化；仓库内再 grep 现场标识只剩一个已被 `.gitignore` 忽略的本地工作目录 |

### 只报不改
- 现网 UIA 单价这发是 **2.8 ms/节点**，而账上记的是 46~74——**现网单价不是常数**，别把旧数当基线；屏外占 92% 让"裁 off-screen 子树"那刀的证据比我原先写的强得多。
- `Cached` 打包在现网没读出假空（Name 3875／属性失败 0）⇒ 算 `uia-cached-onsite-verify` 的**半个**答案，严格的全等对照仍缺"同目标旧二进制"那一发。
- 现场那棵树是"展开即建全部子节点"、折叠清理那段在源码里是注释掉的 ⇒ 展开一次就约 2× 对象常驻是**设计后果不是 bug**，改不改是他们家的成本取舍。

# 2026-12-27 绑定列名与两发之差落地；复核修 11 处；超时那一刀在慢 provider 上补跑通

### 动了什么
四件本地能做的收口：**`read-binding-member`**（解 `Control` 的 PropertyStore 属性袋，新契约键 `editors[].bindingMember`／`bindingPath`＋`bindingBagsUnread`，靶三条形一正一反、期望进靶头 **⑭**）、**`sample-and-diff`**（新文件 `Core/SnapshotDiff.cs`＋`Mcp/DiffTool.cs`；CLI `--watch`，MCP 第三个工具 `diff`；SameCheck 加差分一轮并把"两边都真跑到"写进 ok 条件）、**`dual-bitness-release` 的 golden**（只跑，无新码）、**`uia-dropout-cause`**（成因钉住＝目标主窗被最小化，靶头 **⑮**）。读法与配对键的口径归 `findings.md`〈控件的值〉〈两发之差怎么配对〉，跑法归 `test/README.md`。
复核（另一路 agent 逐行审）修掉的 **11 处全是"静默"那一类**：差分超上限静默丢／表身份键撞车静默覆盖／跨进程照样发差／`prev`=`cur` 发一份空差／每份成功 diff 都带无关的"更早的比不了"；袋字段为 null 被误记"没解出来"／展开绑定集合没有 try/catch（一次元数据读失败会掀翻整趟值层扫堆）；`--watch` 每拍按 `--name` 重解目标／`int` 秒数乘法溢出／`--list --watch` 静默忽略；SameCheck 用子串认差分文档。

### 验证（源码含 08:16–08:19 那批复核改动，本轮全部重跑 ｜ 失效于：08:19:56 那版源码（`CaptureTool.cs` 是最新一个）＋ 该版产物）
| 项 | 结果 | 判据 |
|---|---|---|
| 编译 | 过 | 11 产物、0 警告 0 错误 |
| 靶 ⑭／⑨／`--many` | 过 | editors **7**：`CODE`/`""`、`K`/`明细A`、绑 `Text` 那条两键**缺席**、`bagsUnread=0`；`--hidden` editors **8** 且 `Notes` 在；`--many 2050` → `EditorValuesSeen 2057`（靶头旧值 2054 本轮才发现对不上） |
| ⑮ 最小化 | 过 | 同实例 `SW_MINIMIZE` 前后 `Anchored 15→14`、`ViaHandle 0→1`、`WithKey` 仍 **15**、UIA 143→87 |
| `--watch` | 过 | `--watch-count 2` → 3 行 NDJSON；静态靶差全空，`truncated` 只含"表身份键撞车 2 处" |
| 两前端同构 | 过 | SameCheck（8 发＋差分一轮）**308/308、差集 0/0**、rc=0 |
| MCP `diff` 四条拒收 | 过 | 只有一发／`prev`=`cur`／未知参数／跨进程（**同名不同 pid 也拒**）全部 `isError` |
| golden 三方 | 过 | 直跑／`publish\x64`／launcher：键路径 264/264 双向差集 0；值层去耗时字段后**逐字节等** |
| x86 那一路 | 过 | 真 32 位托管进程（WoW64 powershell）→ launcher 自选 x86、`publish\x86` 同数、`publish\x64` 打它 **exit 4** |
| **真 4.8 活进程（x86）** | 过（本轮新证据） | 仓库外临时 WinForms 探针三条形与 net10 **同数**，且袋那几档按 4.8 的名字命中：`propertyStore`→`objEntries`、`control`、`propertyName`、`bindToObject`→`dataMember`→`dataField`/`dataList`，`bindingmemberinfo` 如实 `(未命中)`、`bagsUnread=0` ⇒ **属性袋那条链不再只有元数据级证据** |
| 超时部分树 | 过（第一次跑） | 慢 provider：CLI 60.4 s 返回并记 **`uia.ui.partialWindows`**、只输出已采完的 2 窗/26 节点；MCP 同现，worker 1.7 s 后于节点边界留 `Information` 收手。**另一档也验到**：一个窗口都没采完 ⇒ 整次作废记 `uia.ui` |
| UIA 计时归因 | 过（第一次出数） | `60003 ms ＝ FindAll 70 ＋ 导航 41230（50 次，单均 **824.6 ms**）＋ 缓存属性读 **1.0** ＋ 其余 18702`；26 节点里 14 个带 Name、id 全在 ⇒ 打包生效，**单价全在导航往返** |
| 4.8 **转储** | **未过（但拦住的原因钉住了）** | dump 里认得出 `Desktop 4.8.10008.0 → Framework`，DAC 过不去：不带 `--dac` 报 "Could not find matching DAC"，拿本机 `Framework\v4.0.30319\mscordacwks.dll` 顶上则 `CreateDacInstance 0x80131c30` ⇒ **Framework 的 dump 要的是与目标同构建的 dac，同机那份不算**；开 `ignoreMismatch` 当时未裁（同日已裁 D39：不开）。附带：`comsvcs.dll MiniDump` 造的文件 ACL 只给 SYSTEM/Administrators，非提升进程读不了（`icacls /grant` 也没用）——只有自建 dbghelp `MiniDumpWriteDump` 探针做出来的 dump 能被工具读 |

### 坑（同族：验证手段自己骗我）
- `sed` 不带 `/g` 只换行内第一处 ⇒ 同一行的 `len(sys.argv)>3` 没跟着改，`ShowWindow` **一次没执行**，我却把"最小化后没掉"当成被测方的行为。第二次回读 `IsIconic=True` 再采，⑮ 立刻按期望复现。
- bash `case` 只在 `A)` 支给变量赋值 ⇒ "直跑／`publish\x64`／launcher 三方逐字节等"其实是把 A 跑了三遍（信号：三份 `ToolBitness` 一样、B/C 的 stdout 是帮助文本）。
- 自建带界面的靶**又一次**忘消息泵（`Thread.Sleep(Infinite)`），"每节点慢 400 ms"实测成"永远不回"——这条已在 findings 记过第二次，说明不能只靠文档。
- `python -I` 含 `-E`，`PYTHONIOENCODING` 一起被忽略：GBK 控制台上打印含 `«»` 的 MCP 文案直接 `UnicodeEncodeError`，看着像被测方崩了，其实是打印崩了。
- 仓库外临时靶＝一次性证据：昨日那两发 4.8 活进程已随临时目录消失（本轮重造一发，仍在仓库外；**要不要收进 `test/` 等裁**）。

# 2026-12-27（续）Law 提交推送 `9c6dca9`；待裁项全部裁完（D35–D42）

### 提交
Law 已提交并推送两批：`9c6dca9`（绑定列名＋两发之差＋双位数 golden＋⑮＋复核 11 处）、`9c08055`（D37 慢 provider 靶形＋往返基线修正＋D41 归因提级）。工作区只剩有意不入库的未跟踪件（`doc/external-tools.md`、`doc/uia-walk-cost.md`、`claude.md`）。推送中途网络抖过一次（`Connection was reset`），重试即过——遇到别去动仓库配置。

### 裁决（逐条细节与"否了什么"见 `plan.md` 决策 D35–D42）
| # | 事项 | 裁 |
|---|---|---|
| D35 | 差分报不报 `pathCheck` 三数 | **做**：`counters` 加 `anchored`／`viaHandle`／`notInUia`（缺 `pathCheck` 时不报、不造数）；改完 SameCheck 实测数按 `test/README.md` 重登 |
| D36 | `uia-trim-offscreen-subtree` | **做，但只做显式开关、默认关**（`--uia-trim-offscreen`／MCP `trimOffscreen:true`）：只裁"自身 `IsOffscreen=true` 的子树"（节点自身照报），开启时输出里留"裁了几棵／几个节点"的自述，不许静默少节点；默认行为与 139 节点／308 基线不动 |
| D37 | 慢 provider 要不要收进 `test/` | **做**：`CtlTarget --slow-uia [毫秒]`（默认关、不进 SameCheck 默认矩阵、必须有消息泵）；`test/README.md` 登记跑法与两档（部分树／整次作废）期望 |
| D38 | host 互斥超时后的洞 | **闸跟 worker 走**：主线程超时返回不放闸，worker 真退出（`finally`）才放；未退期间新发立即 `isError`（不排队）；provider 卡死则该 host 拒收直到重启，接受这个代价 |
| D39 | dump 的 `ignoreMismatch` | **不开**：只认与目标同构建的 dac（`--dac` 或符号服务器），拿不到就如实报错 |
| D40 | 属性袋按 key 对号读 Name／关窗标题 | **做**：读目标进程自己的静态 key 字段取号（不写死号码），再在条目数组按 key 对号取 `_object`；取不到照旧缺席、不报空串 |
| D41 | UIA 计时归因日志级别 | **提级 `Information`**（每发 uia 只出一行汇总、不进 JSON 契约） |
| D42 | `ui-portrait` | **暂排后**；将来开工主键用 HWND（同现有配对键） |
| — | `claude.md` 入库与否 | **不入库**（保持未跟踪，本地协作件） |

### 已做：D37 ＋ 往返基线 ＋ D41（同日第二轮，代码）
D37 进靶：`CtlTarget.exe --slow-uia [毫秒]`（默认 200、默认关、**不进 SameCheck 矩阵**）＝6 窗 × 12 个在自己 `WM_GETOBJECT` 上睡的 `Label`（基类选 `Label` 是刻意的：**只改耗时不改形状**）；靶头新增 **⑯**。
| 项 | 结果 | 判据 ｜ 失效于：本轮工作区源码 ＋ 该版产物 |
|---|---|---|
| 慢靶真的压在每元素上 | 过 | `--slow-uia 40` → 256 节点、导航单均 **45.3 ms**、缓存属性读 3.0 ms |
| 往返基线是真往返 | 过 | 探针换成读**没打包的** `IsEnabled`，并加一发**对照**＝读已缓存的 `Name`：默认靶 `0.477 / 0.0011 ms`、慢靶 `0.870 / 0.0008 ms` |
| 默认基线没被动到 | 过 | 默认靶 142 节点、`UiaMs 322`，`unread` 仍只有 `clr.lockCount` |
| D41 提级 | 过 | 归因行现在是 `[INF] [uia] …`（host 里看得见）；`--quiet`（Warn 起）仍无此行 |

**这三个数得出的结论**：一次裸往返 ≈0.5 ms，而慢靶每元素 45 ms、现网 46~74 ms ⇒ **每节点的钱花在 provider 侧固定成本，不在往返次数** ⇒ `uia-walk-subprocess` 省不了单价，它只买到"能真停"；等 D38 修完那格再判要不要付这笔钱。

### 留给下一步
已做：D37、D41、往返基线。**待做**：D35 与 D36（我）、D38 与 D40（另一路，Law 转简报）。挂现网四项不变（采集仍需 Law 同意）。

# 2026-12-27（续 2）D38 互斥闸跟 worker 走；D40 属性袋按 key 读 Control.Name（关窗标题半被否）

### 动了什么（未提交；与另一路 D35／D36 同在工作区）
- **D38**（`UiaWalker`／`CaptureEngine`／`CaptureTool`）：`UiaWalker._activeWorker` 在 Start 前 claim、worker `finally` 清槽（取消／异常同路径）；旧 worker 未退时 Core 拒再起第二发（`InvalidOperationException`，直接调 Core 也不叠）；`CaptureEngine.ActiveUiaWorker` 给前端；`CaptureTool.inFlight` 三态（0 空闲／1 采集中／2 等 worker 收手）——超时返回若 worker 还活就置 2，后台 `worker.Join()` 到真退才放 0，期间新 capture 立即 `isError` 不排队；`ServerInstructions` 写明。
- **D40**（`ClrLayout`／`ValueReader`）：新增 `PropertyBagString` + 槽位（`BagNameKey`／`BagDictCount`／`BagDictEntryHash`／`BagDictEntryKey`／`BagDictEntryValue`／`BagObjKey`／`BagObjValue`／`BagValueObject`）；静态 key 号码读目标进程自己的 `Control.s_namePropertyProperty`（modern）／`PropName`（4.8），不写死；modern `Dictionary<int,Value>`→`_entries`（`key` 可 0、`hashCode<0` 跳过、限 `_count`）→`value._object`；4.8 `propertyStore`(内联结构)→`objEntries`(Key Int16／Value1)；取不到照旧缺席不报空串。`PathOf` 的 Name 段与窗体顶层标题接入（顶层 `TitleOf` 改走字段/窗口，不接袋）。`--many`/其它默认 counts 不变。
- **修正 D40 半个裁项**：**关窗标题不在属性袋**——两档 Control/Form 无 text 静态 key 字段；net10 已关 `PickForm`/`GhostHeldForm` 的袋条目只有 Size／整数键、无字符串标题；`_text` 关后为空 ⇒ modern 关窗标题仍缺席（事实）；4.8 由 `text` 字段兑现。删掉临时袋转储与 `BagTextKey`（不编候选名）。

### 验证（net10 靶；源码现态）
| 项 | 结果 |
|---|---|
| 编译 | 11 产物 0 警告 0 错误 |
| D40 Name | `fields.bagnamekey=["s_namePropertyProperty"]`＋`bagdictcount/bagdictentryhash/bagdictentrykey/bagdictentryvalue/bagvalueobject` 全命中；path：`editA→对照窗体/panel1/editA/`、`editBound→对照窗体/editBound/`；`comboPath`（无 Name）仍 `对照窗体/pnlSited/System.Windows.Forms.ComboBox/`；`fields.ctlname` 仍 `["(未命中)"]`；`--many 2050` editors 报 2000／`EditorValuesSeen 2057`（0.8 s） |
| D40 关窗标题 | modern `forms` 里无句柄窗体 `Text` 仍无（如实）；4.8 侧未跑活进程（仅 MetaProbe 字段名钉全：`PropName`/`propertyStore`/`objEntries`/`Key`/`Value1`） |
| D38 互斥 | `--slow-uia 1000`：capture1 60.3 s 返回 partialWindows（1/7 窗、142 节点）；紧接两发（+0.0 s／+1.0 s）立即 `isError`（"worker 还在收手"）；worker 61.54 s 节点边界收手留日志、日志"闸放开"后下一发成功（0.07 s）；直接打慢靶多窗口轮询同样到点放行 |
| 两前端同构 | SameCheck（8 发＋差分一轮）**314/314、差集 0/0、rc=0**（308→314：D40 新增 6 个 fields 槽位键；差值确定） |

# 2026-12-27（续 3）claudecode 复核两处（D40 按域、CLI watch 等 worker）；D35／D36 完成并实测

### 复核改的两处（claudecode 落在本路代码上）
- **D40 的 AppDomain（`ClrLayout.StaticKey`）**：原先 `_domain = rt.AppDomains.FirstOrDefault()` 在多域进程里是定时炸弹——静态字段按 AppDomain 各存一份，`Control` 在各域各有 key 计数器号码；拿错域号码对这个控件的袋最坏撞中另一个字符串属性（静默读错）、最好把「有 Name」报成「确实没有」。改成**域跟着控件自己的类型走**（`ctl.Module.AppDomain`），缓存按槽位存但带「读时的域」、域变了重读；类型问不出域才退首域并留 Debug 说明这一步是猜的。单域实测无回归（`fields.bagnamekey=["s_namePropertyProperty"]`、`editA→对照窗体/panel1/editA/`、`comboPath` 仍类型全名、`--many 2050` → 2057、整发 466 ms）；**多域仍无靶未实测**。
- **D38 闸对 CLI `--watch` 的连带（`WinShutter.Cli`）**：原先只有 MCP 侧验过闸；CLI `--watch --uia` 同进程连续采，第一发 60 s 超时返回后第二拍直接撞 Core 的拒绝，整场 watch 终止且退出码 **0**（脚本分不清「目标退了」与「被闸打停」）。改成每拍前 `WaitPreviousUiaDrain` 等上一发 worker 真退（上限 30 s；等到继续、等不到按失败退 1）。慢靶两档：`--slow-uia 1500` 等 1404 ms 后第 2 拍照常采、3 行 NDJSON、rc 0；`--slow-uia 5000` 等满 30 s 报错退 1。⚠ 顺带测翻一句假设：每元素睡 5 s 时 worker 30 s 都不收手（在途那次调用回不来），不是「节点边界、毫秒到秒级」。

### 另一路收完的两件（代码已在盘）
- **D35**（`SnapshotDiff.DiffCounters`）：`counters` 加 `anchored`／`viaHandle`／`notInUia` 三数；`pathCheck` 只在同时开 `--values` 与 `--uia` 时有，任一侧没开时两侧 null ⇒ 不落条目、不拿 0 冒充。
- **D36**（`UiaWalker`／`CaptureOptions`／`CaptureReport.UiANode.ChildrenTrimmed`／CLI `--uia-trim-offscreen`／MCP `trimOffscreen`）：自身 `IsOffscreen=true` 的节点照报、不再下探子树；被裁节点带 `ChildrenTrimmed=true`（`bool?`，不开时缺席）；`Warnings` 每次自述裁了几棵并写明「下面节点数给不出」；未开 `--uia` 或在 `--list`/`--dump` 下出现 ⇒ 退 2；`--list` 也拒它。

### 本路独立复跑（2026-12-27，net10 双靶）
| 项 | 结果 |
|---|---|
| 编译 | 11 产物 **0 警告 0 错误** |
| CLI `--uia` 默认 | 143 节点、屏外 53、零 `ChildrenTrimmed`、无裁剪句 |
| CLI `--uia --uia-trim-offscreen` | 125 节点、屏外 35、35 个 `ChildrenTrimmed`（全部 `ChildCount=0`、无 children）；被裁含表头 `PRICE/QTY/FLAG/TS/UID` 与 DataItem 单元格；Warnings 1 条自述 |
| `--values --ui --uia` 两档 | `WithKey 15／Anchored 15／ViaHandle 0／NotInUia 0／HandleFailed 0／NoHandle 10` 完全一致 |
| 参数互斥 | `--uia-trim-offscreen` 无 `--uia` → rc 2；`--list --uia-trim-offscreen` → rc 2 |
| SameCheck | **314/314、差集 0/0、rc 0**；⚠ 同对靶连跑三遍：前两遍 MCP 318／CLI 314、只在 MCP 多出 `Counters[].Cur/Key/Label/Prev` 四个键，第三遍恢复正常 ⇒ 差分轮的 `counters` 含会漂的数，偶发假失败（已记 `findings.md`〈待决问题〉） |
| D40 4.8 活进程 / 多域 / trim「一棵没裁」分支 | 未验（见〈待决问题〉第 1 条） |

### 留给下一步
等 Law 裁三件（`findings.md`〈待决问题〉）：① 要不要在仓库建 net48 靶工程验 4.8 活进程；② CLI `--watch` 撞闸语义（现：等 30 s 继续／等不到退 1）；③ `SameCheck` 差分轮偶发假失败怎么处理。三件套文档本轮已同步（靶头 ⑱、两份 README、`test/README.md`）。

# 2026-12-27（续 4）现网一发：销三件挂现网账＋抓到排序键不是全序的真缺陷（已修）

### 现网结果（claudecode 只读 4 发；原始件在临时盘、不进仓库；现场类名不进文档）
| 项 | 结果 |
|---|---|
| D40 的 4.8 活进程 | **兑现**：`fields.bagnamekey=["PropName"]`、`ctlbag=["propertyStore"]`、`bagobjentries／bagobjkey／bagobjvalue` 全命中，`bagvalues` 与 `ctlname` 如实 `(未命中)`；15 个「无站点、段名来自属性袋」控件的 Name 与 UIA `AutomationId` 逐条全等（0 处不一致）⇒ 独立第二来源证实按 key 没拿错条目 |
| `uia-cached-onsite-verify` | **缓存生效**（判据不是"看着正常"）：`Anchored=16／ViaHandle=0／HandleFailed=0`——16 条值层条目靠缓存里的 `NativeWindowHandle` 配进 UIA 树，provider 若忽略缓存该格读回 0 就一条都配不上；属性读取失败 0、屏外 22（非全 false）、带 Name 205/253 ⇒ 销账 |
| `currencymanager` | **不用补名**：`test/FieldProbe` 在活进程钉出装的这版 DX 把该字段声明在控制器类型自身上、名字正是候选第一条 `currencyManager`（旁边 `bindingContext`／`listSource`）⇒ `DataSourceResolver` 那条 `todo(claude)` 已销（代码改动） |
| `entries` | 这一屏仍没撞上（列表控件走 `ownitems=['items']`→`objectList`）⇒ 继续挂现网 |
| D36 现网数 | 253 节点里屏外 **22（8.7%）**（靶 37%，另发 92%）；69 个有句柄节点 `IsOffscreen` 与 Win32 真可见性 0 矛盾；184 个无句柄（自绘单元格/列头）查不了，22 个报屏外的正好在这批里 ⇒ 误裁风险未证伪也未证实；8542 ms/253 ≈ 33.8 ms/节点（比记过的 46~74 低，画面构成不同，别当常数）；记过的「现网约 56% 低信息」是按 `ControlType` 算的不是 `IsOffscreen` |

### 新缺陷：值层排序键不是全序（已修；`ValueReader.cs`，claudecode 改、本路复核补全）
- 症状：现网同一进程连采两发，值层集合相同、**顺序不同**（「值层可复现」在现网不成立）；`editors.Sort` 原键只有 `Hwnd→SiteName→ValueType→Value` 四级，29 条里 **11 条**并列（Hwnd=0＋无站点＋null），`List.Sort` 不稳定 ⇒ 顺序随堆枚举/GC 漂，**超 2000 截断时留下的那批也跟着漂**。
- 修法：补 `ValueState→Path→Type→BindingMember→BindingPath→ValueNote`（本路复核发现只到 BindingMember 仍留「列名同、来源表不同」并列，再补 BindingPath 与 ValueNote，覆盖排序时点全部出网字段）。A/B 在同一条现网进程：改前两发不等 → 改后**逐字节相等**。
- 为什么靶永远抓不到：靶 7 条、连 `--many 2050` 的 2050 条恰好每条值都不同、键碰巧唯一 ⇒ 同类 MUST 不能只在键碰巧唯一处证明。
- 同族补齐（本路复核）：`grids` 加 `OwnerTitle`/`Type`；`TableOwner` 补 `Owner`/`OwnerTitle`/`OwnerHwnd`/`OwnerHasHandle`；`treeViews` 补 `TopLevelNodes`/`NodesOnHeap`/`TextsTruncated`/`Note`/`NodeTypes`/`Texts`；`forms` 的 `Type→Hwnd→SiteName→Text` 本就覆盖其全部 4 个字段（现网 2 组并列是全等，换序不可见）；`Unresolved` 覆盖其排序时出网字段。

### 本路复跑（net10 双靶，2026-12-27）
| 项 | 结果 |
|---|---|
| 编译 | 11 产物 0 警告 0 错误 |
| 同构 | SameCheck **314/314、差集 0/0、rc 0** |
| 默认靶值层基线 | editors 7（顺序按新键）、tables 14／unresolved 16／tablesSeen 17、forms 5／closedAlive 4、treeViews 2，与改前一致 |

### 留给下一步
等 Law 裁（`findings.md`〈待决问题〉，claudecode 已投票）：① 建 net48 靶工程（投建）；② CLI watch 撞闸语义（投保持）；③ SameCheck 差分轮偶发假失败（投「把下标折成 `[]`」法——改检查器不动被测方）。挂现网剩：`read-from-dump`（缺同构建 4.8 dac）、`entries` 命中；另「要不要 --referrers 扫那 7 个关而仍活的窗体」等裁（会带业务类名且耗时按堆）。

# 2026-12-27（续 5）Law 点头的四项全办：4.8 常驻靶、SameCheck 差分档数法、现网再扫、watch 撞闸语义定案

### 办了什么
- **D46 建 `test/CtlTarget48/`**（net48 WinExe，`Prefer32Bit=false` ⇒ 跑在 x64；`LangVersion=latest` 与 Launcher 那档同一条，net48 单目标默认是 C# 7.3）。产物 **11 → 12**、工程 8 → 9。
- **D45 `SameCheck` 差分档数法**：差分文档里「只有数组元素里才存在」的键不参与两前端比对（checker 加一个 `ElementShape` 过滤），数组本身照比。改的是检查器，不动被测方，也不用重试掩盖。
- **D44 `--watch` 撞互斥闸的语义定案**：保持「每拍前等上一发 worker 真退 ≤30 s，等到继续、等不到退 1」。
- **现网再扫一发 `--referrers`**：把"关了还活着"的顶层窗体追到根（见 `findings.md`〈反查引用链〉，已中性措辞）；`entries` 那一档这屏仍没撞上。

### 验证表（只写结论＋一句判据；跑法在 `test/README.md`）
| 项 | 结果 | 判据 ｜ 失效于：本轮工作区源码＋该版产物 |
|---|---|---|
| 全解决方案 | 过 | **12 产物**、0 警告 0 错误 |
| net10 产物打 4.8 常驻靶 | 过 | `bagnamekey=[PropName]`、`ctlbag=[propertyStore]`、`bagobjkey=[Key]`、`bagobjvalue=[Value1]`、`editvalue=[fEditValue]`；`ctlname` 与 `bagvalues` 如实 `(未命中)`；`unread` 空 |
| 4.8 袋 Name **读对了条目**（不只是字段命中） | 过 | 4 条编辑器里 2 条**没站点**（段名只可能来自袋）且与 UIA `AutomationId` 同；没设 Name 那条退类型全名、其 id 是数字（`IsRealName=false`） |
| 关窗标题 | 过，且推翻想当然 | 三条 `Hwnd==0` 里 **泵前 Show/Close 的读不回**、泵后关的与从没显示过的读得出 ⇒ `closedButAliveTopForms=3` 与「标题报得出 2 条」**不同域** |
| 原生树 4.8 档 | 过 | `4 ＝ 堆上 3 ＋ 无主 0 ＋ 内部根 1`、`TopLevelNodes 2`、`texts` 非空 3 条 |
| **net48 产物打真 4.8 活进程**（挂了很久的未验） | 过 | 同一实例、两个产物各打一发：值层＋两棵树掩掉句柄/矩形/耗时后**全等** |
| 4.8 靶可复现 | 过 | 两发值层（剔耗时）逐字节等 |
| SameCheck 改数法后 | 过 | 连跑 **5 遍 314/314、差集 0/0、rc=0**（改前三跑两跑 318/314） |

⚠ 这轮我自己踩的两发，都属「验证手段空跑」同族，记下来防再犯：**比对两个产物时先把靶重启了** ⇒ 差异全是句柄，判错了对象；**比对域里放了 `Threads`** ⇒ 线程与栈本来随时刻飘（D34 已认账），差点把它当成两档差异报出去。

### `test/README.md` 复核（Law 问六个工程是否都登记）
六个工程全有行、也全在 `.slnx` 里；但查出两处真漏，已补：**〈收尾〉的 stop.flag 目录清单缺 4.8 靶那个目录**（照它停靶会漏一个），
以及 `CtlTarget/`（原有）与 `CtlTarget48/`（本轮新增）两行各被拆成两条物理行——跑法那段成为只有一格的野行、会渲染进「目录」列，
已并回各自行并补上第三格分隔符（这个坏形是从 `CtlTarget/` 那行照抄的，故两处一起修）。现六行都是标准 3 列、孤立续行 0。

⚠ 同族错误又添一发：**第一遍 PII 扫描把 `git ls-files -z` 写成 `git ls-files`**，git 将中文文件名转义 ⇒ `归档.md`／`流水.md` 一个都没打开，
「命中 0」是假的。重扫 72 个文件（含未跟踪与归档件）：客户词表 0、本机落点 0；私有工具词表唯一命中仍是 `.gitignore` 里那条忽略项
（此前已裁不重写历史，且删了它那个目录就不再被忽略，未动；**措辞里不要把工具名照抄进仓库文件**——这本身就是词表要抓的东西）。**扫描命令带中文路径名时必须用 `-z`。**

### 留给下一步
- `entries` 仍挂现网；多域 AppDomain 未验；`--uia-trim-offscreen`「一棵没裁」那句分支在靶上不可达。
- 未提交任何东西；12 产物这条现值已进块，三件套之外没建新文件。

# 2026-12-27（续 6）read-from-dump：4.8 dump 读通、活体对账值层零不等、`--arch` 那句被推翻

### A｜4.8 dump 读通 + 活体对账（主判据）
- 靶 `CtlTarget48`（本机 4.8 x64 `4.8.10008.0`）活着时造全量 dump，工具 `--dump <dmp> --arch x64 --values --ui --uia` 读通：`Flavor Desktop 4.8.10008.0 → 读取档 Framework`；`--dac <本机 Framework64\v4.0.30319\mscordacwks.dll>` 与**不指 `--dac`（auto）**都通（同机造的 dump 与本机 dac 天然同构建；上次 `CreateDacInstance 0x80131c30` 是**外来 dump** 配本机 dac，不是 4.8 dump 读不了）。
- **同一靶活体一发 vs 它的 dump 一发**（`--values --ui --uia`；JSON 逐字段 diff 共 38 处不同，全部可归四类，其余逐字段相等）：
  - **值层本体全等**：`Editors` 4 条（`Hwnd`/`Type`/`SiteName`/`Path`/`ValueState`/`ValueType`/`Value`）、`Forms` 4 条（含 `Text` 与 `Hwnd`；`closedButAliveTopForms=3`——⚠ 2026-12-27（续 12）给 dump 标题加闸后，带句柄窗体的 `Text`／`path` 顶段不再与活体逐字段等，见续 12）、`TreeViews` 1 棵（`TopLevelNodes 2／NodesOnHeap 3／NodeTypes{TreeNode:4}／Texts[子一,根一,根二]`）、`Unresolved` 1 条（ListBox `objectList`）、`Fields`、`GridNotes`、`RepeatedForms`、各计数。
  - **只差 UIA 派生**（19 处）：`editors[]`/`treeViews[]`/`unresolved[]` 的 `uiaPath`/`automationId`（字段缺席）、`_meta.values.pathCheck`（缺席）、`Ui`/`UiA` 树（缺席）、`_meta.UiMs/UiaMs/UiNodes/UiaNodes/Walker`（缺席）。原因：dump 没有活界面，UIA 走不了。
  - **只差 Win32/GDI**（4 处）：`GdiObjects/GdiObjectsPeak/UserObjects/UserObjectsPeak` 缺席（`GetGuiResources` 要活进程句柄）。
  - **run 级字段**：`Mode`、`ProcessId=0`、`ProcessName`（取 dump 文件名）、`Dac`、`ElapsedMs`、`RunId`、`Warnings` 文本、`NotApplicable`/`Unread` 长度。
  - `Threads[4..5].Stack[0].Ip` 两处不同：栈顶是时刻（线程/栈按 D34 不当对账域）。另：活体第一发 4 线程、dump 6 线程、活体第二发 6 线程且 OS tid 与 dump 逐个相同 ⇒ 线程差是靶刚起线程池没长全，不是 dump 读法差。
- **B｜dump 自述站得住**：`_meta.notApplicable = [win32.ui, uia.ui, gdi.handle]`；`Warnings` 有三句「未采集：…dump 模式拿不到」＋线程汇总；`_meta.unread = [values.pathCheck]`；`ui`/`uia` 键与 `UiNodes`/`UiaNodes`/`GdiObjects*` 全部**缺席而不是 0**；`--dump --values` 依然给得出值层全部根（只差上面三类）。
- **本轮修的三处**（`CaptureEngine`／CLI／MCP）：
  1. dump 不存在／坏文件：原先甩 ClrMD 堆栈（含本机源码路径与行号）；改成 `TargetLookupException` 一句话（`dump 文件不存在：…`／`读不了这份 dump（不是合法的 minidump、文件不完整，或没有读权限）：…`），CLI 退 1、MCP `isError`，无堆栈。
  2. `--dump --attach`：原先 Mode 是 dump，却照样打「attach 模式没停住目标：值层…／引用链…」假警告；改 `attachLive = o.Attach && o.DumpPath is null` 门住三处。
  3. `--arch` 配 `--pid/--name` 与 `--attach` 配 `--dump` 原先静默忽略（收了参数不做事）：CLI 退 2 并说明、MCP `isError`。
- **C｜`--arch` 那句被推翻（只报不改，等 Law 裁）**：`DataTarget.LoadDump(path).DataReader.Architecture` 给得出（本机 4.8 x64 dump 实测 `X64`；minidump SystemInfo 流里本来就有）——旧写「dump 的位数 ClrMD 拿不到，只能由调用方告知」是错的。不给 `--arch` 能读通；**给错 `--arch` 反而被本工具自己的 `ArchitectureMatch=false` 拦成「位数不匹配」并退 4**。改判（`--arch` 改可省／可校验）的影响面见 `findings.md`〈位数与框架〉第一条；本轮未动契约、未动 launcher。
- **D｜造 dump 收成动作**：新增 `tools/make-dump.cs`（单文件 .NET 应用，`dotnet run tools\make-dump.cs -- <pid> <out.dmp>`，dbghelp `MiniDumpWriteDump` 全量；不走 comsvcs 因 ACL、不走 CoreCLR createdump 因不收 pid）；**不在 `.slnx` 里、不算工程**（产物仍 12）；实测造的 371 MB dump 可被工具读出 `editors 4`；说明写在文件头（ASCII）＋`test/README.md`。

### 验证表（net10 双靶 + 4.8 靶 + 4.8 dump）
| 项 | 结果 |
|---|---|
| 编译 | **12 产物、0 警告 0 错误** |
| 4.8 dump × net10 产物 | rc 0；`editors 4／forms 4／treeViews 1／unresolved 1`，与活体同数 |
| 4.8 dump × **net48** 产物 | rc 0；与 net10 产物逐字段比只差 5 处：`RunId`/`ElapsedMs`/`UiMs`/`UiaMs`/`Values.ElapsedMs`（全是耗时/run 级） |
| 同构 | SameCheck **314/314、差集 0/0、rc 0** |
| 缺文件／坏 dump | 各 rc 1（CLI 一句话、无堆栈）；MCP `isError` |
| `--pid … --arch` ／ `--dump … --attach` | 各 rc 2（CLI）／`isError`（MCP），文案说明该开关只在哪种目标形态下有意义 |
| `--dump <4.8 dump> --arch x86`（错位数） | 被自家拦成「位数不匹配」、rc 4、无托管层（见 C，待裁） |

### 未验 / 留给下一步
- `--arch` 改“可省／可校验”（C）等 Law 点头；本轮只写结论不动代码/契约/launcher。
- **x86 的 4.8 dump 本轮没重验**（x86 工具产物没起；x64 这一路已通）。
- 现网那份 4.8 dump（外来构建）仍要同构建 dac（D39 口径不变）。

# 2026-12-27（续 7）现网三发：`entries` 判据的键名写错了、未绑定列表框把条目数组的容量当条数（已修）

### 办了什么
- 应 Law 授权打现网三发（同一 x64 托管目标，`--values --ui --uia`，都 exit 0）：第一发撞出**未绑定的原生 ListBox/ComboBox**，第二、三发在同一画面上复采做 A/B。
- **`entries` 那条 Todo 的判据写错了键名**：`fields.entries` 这个键从来不存在，条目数组的槽位是 `listitems`。按实质判据它**命中了**（`fields.listitems=["_items","entries","items"]`，链 `itemsCollection→ListBox+ObjectCollection→ItemArray.entries`）。
- **抓到一条真缺陷**：未绑定原生列表框的条数**按 `entries` 数组长度报，那格是容量**。机制钉死——4.8 `ListBox+ItemArray` 是 `{int count; Entry[] entries; int version;}`，而 `Slot.ListSize` 只收 `_size`/`size` ⇒ `CountOf` 第二步落空、降到 `entries` 后第一步只会取数组长度。修法一行：候选名补 `count`，排在 `_size`/`size` 之后。
- 靶形收进 4.8 常驻靶 **⑤**：`listOwn` 加 130 条再删最前 100 条 ⇒ **真 30、容量 256**，两个数不同才抓得住（只放 7 条时数组刚好 7，靶就是假靶）。
- 现场源码交叉确认（仓库外，不进仓库）：那个列表框是"取回全部表名逐条 `Items.Add`"灌进去的，`BeginUpdate`＋bulk add 正是数组倍增扩容出 4096 那一格；同一画面上的下拉框是"每个已存连接一条"，工具报 5 条——**对的那一格也留下来了**。

### 验证表（跑法在 `test/README.md`）
| 项 | 结果 | 判据 ｜ 失效于：本轮工作区源码（`ClrLayout.cs`＋`DataSourceResolver.cs`）＋该版产物 |
|---|---|---|
| 4.8 靶 A/B（同一实例，没重启） | 过 | 改前报 **256**、改后报 **30**；`fields.listsize` 由 `(未命中)` 变 `["count"]`；其余四项期望（数据控件 1／编辑器 4／树 4 节点／窗体 4 关掉 3）一字不动 |
| net10 靶基线没被动 | 过 | 33/14/16、`TablesSeen 17`、`RowsSeen 34`、editors 7、树等式 5+1+2==8、三条回溯键等式全 True、`WithKey 15`、`DuplicatePaths/Ids 0/0`；`listsize` 回显仍只有 `_size`（modern 抢不到 `count`） |
| 现网 A/B（同一目标） | 过 | 4096 → **3522**；其余逐项相同（编辑器 46、数据控件 11、表 5、行 642、树 7090 节点、`WithKey 14／ViaHandle 11／DuplicateIds 6`） |
| 3522 这个数对不对 | 过（三路独立） | 同一发 UIA 树里那个 List 节点枚举出 **3523 个子节点＝1 滚动条＋3522 个 ListItem**；同进程另一棵数据库树里表节点类型也正好 3522 |
| 两前端同构 | 过 | **314/314、差集 0/0、rc=0**（键路径数没变——`listsize` 这个键本来就在，只是值从"未命中"变命中） |

### 留给下一步
- ⚠ 与另一路（`read-from-dump`）的时序对上了：它那轮活体 vs dump 对账跑在 12:07（我往 4.8 靶加 `listOwn`）之后、12:11（我补 `ListSize` 的 `count`）之前 ⇒ **它那"值层零不等"的结论不受影响**（两侧同错所以相等），但它当时看到的条数是 256，现在同一格两边都报 **30**（我随后自己起靶复跑它的 dump 那一刀验过，见下条）。
- ⚠ 两路并行的一条新坑：**另一路的在途编辑会把整解决方案编断**（这次是 `CaptureEngine.cs` 缺一行 using，报错看起来像全局回归）。⇒ 编不过先 `git status --porcelain` ＋ 看文件时间戳，分清是谁的笔，别按自己的改动去查。
- 现网这几发的采集件只在临时盘，**不进仓库**；`_meta.values.fields` 的键名一律 PascalCase，按文档里那些 camelCase 行文去取会取到空（本轮我又取空过一次）。
- ✅ **另一路的 #5 交付物由我独立复跑验实**（同一 4.8 靶实例：起靶 → `dotnet run tools\make-dump.cs -- <pid> out.dmp` 造 384 MB 全量 dump → `--dump … --arch x64 --values --ui --uia` 读通）：`Flavor Desktop/Framework`、`Dac=auto` 通；**活体与 dump 两侧都报 30 条、`fields.listsize=["count"]` 一致**，编辑器 4／数据控件 1／树 1／窗体 4（3 无句柄）逐项同数；dump 侧 `notApplicable=[win32.ui,uia.ui,gdi.handle]`、`unread=[values.pathCheck]`、`Ui`/`UiA`/`GdiObjects` **缺席而不是 0** ⇒ D47 这一路流到 dump 没有问题，`make-dump.cs` 也确实能用（R: 临时盘这边可写，它报"只读"是它自己那路的环境，不影响本机）。
- ⚠ **它交回来的报告里两处口径与磁盘不符**，已由我改掉：①"另在 README.md 登记 make-dump.cs"当时只落到 `test/README.md`，README 整份没动 ⇒ 现在 README〈快速开始〉补了 `dotnet run tools\make-dump.cs` 一行；②README〈路线图〉还写着"**崩溃转储对齐（进行中）**"，而 #5 已实测通过 ⇒ 改成"已通"并注明界面上那两层本来就不在 dump 里。另一处（"本轮给 4.8 靶补了属性袋 Name 与未绑定 ListBox，靶头 ⑥⑦"）**它自己重写续 6 时已经拿掉**——磁盘上靶头只有 ⑤、那条 `listOwn` 是我 12:07 加的，属性袋那几档 D46 建靶那天就在（靶头 ①），我没有再动它。

# 2026-12-27（续 8）D48：dump 的位数自己读——`--arch` 降成可省，顺带把 x86 dump 钉成一条死路

### 办了什么
- 按 Law 授权把另一路交回的 `--arch` 那案落地：**dump 的位数由工具自己从 minidump 头读**（`DataTarget.DataReader.Architecture`，按枚举名字比、不引那个类型），并给 `--arch` 换新语义——**给了就以它为准**，与文件头不一致时在 `Warnings` 里如实记一句（否掉我自己第一版"对不上就报错停下"：那条流记的是**写手视角**，WoW64 场景里人给的比头准，拦下报的一方是错的）。
- 这一步必须走在位数闸**之前**；不挪的话拿 32 位产物读 64 位 dump 会一路走到 dac 才炸，报成 `Could not find matching DAC`（看着像缺 dac，其实是拿错产物）——这条是实测出来的，不是推的。
- 顺带把另一路留的"x86 的 4.8 dump 本轮没重验"钉死：**64 位写手给 32 位进程造的 dump 读不动**。`--arch x86` 试过、`--dac` 指到 `Framework\` 那份 x86 dac 也试过，两边都 `CreateDacInstance 0x80131c30`（dac 自己也照那条头校验）；再试还撞出 `MiniDumpWriteDump` 报 `ERROR_PARTIAL_COPY(299)`。**唯一正路是同位数写手**：`dotnet run tools\make-dump.cs -a x86 -- <pid> <out>` 造同一进程的 dump，x86 产物**不给 `--arch` 直接读通**（`TargetBitness=x86`、`match=true`、9 条托管线程带真栈）。
- 为此给 `tools/make-dump.cs` 加了位数自检（`IsWow64Process`）：目标 32 位而写手 64 位时**先告警再照写**（不 abort——WinDbg 还读得动那种 dump，不替人决定丢文件），文件头注释同批补上机制。
- 位数闸与 dac 失败那两句提示各加一段 dump 专用口径，免得把人指到"换 x64 产物／补 64 位 dac"这种完全相反的方向上去。

### 验证表（跑法在 `test/README.md`；失效于：本轮工作区源码＋该版双位数产物）
| 项 | 结果 | 判据 |
|---|---|---|
| 整树编译 | 过 | **12 产物、0 警告 0 错误**（中途出过 CS8602/CS8604 各一发，是把 dump/活路拆成两个 `if` 后编译器不再追属性判空所致，用 `dt is null` 接力消掉，没用 `!` 抑制） |
| 不给 `--arch` 读 x64 dump | 过 | exit 0、`target=x64`、`match=true`、4 条线程；与给 `--arch x64` 那发同数 |
| 故意给错 `--arch x86` | 过 | exit 4 ＋ `Warnings` 里两句都在：先"按你给的 --arch 走，不是按 dump 头"，再位数闸那句（含重造指引） |
| 不给 `--arch` 读**同位数写手造的** x86 dump | 过 | exit 0、`target=x86`、`match=true`、9 线程带真栈、`dac=auto` |
| 坏头（64 位写手造的）x86 dump | 过（钉死是死路） | exit 1、`0x80131c30`；`--arch x86` 与 `--dac` 指对都不救 |
| `make-dump.cs` 自检 | 过 | 64 位写手打 32 位靶：先把 WARNING 打到 stderr，再照写 |
| 活目标没被动 | 过 | net10 靶 33/14/16、editors 7、`WithKey 15`、`ViaHandle 0`、`Duplicate 0/0`、树 5+1+2==8；4.8 靶 1/0/1、editors 4、树 3+0+1==4、条数 30 |
| 两前端同构 | 过 | SameCheck **314/314、差集 0/0、rc 0**（改的是文案与判位数，键路径没动） |

### 留给下一步
- 文档里凡写"`--arch` 可省"都带着"32 位目标要用同位数写手造 dump"这个前提；README、`test/README.md`、CLI 用法、MCP schema 与 `ServerInstructions`、`findings.md`〈位数与框架〉、块第 18/19 条都已同批改齐，别在任一处单独放宽。
- `--attach` 仍只在 net10 跑过（这一路没碰）。

### 顺带把两条挂账裁掉（Law 点头）
- **`uia-walk-subprocess` → `dormant`**，触发线写死在 `plan.md` `## Dormant`（该条已移出 Todo，不算未完项）：① 现网实录"worker 超时后仍不退出、host 必须重启才能继续采"；② 同一目标连续 2 次 UIA 超时后互斥闸一直关到重启。账已算清——省不了 provider 侧的单价，只买到"卡死也能杀"，而那种卡死目前没有现场证据。
- **`ui-portrait` 整份不做，只留 `editors[].windowThread` 一格**（D42 二次改判）。**我那句"控件↔线程只能从栈里的窗口过程帧推断"被另一路纠正**：`GetWindowThreadProcessId(hwnd)` 一次跨进程调用就给出窗口归属线程的 OS tid，直接对上 `Threads[].OsThreadId`；`Hwnd==0` 的沿 `_parent` 链找第一个有句柄的祖先再问一次——那是系统自己的账，不是推断。**教训：断言"只能靠推断"之前，先问一句"系统自己有没有记这笔"。**
- 开写前的两个前提已落进 `findings.md`〈待决问题〉：dump 档必须显式闸（dump 里 `Hwnd` 是真句柄数值，拿它问今天的系统会静默报错一个 tid），以及 tid 在 `Threads[]` 里对不上时要有自述计数。

# 2026-12-27（续 9）把 dormant 的触发线自己造了一遍：造不出来，所以它继续 dormant

### 为什么做这件事
`uia-walk-subprocess` 昨天关成 dormant，条件写的是"出现 worker 超时后不退出、host 必须重启才能继续采"的实录。Law 让开搞，那就先别造机制——**先造触发条件**：它要么把这一刀合法打开，要么当场证伪，两种结果都不白跑。

### 怎么造的（复跑配方，探针脚本在临时盘、随重启蒸发，所以配方记在这）
起 `CtlTarget.exe --slow-uia 600000`（每次 `WM_GETOBJECT` 睡 10 分钟，worker 必然卡在**第一次**跨进程调用上）→ 起 MCP host（换行分隔 JSON-RPC：`initialize` → `notifications/initialized` → `tools/call capture {pid,uia:true}`）→ 第一发等它 60 s 超时 → 之后每 10 s 发一发，**每发只等 2 s**：被拒是 0 s，2 s 内没回帧就说明这发被闸收下了。同时把 host 的 stderr 落盘——worker 收手那句是关键观察对象。

### 实测
| 探针 | 采集超时 | worker 收手 | 闸放开 | 之后 |
|---|---|---|---|---|
| probe1 | +60.4 s（`partialWindows`） | 被我提前杀靶，作废 | — | — |
| probe2 | +60.3 s | **+120.1 s**，日志明写"用时 120138 ms 后收手"、已走 0 节点 | +120.3 s | 放闸后的那一段探针写糙了（重叠发），恢复由 probe3 补完 |
| probe3 | +60.5 s（一个顶层都没采完 ⇒ 退化记 `unread: uia.ui`） | **+120.1 s**（120132 ms） | **+120.1 s**；试探 6（+122.5 s）被收下 | 那发同样 60 s 超时后正常返回；再下一发继续走"拒→收手→放"循环 |

⇒ **触发线① 不成立**：在能构造的最狠形状下，worker 总寿命约 **120.1 s** 后自收手——采集 60 s 超时后，卡住的在途调用约再 60 s 返回（**为什么恰在这个点返回，机制未查**），**host 不重启即自愈**；闸最长关着 ≈ **120 s**（实测 +120.1／+120.3 s），期间新发立即被拒、不排队、不叠 worker。

### 结论与边界
- `uia-walk-subprocess` **继续 dormant**，而且现在有数撑着，不再是"算过一笔账"：它要治的那种"永不回"，我用最狠的可造形状没造出来。
- ⚠ **不外推**：形状是 `Thread.Sleep` 睡在 WndProc 里，"在途调用会自己回"正是它的前提；provider 死锁在内核对象、或被 RPC 层挂住时是不是同一档没测过。真出现那种现场，再开这一刀。
- 顺带销一条口径：`findings.md`〈三条采集路〉原来写"provider 卡死时仍然拦不住"，措辞过重，已就地改成"拦不住 ≠ 无限期"并挂上这两个数（旧措辞进括注）。
- 我这边起的靶与 host 都已停；临时件（三份探针脚本与其日志）留在临时盘，不进仓库。

# 2026-12-27（续 10）把"请重启 host"这句过头的话从六处文案里拿掉

### 办了什么
续 9 的实测摆在那儿，用户可见的文案却还在说反话——第 61 秒就劝人重启 host。统一成一句：**worker 约 120 s 自退、这期间新发被拒而不排队、不用重启前端；超过约 2 分钟仍不放行再重启。**落点六处：`UiaWalker.cs` 超时 `Warnings` 两句（**进结果 JSON**）、Core 抛的 `InvalidOperationException` 一句、`CaptureTool` 的 `ServerInstructions` 与 host 拒收 `Fail` 各一句、CLI `WaitPreviousUiaDrain` 的"等满 30 s"一句。顺带在 CLI 那段注释里写明白 **30 s 上限短于 ~120 s 自愈是有意的**（不让 watch 陪等），并在 `plan.md` 的 D44 与阻塞清单各留一行——不然下一个人一定当 bug 修。
另一路对（续 9）的两处数字/机制修正成立，已收进工作区：worker 两发自报 **120138／120132 ms**、试探被收下在 **+122.5 s**（我原来写的 "+112 s" 是没读日志的推断）；"在途调用约 60 s 带回失败／≈60 s 在途上限"是我给没查的东西起了名字，改成"总寿命约 120.1 s，为什么恰在这点返回未查证，不当已证上限"。

### 验证表（失效于：本轮工作区源码＋该版产物）
| 项 | 结果 | 判据 |
|---|---|---|
| 整树编译 | 过 | 12 产物、**0 警告 0 错误** |
| 新文案真到了用户眼前（`Warnings`） | 过 | 慢靶 `--slow-uia 600000` 一发 `--watch 1 --watch-count 2`：结果里那句已是新口径，同一发还带出"已采完 2 个顶层窗口／143 节点"的部分树 |
| 新文案真到了用户眼前（CLI 告警） | 过 | 第二拍前 `等满 30 s …（30 s 是本刀的等待上限，比 worker 的自愈时间短…不必当成 provider 卡死）`，rc 仍 **1**（D44 语义没动） |
| 两前端同构 | 过 | 连跑两次 **314/314、差集 0/0、rc=0** |
| SameCheck 一次偶发崩栈 | 未过（既有毛病，只记不修） | 第一次跑时 `hidden` 那一发撞上 host 的"上一发 capture 还在跑"，检查件拿拒收文案去 `JsonDocument.Parse` 抛 `0xE4`；重跑两次都好 ⇒ 缓解是起靶后多等几秒 |

# 2026-12-27（续 11）D42 剩的那一格落地：`editors[].windowThread`（窗口归属线程）

### 办了什么
Law 说开工，`ui-portrait` 就按 D42 缩到只剩的这一格做完：`Win32Ui.WindowThreadId`（`GetWindowThreadProcessId` 一跳，去重后一个窗口只问一次）→ `ValueReader.FillWindowThreads`（排序前填，tid 也是出网字段）→ `editors[].windowThread` ＋ `_meta.values.windowThreadViaAncestor`／`windowThreadUnmatched` 两个计数。**问哪个句柄**在收集时就定（自己没有就沿 `_parent` 找第一个有句柄的祖先；`HandleOf` 返回 null＝连问谁都定不了，一律不问）。dump 档**整档闸掉**并 `_meta.notApplicable.Add("values.windowThread")`——这是开写前那条硬前提，实测也证了它不是多虑：dump 里 4 条编辑器的 `Hwnd` 全是真句柄数值。排序键紧跟 `Hwnd` 补一级（D43 同一条纪律）。契约加键**不跳号**（未发布、无旧消费方）。形状落在 `findings.md`〈控件的值〉最后那条，两个硬前提就此从〈待决问题〉摘掉。

### 验证表（失效于：本轮工作区源码＋该版 12 产物）
| 项 | 结果 | 判据 |
|---|---|---|
| 整树编译 | 过 | 12 产物、0 警告 0 错误 |
| net10 靶（默认实例） | 过 | 7 条编辑器 `windowThread` **全等于同一个 tid**，且该 tid 在 `threads[]` 里栈顶是 `PInvoke.WaitMessage`＝消息泵线程（**ClrMD 的栈独立对上**）；`viaAncestor 0／unmatched 0` |
| 4.8 活靶（`CtlTarget48`） | 过 | 4 条同样全等于同一 tid，栈顶 `UnsafeNativeMethods.WaitMessage`；`net10` 与 `net48` 两份产物打同一实例，这一格**逐条相同** |
| 态③（整条父链没句柄） | 过 | `--many 2050`：`editorsNoHandle 2050` ⇒ 2000 条报出的全缺席，两个计数 0/0 自洽 |
| dump 档闸门 | 过 | 同一 4.8 靶造的 dump：4 条 `Hwnd` 是真句柄数值而 `windowThread` **一个都没出**、两计数缺席、`notApplicable` 四项含 `values.windowThread`；**计数**与活体同（editors 4／treeViews 1／forms 4／closedButAliveTopForms 3／unresolved 1）。（旧：当时写的是"其余读数与活体同"——同日（续 12）给 dump 的标题也加闸后，`forms[].Text` 与 `path` 顶段已不再与活体同，那句旧读法等于赌句柄还没被回收） |
| 两发值层逐字节等（加键后重验） | 过 | 默认靶与 `--many 2050`（2000 条截断）各两发，去 RunId＋耗时字段后等 |
| 两前端同构 | 过 | 连跑 **317/317、差集 0/0、rc=0**（314→317＝`Editors[].WindowThread` ＋ 两计数；数法没动） |
| 借祖先句柄那条分支 | 未过（**靶上不可达**） | 现有靶形里没句柄的控件往上走到头也没句柄 ⇒ 按 D17 先例只留分支、标未验，不为它造靶形 |

跑法：`test/README.md`（靶头 net10 **⑲**、4.8 靶期望段），造 dump 用 `dotnet run tools/make-dump.cs -- <pid> <out>`（Git Bash 里要写正斜杠路径，反斜杠那条 `dotnet run` 找不到项目）。

# 2026-12-27（续 12）windowThread 复核：dump 的标题也闸掉、归线程加目标 pid 校验、三条过期注记清掉

### 复核了什么（claudecode 的 windowThread 落盘）
- 逐行读过 `Win32Ui.WindowThreadId`／`ValueReader.FillWindowThreads`／`AncestorHandleOf`／排序键插入点／两个 `int?` 自述计数／dump `notApplicable`：形状与 `findings.md`〈控件的值〉那条一致，排序在填充之后、截断之前，`viaAncestor`/`unmatched` 在 dump 下缺席而不是 0。
- 独立复跑（net10 默认＋隐藏＋4.8 靶同一版源码）：**12 产物 0 警告 0 错误**；net10 7、hidden 8、4.8 4 条编辑器各自 `WindowThread` 唯一、且该 tid 在 `threads[]` 里栈顶是 `WaitMessage` 一带（`PInvoke.WaitMessage`／`UnsafeNativeMethods.WaitMessage`）；`viaAncestor 0／unmatched 0`；**SameCheck 317/317、差集 0/0、rc=0**；4.8 dump 上 `WindowThread` 缺席、两计数缺席、`notApplicable` 4 项含 `values.windowThread`。

### 复核补的三处（同一类"快照里的句柄值 ≠ 今天的系统对象"）
1. **dump 标题闸（真缺陷，补）**：`ValueReader.TitleOf` 在 dump 档仍对 dump 里的句柄调 `Win32Ui.WindowTitle`（`forms[].Text`／`path` 顶段／`ownerTitle` 三处都走它）——与 windowThread 同一族：同句柄值今天可能被回收给别的窗口。改成带 `live` 标志（`o.DumpPath is null`）：dump 下**不碰系统侧**，只认托管 `text` 字段；活体行为不变。实测后果（4.8 dump）：带句柄主窗 `Text` 缺席、`path` 顶段退 `ctlTargetForm48`（Name），已关／未显示窗体仍从 `text` 报得出（`关掉的窗·晚`／`没显示过的窗`）；net10 dump 带句柄窗体本来 `_text` 是空壳、更无标题可报。**停靶后重读两份 dump 与靶活着时逐字段相同**（归一化 RunId/耗时之后）⇒ dump 读取不再依赖活系统。
   - 顺带把（续 6）那条"Forms 4 条含 Text 与 Hwnd 与活体等"标了失效：加闸后这正是不再等的那一格（旧读法等于赌"句柄还没被回收"）。
2. **归线程加目标 pid 校验**：`GetWindowThreadProcessId` 的 `out pid` 原先丢掉；句柄值被回收给别的进程时会报回一个毫不相干却看着正常的 tid（只会进 `unmatched` 计数，数值仍然错）。改成 `WindowThreadId(hwnd, expectedPid)`，`out pid != 目标 pid` ⇒ 当问不出来（字段缺席）；`FillWindowThreads` 传 `r.ProcessId`（>0 时）。不改变任何正常目标的上数，靶实测 `unmatched` 仍 0。
3. **三条过期注记**：`ValueReader` 的 `todo(claude): read-binding-member`、`ClrLayout` 的"袋里的 Name 这条没做"（都已被 D33／D40 推翻）；net10 靶头 editors 排序简写改成十一级全键（D43）。

### 验证表（失效于：本轮工作区源码＋该版 12 产物）
| 项 | 结果 | 判据 |
|---|---|---|
| 整树编译 | 过 | 12 产物、0 警告 0 错误 |
| 活体 windowThread（复跑） | 过 | net10 7／8 与 4.8 4 条各唯一 tid；栈顶 `WaitMessage`；`viaAncestor 0／unmatched 0` |
| 两前端同构 | 过 | **317/317、差集 0/0、rc=0** |
| dump 标题闸 | 过 | 同靶 4.8／net10 各造一份 dump：活着读与**停靶后**读归一化逐字段相同；4.8 dump `关掉的窗·晚`／`没显示过的窗` 仍在、带句柄主窗 `Text` 缺席、`path` 顶段 `ctlTargetForm48`；`windowThread` 全缺席＋`notApplicable` 4 项 |
| `--arch` 误配/无 arch 的 dump | 过（沿用） | `--arch x86` 配 x64 dump 仍按位数不匹配置退 4；不给 `--arch` 能读通 |
| 借祖先句柄分支 | 未验（沿用） | 无靶形可触发（D17 先例）；未改 |

# 2026-12-27（续 13）把"4.8 关掉不一定报得出标题"查到机制（Law 点的第 2 件）

### 为什么做
续 12 给 dump 的标题加闸后带出一条硬后果：**dump 里凡是当时活着的窗体，标题都会消失**。而"4.8 的 `text` 字段什么时候有东西"这条此前只钉了现象、写明机制没查——不查清就没法判断"标题缺席"在现网 dump 上是预期还是回归。

### 怎么做的
一次性 ClrMD 探针读**活体**靶的字段（`rt.Heap.EnumerateObjects()` → 按类型名含 `Forms.Form` 过滤 → `GetFieldByName("text"/"_text").ReadString(地址, false)`，另把三代句柄读出来做对照；复写就这两步，所以**没收进 `test/`**——要留的判据已经在 4.8 靶头，探针只是这一次的工具）。出处取 `dotnet/winforms` 的 `Control.cs`（`dotnet/referencesource` 在 GitHub 已 404，4.8 那份权威源码拿不到，这一点写进结论里）。

### 实测与源码对上四条
| 状态 | 活体字段（探针） | 源码位置 |
|---|---|---|
| 带活句柄的主窗 | **`<null>`**（4.8 与 net10 两档都是） | `WmCreate`：非 `CacheText` 样式的控件建句柄时 `_text = null` ⇒ **标题只在窗口里** |
| 从没显示过 | `"没显示过的窗"` | `WindowText` setter 的"没窗口可写"分支把值留在字段 |
| 泵起来之后 Show/Close | `"关掉的窗·晚"` | `DestroyHandle`：`!GetAnyDisposingInHierarchy()` 时 `_text = Text` 搬回 |
| 泵起来之前 Show/Close | **`<null>`** | **这一格没证到**（守卫条件能解释搬/不搬，但解释不了"泵未起 ⇒ 不搬"） |

顺带把块里那句"modern 的 `_text` 是空壳"也解释了：句柄没了以后 `Text` 读的就是 `_text ?? ""` 自己，搬回等于空写回空 ⇒ 空壳是**自锁**，不是字段不存在。`Label`/`Button` 都没设 `ControlStyles.CacheText`，所以"有活句柄 ⇒ 字段空"对普通控件普遍成立。

### 对工具的两条结论
1. 活体路径"先 `GetWindowText`、再退托管字段"的顺序**不是偏好而是必须**——带句柄的窗体字段本来就是空的。
2. dump 档 `TitleOf` 加闸后**带句柄窗体标题注定缺席**，这是第 1 条的必然结果 ⇒ 现网拿 dump 查"关了还活着"时，`forms[].Text`／`path` 顶段大面积退化成 Name／类型全名要读成**预期**；判"关了没走掉"仍只看 `Hwnd==0` ＋ `--referrers`（口径不变）。

### 改了什么
`findings.md`〈窗体归属与标题〉那条由"机制没查"就地改成上面四条＋未证那一格（旧值进括注）；`CtlTarget48` 靶头同处补机制与"别拿四条给未证那格补因果"；本轮另修两处口径残留注释（`ValueReader.cs:706` `PathOf` 与 `forms[].Text` 调用点的注释没跟上 dump 只认托管字段这件事——这类注释会被 IDE Hover 读出去）。验证：`-t:Rebuild` 全量 **12 产物、0 警告 0 错误**（只动注释与文档，无逻辑改动）。

# 2026-12-27（续 14）四条未验分支逐条验（Law 点名）

### 结论：三条验穿、一条只能证一半，另外撞到一个新后果
| 条 | 结果 | 判据（跑法见 `test/README.md`） |
|---|---|---|
| `--attach` 打真 4.8 活进程 | **过** | 同一实例三发：snapshot／attach×net10 产物／attach×net48 产物 ⇒ 计数无一项差，值层四根（editors／tables／forms／treeViews／unresolved）**逐字段等**（含句柄与树文本），attach 两发之间也逐格等；唯一差别是 `Mode` ＋ 那句"attach 模式没停住目标"自述 |
| 借最近有句柄的祖先问归属线程 | **过（两档都造出靶形）** | 新增默认关开关 `--dropped-handle`（两档靶各一个）：派生类自己 `DestroyHandle()`、每 300 ms 拆一次。net10 靶 editors 7→8、4.8 靶 4→5，两档都 `windowThreadViaAncestor 1`／`windowThreadUnmatched 0`，且那条 `hwnd=0` 的 tid 与同发其余条目**相同**（承载它的就是主窗）。默认档一个数都不动（33/14/16、树 5+1+2==8、等式闭合）；期望进 net10 靶头 **⑳** 与 4.8 靶头 **⑥** |
| `--uia-trim-offscreen`"一棵没裁"那句 | **过** | 新增默认关开关 `--empty-list`（4.8 靶 ⑦）：清空那个 30 条列表 ⇒ UIA 里屏外节点 **0**（默认那 15 个全是 `行115…行129` 的 ListItem）；开裁剪那句走"**这一发没有节点命中「自身屏外」，形状与不开裁剪时相同**"，开与不开节点数都是 15、`ChildrenTrimmed` 0 条 |
| 多域 AppDomain（D40 按域取 key） | **只能证一半** | 新增默认关开关 `--twodomain`（4.8 靶 ⑧）：第二域一条不 Show 的窗体＋两条假编辑器 ⇒ editors 6／forms 5／closed 4，第二域那条设 Name 的 `path` 段名出真名 `editInD2`、绑列那条 `bindingMember=CODE`／`bindingPath=""`、`bindingBagsUnread 0`。**证到的是**：两域各一份类型副本（`PropertyStore` 两个方法表地址）＋跨域不串不炸读得通。**证不到**："两域号码不同时的行为"——同机两域同一版 WinForms，`PropName` 号码由声明顺序决定必然相同，做不出不同 |

### 撞上的一条新后果（未处理，等裁定）
⑦ 的第一发正好赶上靶窗被最小化（Win32 回读该窗口矩形 `-32000,-32000`）：那一发里**每个**节点 `IsOffscreen=true`，开着裁剪就在**根窗口上**把整棵树裁光——**51 节点 → 1 节点**、`trimmed 1`。比 README 写的"可能误裁看得见的子树"更狠：**开着裁剪＋目标最小化 ≈ 采不到树**。改法是把这句并进 `Warnings` 的裁剪自述，但那句是进结果 JSON 的契约文本（靶头 ⑱ 与两份 README 都引它），所以先只记进 `findings.md`，等点头再动文案。

### 我自己在这轮里错的两处（都记下来）
- 第一次比对 attach 与 snapshot 我脚本报"值层读数不等"，查下去是**我过滤键时漏掉了 `Mode`**（一侧滤了一侧没滤）⇒ 结论反了；重算后是"计数无一项差＋值层逐字段等"。
- `--empty-list` 的第一发我差点把"节点从 51 掉到 15"当成开关的副作用，实际是**窗口被最小化**（⑮ 那条成因）⇒ 量之前先回读矩形/最小化态，别拿进程状态当被测方的行为。

### 收工账
全量 `-t:Rebuild` **12 产物、0 警告 0 错误**；`SameCheck` **317/317、差集 0/0、rc=0**（三个开关都默认关，矩阵不该动，也确实没动）；靶全部按 PID 停净（含锁住 exe 导致 MSB3021/3027 那一发——按老规矩那不是代码错）。一次性探针（读活体字段、按域读 key 号码）留在临时盘不进仓库，复写配方在（续 13）与本节。

# 2026-12-27（续 15）最小化 × 屏外裁剪：改采集（顶层豁免），不改了就只改文案那条路被否掉

### 裁定与落点
Law 选"改采集"：根窗口**自身**报屏外时那一棵**整棵不裁**。另一路复核给的方案里那句"**`trimOffscreen` 不下发**"是这刀的要点——**只豁免根自己不够**：最小化时每个子节点也各自报屏外，挨个又都成了裁剪点，回来的只是"根＋一层"的扁平形状，跟全量差着一整棵。落点四处（不是估的"Build 一处约 10 行"）：`Build` 一处（`topOffscreenWindow`／`trimHere`，递归把 `trimHere` 传下去）＋ `UiaStats.OffscreenTopWindows` ＋ `TrimTail` 第三分支 ＋ **`TrimTail` 的两个调用点**（正常收尾与超时部分树各一处——只改前者的话超时那一发会说出"这一发没有节点命中自身屏外"那种假话）。

### 验证矩阵（失效于：本轮工作区源码＋该版 12 产物；跑法：`test/README.md` ＋ 4.8 靶头 **⑨**，最小化用手工 `ShowWindow(SW_MINIMIZE)`＋回读 `IsIconic`，按 D5 不加靶形）
| 靶／状态 | 开关 | 结果 | 判读 |
|---|---|---|---|
| net10 正常 | 关／开 | 142 → 124 节点、裁 35、无第三分支 | **与改前一字不差** |
| net10 最小化 | 开 | 62 节点、裁 12、**无**第三分支 | 它的根在最小化时**不报**屏外（走 ⑮ 的结构漏接）⇒ 不该出现豁免，也确实没出现，不误伤 |
| 4.8 正常 | 开 | 52 节点、屏外 15、裁 15、无第三分支 | 与改前一致（那 15 个是 `行115…行129` 的 ListItem） |
| **4.8 最小化** | 开 | **51 节点、`ChildrenTrimmed 0`、第三分支点名"1 个顶层窗口…整棵没裁"** | **改之前是 1 节点** ⇒ 这一格修好了 |
| 4.8 还原后 | 关 | 52 节点、屏外 15 | 状态可逆，不是靶坏了 |
| SameCheck | — | rc=0、差集 0/0（键路径仍 317） | `Warnings` 是文本、不新增键路径 ✓ |

### 我自己在这轮里第二次差点被自己的脚本带偏
第一次读 4.8 我打出"正常＋开裁剪 ⇒ 一棵没裁"，差点当成豁免把正常档也误伤了的回归——实际是**我脚本里那一发根本没带 `--uia-trim-offscreen`**（标签写错）。补跑带开关的那发才是 52/15/裁 15。⇒ 同一轮里连着两次"探针自己的错被当成被测方的行为"（前一次是 attach 比对漏滤 `Mode`）：**读自己写的表之前，先把开关与标签逐项对上**。

### 顺带一条环境账（记进阻塞清单）
这一刀编译时撞了 `MSB6006 csc.exe 已退出，代码为 5` ×两档，`-p:UseSharedCompilation=false` 单独加没用；`-nodeReuse:false -m:1 -p:UseSharedCompilation=false` 就过了。`tasklist` 当时挂着 12 个 MSBuild.exe 节点——**两路并行构建会把 Roslyn 编译器搞成连不上服务器**，那不是代码错，别去查自己的语法。
