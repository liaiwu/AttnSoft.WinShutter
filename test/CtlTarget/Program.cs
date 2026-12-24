// 控件靶进程：**答案已知的假数据**，用来验值层读法与 HWND 连接键，不连任何生产进程。
// 期望输出写死在这段注释里——打出来对不上就是工具错，不是这个进程的问题。
//
//   test/FieldProbe：FieldProbe <本进程 pid> FakeEdit   → 应看到 fEditValue 与 <FieldName>k__BackingField
//   值层 `--values` 打本进程的期望（2026-12-24 已实测全中，对不上就是工具错）：
//     editors 4 条：
//         START_DATE = 2026-12-23 07:47:30  value  System.DateTime   ← 装箱 DateTime
//         REM        = "示例客户甲"           value  System.String     ← 装箱 string
//         CUSTOMER   = null（字段必须写出来） null                    ← 空值要打成 null，不是崩也不是缺席
//         WAREHOUSE  = 1234                  value  System.Int32，且 siteName="editSited"
//       前三条没设 Site，托管侧读不到 Name（modern .NET 的 Control.Name 收在属性袋、不是明面字段）→
//       siteName 为空是**正确结果**；它们的真名（editA/editB/editNull）在 UIA 节点的 AutomationId 里，
//       按 editors[].hwnd 一跳配对，实测 4/4 全上。
//     tables 2 条（按表名 Ordinal 排序，三方表在前）：
//       "三方表" 2 行 × 2 列，归属 ["DevExpress.XtraGrid.GridControl"]（那个假类的全名就是要跟真 DevExpress 一样，
//         值层认网格靠类型名；**不能用 file 修饰**，file 类型会被编译器改名，就永远匹配不上）
//       "样例表" 3 行 × 6 列，归属 ["System.Windows.Forms.DataGridView"]，列序与值都固定：
//     fields.gridsource 必须出**两个**名字 ["<DataSource>k__BackingField","dataSource"]：同一槽位在两种网格上
//       各命中一档，只留一个就等于把另一条档说假。fields.ctlhandledirect 必须是 ["(未命中)"]（net10 走包装对象那条）
//       CODE(String) | PRICE(Decimal) | QTY(Int32) | FLAG(Boolean) | TS(DateTime) | UID(Guid)
//       AAA-0001       | 1.25         | 12         | true        | 2026-12-23 07:47:30 | 3f2504e0-…-01
//       BBB-0002 乙型   | 3000.50      | 0          | false       | 2026-12-23 00:00:00 | 3f2504e0-…-02
//       （空）          | 0            | -1         | true        | （空）              | 3f2504e0-…-03
//     `CtlTarget.exe --many-forms 65`（默认 0）再造 65 个**不 Show** 的顶层窗体（各带唯一站点名 bulkForm0000…，
//       没有句柄、不进两棵树），用来验窗体清单的截断是确定的：期望 Forms 恰 60 条 = PickForm×2 + bulkForm0000…
//       bulkForm0057（按 Type→Hwnd→SiteName 排，主窗句柄非 0 排在最后、被截掉），`Truncated` 带「识别到 68 个」
//       （65 + 主窗 + PickForm×2），且同一进程两发的 Forms 序列完全相同。站点名是**倒着发**的，所以
//       bulkForm0000…0057 恰好是**最后创建**的那一批：代码若退化成"先到先留"，留下的就是 bulkForm0064…0005，一眼可辨。
//     `CtlTarget.exe --many 2050`（默认 0）再多加 2050 个只存在于堆上的假编辑器（不进 Controls，别把两棵树撑爆），
//       用来验"收齐→排序→再截"：期望 editors 恰 2000 条、editorValuesSeen 仍是 2054、truncated 带总数，
//       且同一进程两发的编辑器序列完全相同（截断若跟着堆枚举顺序走，这条就会翻）。
//     通用数据源形状（网格共 8 个、表 7 张）的期望：
//       "过滤表"  ← gridDV：数据源是 DataView，rowcount 必须是 **4（DataTable 全量）**而不是界面上的 2，
//                   且 notes 里要出现「设了 RowFilter…界面只是过滤后的子集」与 Sort="CODE ASC"
//       "明细B"    ← dxMember：via 含 `tables[明细B]`（DataSet 按 DataMember 命中）
//       "明细A"    ← dxFirst ：via 含 `tables[0]`（DataMember 留空，按源侧语义取首表）
//       dxWrong（dataMember="没这张表"）→ 不出表，进 gridNotes，且必须把现有表名摊出来
//       dxPoco / dxBind → 不出表，进 gridNotes 且 kind=objectList，条数分别为 2 与 1（不许报 0 行）
//       dxEmptyList → 同样 kind=objectList，但条数必须是 **0**（确实是空），不能报成"条数读不出"
//     另有两张**没有任何网格指向**的表（查表源/缓存表形状），值层不该报它们，只在计数里出现：
//       "速查表" 2 行 × 2 列；"缓存表" 0 行 × 1 列（0 行要读成"确实是空表"，不是没读到）
//
// 刻意设计：装箱 DateTime 与装箱 int 是不同读法；`editSited` 的 `Control.Name` 为空、只有站点名，
// 用来验「先 site 再 nameValue」那条取名顺序；`editNull` 验 null 不抛；`editA` 的日期值用来复现
// "UIA 的 Value 是显示文本、托管 EditValue 才是准的"那条差异。
// 网格那侧：decimal 与 DateTime 在 storage 里是**带类型数组的内联结构**、bool 存成字节、
// 空单元格是 DBNull（必须跟"没读到"长得不一样）；Guid 那一列故意留成值层没解的一档，
// 逼它把"这一档不会解"显式说出来而不是静默给空串。所有值写死，不许用 Guid.NewGuid()——
// 两发逐帧比对是本仓库的回归判据，随机值会让它永远比不齐。
using System.ComponentModel;
using System.Data;   // 假数据表：DataTable/DataColumn/DBNull

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

