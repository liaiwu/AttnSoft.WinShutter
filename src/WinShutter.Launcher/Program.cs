// 位数 launcher：现场只敲一条命令，不必先自己判目标是 32 位还是 64 位。
//
// 为什么要有它：ClrMD 按**本进程位数**加载 dac，工具位数与目标不一致就只能跳过托管那一层（D8：不整体失败，
// 只跳那一层并在 _meta.unread 里写清楚）。现场跑的是 x86 的 .NET Framework 程序，而手边默认那份是 x64——
// 采回来线程/栈/值全缺，报错写得再明白也要多跑一轮。launcher 多做的那一件事只有"问一次目标位数"。
//
//   用法: WinShutter.exe <参数与平时完全一样>      例: WinShutter.exe --name AttnSoft --values --ui
//   摆法: 本 exe 同目录下要有 x86\ 与 x64\ 两份产物（tools\publish-both.cmd 就是按这个摆的）
//
// ⚠ 它**不复制**任何"该采谁"的判断：--name 撞上多实例、进程不存在、权限不够、dump 没给位数——
//   全部原样转给真正的 WinShutter，让那一份去说"我不认"。判断写两处必然漂移（本仓库已经为此清过两轮口径）。
//   判不出位数时一律走 x64 那份，所以 launcher 永远不会替工具拿主意。
// ⚠ 输出是**字节直拷**（BaseStream），不经过 Console 的行读写：结果 JSON 的逐字节可复现是回归判据，
//   中间加一层编码转换就等于给自己造一个"两发不一样"的新来源。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

string here = AppContext.BaseDirectory;

// 位数来源只有三个：调用方明说（--arch，dump 场景唯一途径）、--pid 直接问、--name 且同名只剩一种位数。
string? arch = Opt(args, "--arch");
if (arch != "x86" && arch != "x64")
{
    arch = null;
    string? pidText = Opt(args, "--pid");
    if (pidText is not null && int.TryParse(pidText, out int pid)) arch = BitnessOf(pid);
    else if (Opt(args, "--name") is not null) arch = BitnessOfName(args);
}
arch ??= "x64";

string runner = Path.Combine(here, arch, "WinShutter.exe");
if (!File.Exists(runner))
{
    Console.Error.WriteLine($"位数 launcher 找不到产物: {runner}");
    Console.Error.WriteLine(@"（先跑 tools\publish-both.cmd，它会把 x86\ 与 x64\ 两份摆在 launcher 同目录下）");
    return 2;
}

ProcessStartInfo si = new(runner)
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    WorkingDirectory = Environment.CurrentDirectory,
};
// 不用 ArgumentList：那是 netcoreapp2.1 才有的，本 launcher 走 net48（理由见 csproj），自己按命令行规则加引号。
si.Arguments = string.Join(" ", Array.ConvertAll(args, Quote));

using Process? child = Process.Start(si);
if (child is null) { Console.Error.WriteLine($"起不来: {runner}"); return 2; }

// 两条流都得抽干，且不能同步等第二条：子进程把 stderr 管道写满就会卡住，而它卡住我们就拿不到退出码
// （SameCheck 从前就栽在同步 ReadToEnd 上，实测挂 25 分钟）。
Task err = Task.Run(() => child.StandardError.BaseStream.CopyTo(Console.OpenStandardError()));
child.StandardOutput.BaseStream.CopyTo(Console.OpenStandardOutput());
err.Wait();
child.WaitForExit();
return child.ExitCode;

// 取 --flag 的值；同时认 "--flag v" 与 "--flag=v" 两种写法。
static string? Opt(string[] args, string flag)
{
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == flag && i + 1 < args.Length) return args[i + 1];
        if (args[i].StartsWith(flag + "=", StringComparison.Ordinal)) return args[i].Substring(flag.Length + 1);
    }
    return null;
}

// Windows 命令行的引号规则：反斜杠只在紧挨着引号前面时才需要翻倍，行尾的连续反斜杠要全部翻倍。
static string Quote(string a)
{
    if (a.Length > 0 && a.IndexOf(' ') < 0 && a.IndexOf('\t') < 0 && a.IndexOf('"') < 0) return a;
    StringBuilder sb = new StringBuilder("\"");
    int back = 0;
    foreach (char c in a)
    {
        if (c == '\\') { back++; continue; }
        if (c == '"') sb.Append('\\', back * 2 + 1).Append('"');
        else { sb.Append('\\', back); sb.Append(c); }
        back = 0;
    }
    sb.Append('\\', back * 2);
    sb.Append('"');
    return sb.ToString();
}

/// <summary>目标进程位数。判不出（进程已退出、权限不够、非 x86/x64 的模拟形状）一律返回 null，
/// 由调用方退到 x64 那份——那一份会把"读不到位数"的原始说法报出来，比这里替它猜强。</summary>
static string? BitnessOf(int pid)
{
    IntPtr h = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
    if (h == IntPtr.Zero) return null;
    try
    {
        try
        {
            // Win10 起才有：直接给"这个进程实际是什么机器码"，比 IsWow64Process 那种布尔问法准
            //（64 位系统上的真 x64 进程与 32 位进程在它面前是分开的两档）。
            if (Win32.IsWow64Process2(h, out ushort procMachine, out ushort _))
            {
                if (procMachine == Win32.IMAGE_FILE_MACHINE_UNKNOWN) return Environment.Is64BitOperatingSystem ? "x64" : "x86";
                return procMachine switch
                {
                    Win32.IMAGE_FILE_MACHINE_I386 => "x86",
                    Win32.IMAGE_FILE_MACHINE_AMD64 => "x64",
                    _ => null,
                };
            }
        }
        catch (EntryPointNotFoundException) { }   // Win10 以前没有这一发，退老 API
        if (!Win32.IsWow64Process(h, out bool wow64)) return null;
        if (wow64) return "x86";
        return Environment.Is64BitOperatingSystem ? "x64" : "x86";
    }
    finally { Win32.CloseHandle(h); }
}

/// <summary>--name 场景：同名进程只剩一种位数才用它。多个实例／一个都没找到就返回 null，
/// 让工具本体去报它那一句"同名多实例不猜"（过滤规则也只有一份，见 CaptureEngine.ResolveProcessName）。</summary>
static string? BitnessOfName(string[] args)
{
    string? name = Opt(args, "--name");
    if (name is null) return null;
    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
    HashSet<string> bits = new HashSet<string>();
    foreach (Process p in Process.GetProcessesByName(name))
    {
        try
        {
            string? b = BitnessOf(p.Id);
            if (b is null) return null;
            bits.Add(b);
        }
        finally { p.Dispose(); }
    }
    if (bits.Count != 1) return null;
    using IEnumerator<string> e = bits.GetEnumerator();
    e.MoveNext();
    return e.Current;
}

// 常量与 P/Invoke 只能住在类型里：顶级语句那儿允许本地函数，不允许字段与外部方法声明。
static class Win32
{
    internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    internal const ushort IMAGE_FILE_MACHINE_UNKNOWN = 0x0,
                        IMAGE_FILE_MACHINE_I386 = 0x014c,
                        IMAGE_FILE_MACHINE_AMD64 = 0x8664;

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool IsWow64Process(IntPtr process, out bool wow64);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

    [DllImport("kernel32.dll")]
    internal static extern bool CloseHandle(IntPtr handle);
}
