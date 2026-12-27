// CtlTarget48 —— .NET Framework 4.8 常驻靶（**不是交付物**，别当测试套件）。
//
// 它只为一件事存在：让 4.8 那几档读法有一个不靠"现网正好开着才能验"的回归靶。
// 2026-12-27 之前这些全只有现网证据（现网一关就没，而现网采集件也不该拿来当常驻判据）：
//   ① 属性袋按 key 对号读 `Control.Name`（D40）：4.8 的 key 静态字段叫 **PropName**，
//      袋是 `Control.propertyStore`（内联结构）→ `objEntries`（`ObjectEntry.Key:Int16` ＋ `Value1:Object`）。
//      modern 靶给不了这一档（它走 `_values`→`_entries`→`Value._object`）。
//   ② 关掉、句柄已销毁的窗体的标题：4.8 的托管存文字段 `text` 该兑现（modern 的 `_text` 是空壳）。
//      三种生命周期各摆一条（早关／晚关／从没显示），让"什么时候还读得出"这件事本身有答案。
//   ③ 原生 `TreeView` 在 4.8 的字段档与顶层判据（`root`／`parent`／`text`，顶层按 `parent==0`，
//      与 modern 的 `parent==_root` 不同档——这条错位 2026-12-26 在现网咬过一整批派生节点）。
//   ④ 存值字段这一档（`fEditValue`）：编辑器判据就是"类型链上有它"，普通 BCL `TextBox` **没有**、
//      所以不进 `editors`（这不是缺陷，是判据）；假类 `FakeEdit` 补上它才成编辑器——与 modern 靶同一手法。
//   ⑤ 未绑定列表框的**条数**：4.8 的 `ListBox+ItemArray` 计数在 `count`、`entries` 是**容量**数组。
//      这一格 2026-12-27 之前只能靠现网证据（真 3522 被报成 4096），现在靶上自己就能揭穿。
//
// 期望（跑法见 `test/README.md`；条数按下"实测"那几行核）：
//   `fields.bagnamekey=["PropName"]`、`ctlbag=["propertyStore"]`、`bagobjentries=["objEntries"]`、
//     `bagobjkey=["Key"]`、`bagobjvalue=["Value1"]`、`editvalue=["fEditValue"]`、`ctltext=["text"]`；
//     `bagvalues`／`bagdictcount`／`bagdictentry*`／`bagvalueobject` 是 modern 专有的，在 4.8 **必须 `(未命中)`**；
//     `ctlname` 仍 `(未命中)`（明面 Name 字段两档都没有，真名走袋）。
//   编辑器 4 条，`editors[].path` 的末段依次
//     `editNamed`、`editNamed2`、`editSited`、`FakeEdit`（实测段名，最后那条就是类型全名——类在全局命名空间下）
//     ↑ **前两条没有站点**（只有代码里的变量名），段名只可能来自属性袋 ⇒ ① 的当场证据；
//       第三条走站点名（钉"站点 → 袋 Name"的先后，它自己没设 Name）；最后一条没设 Name ⇒ 退类型全名，
//       **别读成"解袋失败"**，它本来就没名字。
//   四条编辑器的值各是一档：`甲`（string）／`null`（确认空）／`3000.50`（decimal **尾零要保持**）／
//     `2026-12-27 08:30:00`（DateTime，按固定区域性解析写死）；没设 Name 那条的 UIA AutomationId 是**数字**
//     （拿 HWND 顶的，`IsRealName=false`），不是"真名读错了"。
//   树 1 棵：`TopLevelNodes 2`、节点账 `4 ＝ 堆上 3 ＋ 无主 0 ＋ 内部虚拟根 1`、`texts` 三条非空（空文本排最后）。
//   未绑定的原生 ListBox（`listOwn`）：进 `unresolved[]`／`gridNotes` 的 objectList，**条数必须报 30**
//     （130 条加进去、再删掉最前 100 条）。报出 256 就是没走 `ItemArray.count`、把 `entries` 的容量当了条数
//     ——这一格 2026-12-27 在现网就是这么多报的，靶头是它唯一的常驻判据。
//     另有两条不依赖 `count` 字段的交叉判据（同一发 `--values --ui --uia` 里核）：UIA 那个 `listOwn` 节点
//     `ChildCount 31 ＝ 1 滚动条 ＋ 30 个 ListItem`（名字从 `行100` 到 `行129`），Win32 树里它是 `LISTBOX#5`。
//   `forms` 4 条里三条 `Hwnd==0`（`closedButAliveTopForms=3`），**标题不是三条都能报**（2026-12-27 实测、两发逐字节等）：
//     `关掉的窗·晚`（消息泵起来之后 Show/Close）**报得出**、`没显示过的窗` **报得出**、
//     `关掉的窗·早`（泵起来之前就 Show/Close）**报不出**（字段已空 ⇒ 报成字段缺席，不报空串）。
//     ⚠ 机制 2026-12-27 已对上（探针读**活体**字段 ＋ `dotnet/winforms` 源码，四条规律写在 `findings.md`〈窗体归属与标题〉）：
//       窗口一建起来标题就交出去、托管字段清空 ⇒ **带活句柄的窗体字段必空**（本靶主窗活体实测 `text=<null>`，所以 dump 上
//       它注定没标题）；句柄销毁时才按"不在 Dispose 链中"把标题搬回字段 ⇒ 晚关那条读得出、早关那条读不回。
//       ⚠ 但**"泵未起时为什么不搬回"这一格仍未证**（4.8 权威参考源 GitHub 已取不到），别拿上面四条给它补因果。
//       它顺带钉住一句要紧的读法：`closedButAliveTopForms` 是**个数**，与"几个报得出标题"不同域，别互相对。
//   窗口归属线程 `editors[].windowThread`（D42 缩到只剩的这一格）：4 条编辑器**全等于同一个 tid**，而那个 tid 在
//     `threads[]` 里的栈顶是 `UnsafeNativeMethods.WaitMessage` ⇒ 消息泵线程（tid 每次起靶都不同，别写死）。
//     `_meta.values.windowThreadViaAncestor`／`windowThreadUnmatched` 都是 **0**；`net10` 与 `net48` 两份产物
//     打同一实例，这一格逐条相同。
//   ⚠ 用本靶造的 dump 上**这一档整档消失**（2026-12-27 实测）：4 条编辑器的 `Hwnd` 在 dump 里**仍是非零的真句柄数值**
//     （每次起靶都不同，别写死），不设闸就会拿它去问今天的系统、安静报回一个毫不相干的 tid。⇒ `--dump <本靶的 dmp> --values`
//     期望 `editors[].windowThread` 一律缺席、两个计数也缺席，而 `_meta.notApplicable` 里**多出 `values.windowThread`**
//     （共 4 项），其余值层读数与活体同（editors 4／treeViews 1／forms 4／closedButAliveTopForms 3／unresolved 1）。
//   ⚠ **同一条理由也闸住了 dump 的标题**（同日复核补）：dump 下 `forms[].Text`／`path` 顶段／`ownerTitle` 不再拿
//     快照里的句柄问今天的 `GetWindowText`，只认托管 `text` 字段 ⇒ 带句柄的主窗在 dump 里 `Text` **缺席**、`path`
//     顶段退 `ctlTargetForm48`（Name），而 `关掉的窗·晚`／`没显示过的窗` 仍从 `text` 字段报得出（活体不变，先走系统侧）。
//
// 值全部写死，不许随机（同一靶两发逐帧比是回归判据）。收尾沿用别的靶的约定：exe 同目录出现 stop.flag
// （其写入时间晚于本进程启动）就关窗退出，不删文件、不用 kill。