Container components = new Container();   // Container 不可用集合表达式初始化
Form form = new() { Name = "ctlTargetForm", Text = "对照窗体" };
Panel panel = new() { Name = "panel1" };

FakeEdit a = new() { Name = "editA", FieldName = "START_DATE" };
a.SetEditValue(new DateTime(2026, 12, 23, 7, 47, 30));

FakeEdit b = new() { Name = "editB", FieldName = "REM" };
b.SetEditValue("示例客户甲");

FakeEdit nul = new() { Name = "editNull", FieldName = "CUSTOMER" };   // fEditValue 留 null

FakeEdit sited = new() { FieldName = "WAREHOUSE" };                   // 不设 Name
sited.SetEditValue(1234);

panel.Controls.Add(a);
panel.Controls.Add(b);
panel.Controls.Add(nul);
form.Controls.Add(panel);
form.Controls.Add(sited);
components.Add(sited, "editSited");          // 命名只挂在 Site 上

// ---- 网格与数据源：值层读的是这张 DataTable，不是界面上实现了几个行节点 ----
DataTable car = new("样例表");
car.Columns.Add("CODE", typeof(string));
car.Columns.Add("PRICE", typeof(decimal));
car.Columns.Add("QTY", typeof(int));
car.Columns.Add("FLAG", typeof(bool));
car.Columns.Add("TS", typeof(DateTime));
car.Columns.Add("UID", typeof(Guid));
// decimal 尾零照写：3000.50 与 3000.5 在存储里是同一个数，比对时按数值不按规定小数位
car.Rows.Add("AAA-0001", 1.25m, 12, true, new DateTime(2026, 12, 23, 7, 47, 30), new Guid("3f2504e0-4f89-11d3-9a0c-03e000000001"));
car.Rows.Add("BBB-0002 乙型", 3000.50m, 0, false, new DateTime(2026, 12, 23, 0, 0, 0), new Guid("3f2504e0-4f89-11d3-9a0c-03e000000002"));
car.Rows.Add(DBNull.Value, 0m, -1, true, DBNull.Value, new Guid("3f2504e0-4f89-11d3-9a0c-03e000000003"));
DataGridView grid = new() { Name = "gridA", DataSource = car, Dock = DockStyle.Bottom, Height = 140 };
form.Controls.Add(grid);

// 假第三方网格：类名与 DevExpress 的 GridControl **全名一致**，数据源字段用 Framework 那一档的裸名字 dataSource。
// 为什么要它：fields 要把"这一档实际用的字段名"如实报出来，而两种网格同时在场时，gridsource 只留一个名字
// 就等于把另一条档说假了。这一发的期望是 gridsource 出**两个**名字（dataSource 与 <DataSource>k__BackingField）。
DataTable dxTable = new("三方表");
dxTable.Columns.Add("CODE", typeof(string));
dxTable.Columns.Add("NUM", typeof(int));
dxTable.Rows.Add("A-1001", 1);
dxTable.Rows.Add("B-2002", 2);
DevExpress.XtraGrid.GridControl dxGrid = new() { dataSource = dxTable };

// ---- 通用数据源的其余形状：每一种都对着值层解析器的一条分支与一个"假空"陷阱 ----
// DataView：界面上只有过滤后的 2 行，DataTable 里是 4 行——值层必须把这件事说出来，
// 否则读出的 rowCount=4 会被当成"界面有 4 行"，或者反过来被当成数据错了。
DataTable filterTbl = new("过滤表");
filterTbl.Columns.Add("CODE", typeof(string));
filterTbl.Columns.Add("QTY", typeof(int));
filterTbl.Rows.Add("F-01", 5);
filterTbl.Rows.Add("F-02", 0);
filterTbl.Rows.Add("F-03", 7);
filterTbl.Rows.Add("F-04", 0);
DataView dv = new(filterTbl) { RowFilter = "QTY > 0", Sort = "CODE ASC" };
DataGridView gridDV = new() { Name = "gridDV", DataSource = dv, Width = 8, Height = 8 };
form.Controls.Add(gridDV);

