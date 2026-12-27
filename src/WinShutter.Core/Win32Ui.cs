using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// Win32 侧取证：目标位数判定、GDI/USER 句柄数、窗口树。这一段不依赖 ClrMD，dump 模式给不了的部分自己标 notApplicable。
/// </summary>
internal static class Win32Ui
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    /// <summary>4.8 没有 <c>Marshal.SetLastPInvokeError</c>（那是 .NET Core 才加的），清零只能打 kernel32 那份。
    /// 对 <c>SetLastError=true</c> 的 P/Invoke 来说，"调用前 OS 错误码为零"就是这段需要的全部前提，
    /// 两档在这一发上语义相同（运行时是在调用之后才把 OS 错误码搬进托管槽）。</summary>
    [DllImport("kernel32.dll")] private static extern void SetLastError(uint value);

    // UI 树用的 Win32 部分。常量与语义逐条对着本机 SDK WinUser.h 写：
    // GWL_STYLE=-16（1911 行）、WS_CHILD=0x40000000（2800 行）、WS_VISIBLE=0x10000000（2802 行）、
    // WS_DISABLED=0x08000000（2803 行）、GA_PARENT=1（14902 行）。
    private const int GWL_STYLE = -16;
    private const uint WS_DISABLED = 0x0800_0000, WS_VISIBLE = 0x1000_0000, WS_CHILD = 0x0400_0000;
    private const uint GA_PARENT = 1;

    private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);
    /// <summary>按句柄取窗口标题（跨进程读标准窗口的标题是允许的）。hwnd=0 或读不到一律返回 null——不是空串。</summary>
    public static string? WindowTitle(ulong hwnd)
    {
        if (hwnd == 0) return null;   // 窗体已关/未显示：没有句柄就没有标题，这本身是条信息
        StringBuilder sb = new(512);
        try { return GetWindowText(new IntPtr((long)hwnd), sb, sb.Capacity) > 0 ? sb.ToString() : null; }
        catch { return null; }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern uint GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>**只对活目标**：这个窗口的归属线程（OS 线程号），即创建它的那条线程——系统自己记的账，
    /// 不是从托管栈里的窗口过程帧推断的。返回 0＝问不出来（句柄已销毁、不在本机窗口站里，或
    /// <paramref name="expectedPid"/>&gt;0 时答回的是<b>另一个进程</b>——那是句柄值已被系统回收给别人的窗口，
    /// 这个 tid 长得完全正常却毫不相干，必须当"问不出来"而不是报出去）。
    /// ⚠ 别拿 <b>dump 里读出的句柄值</b>走这条路：那是当年那份快照里的数值（值层那格因此整档闸掉，
    /// 见 <see cref="EditorInfo.WindowThread"/>）。</summary>
    public static uint WindowThreadId(ulong hwnd, uint expectedPid = 0)
    {
        if (hwnd == 0) return 0;
        try
        {
            uint tid = GetWindowThreadProcessId(new IntPtr((long)hwnd), out uint pid);
            if (expectedPid != 0 && pid != expectedPid) return 0;   // 回收复用给别的进程了：不认
            return tid;
        }
        catch { return 0; }
    }
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out WinRect rect);

    private const uint GR_GDIOBJECTS = 0;
    private const uint GR_USEROBJECTS = 1;
    // 常量值取自本机 SDK：WinUser.h:12502-12507。PEAK 两档的 guard 是 WINVER >= 0x0601（Windows 7 起）。
    private const uint GR_GDIOBJECTS_PEAK = 2;
    private const uint GR_USEROBJECTS_PEAK = 4;

    /// <summary>**只对活目标**：位数问操作系统（见 <see cref="ProcessProbe"/>，只要最小权利句柄）。读不到返回 0，
    /// 调用方按 "unknown" 处理。dump 不走这里——ClrMD 从 minidump 头就给了（<c>CaptureEngine.DumpTargetPtr</c>，
    /// 2026-12-27 实测；旧口径"dump 只能由调用方告知、ClrMD 4.x 不暴露该信息"已被推翻）。</summary>
    public static int ResolveTargetPtr(CaptureOptions o)
    {
        int? ptr = ProcessProbe.Bitness(o.Pid);
        if (ptr is null)
        {
            // 同样是"读不到位数"，出路完全相反：进程根本不在（提权没用）vs 在但完整性级别更高。
            // pid 不存在属于调用方指错了目标，走一行提示，不让后面的 ClrMD 抛裸栈（含本机路径）。
            bool alive;
            try { using Process p = Process.GetProcessById(o.Pid); alive = true; }
            catch (ArgumentException) { alive = false; }
            if (!alive)
                throw new TargetLookupException($"pid={o.Pid} 已不存在（进程没在跑，或 pid 填错／已退出）");
            Trace.Warn(Trace.Win32, "读不到 pid={Pid} 的位数——多半是目标以更高完整性级别运行（管理员），本工具不是；" +
                        "请用管理员身份再起一个工具。", o.Pid);
        }
        return ptr ?? 0;
    }

    /// <summary>
    /// GDI / USER 句柄数。WinForms 最致命的一类病灶——"用久了界面画不出、按钮变白块"——判据就是这两个数
    /// 逼近每进程默认配额（GDI、USER 各 10000），而调用栈完全看不出来，所以必须单独取。
    /// </summary>
    public static void ResolveGuiResources(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            Trace.Warn(r.Warnings, Trace.Win32, "GDI/USER 句柄数未采集：GetGuiResources 需要活进程句柄，dump 模式拿不到。");
            return;
        }

        try
        {
            using Process p = Process.GetProcessById(o.Pid);
            r.GdiObjects = GuiResource(r, p.Handle, GR_GDIOBJECTS, "GDIOBJECTS");
            r.UserObjects = GuiResource(r, p.Handle, GR_USEROBJECTS, "USEROBJECTS");
            r.GdiObjectsPeak = GuiResource(r, p.Handle, GR_GDIOBJECTS_PEAK, "GDIOBJECTS_PEAK");
            r.UserObjectsPeak = GuiResource(r, p.Handle, GR_USEROBJECTS_PEAK, "USEROBJECTS_PEAK");
        }
        catch (Exception e)
        {
            Trace.Warn(r.Warnings, Trace.Win32, $"读取 GDI/USER 句柄数失败（不影响取栈）: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>
    /// GetGuiResources 调用失败同样返回 0，不先清零错误码就没法把"真的一个句柄都没有"（无窗口站的服务进程）
    /// 和"调用失败"区分开——又是一类不报错的错值。
    /// </summary>
    private static uint? GuiResource(CaptureReport r, IntPtr process, uint flags, string what)
    {
        SetLastError(0);
        uint count = GetGuiResources(process, flags);
        if (count != 0) return count;

        int err = Marshal.GetLastWin32Error();
        if (err == 0) return 0;

        Trace.Warn(r.Warnings, Trace.Win32, $"GetGuiResources({what}) 失败：Win32 错误 {err}（服务进程无窗口站、或系统版本不支持 PEAK 档）。");
        return null;
    }

    /// <summary>
    /// UI 控件树（纯 Win32，不依赖 ClrMD）：每个节点带一条从顶层窗口到它自己的路径，
    /// 可见性按祖先链算——IsWindowVisible 只看自身 WS_VISIBLE，未激活 tab 页里的控件照样返回真，
    /// 所以必须逐级与祖先的 WS_VISIBLE 相与，否则会把没显示的控件报成"界面上有"。
    /// </summary>
    public static void ResolveUi(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            Trace.Warn(r.Warnings, Trace.Win32, "UI 树未采集：枚举窗口需要活进程，dump 模式拿不到。");
            return;
        }

        // 这两个必须声明在 try 之外：末尾的 Build/Add 是方法体级的局部函数，看不见 try 块内部的变量。
        Dictionary<IntPtr, Wnd> raw = [];
        List<IntPtr> topList = [];

        try
        {
            using Process p = Process.GetProcessById(o.Pid);

            // 回调委托必须用局部变量托住并在枚举后 KeepAlive，否则枚举中途可能被 GC 回收（崩在 native 回调里）。
            EnumProc onChild = (h, _) => { Add(h); return true; };
            EnumProc onTop = (h, _) =>
            {
                topList.Add(h);
                Add(h);
                EnumChildWindows(h, onChild, IntPtr.Zero);
                return true;
            };
            foreach (ProcessThread pt in p.Threads)
                EnumThreadWindows((uint)pt.Id, onTop, IntPtr.Zero);
            GC.KeepAlive(onTop);
            GC.KeepAlive(onChild);

            if (raw.Count > EngineLimits.MaxNodes)
            {
                Trace.Warn(r.Warnings, Trace.Win32, $"窗口节点 {raw.Count} 个超过上限 {EngineLimits.MaxNodes}，UI 树未输出。");
                Trace.Unread(r, Trace.Win32, "win32.ui");
                return;
            }

            // EnumChildWindows 是扁平返回所有后代、不给层级，父子关系得自己用 GetAncestor(GA_PARENT) 还原。
            foreach (Wnd w in raw.Values)
                w.Parent = w.IsChild ? raw.GetValueOrDefault(GetAncestor(w.H, GA_PARENT)) : null;

            foreach (Wnd w in raw.Values)
            {
                w.VisibleForReal = w.SelfVisible;
                for (Wnd? a = w.Parent; a is not null; a = a.Parent) w.VisibleForReal &= a.SelfVisible;
                Wnd root = w;
                while (root.Parent is not null) root = root.Parent;
                w.Minimized = IsIconic(root.H);
            }

            r.Ui = [.. topList.Select((h, i) => Build(raw[h], "", i, 0))];
            int real = raw.Values.Count(v => v.VisibleForReal);
            int fake = raw.Values.Count(v => v.SelfVisible && !v.VisibleForReal);
            Trace.Warn(r.Warnings, Trace.Win32, $"UI 树：顶层窗口 {topList.Count} 个、节点 {raw.Count} 个；其中真可见 {real} 个、" +
                           $"自身 WS_VISIBLE 但被隐藏祖先（如未激活 tab 页）挡住 {fake} 个；" +
                           "同一父节点下的兄弟按位置（上→下、左→右）排序，Z 序只在顶层窗口那层保留。");
        }
        catch (Exception e)
        {
            Trace.Warn(r.Warnings, Trace.Win32, $"采集 UI 树失败（不影响取栈）: {e.GetType().Name}: {e.Message}");
            Trace.Unread(r, Trace.Win32, "win32.ui");
        }

        // 不能声明成 static：它要闭包捕获 raw。
        // ordinal：匿名节点（没窗口文本的 panel 一类）在兄弟中的位置，拼成 Window.8#2 这样才可指位；
        // Win32 层拿不到控件 Name 的节点占大多数，不编号则整条路径全是重复的 Window.8，等于没说。
        UiNode Build(Wnd w, string parentPath, int ordinal, int depth)
        {
            string seg = NodePath.Seg(w.Text.Length > 0 ? w.Text : $"{w.ShortClass}#{ordinal}");
            string path = NodePath.Join(parentPath, seg);
            List<UiNode> kids =
            [
                .. raw.Values.Where(v => v.Parent?.H == w.H)
                             .OrderBy(v => v.Rc.Top).ThenBy(v => v.Rc.Left)
                             .Select((v, i) => Build(v, path, i, depth + 1)),
            ];
            return new UiNode
            {
                Path = path,
                Hwnd = $"0x{w.H:x}",
                Class = w.ShortClass,
                Text = w.Text,
                Depth = depth,
                SelfVisible = w.SelfVisible,
                VisibleForReal = w.VisibleForReal,
                Enabled = w.Enabled,
                Minimized = w.Minimized,
                ChildCount = kids.Count,
                Rect = FormattableString.Invariant($"{w.Rc.Width}x{w.Rc.Height}+{w.Rc.Left}+{w.Rc.Top}"),
                Children = kids,
            };
        }

        void Add(IntPtr h)
        {
            if (raw.ContainsKey(h)) return;
            var t = new StringBuilder(256);
            GetWindowText(h, t, t.Capacity);
            var c = new StringBuilder(256);
            GetClassName(h, c, c.Capacity);
            GetWindowRect(h, out WinRect rc);
            uint style = GetWindowLong(h, GWL_STYLE);
            raw[h] = new Wnd(h, c.ToString(), t.ToString(), rc,
                             (style & WS_VISIBLE) != 0, (style & WS_CHILD) != 0, (style & WS_DISABLED) == 0);
        }
    }

    /// <summary>枚举窗口时的原始记录，父子与可见性是枚举完再补算的。</summary>
    private sealed class Wnd(IntPtr h, string className, string text, WinRect rc,
                             bool selfVisible, bool isChild, bool enabled)
    {
        public IntPtr H { get; } = h;
        public string Class { get; } = className;
        public string Text { get; } = text;
        public WinRect Rc { get; } = rc;
        public bool SelfVisible { get; } = selfVisible;
        public bool IsChild { get; } = isChild;
        public bool Enabled { get; } = enabled;
        public Wnd? Parent { get; set; }
        public bool VisibleForReal { get; set; }
        public bool Minimized { get; set; }

        // WinForms 子窗口类名一律是 WindowsForms10.Window.8.app.0.<hash>_rN_adM，
        // 去掉这层噪音只剩 Window.8 / EDIT / STATIC / .b. 之类，才认得出个大概。
        public string ShortClass { get; } = Short(className);

        private static string Short(string clazz)
        {
            string s = clazz.StartsWith("WindowsForms10.", StringComparison.Ordinal) ? clazz.Substring(15) : clazz;
            int cut = s.IndexOf(".app.", StringComparison.Ordinal);
            return cut > 0 ? s.Substring(0, cut) : s;
        }
    }

    private struct WinRect
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }
}
