using System.Text.Json.Serialization;

namespace AttnSoft.WinShutter.Core;

/// <summary>一次采集的结果。Cli 与 Mcp 共用这一份契约（见 <see cref="CaptureJson"/>），所以字段只增不改义。</summary>
public sealed class CaptureReport
{
    /// <summary>契约版本。消费方据此判断字段语义，破坏性改名要跳号。</summary>
    public int SchemaVersion { get; set; } = CaptureJson.SchemaVersion;

    public string Mode { get; set; } = "snapshot";
    public int ProcessId { get; set; }
    public string ProcessName { get; set; } = "";
    public bool ToolIs64 { get; set; }
    public int TargetPtr { get; set; }
    public string ToolBitness => ToolIs64 ? "x64" : "x86";
    public string TargetBitness => TargetPtr switch { 8 => "x64", 4 => "x86", _ => "unknown" };
    /// <summary>true=同位数，false=不匹配。null=目标位数没读到（dump 未给 arch 或探测失败），
    /// 与 <see cref="TargetBitness"/> 的 "unknown" 对齐——序列化时按 null 省略，不伪装成 true。</summary>
    public bool? ArchitectureMatch => TargetPtr == 0 ? null : (TargetPtr == 8) == ToolIs64;
    public int DeadThreadRecords { get; set; }
    public uint? GdiObjects { get; set; }
    public uint? UserObjects { get; set; }
    public uint? GdiObjectsPeak { get; set; }
    public uint? UserObjectsPeak { get; set; }
    public List<RuntimeInfo> Runtimes { get; set; } = [];
    public List<ThreadInfo> Threads { get; set; } = [];
    public List<UiNode>? Ui { get; set; }
    public List<UiANode>? UiA { get; set; }
    public List<string> Warnings { get; set; } = [];
    [JsonPropertyName("_meta")] public CaptureMeta Meta { get; set; } = new();
}

/// <summary>自述块：这份结果的覆盖率、这次跑的用时与关键决策，让 agent 判"是真空还是没读到"。</summary>
public sealed class CaptureMeta
{
    public string RunId { get; set; } = "";
    public bool Redacted { get; set; }
    public long ElapsedMs { get; set; }
    public string Flavor { get; set; } = "";
    public string ReadProfile { get; set; } = "";
    public string Dac { get; set; } = "auto";
    public string? Walker { get; set; }
    public long? UiMs { get; set; }
    public long? UiaMs { get; set; }
    public int? UiNodes { get; set; }
    public int? UiaNodes { get; set; }
    public List<string> Unread { get; set; } = [];          // 这次没读到的（控件的值等，后续补上）
    public List<string> NotApplicable { get; set; } = [];   // 本模式压根给不了（dump 下的 ui/uia/gdi）
}

public sealed class RuntimeInfo
{
    public string Version { get; set; } = "";
    public string Flavor { get; set; } = "";
}

public sealed class ThreadInfo
{
    public uint OsThreadId { get; set; }
    public int ManagedThreadId { get; set; }
    public bool IsGcThread { get; set; }
    public bool IsFinalizer { get; set; }
    /// <summary>该线程当前持有几把托管锁（monitor）。取不出时字段缺席（见 _meta.unread 的 clr.lockCount），
    /// 不是 0——ClrMD 在这档给的是 -1 哨兵，转成无符号会显示成 4294967295。</summary>
    public int? LockCount { get; set; }
    public string Address { get; set; } = "";
    public string? CurrentException { get; set; }
    public string StackBase { get; set; } = "";
    public string StackLimit { get; set; } = "";
    public string? StackError { get; set; }
    public List<FrameInfo> Stack { get; set; } = [];
}

public sealed class FrameInfo
{
    public string Ip { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>UI 树节点。Path 就是"这控件在哪儿"的答案，例：订单录入/查询条件/lc/请输入搜索内容...</summary>
public sealed class UiNode
{
    public string Path { get; set; } = "";
    public int Depth { get; set; }
    public string Hwnd { get; set; } = "";
    public string Class { get; set; } = "";
    public string Text { get; set; } = "";
    public bool SelfVisible { get; set; }
    public bool VisibleForReal { get; set; }
    public bool Enabled { get; set; }
    public bool Minimized { get; set; }
    public int ChildCount { get; set; }
    public string Rect { get; set; } = "";
    public List<UiNode> Children { get; set; } = [];
}

/// <summary>UIA 节点。与 UiNode（Win32）语义不同：带 ControlType 与界面文字 Name；
/// 这里的 IsOffscreen 原样记录但不作可见性判据（实测不可信），真可见性只认 Win32 的 VisibleForReal。</summary>
public sealed class UiANode
{
    public string Path { get; set; } = "";
    public int Depth { get; set; }
    public string ControlType { get; set; } = "";
    public string AutomationId { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsRealName { get; set; }
    public bool IsOffscreen { get; set; }
    /// <summary>元素的宿主 HWND（0＝这个节点没有窗口载体，比如纯布局/自绘元素）。
    /// 有了它，UIA 真名就能跟 ClrMD 从托管层读到的值对上是同一个控件。</summary>
    public int NativeHwnd { get; set; }
    public string Rect { get; set; } = "";
    public int ChildCount { get; set; }
    public List<UiANode> Children { get; set; } = [];
}

/// <summary>Path 的拼接约定：以 '/' 分段；段内的 '/' 换成 '∕'，否则一条路径会被拆成两段、
/// 按 '/' 数出来的 Depth 也会错。脱敏后重建 Path 同样依赖"父子路径前缀"这条约定。</summary>
internal static class NodePath
{
    public const char Sep = '/';
    public static string Seg(string s) => s.Replace(Sep, '∕');
    public static string Join(string parent, string seg) => parent.Length == 0 ? seg : $"{parent}{Sep}{seg}";
}
