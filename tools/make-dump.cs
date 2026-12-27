// make-dump.cs - write a full-memory minidump of a running Windows process (dbghelp MiniDumpWriteDump).
//
//   dotnet run tools\make-dump.cs -- <pid> <out.dmp>
//
// Why this exists: to reproduce the --dump path of WinShutter without a debugger installed.
//   * comsvcs.dll MiniDump works but its dmp ACL only grants SYSTEM/Administrators, so a
//     non-elevated WinShutter cannot read the file it just made.
//   * the createdump.exe under Microsoft.NETCore.App no longer accepts a pid argument;
//     the Windows Performance Toolkit copy accepts one, but it is not on every machine.
//   * MiniDumpWriteDump with FullMemory gives a normal file ACL and is what this file calls.
//
// This is a single-file .NET app: run it with `dotnet run <file.cs>` (SDK 10+). It is NOT a
// project: it is not in AttnSoft.WinShutter.slnx and adds nothing to the product build.
// It only reads the target (OpenProcess with PROCESS_VM_READ | PROCESS_QUERY_INFORMATION and the
// debug privilege for PDB walking, then MiniDumpWriteDump); the target keeps running normally.
//
// Note: a dump is only readable by WinShutter when the reader and the dump's CLR runtime are the
// same build (WinShutter refuses a mismatched dac on purpose: a wrong dac silently misreads).
// The dac of the machine that made the dump is usually still next to that machine's runtime, e.g.
// C:\Windows\Microsoft.NET\Framework64\v4.0.30319\mscordacwks.dll (use Framework\ for x86 targets).
//
// BITNESS OF THE WRITER MATTERS. The dump's SystemInfo stream says what the WRITER's machine looked like,
// not what the target process was: dump a 32-bit process with this file built as x64 and the header records
// x64 - measured on this machine, and no flag on the reading side fixes it (the dac validates against that
// same header). For a 32-bit target build the writer as x86 too:
//
//   dotnet run tools\make-dump.cs -a x86 -- <pid> <out.dmp>
//
// The tool detects the mismatch and prints a WARNING (it still writes the file - WinDbg reads those dumps).

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: dotnet run tools\\make-dump.cs -- <pid> <out.dmp>");
    return 2;
}
if (!int.TryParse(args[0], out int pid))
{
    Console.Error.WriteLine("pid must be a number: " + args[0]);
    return 2;
}
string outPath = args[1];

// FullMemory | WithHandleData | WithUnloadedModules | WithProcessThreadData | WithMemoryInfo
uint flags = 0x00000002 | 0x00000004 | 0x00000020 | 0x00001000 | 0x00200000;
Native.EnableDebugPrivilege();
try
{
    using SafeFileHandle hFile = File.OpenHandle(outPath, FileMode.Create, FileAccess.Write, FileShare.None);
    using SafeFileHandle hProc = Native.OpenProcess(0x0010 | 0x0400 | 0x0020 | 0x0800, false, pid);
    if (hProc.IsInvalid)
    {
        Console.Error.WriteLine($"OpenProcess failed, Win32 error {Marshal.GetLastPInvokeError()} (elevated target? wrong pid?)");
        return 3;
    }
    // The minidump's SystemInfo stream records the WRITER's view of the machine, not the target's:
    // a 64-bit writer dumping a 32-bit process writes "AMD64" there, and WinShutter then reads the dump
    // as x64 - including the dac loader, which validates against that header, so both --arch and --dac
    // fail (0x80131c30). WinDbg copes with such dumps; don't abort the write for them, just say it out loud.
    if (Environment.Is64BitProcess && Native.IsWow64Process(hProc, out bool targetIs32) && targetIs32)
        Console.Error.WriteLine("WARNING: target is 32-bit while this writer is 64-bit -> the dump header will say x64, " +
                                "and WinShutter cannot read that dump (the dac follows the header). Rerun with: " +
                                "dotnet run tools\\make-dump.cs -a x86 -- " + pid + " " + outPath);

    bool ok = Native.MiniDumpWriteDump(hProc, pid, hFile, flags, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
    if (!ok)
    {
        Console.Error.WriteLine($"MiniDumpWriteDump failed, Win32 error {Marshal.GetLastPInvokeError()}");
        return 4;
    }
    Console.WriteLine($"dump ok -> {outPath}");
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine($"{e.GetType().Name}: {e.Message}");
    return 1;
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] struct Luid { public long Value; }
    [StructLayout(LayoutKind.Sequential)] struct TkPrivilege { public int Count; public Luid Luid; public int Attributes; }

    [DllImport("kernel32.dll", SetLastError = true)] public static extern SafeFileHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool IsWow64Process(SafeFileHandle hProcess, out bool wow64);
    [DllImport("dbghelp.dll", SetLastError = true)] public static extern bool MiniDumpWriteDump(SafeFileHandle hProcess, int pid, SafeFileHandle hFile, uint flags, IntPtr ex, IntPtr cs, IntPtr ue);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, uint access, out SafeFileHandle tok);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string? host, string name, out Luid luid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(SafeFileHandle tok, bool disableAll, ref TkPrivilege newState, int len, IntPtr prev, IntPtr ret);

    public static void EnableDebugPrivilege()
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x0020 | 0x0008, out SafeFileHandle tok)) return;
        if (LookupPrivilegeValue(null, "SeDebugPrivilege", out Luid luid))
        {
            var tp = new TkPrivilege { Count = 1, Luid = luid, Attributes = 0x00000002 };
            AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        tok.Dispose();
    }
}
