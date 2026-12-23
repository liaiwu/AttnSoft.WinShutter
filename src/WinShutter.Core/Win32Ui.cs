using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// Win32 侧取证：目标位数判定、GDI/USER 句柄数、窗口树。这一段不依赖 ClrMD，dump 模式给不了的部分自己标 notApplicable。
/// </summary>
internal static class Win32Ui
{
    private const ushort IMAGE_FILE_MACHINE_UNKNOWN = 0;
    private const ushort IMAGE_FILE_MACHINE_I386 = 0x014c;
    private const ushort IMAGE_FILE_MACHINE_AMD64 = 0x8664;
    private const ushort IMAGE_FILE_MACHINE_ARM64 = 0xAA64;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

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
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder className, int maxCount);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern uint GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out WinRect rect);

    private const uint GR_GDIOBJECTS = 0;
    private const uint GR_USEROBJECTS = 1;
    // 常量值取自本机 SDK：WinUser.h:12502-12507。PEAK 两档的 guard 是 WINVER >= 0x0601（Windows 7 起）。
    private const uint GR_GDIOBJECTS_PEAK = 2;
    private const uint GR_USEROBJECTS_PEAK = 4;

    /// <summary>进程位数：attach 问操作系统，dump 只能由调用方告知（ClrMD 4.x 的 DataTarget 不暴露该信息）。</summary>
    public static int ResolveTargetPtr(CaptureOptions o)
    {
        if (o.DumpPath is not null)
            return o.Arch switch { "x86" => 4, "x64" => 8, _ => 0 };

        try
        {
            using Process p = Process.GetProcessById(o.Pid);
            // IsWow64Process2 的语义（实测踩到）：目标与系统同位数（非 WOW64）时 processMachine 返回
            // IMAGE_FILE_MACHINE_UNKNOWN，此时目标位数等于系统位数，必须用 nativeMachine 兜底，
            // 否则 64 位目标一律被误判为"unknown"。
            if (IsWow64Process2(p.Handle, out ushort processMachine, out ushort nativeMachine))
            {
                ushort m = processMachine != IMAGE_FILE_MACHINE_UNKNOWN ? processMachine : nativeMachine;
                return m switch
                {
                    IMAGE_FILE_MACHINE_AMD64 or IMAGE_FILE_MACHINE_ARM64 => 8,
                    IMAGE_FILE_MACHINE_I386 => 4,
                    _ => 0,
                };
            }
        }
        catch (Exception e)
        {
            Log.Warning("读取目标位数失败（不影响取栈）: {Type}: {Message}", e.GetType().Name, e.Message);
        }

        return 0;
    }

    /// <summary>
    /// GDI / USER 句柄数。WinForms 最致命的一类病灶——"用久了界面画不出、按钮变白块"——判据就是这两个数
    /// 逼近每进程默认配额（GDI、USER 各 10000），而调用栈完全看不出来，所以必须单独取。
    /// </summary>
    public static void ResolveGuiResources(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            r.Warnings.Add("GDI/USER 句柄数未采集：GetGuiResources 需要活进程句柄，dump 模式拿不到。");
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
            r.Warnings.Add($"读取 GDI/USER 句柄数失败（不影响取栈）: {e.GetType().Name}: {e.Message}");
        }
    }

    /// <summary>
    /// GetGuiResources 调用失败同样返回 0，不先清零错误码就没法把"真的一个句柄都没有"（无窗口站的服务进程）
    /// 和"调用失败"区分开——又是一类不报错的错值。
    /// </summary>
    private static uint? GuiResource(CaptureReport r, IntPtr process, uint flags, string what)
    {
        Marshal.SetLastPInvokeError(0);
        uint count = GetGuiResources(process, flags);
        if (count != 0) return count;

        int err = Marshal.GetLastPInvokeError();
        if (err == 0) return 0;

        r.Warnings.Add($"GetGuiResources({what}) 失败：Win32 错误 {err}（服务进程无窗口站、或系统版本不支持 PEAK 档）。");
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
            r.Warnings.Add("UI 树未采集：枚举窗口需要活进程，dump 模式拿不到。");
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
                r.Warnings.Add($"窗口节点 {raw.Count} 个超过上限 {EngineLimits.MaxNodes}，UI 树未输出。");
                r.Meta.Unread.Add("win32.ui");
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
            r.Warnings.Add($"UI 树：顶层窗口 {topList.Count} 个、节点 {raw.Count} 个；其中真可见 {real} 个、" +
                           $"自身 WS_VISIBLE 但被隐藏祖先（如未激活 tab 页）挡住 {fake} 个；" +
                           "同一父节点下的兄弟按位置（上→下、左→右）排序，Z 序只在顶层窗口那层保留。");
        }
        catch (Exception e)
        {
            r.Warnings.Add($"采集 UI 树失败（不影响取栈）: {e.GetType().Name}: {e.Message}");
            r.Meta.Unread.Add("win32.ui");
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
            string s = clazz.StartsWith("WindowsForms10.", StringComparison.Ordinal) ? clazz[15..] : clazz;
            int cut = s.IndexOf(".app.", StringComparison.Ordinal);
            return cut > 0 ? s[..cut] : s;
        }
    }

    private struct WinRect
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }
}
