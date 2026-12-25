# test/ — 靶进程与元工具（**不是交付物**，也别当测试套件）

这里的东西让"改完工具能不能自证没坏"这件事**不依赖任何生产进程**：靶子的答案写死在源码注释里，工具打出来对不上就是工具错。三个都进了 `AttnSoft.WinShutter.slnx`，`dotnet build -c Release` 一起编，防它们烂掉。

| 目录 | 干什么 | 跑法（仓库根） |
|---|---|---|
| `ThreadTarget/` | 造出「等锁 / 永久等待 / 深调用栈」三种线程形态 | `./test/ThreadTarget/bin/Release/net10.0/ThreadTarget.exe &` 起来后 `./src/WinShutter.Cli/bin/Release/net10.0-windows/WinShutter.exe --pid <pid>` |
| `CtlTarget/` | **假数据**的 WinForms 控件靶：装箱 `DateTime`、装箱 `int`、只有站点名没设 `Name` 的控件、空值各一个；另有一张 `DataGridView` + `DataTable` 的假网格（3 行 × 6 列：decimal 尾零、DateTime、bool、DBNull，还有一列 Guid 故意留成"不会解"）与两张**没有网格指向**的表。期望输出写死在 `Program.cs` 头注释，值全固定（不许 `Guid.NewGuid()`——两发逐帧比对是回归判据） | 起 `./test/CtlTarget/bin/Release/net10.0-windows/CtlTarget.exe`（记下它打的 pid）→ `./src/WinShutter.Cli/bin/Release/net10.0-windows/WinShutter.exe --pid <pid> --values --ui --uia`；字段名核对用 `./test/FieldProbe/bin/Release/net10.0/FieldProbe.exe <pid> FakeEdit`；另覆盖通用数据源的六种形状：DataView（带 RowFilter＋Sort，行数必须是 DataTable 全量）、DataSet 命中 DataMember、空 DataMember 取 Tables[0]、DataMember 写错（进 gridNotes 并摊出现有表名）、`List<T>` 与 `BindingList<T>`（objectList，报条数不报 0 行）；期望同样写死在头注释。另覆盖原生 `TreeView`（2026-12-25 接入）：`treeNative` 3 顶层其中一个带 2 子、`treeEmpty` 空树、还有一个 `new` 出来没 `Add` 的游离节点；期望走 `_meta.values.treeViews`（**不是** `tables`/`gridNotes`），判据等式 `sum(NodesOnHeap)+TreeNodesUnowned+TreeNodesInternal == TreeNodesSeen` = `5+1+2==8`——**现代档每棵树底下垫一个普通 `TreeNode` 当虚拟根，按 `TreeView._root` 的地址认，按类型名筛不掉**。⚠ 回溯键在靶上钉的是**等式**不是单个数：`comboPath` 那个无站点运行时控件**确实会**掉出 ControlView 树（实测 `Anchored 11 + ViaHandle 1` 与 `12 + 0` 两种状态都出现过），但**为什么掉没定住**——旧归因"前台/可见性"已被 A/B 实验否掉（同一实例连采 6 发全掉、另一实例 14 发全不掉、拿第二个实例挡在前面反而 8/8 不掉），见 `doc/active/findings.md`〈待决问题〉与待办 `uia-dropout-cause`，详见靶头注释 ⑦。
  验截断确定性加起 `CtlTarget.exe --many 2050`（期望 editors 恰 2000、editorValuesSeen=2054、两发序列全等）；验反查引用链跑 `WinShutter.exe --pid <pid> --referrers Ghost`（期望**一正一反**：`GhostHeldForm` 出链、末两跳是 `字段 _items` → `数组元素 +0x..`；`GhostFreeForm` 0 条链且 `rootsSwept=true`——反面那条靠 `GhostDropper.Free()` 的 `NoInlining` 才成立，去掉就会被内联成有根；另有一组"名字也算匹配但不是本体"的形状：6 个 `GhostHeldForm+Nest` ＋ 1 个闭包显示类，都比本体先创建、地址更低，期望 `targets[0]` 是本体且**有链**、那个地址更低的 Nest 反而排在本体之后、`nestedSeen=11`（含 `compilerGeneratedSeen=1`）——它专治"截断名额被嵌套类型占满、本体被报成没根"；链的 `hops` 只列对象之间的边，所以 `List<GhostHeldForm+Nest>` 会被栈槽直接持有而报 **0 跳**（合法，别当截断），数组目标 `GhostHeldForm+Nest[]` **不报 `size`**（运行时那档尺寸不可信）。2026-12-24 实测：本体 3 条链、跳数分布 `[6,7,14]`，`GhostFreeForm` 0 链且 `rootsSwept=true`） |
| `FieldProbe/` | 元工具：把活进程里某类型的**真实实例字段清单**沿基类链打出来 | `./test/FieldProbe/bin/Release/net10.0/FieldProbe.exe <pid> <类型名子串> [类型上限=5]` |

`FieldProbe` 为什么单独存在：读私有字段前先用它钉名字，别凭记忆猜。取错字段名是**静默失败**（整批数据丢掉、不报错，结果看着像"这进程里没有这东西"），而跨框架名字还会变（.NET Framework 与 modern .NET 的 BCL 私有字段不同名，WinForms 的句柄布局在 Core 8 又变一次）。实测本机 .NET 10 靶：`Control` 侧是 `_window`，`Control+ControlNativeWindow` 里是 `<HWND>k__BackingField:Windows.Win32.Foundation.HWND`。

三个注意点：

- **位数**：探针与靶进程的位数必须一致，不匹配时 `FieldProbe` 会直接告诉你该 `dotnet publish -r win-x86` 还是 `win-x64`。
- **挂起**：`FieldProbe` 与 WinShutter 默认都走快照模式，挂起目标几十至几百毫秒。
- **收尾**：停靶不用 kill——在靶的 exe 同目录放一个 `stop.flag`（`test/ThreadTarget/bin/Release/net10.0/`、`test/CtlTarget/bin/Release/net10.0-windows/`），靶自己退出；控件靶也可以直接关窗口。判据是**哨兵的写入时间晚于该进程启动**、且文件不删：这样一次写入放倒当时所有活实例，而上一轮遗留的旧 flag 对新起的实例无效（若改成"见到就删"，一个 flag 只能放倒第一个轮询到的进程，实测过）。

## 真进程的采集件不放这儿

从真实业务进程采到的 JSON 含用户名、账号、业务数据与绝对路径，**不要提交进仓库**——工具不做掩码，所以这道防线只在"写文件"这一环：仓库内一律用 `CtlTarget` 这种答案已知的假数据靶做回归，现场采集件留在本机。