// DataSet：同一份源配三种 DataMember——命中、留空取首表、名字写错（源侧返回 null 不抛异常，
// 所以"写错"和"空表"在数据侧长得一样，只能由工具把现有表名摊出来）
DataSet ds = new("业务集");
DataTable aTbl = ds.Tables.Add("明细A");
aTbl.Columns.Add("K", typeof(string));
aTbl.Rows.Add("A-1");
DataTable bTbl = ds.Tables.Add("明细B");
bTbl.Columns.Add("K", typeof(string));
bTbl.Rows.Add("B-1");
bTbl.Rows.Add("B-2");
DevExpress.XtraGrid.GridControl dxMember = new() { dataSource = ds, dataMember = "明细B" };
DevExpress.XtraGrid.GridControl dxFirst = new() { dataSource = ds };
DevExpress.XtraGrid.GridControl dxWrong = new() { dataSource = ds, dataMember = "没这张表" };

// 对象列表与 BindingList：有行是事实，但"列"不是堆上现成的表——值层只能报形状与条数
List<PocoRow> poco = [new("P-1", 3), new("P-2", 4)];
BindingList<PocoRow> blist = [new("Q-1", 9)];
DevExpress.XtraGrid.GridControl dxPoco = new() { dataSource = poco };
DevExpress.XtraGrid.GridControl dxBind = new() { dataSource = blist };

// 空列表：条数必须是 0（"确实是空"），不能因为 0 就掉回"条数读不出"——这两种结局对使用者是两回事
List<PocoRow> pocoEmpty = [];
DevExpress.XtraGrid.GridControl dxEmptyList = new() { dataSource = pocoEmpty };

// 两张没有网格指向的表：值层只报"有网格指向"的，它们进计数、不进 Tables（现实里这类表成把存在，全打出来淹掉结果）
DataTable lookup = new("速查表");
lookup.Columns.Add("K", typeof(string));
lookup.Columns.Add("V", typeof(string));
lookup.Rows.Add("E001", "业务员甲");
lookup.Rows.Add("D100", "部门乙");
DataTable empty = new("缓存表");
empty.Columns.Add("ID", typeof(int));
// 不挂到任何控件上，但要有个活的引用根（挂 form.Tag）——不然 Release 下 JIT 认为它们已死，
// 快照时这两张表可能早回收了，"没扫到"就变成假通过。
List<object> roots = [lookup, empty, dxGrid, dxTable, filterTbl, dv, ds, aTbl, bTbl, dxMember, dxFirst, dxWrong, dxPoco, dxBind, dxEmptyList, poco, blist, pocoEmpty];
form.Tag = roots;

// ---- 关掉但还有人引用的弹窗：验"顶层窗体清单 + 标题 + 有没有句柄"这三件事 ----
// 现网速查每开一次就刷一份结果表、窗体不释放，工具要能把"几个窗体还活着、各自挂哪张表"说出来。
// 这里刻意开两个同名弹窗（各带一份表），关掉后仍被 roots 引用。
PickForm popA = new() { Text = "速查（样例弹窗甲）" };
DataTable pickA = new();                       // 与现网一样：结果表不起名字，只能靠所属窗体区分
pickA.Columns.Add("K", typeof(string));
pickA.Rows.Add("S-A1");
pickA.Rows.Add("S-A2");
DevExpress.XtraGrid.GridControl popGridA = new() { dataSource = pickA };
popA.Controls.Add(popGridA);
PickForm popB = new() { Text = "速查（样例弹窗乙）" };
DataTable pickB = new();
pickB.Columns.Add("K", typeof(string));
pickB.Rows.Add("S-B1");
DevExpress.XtraGrid.GridControl popGridB = new() { dataSource = pickB };
popB.Controls.Add(popGridB);
roots.AddRange(new object[] { popA, popB, popGridA, popGridB, pickA, pickB });
popA.Show(); popA.Close();                     // Close 会销毁句柄：值层应当报「顶层窗体 + 无句柄」
popB.Show(); popB.Close();

