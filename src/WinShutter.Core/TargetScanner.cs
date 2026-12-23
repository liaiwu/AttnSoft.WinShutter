using System.Diagnostics;
using Serilog;

namespace AttnSoft.WinShutter.Core;

/// <summary>候选目标枚举：不挂起任何进程，只回答"这台机器上有哪些进程值得采、能不能采"。
/// 有了它，调用方不必先去学别的工具的进程列表读法；`--name` 报"同名多实例"时也拿这份当候选表。</summary>
public static class TargetScanner
{
    /// <summary>默认只列**可能被采**的：有可见主窗，或已加载 CLR（无窗的后台托管进程也算）。
    /// 全量枚举会把几十个系统噪声进程一起塞给调用方。redact=true 时抹掉主窗标题（自由文本，常带业务/路径信息），
    /// 留 pid/名字/位数/是否 .NET/工作集。</summary>
    public static TargetReport Scan(bool all = false, bool redact = false)
    {
        Stopwatch sw = Stopwatch.StartNew();
        List<TargetInfo> list = [];
        foreach (Process p in Process.GetProcesses())
        {
            try
            {
                string title;
                try { title = p.MainWindowTitle; } catch { title = ""; }
                bool? managed = ProcessProbe.IsManaged(p);
                if (!all && title.Length == 0 && managed != true) continue;

                long? ws;
                try { ws = p.WorkingSet64 / (1024 * 1024); } catch { ws = null; }

                list.Add(new TargetInfo
                {
                    Pid = p.Id,
                    Name = p.ProcessName,
                    Title = title.Length == 0 ? null : redact ? $"«redacted:{title.Length}»" : title,
                    Bitness = ProcessProbe.Bitness(p.Id) switch { 4 => "x86", 8 => "x64", _ => null },
                    Managed = managed,
                    WorkingSetMb = ws,
                });
            }
            catch (Exception e)
            {
                // 单个进程读不动不影响整份列表；但也不能把它整个跳过却不吭声。
                Log.Debug("跳过 pid 读取失败的进程: {Type}: {Message}", e.GetType().Name, e.Message);
            }
            finally { p.Dispose(); }
        }

        list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        Log.Information("候选目标枚举完成：{Count} 个（{Mode}{Redact}）用时 {Ms} ms", list.Count,
            all ? "全量" : "只看可能有窗或托管", redact ? "，窗口标题已抹" : "", sw.ElapsedMilliseconds);
        return new TargetReport { Total = list.Count, ElapsedMs = sw.ElapsedMilliseconds, Targets = list };
    }
}

/// <summary>一次候选目标枚举的结果（与采集结果同样走 SchemaVersion 与"缺席＝读不到"约定）。</summary>
public sealed class TargetReport
{
    public int SchemaVersion { get; set; } = CaptureJson.SchemaVersion;
    public int Total { get; set; }
    public long ElapsedMs { get; set; }
    public List<TargetInfo> Targets { get; set; } = [];
}

public sealed class TargetInfo
{
    public int Pid { get; set; }
    public string Name { get; set; } = "";
    /// <summary>主窗口标题；无可见主窗时缺席（不是空串）。</summary>
    public string? Title { get; set; }
    /// <summary>x86 / x64；读不到时缺席（多半是目标完整性级别更高，别当成"不是 .NET"）。</summary>
    public string? Bitness { get; set; }
    /// <summary>是否加载了 CLR；读不到模块时缺席＝无法判断。</summary>
    public bool? Managed { get; set; }
    /// <summary>工作集 MB；读不到时缺席。</summary>
    public long? WorkingSetMb { get; set; }
}
