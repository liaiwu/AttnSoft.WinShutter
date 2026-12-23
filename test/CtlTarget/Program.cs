// 控件靶进程：**答案已知的假数据**，用来验值层读法与 HWND 连接键，不连任何生产进程。
// 期望输出写死在这段注释里——打出来对不上就是工具错，不是这个进程的问题。
//
//   test/FieldProbe：FieldProbe <本进程 pid> FakeEdit   → 应看到 fEditValue 与 <FieldName>k__BackingField
//   值层（将来的 `--values`）打本进程时的期望（顺序不敏感）：
//     Form  name="ctlTargetForm"
//       Panel  name="panel1"
//         FakeEdit  name="editA"     字段=START_DATE  值=2026-12-23 07:47:30   ← 装箱 DateTime
//         FakeEdit  name="editB"     字段=REM         值="示例客户甲"           ← 装箱 string
//         FakeEdit  name="editNull"  字段=CUSTOMER    值=null                  ← 空值要打成 null，不是崩
//       FakeEdit  name="editSited"   字段=WAREHOUSE   值=1234                  ← 没设 Name，名字只能从 Site 取
//
// 四处刻意设计：装箱 DateTime 与装箱 int 是不同读法；`editSited` 的 `Control.Name` 为空、只有站点名，
// 用来验「先 site 再 nameValue」那条取名顺序；`editNull` 验 null 不抛；`editA` 的日期值用来复现
// "UIA 的 Value 是显示文本、托管 EditValue 才是准的"那条差异。
using System.ComponentModel;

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

/// <summary>刻意把字段名起成跟 DevExpress BaseEdit 一样的 `fEditValue`，用来验字段查找与装箱取值；
/// `FieldName` 也照抄 IDbEdit 的 auto-property 形状（ClrMD 里看到的是 &lt;FieldName&gt;k__BackingField）。</summary>
file class FakeEdit : TextBox
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string FieldName { get; set; } = "";
    protected object? fEditValue;
    public void SetEditValue(object v) => fEditValue = v;
}