// ---- 可选：`--many <n>` 批量造假编辑器，验截断是不是确定的 ----
// 截断如果发生在堆枚举里（"先到先留 2000"），同一进程两发可能各留一半，--watch 的 diff 会凭空多出删增。
// 期望：n 大于上限时 editors 恰为上限条数、editorValuesSeen 仍是 n，且两发的编辑器集合完全相同。
int many = args.Length > 1 && int.TryParse(args[1], out int m) && args[0] == "--many" ? m : 0;
if (many > 0)
{
    List<FakeEdit> bulk = [];
    for (int i = 0; i < many; i++)
    {
        FakeEdit fe = new() { FieldName = $"BULK{i:D5}" };   // 值按序号写死，可排序、可比对
        fe.SetEditValue(i);
        bulk.Add(fe);
    }
    roots.Add(bulk);   // 不进 Controls：只要堆上活着就够，挂上去反而把两棵树撑爆
}

// ---- 可选：`--many-forms <n>` 批量造顶层窗体，验窗体清单的截断是确定的 ----
// 不 Show：这样没有句柄、不进 Win32/UIA 两棵树，只在堆上多 n 个"parent 为空的 Form"。
// 每个都挂唯一站点名，排序（Type→Hwnd→SiteName→Text）才认得出留下的是哪几个。
// 站点名**故意倒着发**（最先 new 的那个拿到最大号）：这样堆枚举顺序与排序顺序相反，
// "先到先留"与"排完再留"就会留下两批不同的窗体——这条测试才真有判别力，否则两种写法都碰巧留下同一批。
int manyForms = args.Length > 1 && int.TryParse(args[1], out int mf) && args[0] == "--many-forms" ? mf : 0;
if (manyForms > 0)
{
    List<Form> bulkForms = [];
    for (int i = 0; i < manyForms; i++)
    {
        Form bf = new();
        components.Add(bf, $"bulkForm{manyForms - 1 - i:D4}");
        bulkForms.Add(bf);
    }
    roots.Add(bulkForms);
}

// 收尾：exe 同目录出现 stop.flag 就关窗退出——与 ThreadTarget 同一个约定，回归脚本不必 kill 进程。
// 判据是"写入时间晚于本进程启动"且不删哨兵：删了就只能放倒第一个轮询到的实例（实测）。
// Path/File 写全限定：TFM 带 -windows 后 System.IO 不在隐式 using 里。
var startedAtUtc = DateTime.UtcNow;
string stopFile = System.IO.Path.Combine(AppContext.BaseDirectory, "stop.flag");
new System.Threading.Thread(() =>
{
    while (true)
    {
        try
        {
            if (System.IO.File.GetLastWriteTimeUtc(stopFile) >= startedAtUtc) break;
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        System.Threading.Thread.Sleep(300);
    }
    form.BeginInvoke(new Action(() => form.Close()));
})
{ IsBackground = true }.Start();

Console.WriteLine($"CtlTarget pid={Environment.ProcessId}，窗口已显示；关窗口或在同目录放 stop.flag 即退出");
// 必须走 Application.Run：光 new Form 而不 Show、或 Show 了却堵在 ManualResetEventSlim 上，
// 都没有消息泵——界面层压根没建立，UIA 一个节点都读不到（实测：窗口节点 2＝只有非客户区，UIA 节点 0）。
Application.Run(form);

/// <summary>假网格：只为了让堆上出现一个全名等于 DevExpress.XtraGrid.GridControl 的 Control 派生类型，
/// 并把数据源挂在 Framework 那一档的裸字段名 `dataSource` 上（真 DevExpress 就是这么存的）。
/// 它不显示、不建句柄——值层认网格靠类型名与字段，不靠界面。</summary>
namespace DevExpress.XtraGrid
{
    // 不能写 file：file 类型会被编译器改名（靶里那个 FakeEdit 的运行时全名是 <Program>F14…__FakeEdit），
    // 而值层认网格靠的正是"全名等于 DevExpress.XtraGrid.GridControl"这条。
    class GridControl : Control
    {
        // 字段名照真 DevExpress 的 GridControl 抄：显式命名字段，不是 auto-property（没有 k__BackingField），
        // 值层沿基类链按候选名找的就是这两个。
        public object? dataSource;
        public string? dataMember;
    }
}

/// <summary>刻意把字段名起成跟 DevExpress BaseEdit 一样的 `fEditValue`，用来验字段查找与装箱取值；
/// `FieldName` 也照抄 IDbEdit 的 auto-property 形状（ClrMD 里看到的是 &lt;FieldName&gt;k__BackingField）。</summary>
/// <summary>速查弹窗的样子：顶层窗体，标题是人看的，表体挂一份不起名的结果表。</summary>
class PickForm : Form { }

/// <summary>对象列表的行形状：值层看得见"有 2 条"，但它的"列"不是堆上现成的表，只能报形状与条数。</summary>
record PocoRow(string Code, int Qty);

file class FakeEdit : TextBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string FieldName { get; set; } = "";
    protected object? fEditValue;
    public void SetEditValue(object v) => fEditValue = v;
}
