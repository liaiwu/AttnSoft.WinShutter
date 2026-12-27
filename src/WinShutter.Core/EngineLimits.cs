namespace AttnSoft.WinShutter.Core;

/// <summary>采集上限。Win32 树与 UIA 树共用节点上限，两边超限都如实写进 Warnings，不静默截。</summary>
internal static class EngineLimits
{
    public const int MaxNodes = 5000;
    public const int UiaTimeoutMs = 60_000;

    // 值层的四道闸：一张真实网格实测 9 行 × 65 列，一个单据页 88 个编辑器、43 张候选表——
    // 不封顶的话一份结果能顶几十 MB；超了必须写进 Warnings 与 _meta.values.truncated，不静默截。
    public const int MaxEditors = 2000;
    public const int MaxTables = 40;
    public const int MaxColumns = 300;
    public const int MaxRowsPerTable = 200;
    public const int MaxForms = 60;

    /// <summary>界面上树的棵数与每棵树报出的节点 text 条数（工具不掩码，所以**条数**是唯一的体积闸，
    /// text 本身不截——与单元格里那一份口径一致）。超了写进 <c>TreeViewInfo.TextsTruncated</c> 与 _meta。</summary>
    public const int MaxTreeViews = 40;
    public const int MaxTreeTexts = 200;

    /// <summary>属性袋那一档的两道小闸：袋里那个数组最多看几个引用、一个控件最多检查几条绑定。
    /// 它们只防"新 BCL 形状把整发采集拖没"，到顶不静默——认不出归属就按"袋没解出来"计入
    /// <c>_meta.values.bindingBagsUnread</c>，不会报成"没绑"。</summary>
    public const int MaxBagRefs = 64;
    public const int MaxBindingsPerControl = 32;

    /// <summary>数条数专用的上限，**不借列上限**（300）：借了会把 305 条报成 300 条。
    /// 只有"这个集合上没有计数字段、只能逐个元素数"时才会走到这，走到顶就停并报「≥上限」。</summary>
    public const int MaxListElements = 1000;

    /// <summary>差分每一档最多报几条（编辑器值／表行数／计数各算一档）。超了写进
    /// <c>diff.truncated</c>，不静默——目标在动的时候一秒就能变出几百条，全倒给使用者等于没 diff。</summary>
    public const int MaxDiffEntries = 200;

    // 反查引用链：从每个 GC 根做深度优先，代价随堆大小涨，所以目标数、每条目标的链数、链长都封顶，
    // 整块再给一个时限。超时与截断一律写进 Warnings 与 _meta.referrers——**没报出来不等于没有根**。
    public const int MaxReferrerTargets = 5;
    public const int MaxReferrerPathsPerTarget = 3;
    public const int MaxReferrerChainHops = 32;
    public const int MaxReferrerEdgeLabels = 3;
    public const int ReferrerTimeoutMs = 90_000;
}
