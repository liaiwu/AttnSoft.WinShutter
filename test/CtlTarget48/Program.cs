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
//   ⑥ `CtlTarget48.exe --dropped-handle`（默认关；验"自己没句柄就退最近有句柄的祖先"那条分支）：多一条
//     `editDropped` ⇒ editors **5**、`editorsNoHandle` **1**、**`windowThreadViaAncestor` 必须 = 1**、
//     `windowThreadUnmatched` 仍 **0**；那一条 `hwnd=0` 却有 `windowThread`，且**与其余 4 条自己窗口的 tid 相同**
//     （承载它的就是主窗，所以线程该一样）。句柄是派生类自己 `DestroyHandle()` 拆的，且每 300 ms 拆一次——
//     布局会把它建回去，只拆一次不稳定。net10 靶有同名开关 `--dropped-handle`（两档读句柄的路不同形，
//     不能拿一档替另一档说"验过了"）；实测两档都命中 1。
//   ⑦ `CtlTarget48.exe --empty-list`（默认关；验裁剪"一棵没裁"那句）：清空 ⑤ 那个列表 ⇒ UIA 里**零个**
//     `IsOffscreen=true` 的节点（默认靶上那 15 个屏外全是 `行115…行129` 的 ListItem）⇒
//     `--uia --uia-trim-offscreen` 那句必须走"**这一发没有节点命中「自身屏外」，形状与不开裁剪时相同**"，
//     开与不开**节点数相同（实测都 15）**、`ChildrenTrimmed` **0 条**。⚠ 这一发上 ⑤ 的"条数报 30"不适用。
//   ⑧ `CtlTarget48.exe --twodomain`（默认关；D40 那句"静态 key 号码按控件自己类型所属的域取"此前没有靶）：
//     第二个 AppDomain 里一条不 Show 的窗体＋两个假编辑器 ⇒ editors **6**、`forms` **5**、
//     `closedButAliveTopForms` **4**、两条新编辑器 `windowThread` 一律缺席（它们和父窗都没句柄）；
//     硬判据是第二域那两条也读通了——设了 Name 的那条 `path` 段名出真名 `editInD2`（属性袋按 key 对号在**第二域**
//     照样兑现），绑列那条 `bindingMember=CODE`／`bindingPath=""`，而 `bindingBagsUnread` 仍 **0**。
//     ⚠ **这条证不到"两域号码不同时的行为"**：同机两域加载的是同一版 WinForms，`PropName` 的号码由声明顺序决定、
//     必然相同，造不出不同；能证的只有"两域各有一份类型副本（方法表不同）＋ 值层在第二域没串、没炸、读得通"。
//   ⑨ 屏外子树裁剪的**顶层豁免**（2026-12-27 落刀；判"整扇窗都不在屏上"的那一格只有本靶给得出）：
//     手工把主窗最小化（`ShowWindow(h, SW_MINIMIZE)`，回读 `IsIconic=True` 再采——手法同 net10 靶头 ⑮，
//     **不为它加靶形**）⇒ 这一发里 provider 把**窗口根自己**也报成屏外，且 51 个节点全报屏外。
//     期望：`--uia --uia-trim-offscreen` 与不开裁剪**同为 51 节点**、`ChildrenTrimmed` **0 条**，
//     `Warnings` 走第三分支"另有 1 个**顶层窗口自身**报屏外……**那几棵整棵没裁**"。
//     ⚠ 改之前这一发是 **1 个节点**（规则在根上生效 ⇒ 整棵子树一节点都不采），跟"那扇窗没有控件"分不开。
//     对照：本靶**正常状态**开裁剪照旧裁 15 棵（那 15 个是 `行115…行129` 的 ListItem）⇒ 豁免只管根，
//     窗口里面的屏外内容照裁；net10 靶最小化时根**不**报屏外（走的是 ⑮ 的结构漏接），所以那里不该出现第三分支。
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

// ⑥ `--dropped-handle`（默认关）：专门造"自己没句柄、父链上有句柄"那一格（`windowThreadViaAncestor`）。
//   这条不是自然状态——WinForms 给已建句柄的窗体加子控件时通常会连带把子的句柄也建出来，所以让派生类
//   自己调一次 `Control.DestroyHandle()`（protected，派生类能碰），并且**每个 tick 都拆一遍**：
//   布局/校验可能把句柄又建回去，重复拆才保证采集那一刻它稳定地没有句柄。不依赖屏幕尺寸，换机器不漂。
if (args.Contains("--dropped-handle"))
{
    FakeEdit editDropped = new() { Name = "editDropped", Location = new Point(12, 224), Width = 180 };
    editDropped.SetEditValue("丁");
    form.Controls.Add(editDropped);
    // 计时器只在消息泵跑起来之后才走，所以在这里建就够了；**每个 tick 都拆一遍**——布局与校验可能把句柄建回去。
    System.Windows.Forms.Timer tDrop = new() { Interval = 300 };
    tDrop.Tick += (_, _) => editDropped.DropHandle();
    tDrop.Start();
}

