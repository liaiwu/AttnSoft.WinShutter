namespace AttnSoft.WinShutter.Core;

/// <summary>采集上限。Win32 树与 UIA 树共用节点上限，两边超限都如实写进 Warnings，不静默截。</summary>
internal static class EngineLimits
{
    public const int MaxNodes = 5000;
    public const int UiaTimeoutMs = 60_000;
}
