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
}
