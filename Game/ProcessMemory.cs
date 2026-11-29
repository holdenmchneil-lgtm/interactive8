using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Interactive8.Game;

public sealed class MemoryAccessException : Exception
{
    public MemoryAccessException(string message) : base(message) { }
}

/// <summary>Thin ReadProcessMemory / WriteProcessMemory wrapper around the FF8 process.</summary>
public sealed class ProcessMemory : IDisposable
{
    private const uint ProcessVmRead = 0x0010;
    private const uint ProcessVmWrite = 0x0020;
    private const uint ProcessVmOperation = 0x0008;
    private const uint ProcessQueryInformation = 0x0400;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, int size, out int bytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr process, IntPtr address, byte[] buffer, int size, out int bytesWritten);

    private readonly IntPtr _handle;
    private readonly Process _process;

    public long ModuleBase { get; }
    /// <summary>Full path of FF8_EN.exe, used to find the game folder.</summary>
    public string? ExePath { get; private set; }

    private ProcessMemory(Process process, IntPtr handle, long moduleBase)
    {
        _process = process;
        _handle = handle;
        ModuleBase = moduleBase;
    }

    public static ProcessMemory? TryAttach(string processName)
    {
        foreach (var process in Process.GetProcessesByName(processName))
        {
            try
            {
                var handle = OpenProcess(
                    ProcessVmRead | ProcessVmWrite | ProcessVmOperation | ProcessQueryInformation,
                    false, process.Id);
                if (handle == IntPtr.Zero) continue;

                // While the game is still starting, MainModule can return the wrong module (a 64-bit
                // system DLL). Find FF8_EN.exe by name and confirm it has a valid MZ header; if not,
                // give up for now and let the monitor retry in a second.
                var baseAddr = FindModuleBase(process, processName, out var exePath);
                if (baseAddr == 0 || !HasMzHeader(handle, baseAddr))
                {
                    CloseHandle(handle);
                    continue;
                }
                return new ProcessMemory(process, handle, baseAddr) { ExePath = exePath };
            }
            catch (Win32Exception) { /* try the next candidate */ }
            catch (InvalidOperationException) { }
        }
        return null;
    }

    private static long FindModuleBase(Process process, string processName, out string? exePath)
    {
        exePath = null;
        var wanted = processName + ".exe";
        foreach (ProcessModule m in process.Modules)
        {
            if (string.Equals(m.ModuleName, wanted, StringComparison.OrdinalIgnoreCase))
            {
                exePath = m.FileName;
                return m.BaseAddress.ToInt64();
            }
        }
        return 0;
    }

    private static bool HasMzHeader(IntPtr handle, long address)
    {
        var buf = new byte[2];
        return ReadProcessMemory(handle, (IntPtr)address, buf, 2, out var read)
               && read == 2 && buf[0] == 'M' && buf[1] == 'Z';
    }

    public bool IsAlive
    {
        get
        {
            try { return !_process.HasExited; }
            catch { return false; }
        }
    }

    // ---- absolute addresses ----

    public byte[] ReadBytesAbs(long address, int length)
    {
        var buffer = new byte[length];
        if (!ReadProcessMemory(_handle, (IntPtr)address, buffer, length, out var read) || read != length)
            throw new MemoryAccessException($"Read of {length} byte(s) at 0x{address:X} failed.");
        return buffer;
    }

    public void WriteBytesAbs(long address, byte[] data)
    {
        if (!WriteProcessMemory(_handle, (IntPtr)address, data, data.Length, out var written) || written != data.Length)
            throw new MemoryAccessException($"Write of {data.Length} byte(s) at 0x{address:X} failed.");
    }

    public byte ReadU8Abs(long address) => ReadBytesAbs(address, 1)[0];
    public ushort ReadU16Abs(long address) => BitConverter.ToUInt16(ReadBytesAbs(address, 2));
    public uint ReadU32Abs(long address) => BitConverter.ToUInt32(ReadBytesAbs(address, 4));

    public void WriteU8Abs(long address, byte value) => WriteBytesAbs(address, new[] { value });
    public void WriteU16Abs(long address, ushort value) => WriteBytesAbs(address, BitConverter.GetBytes(value));
    public void WriteU32Abs(long address, uint value) => WriteBytesAbs(address, BitConverter.GetBytes(value));

    // ---- module-relative offsets ----

    public byte ReadU8(int offset) => ReadU8Abs(ModuleBase + offset);
    public ushort ReadU16(int offset) => ReadU16Abs(ModuleBase + offset);
    public uint ReadU32(int offset) => ReadU32Abs(ModuleBase + offset);

    public void WriteU8(int offset, byte value) => WriteU8Abs(ModuleBase + offset, value);
    public void WriteU16(int offset, ushort value) => WriteU16Abs(ModuleBase + offset, value);
    public void WriteU32(int offset, uint value) => WriteU32Abs(ModuleBase + offset, value);

    public void Dispose() => CloseHandle(_handle);
}