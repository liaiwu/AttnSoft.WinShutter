using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AttnSoft.WinShutter.Core;

/// <summary>不挂起目标就能拿到的进程侧信息：位数、是否加载了 CLR。全部只读 API。
/// 拿不到一律返回 null（＝"无法判断"），**不冒充"不是 .NET"或"不是 x86"**——目标以更高完整性级别
/// 运行时这些调用会 `拒绝访问`，把"读不到"报成"不是"会让调用方彻底找错方向。</summary>
internal static class ProcessProbe
{
    private const ushort MACHINE_UNKNOWN = 0;
    private const ushort MACHINE_I386 = 0x014c;
    private const ushort MACHINE_AMD64 = 0x8664;
    private const ushort MACHINE_ARM64 = 0xAA64;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

    /// <summary>目标位数：4 或 8，读不到返回 null。</summary>
    public static int? Bitness(int pid)
    {
        // 只要 QUERY_LIMITED_INFORMATION：用 Process.Handle 那档（还要 VM_READ）会在更高完整性级别的
        // 目标上白白失败，而位数根本不需要读内存。
        IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            if (!IsWow64Process2(h, out ushort processMachine, out ushort nativeMachine)) return null;
            // 同位数（非 WOW64）时 processMachine 是 UNKNOWN，必须用 nativeMachine 兜底。
            ushort m = processMachine != MACHINE_UNKNOWN ? processMachine : nativeMachine;
            return m switch
            {
                MACHINE_AMD64 or MACHINE_ARM64 => 8,
                MACHINE_I386 => 4,
                _ => null,
            };
        }
        finally { CloseHandle(h); }
    }

    /// <summary>是否加载了 CLR：coreclr.dll（.NET Core/5+）、clr.dll / mscorwks.dll（Framework）、
    /// mscoree.dll（宿主 shim）。读不到模块返回 null，不算"不是 .NET"。</summary>
    public static bool? IsManaged(Process p)
    {
        try
        {
            foreach (ProcessModule m in p.Modules)
            {
                string n = m.ModuleName;
                if (n.Equals("coreclr.dll", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("clr.dll", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("mscorwks.dll", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("mscoree.dll", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
        catch { return null; }
    }
}