// ⑧ `--twodomain`（默认关）：多域 AppDomain——D40 那句"静态 key 号码按控件自己类型所属的域取"此前**没有靶**。
//   第二个 AppDomain 里放一条窗体（不 Show）＋两个假编辑器：一个设了 Name（走属性袋按 key 对号读 Name 那一档），
//   一个用 DataBindings 绑列（走 `ControlBindingsCollection` ＋ `_control` 回认归属那一档）。两域各加载一份
//   System.Windows.Forms ⇒ 同一类型在堆上是两个 ClrType，静态字段也各存一份，正是那条路要走的地方。
//   ⚠ 这一发上默认档那几个数**该变**：editors 4→6、`closedButAliveTopForms` 3→4（那条新窗体没 Show 过 ⇒ 无句柄），
//     新来的两条 `windowThread` 一律缺席（它们和它们的父窗都没有句柄）。
if (args.Contains("--twodomain"))
{
    AppDomain second = AppDomain.CreateDomain("domain2");
    second.CreateInstanceAndUnwrap(typeof(DomainWorker).Assembly.FullName, typeof(DomainWorker).FullName);
}

// ⑦ `--empty-list`（默认关）：把 ⑤ 那个列表清空，让界面上**没有任何超出可视区的内容** ⇒ UIA 里零个
//   `IsOffscreen=true` 的节点，好让"开了裁剪却一棵没裁"那句有能触发的画面（默认靶上屏外全是行 115-129 那些 ListItem）。
//   ⚠ 这一发上 ⑤ 那条"条数必须报 30"**不适用**——它就是为了让屏外归零而存在的形状，别拿它核 ⑤。
if (args.Contains("--empty-list")) list.Items.Clear();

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

static class Held { public static readonly System.Collections.Generic.List<Form> Forms = new(); }   // 静态字段按域各存一份：第二域那份由 DomainWorker 自己填

/// <summary>⑧ 用：在**第二个 AppDomain** 里造窗体与编辑器。必须派生 <see cref="MarshalByRefObject"/>，
/// 否则跨域调用会被序列化、构造函数仍在调用方那个域里跑，这一档就白造了。
/// 两域各加载一份 System.Windows.Forms ⇒ 堆上是两个 <c>ClrType</c>、静态 key 字段也各存一份，
/// 正是 D40"号码按控件自己类型所属的域取"那条路要过的地方。</summary>
class DomainWorker : MarshalByRefObject
{
    public DomainWorker()
    {
        Form f = new() { Name = "formInDomain2", Text = "第二域的窗" };
        FakeEdit named = new() { Name = "editInD2" };                       // 设了 Name：走属性袋按 key 对号读 Name
        named.SetEditValue("域二");
        FakeEdit bound = new();                                             // 绑列：走 ControlBindingsCollection ＋ _control 回认
        System.Data.DataTable dt = new("域二表");
        dt.Columns.Add("CODE", typeof(string));
        dt.Rows.Add("绑来的");
        bound.DataBindings.Add("EditValue", dt, "CODE");
        f.Controls.AddRange(new Control[] { named, bound });
        Held.Forms.Add(f);   // 本域的静态持有：不 Show 也要留在堆上
    }
}

/// <summary>假编辑器：只要类型链上有 <c>fEditValue</c> 这一位就算编辑器（真 DX 的 BaseEdit 就是这样）。
/// 刻意用字段而不是 auto-property——多一个后备字段就会把"链上只有 fEditValue 一个存值档"那条期望变成假通过。</summary>
class FakeEdit : TextBox
{
    protected object? fEditValue;
    public void SetEditValue(object v) => fEditValue = v;
    /// <summary>带 setter 是为了 ⑧ 那条跨域绑定：真 DX 的 `BaseEdit.EditValue` 本来就可写，只读属性会让
    /// `DataBindings.Add("EditValue", …)` 当场抛"属性是只读的"。值层读的一直是 `fEditValue` 这个字段，
    /// 多一个 setter 不新增后备字段 ⇒ 不动"链上只有 fEditValue 一个存值档"那条判据。</summary>
    public object? EditValue { get => fEditValue; set => fEditValue = value; }
    /// <summary>⑥ 用：把自己的窗口拆掉（父窗的句柄留着）。`Control.DestroyHandle()` 是 protected，
    /// 派生类能调；值层因此读回 <c>hwnd=0</c>，而"归哪条线程"只能沿 <c>_parent</c> 退到父窗去问。</summary>
    public void DropHandle() => DestroyHandle();
}
