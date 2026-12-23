namespace AttnSoft.WinShutter.Core;

/// <summary>按进程名定位目标失败（不存在、同名且无法唯一确定、同名者都不是托管进程，或无法读取模块判不定）。
/// 这是操作者改一下参数就能解决的事，不是崩溃：前端/引擎只应给一行可操作的提示，别把堆栈连本机路径一起甩出来。</summary>
public sealed class TargetLookupException(string message) : ArgumentException(message);
