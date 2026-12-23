// 元工具：把一个**活进程**里某个类型的真实实例字段清单打出来（沿基类链，标明每个字段声明于哪个类型）。
//
// 为什么要有它：读私有字段之前先钉名字，别凭记忆猜。取错字段名是**静默失败**——整批丢数据、
// 不报错、结果看着像"这进程里没有这些东西"。跨框架还会翻车：.NET Framework 与 modern .NET 的
// BCL 私有字段名不同（如 ADO 的 newRecord / _newRecord），WinForms 的句柄布局在 Core 8 又变了一次。
//
//   用法: FieldProbe <pid> <类型名子串> [类型上限=5]
//   例:   FieldProbe 1234 FakeEdit
//         FieldProbe 1234 ControlNativeWindow
//
// 注意：本工具走快照模式，会挂起目标几十至几百毫秒；位数必须与目标一致。
using System.Diagnostics;
using Microsoft.Diagnostics.Runtime;

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

if (args.Length < 2 || !int.TryParse(args[0], out int pid))
{
    Console.Error.WriteLine("用法: FieldProbe <pid> <类型名子串> [类型上限=5]");
    return 2;
}
string needle = args[1];
int maxTypes = args.Length > 2 && int.TryParse(args[2], out int m) ? m : 5;

DataTarget dt;
try
{
    dt = DataTarget.CreateSnapshotAndAttach(pid);
}
catch (Exception e) when (e.Message.Contains("Mismatched architecture", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"位数不匹配：本工具 {(Environment.Is64BitProcess ? "x64" : "x86")} 读不了目标 → 用 dotnet publish -r win-{(Environment.Is64BitProcess ? "x86" : "x64")} 出一份对应位数的再来。");
    return 3;
}
catch (Exception e)
{
    Console.Error.WriteLine($"无法附加目标 pid={pid}: {e.GetType().Name}: {e.Message}");
    return 1;
}

using (dt)
{
    if (dt.ClrVersions.Length == 0)
    {
        Console.Error.WriteLine("进程内未发现 CLR 运行时：可能不是托管进程。");
        return 4;
    }

    using ClrRuntime rt = dt.ClrVersions[0].CreateRuntime();
    Console.WriteLine($"目标 pid={pid} runtime={dt.ClrVersions[0].Flavor} {dt.ClrVersions[0].Version} 找包含 \"{needle}\" 的类型（上限 {maxTypes} 种）");

    HashSet<string> seen = new(StringComparer.Ordinal);
    Stopwatch sw = Stopwatch.StartNew();
    int scanned = 0;
    foreach (ClrObject obj in rt.Heap.EnumerateObjects())
    {
        ClrType? type = obj.Type;
        if (type?.Name is not string name) continue;
        scanned++;
        if (!name.Contains(needle, StringComparison.OrdinalIgnoreCase) || !seen.Add(name)) continue;

        Console.WriteLine($"\n=== {name} （第 {seen.Count} 个命中类型，已扫 {scanned} 个对象 / {sw.ElapsedMilliseconds} ms）");
        DumpFields(type);
        if (seen.Count >= maxTypes) break;
    }

    if (seen.Count == 0)
        Console.WriteLine($"\n没找到名字含 \"{needle}\" 的堆上实例（扫了 {scanned} 个对象 / {sw.ElapsedMilliseconds} ms）。" +
                          "注意：抽象类与基类本身堆上不会有实例，要探基类的字段得挑一个已实例化的派生类，看它\"声明于 …\"那一段。");
}
return 0;

// 沿基类链把每层自己声明的实例字段打出来：值往往藏在基类里（Control 里那句柄就是），只看叶子类型会以为"没有这个字段"。
static void DumpFields(ClrType leaf)
{
    for (ClrType? t = leaf; t is not null; t = t.BaseType)
    {
        List<string> fields = [];
        try
        {
            foreach (ClrInstanceField f in t.Fields)
                fields.Add($"{f.Name}:{(f.Type?.Name ?? "?")}");
        }
        catch (Exception e)
        {
            fields.Add($"(这一层的字段读不出:{e.GetType().Name})");
        }
        Console.WriteLine($"  声明于 {t.Name} —— {fields.Count} 个实例字段");
        foreach (string f in fields) Console.WriteLine($"      {f}");
        if (t.Name?.Contains("System.Windows.Forms.Control", StringComparison.Ordinal) == true)
            Console.WriteLine("      ↑ WinForms 句柄的三代形状：4.8 与 Core 3.1–7 是 window（包装对象）里的裸 nint handle；Core 8+ 是 _window 里的 <HWND>k__BackingField（内含单个 nint，按 8 字节直读）。");
    }
}
