namespace AttnSoft.WinShutter.Core;

/// <summary>Core 自述的唯一出口：一次调用同时写两汇——日志流（带子系统段）与结果里的 <c>Warnings</c>／<c>_meta.unread</c>。
///
/// 为什么要收成一处：从前"进结果"与"进日志"是两次手写，于是两边各说一套。本仓库真栽过的样子是
/// 现网只拿得到结果 JSON、日志留在 host 的 stderr 里，同一件事一句有一句没有（UIA 超时那一路从前
/// 只在结果里留话，worker 后来到底有没有收手日志里查无一句，2026-12-25 才补上）。剩下那些只写日志的
/// （进度、计时、逐格读不出）走 Debug/Info 两档，本来就不该进结果。
///
/// 子系统段（<c>sub</c>）是给日志分面用的：同一发采集里 <c>uia</c> 与 <c>values</c> 的行数差一个数量级，
/// 没有这一段就没法只看一根。它**只加在日志那一侧**——结果里的 <c>Warnings</c> 文本一个字节都不动，
/// 那些句子是靶头注释与 <c>test/README.md</c> 里写死的回归 oracle，加前缀等于把整套期望值重排，
/// 换来的只有"看着整齐"。
///
/// 命名空间刻意留在 <c>AttnSoft.WinShutter.Core</c>（文件虽在 Logging/ 下）：Core 九个文件都要用它，
/// 各自补一条 using 是纯噪声。</summary>
public static class Trace
{
    // 子系统名。写死成常量而不是各文件自己传字符串：日志里同一根出现 "uia" 与 "UIA" 两种写法，
    // 分面就漏行——这正是本仓库"两个清单没跟着代码走"栽过的同类。
    public const string Core = "core", Target = "target", Clr = "clr", Win32 = "win32",
                        Uia = "uia", Values = "values", Resolver = "resolver",
                        Referrer = "referrer", Path = "path",
                        Cli = "cli", Mcp = "mcp";

    private static Serilog.ILogger Sub(string sub) => Serilog.Log.ForContext("sub", sub);

    // 模板与参数原样转给 Serilog，结构化占位符（{Nodes} 那些）继续可用。
    public static void Debug(string sub, string messageTemplate, params object?[] args) => Sub(sub).Debug(messageTemplate, args);
    public static void Info(string sub, string messageTemplate, params object?[] args) => Sub(sub).Information(messageTemplate, args);
    public static void Warn(string sub, string messageTemplate, params object?[] args) => Sub(sub).Warning(messageTemplate, args);
    public static void Error(string sub, string messageTemplate, params object?[] args) => Sub(sub).Error(messageTemplate, args);
    public static void Error(string sub, Exception e, string messageTemplate, params object?[] args) => Sub(sub).Error(e, messageTemplate, args);
    public static void Fatal(string sub, Exception e, string messageTemplate, params object?[] args) => Sub(sub).Fatal(e, messageTemplate, args);

    /// <summary>同一句写进结果里那一串给人读的句子（<c>Warnings</c>／<c>_meta.*.truncated</c> 都是这一个形状）
    /// 与日志。形参不收 <see cref="CaptureReport"/> 而收清单本身，是为了让 <c>rep.Truncated</c> 这类
    /// _meta 里的子清单走同一个入口——它们同样"该在日志里也有一句"。</summary>
    public static void Warn(IList<string> lines, string sub, string message)
    {
        lines.Add(message);
        Sub(sub).Warning("{Message:l}", message);
    }

    /// <summary>同上，但日志走 Error 档：调用点本来就是"这块彻底没戏"（如反查引用链整体失败）时，
    /// 不该因为要顺手写进结果就把日志降成 WRN——查日志的人按 ERR 捞过一遍才算看过。</summary>
    public static void Error(IList<string> lines, string sub, string message)
    {
        lines.Add(message);
        Sub(sub).Error("{Message:l}", message);
    }

    /// <summary>写进 <c>_meta.unread</c> 并在日志留一句（Debug：每一个 unread 旁边本来都有一条 Warnings，
    /// 那一发已经把话说完了，这里只是让"没读到"在日志里也能单独查）。</summary>
    public static void Unread(CaptureReport r, string sub, params string[] tokens)
    {
        foreach (string t in tokens) r.Meta.Unread.Add(t);
        Sub(sub).Debug("本次没读到：{Tokens}", string.Join(", ", tokens));
    }
}