using System.Globalization;   // 日期值要按固定区域性解析，别跟着机器区域设置漂
using System.Threading;             // 只要 Thread；WinForms 的 Timer 下面全名写出来（这里不 import 命名空间，避免两个 Timer 撞名）

Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);

Form form = new()
{
    Name = "ctlTargetForm48",
    Text = "对照窗体48",
    ClientSize = new Size(420, 250),
    StartPosition = FormStartPosition.Manual,
    Location = new Point(80, 80),
};

// ④① 假编辑器：有 fEditValue 才进得了 editors；其中两条**没站点但设了 Name** ⇒ path 段名只能来自属性袋。
FakeEdit editNamed = new() { Name = "editNamed", Location = new Point(12, 12), Width = 180 };
editNamed.SetEditValue("甲");
FakeEdit editNamed2 = new() { Name = "editNamed2", Location = new Point(12, 42), Width = 180 };   // 确认空：故意不设值
FakeEdit editUnnamed = new() { Location = new Point(12, 72), Width = 180 };                        // 没设 Name
editUnnamed.SetEditValue(3000.50m);                                                                // decimal 尾零也得对
FakeEdit editSited = new() { Location = new Point(12, 102), Width = 180 };
editSited.SetEditValue(DateTime.Parse("2026-12-27 08:30:00", CultureInfo.InvariantCulture));
// 站点要挂在 Container 上（与 modern 靶同一手法：Container.Add(控件, 名字)），不写这行就没有"有站点"这一档。
var components = new System.ComponentModel.Container();
components.Add(editSited, "editSited");

