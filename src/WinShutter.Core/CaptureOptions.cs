namespace AttnSoft.WinShutter.Core;

/// <summary>
/// 一次采集的输入。前端（Cli 解析 argv、Mcp 解析 tool 参数）负责把外部表示映射到这里，Core 不做解析。
/// 日志相关（详细程度、是否 JSONL、是否另写文件）不在这里——那是前端的日志策略。
/// </summary>
public sealed class CaptureOptions
{
    /// <summary>活目标进程 pid。与 <see cref="ProcessName"/>、<see cref="DumpPath"/> 三选一；
    /// 由 <see cref="ProcessName"/> 解析出 pid 后引擎会回填这里。</summary>
    public int Pid { get; set; }

    /// <summary>活目标进程名（可不带 .exe，大小写不敏感）。与 Pid、DumpPath 三选一；
    /// 同名多实例时先按是否 .NET 进程、再按有无可见主窗过滤，仍不唯一则报错要求改用 Pid。只对活进程有效，dump 用不了。</summary>
    public string? ProcessName { get; init; }

    /// <summary>离线崩溃转储路径。</summary>
    public string? DumpPath { get; init; }

    /// <summary>手工指定 mscordacwks.dll，用于内网离线场景，避开公共符号服务器。</summary>
    public string? DacPath { get; init; }

    /// <summary>dump 场景下由调用方告知目标位数：x86 / x64（ClrMD 4.x 的 DataTarget 不暴露该信息）。</summary>
    public string? Arch { get; init; }

    /// <summary>true=DataTarget.AttachToProcess（不挂起快照），false=CreateSnapshotAndAttach。</summary>
    public bool Attach { get; init; }

    /// <summary>是否采 Win32 窗口树。</summary>
    public bool Ui { get; init; }

    /// <summary>是否采 UIA 控件树（比 Win32 慢一个数量级，所以是显式开关）。</summary>
    public bool Uia { get; init; }

    /// <summary>采 UIA 树时，<b>节点自身照报、不再往它屏外的子树里下探</b>（默认关；只在 <see cref="Uia"/> 开着时有意义）。
    /// 开它的唯一理由是省 provider 的固定成本（实测每元素 45~74 ms，与请求几个属性无关），
    /// 代价是<b>输出形状变</b>：树里少节点、<c>Path</c> 的 <c>#序号</c> 与 <c>ChildCount</c> 跟着变，
    /// 屏外的列头与菜单项就不在这棵树里了（README「能看到菜单项与列头」那句承诺只在默认档成立）。
    /// ⚠ 判据本身可疑——<c>IsOffscreen</c> 现网实测<b>不可信</b>（状态栏各格正常显示却全报屏外），
    /// 所以这一刀可能把界面上真看得见的子树一起裁掉。裁了几棵每次都在 <c>Warnings</c> 里自述，
    /// 被裁的节点带 <c>ChildrenTrimmed=true</c>；默认档一个节点都不少。</summary>
    public bool UiaTrimOffscreen { get; init; }

    /// <summary>是否走值层：读编辑器控件的值与网格背后的数据表。要多扫一遍托管堆，所以是显式开关；
    /// 不额外挂起目标——用的还是线程那一趟的同一份快照。</summary>
    public bool Values { get; init; }

    /// <summary>反查引用链：按**类型名子串**（大小写不敏感）挑出堆上的对象，报出"从哪个 GC 根、经哪些字段"挂住它。
    /// 会把所有根都走一遍，比值层还重，所以是显式开关、且只追上限内的前几个目标。</summary>
    public string? ReferrersOf { get; init; }

    /// <summary>日志关联用的运行号；留空则引擎自己生成。</summary>
    public string RunId { get; init; } = "";
}
