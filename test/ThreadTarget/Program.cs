// 线程靶进程：故意造出「等锁 / 永久等待 / 深调用栈」三种典型形态，喂给 WinShutter 验证输出。
// 期望（快照模式，栈按 ClrMD 报告顺序、栈顶在前；实测 2026-12-23 本机 net10）：
//   waiter          等 gate 锁（先抢到就进 Monitor.Wait，没抢到就阻塞在 lock 入口，取决于与 holder 谁先跑）
//   lock-holder     持 gate 锁睡死（Thread.Sleep(Timeout.Infinite)）
//   deep-stack      Level5→Level4→…→Level0→Sleep，一条 6 层以上的深链（实测 12 帧含 Sleep 在内）
//   另有 1 条主线程睡在 Sleep(Infinite) 加若干 runtime 自己的线程 → 活线程总数 6 上下浮动
// 两条例子别拿来当判据：**线程数**（同一进程两发之间实测 5→9）与 **LockCount**
// （这个靶上六条线程全是 0xFFFFFFFF＝-1，不是"每人 42 亿把锁"，见 doc/active/findings.md〈输出契约〉）。
using System.Diagnostics;

Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
Console.WriteLine($"ThreadTarget pid={Environment.ProcessId} bitness={(Environment.Is64BitProcess ? "x64" : "x86")}");

object gate = new();

var waiter = new Thread(() => { lock (gate) { Monitor.Wait(gate); } }) { Name = "waiter" };
var holder = new Thread(() => { lock (gate) { Thread.Sleep(Timeout.Infinite); } }) { Name = "lock-holder" };
var deep = new Thread(() => Level5(Environment.TickCount64)) { Name = "deep-stack" };

foreach (Thread t in new[] { waiter, holder, deep })
{
    t.IsBackground = true;
    t.Start();
}

// 收尾：在本 exe 同目录放一个 stop.flag，靶进程自己退出。回归脚本不必再 kill 进程，
// 也不用为停一个测试靶去找人批命令；三条 worker 都是 IsBackground，主线程一撤就跟着走。
// 判据是"哨兵的写入时间晚于本进程启动"，而不是"文件存在"：**不能删哨兵**——实测多实例时
// 先轮询到的那个把文件删了，后面的实例永远等不到，一个 flag 只能放倒一个进程。
// 用时间戳则一举两得：一次写入放倒当时所有活实例，而上一轮遗留的旧 flag 对新起的实例无效。
var startedAtUtc = DateTime.UtcNow;
string stopFile = Path.Combine(AppContext.BaseDirectory, "stop.flag");
while (true)
{
    try
    {
        if (File.GetLastWriteTimeUtc(stopFile) >= startedAtUtc) break;
    }
    catch (FileNotFoundException) { }
    catch (DirectoryNotFoundException) { }
    Thread.Sleep(300);
}

static void Level5(long seed)
{
    Level4(seed + 1);
    static void Level4(long s) => Level3(s + 1);
    static void Level3(long s) => Level2(s + 1);
    static void Level2(long s) => Level1(s + 1);
    static void Level1(long s) => Level0(s + 1);
    static void Level0(long s)
    {
        while (true) { Thread.Sleep(50); }
    }
}