// ③ 一棵原生树：两个顶层，其中一个带一个子节点。
TreeView tree = new() { Name = "treeNet", Location = new Point(210, 12), Size = new Size(196, 150) };
TreeNode topA = tree.Nodes.Add("根一");
topA.Nodes.Add("子一");
tree.Nodes.Add("根二");

// ⑤ 未绑定的原生 ListBox：条目不在数据源里，躺在 `itemsCollection`→`ListBox+ItemArray` 上。
//   4.8 的 ItemArray 里计数字段叫 **count**、条目数组叫 **entries**，两者不是一回事（entries 是容量）。
//   先加 130 条再删掉最前面 100 条，就是要让"容量 ≠ 条数"这一格**在靶上真存在**：只加 7 条时数组刚好是 7，
//   按长度数和按 count 数报出来一样，靶就成了假靶。
ListBox list = new() { Name = "listOwn", Location = new Point(12, 132), Size = new Size(180, 90) };
for (int i = 0; i < 130; i++) list.Items.Add("行" + i.ToString(CultureInfo.InvariantCulture));
for (int i = 0; i < 100; i++) list.Items.RemoveAt(0);

form.Controls.AddRange(new Control[] { editNamed, editNamed2, editUnnamed, editSited, tree, list });

// ② 三种"关掉的窗"：早关（消息泵起来之前 Show/Close）、晚关（泵跑起来之后由计时器关）、从没显示过。
Form closedEarly = new() { Name = "formEarly", Text = "关掉的窗·早" };
closedEarly.Show();
closedEarly.Close();
Form closedLate = new() { Name = "formLate", Text = "关掉的窗·晚" };
Form neverShown = new() { Name = "formNever", Text = "没显示过的窗" };
Held.Forms.AddRange(new[] { closedEarly, closedLate, neverShown });   // 静态攥住：不然什么时候被回收是 GC 的事

System.Windows.Forms.Timer t = new() { Interval = 400 };
t.Tick += (_, _) => { t.Stop(); closedLate.Show(); closedLate.Close(); };

string stopFile = Path.Combine(AppContext.BaseDirectory, "stop.flag");
DateTime born = DateTime.UtcNow;
new Thread(() =>
{
    while (true)
    {
        try { if (File.GetLastWriteTimeUtc(stopFile) > born) break; } catch { /* 还没出现 */ }
        Thread.Sleep(300);
    }
    try { form.BeginInvoke(new Action(form.Close)); } catch { }
})
{ IsBackground = true }.Start();

// net48 没有 Environment.ProcessId（那是 .NET 5+ 才有的），Core 那侧的 polyfill 也跨不到这个工程
Console.WriteLine($"CtlTarget48 pid={System.Diagnostics.Process.GetCurrentProcess().Id}，窗口已显示；关窗口或在同目录放 stop.flag 即退出");
Application.Run(form);

static class Held { public static readonly System.Collections.Generic.List<Form> Forms = new(); }

/// <summary>假编辑器：只要类型链上有 <c>fEditValue</c> 这一位就算编辑器（真 DX 的 BaseEdit 就是这样）。
/// 刻意用字段而不是 auto-property——多一个后备字段就会把"链上只有 fEditValue 一个存值档"那条期望变成假通过。</summary>
class FakeEdit : TextBox
{
    protected object? fEditValue;
    public void SetEditValue(object v) => fEditValue = v;
    public object? EditValue => fEditValue;
}
