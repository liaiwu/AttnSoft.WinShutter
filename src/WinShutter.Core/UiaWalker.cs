using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows.Automation;

namespace AttnSoft.WinShutter.Core;

/// <summary>
/// UIA 控件树：真名来自 AutomationId（WinForms/DevExpress 填的就是控件 Name），Name 是界面上的显示标签，
/// 另外能看到 Win32 路线完全看不到的菜单项与表格列头。慢 Win32 一个数量级，所以是显式开关。
/// </summary>
internal static class UiaWalker
{
    /// <summary>UIA 客户端要求 STA 线程；另加超时上限——目标 UI 线程不响应时 UIA 调用会阻塞，
    /// 而"界面卡死"正是最需要它的场合，不能让它把整个取证拖没。</summary>
    public static void Resolve(CaptureOptions o, CaptureReport r)
    {
        if (o.DumpPath is not null)
        {
            r.Warnings.Add("UIA 树未采集：UI Automation 需要活进程，dump 模式拿不到。");
            return;
        }

        Stopwatch sw = Stopwatch.StartNew();
        // 结果只在遍历完全结束后通过一次引用赋值发布：超时后 worker 仍在跑，不能让它继续改我们正在序列化的树/计数。
        WalkResult? result = null;

        Thread worker = new(() =>
        {
            try
            {
                List<UiANode> roots = [];
                UiaStats st = new();
                Walk(o.Pid, roots, st);
                result = new WalkResult(roots, st, null);
            }
            catch (Exception e)
            {
                result = new WalkResult([], new UiaStats(), e);
            }
        })
        { IsBackground = true };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        bool finished = worker.Join(EngineLimits.UiaTimeoutMs);

        if (!finished)
        {
            r.Warnings.Add($"采集 UIA 树超时（>{EngineLimits.UiaTimeoutMs / 1000} s，目标 UI 线程可能没在响应），本次 UIA 树未输出；" +
                           "线程/栈与 Win32 结果不受影响。");
            r.Meta.Unread.Add("uia.ui");
            return;
        }
        // Join 返回后 worker 已结束，交接的结果可见。
        WalkResult res = result!;
        if (res.Error is not null)
        {
            r.Warnings.Add($"采集 UIA 树失败（不影响取栈）: {res.Error.GetType().Name}: {res.Error.Message}");
            r.Meta.Unread.Add("uia.ui");
            return;
        }

        UiaStats st = res.Stats;
        r.UiA = res.Roots;
        r.Warnings.Add($"UIA 树：节点 {st.Nodes} 个、真名 AutomationId {st.RealId} 个、数字型 id {st.NumericId} 个" +
                       "（WinForms 拿 HWND 顶上去的，不是真名，已按全数字判出来并标 IsRealName=false）、" +
                       $"带 Name {st.WithName} 个、屏外 {st.Offscreen} 个、属性读取失败 {st.Errors} 次；用时 {sw.ElapsedMilliseconds} ms。" +
                       (st.Nodes >= EngineLimits.MaxNodes ? $" 已达节点上限 {EngineLimits.MaxNodes}，树不完整。" : ""));
    }

    private static void Walk(int pid, List<UiANode> roots, UiaStats st)
    {
        // 只取本进程的顶层窗口再往下走。顺着根窗口的兄弟链走会把别的进程的窗口也遍历进来（实测混进过系统设置类窗口）。
        var wins = AutomationElement.RootElement.FindAll(
            TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
        foreach (AutomationElement w in wins)
        {
            if (st.Nodes >= EngineLimits.MaxNodes) break;
            roots.Add(Build(w, "", roots.Count, 0, st));
        }
    }

    private static UiANode Build(AutomationElement e, string parentPath, int ordinal, int depth, UiaStats st)
    {
        st.Nodes++;
        string id = "", name = "", controlType = "?", rect = "";
        bool offscreen = false;
        int hwnd = 0;
        try
        {
            var c = e.Current;
            id = c.AutomationId;
            name = c.Name;
            offscreen = c.IsOffscreen;
            controlType = c.ControlType?.ProgrammaticName?.Replace("ControlType.", "") ?? "?";
            rect = c.BoundingRectangle.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            // 元素在遍历过程中失效会抛 InvalidOperationException，不包起来整棵树走到那儿就崩（实测第一发就崩在这）。
            st.Errors++;
            controlType = "(属性读不出:" + ex.GetType().Name + ")";
        }
        // 单独包一层：有些元素读 NativeWindowHandle 会抛，不能让它把上面那几项一起带崩。
        try { hwnd = e.Current.NativeWindowHandle; } catch { st.Errors++; }

        bool real = id.Length > 0 && !id.All(char.IsDigit);
        if (real) st.RealId++;
        else if (id.Length > 0) st.NumericId++;
        if (name.Length > 0) st.WithName++;
        if (offscreen) st.Offscreen++;

        string rawSeg = real ? id : name.Length > 0 ? name : $"{controlType}#{ordinal}";
        string path = NodePath.Join(parentPath, NodePath.Seg(rawSeg));

        List<UiANode> kids = [];
        if (st.Nodes < EngineLimits.MaxNodes)
        {
            AutomationElement? child = Safe(() => TreeWalker.ControlViewWalker.GetFirstChild(e), st);
            while (child is not null && st.Nodes < EngineLimits.MaxNodes)
            {
                kids.Add(Build(child, path, kids.Count, depth + 1, st));
                AutomationElement cur = child;
                child = Safe(() => TreeWalker.ControlViewWalker.GetNextSibling(cur), st);
            }
        }

        return new UiANode
        {
            Path = path,
            Depth = depth,
            ControlType = controlType,
            AutomationId = id,
            Name = name,
            IsRealName = real,
            IsOffscreen = offscreen,
            NativeHwnd = hwnd,
            Rect = rect,
            ChildCount = kids.Count,
            Children = kids,
        };
    }

    private static T? Safe<T>(Func<T> f, UiaStats st) where T : class
    {
        try { return f(); } catch { st.Errors++; return null; }
    }

    private sealed record WalkResult(List<UiANode> Roots, UiaStats Stats, Exception? Error);

    private sealed class UiaStats
    {
        public int Nodes, RealId, NumericId, WithName, Offscreen, Errors;
    }
}
