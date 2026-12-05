using System.Runtime.InteropServices;

namespace TempPanel.Services;

/// <summary>
/// Reusable native state for PresentMon's high-rate CSV stream. When the
/// optional Rust DLL is absent, FpsCounter keeps its managed compatibility path.
/// </summary>
internal sealed class RustFpsCore : IDisposable
{
    private const string Library = "temppanel_core.dll";
    private readonly char[] _nameBuffer = new char[96];
    private IntPtr _state;

    private RustFpsCore(IntPtr state) => _state = state;

    public static RustFpsCore? TryCreate(int processId)
    {
        IntPtr state = IntPtr.Zero;
        try
        {
            UIntPtr size = Native.StateSize();
            ulong bytes = size.ToUInt64();
            if (bytes == 0 || bytes > int.MaxValue) return null;
            state = Marshal.AllocHGlobal((int)bytes);
            if (Native.Initialize(state, size, processId) != 0)
            {
                Marshal.FreeHGlobal(state);
                return null;
            }
            return new RustFpsCore(state);
        }
        catch (DllNotFoundException)
        {
            if (state != IntPtr.Zero) Marshal.FreeHGlobal(state);
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            if (state != IntPtr.Zero) Marshal.FreeHGlobal(state);
            return null;
        }
        catch (BadImageFormatException)
        {
            if (state != IntPtr.Zero) Marshal.FreeHGlobal(state);
            return null;
        }
        catch
        {
            if (state != IntPtr.Zero) Marshal.FreeHGlobal(state);
            throw;
        }
    }

    public void Feed(string line, long arrivalTicks)
    {
        if (_state == IntPtr.Zero) throw new ObjectDisposedException(nameof(RustFpsCore));
        if (Native.ProcessLine(_state, line, line.Length, arrivalTicks) < 0)
            throw new InvalidOperationException("The Rust FPS core rejected a PresentMon record.");
    }

    public FpsReading Read(int foregroundProcessId, long nowTicks)
    {
        if (_state == IntPtr.Zero) throw new ObjectDisposedException(nameof(RustFpsCore));
        int count = Native.Read(_state, foregroundProcessId, nowTicks, _nameBuffer,
            _nameBuffer.Length, out int nameLength);
        if (count < 0) throw new InvalidOperationException("The Rust FPS core could not read its frame window.");
        if (count == 0) return new(null, null, "Esperando frames de una aplicación gráfica.");

        nameLength = Math.Clamp(nameLength, 0, _nameBuffer.Length);
        string? processName = nameLength > 0 ? new string(_nameBuffer, 0, nameLength) : null;
        return new(count, processName, "Frames mostrados en el último segundo.");
    }

    public void Dispose()
    {
        IntPtr state = _state;
        _state = IntPtr.Zero;
        if (state != IntPtr.Zero) Marshal.FreeHGlobal(state);
    }

    private static class Native
    {
        [DllImport(Library, EntryPoint = "tp_core_size", CallingConvention = CallingConvention.Cdecl)]
        internal static extern UIntPtr StateSize();

        [DllImport(Library, EntryPoint = "tp_core_init", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int Initialize(IntPtr state, UIntPtr capacity, int processId);

        [DllImport(Library, EntryPoint = "tp_core_process_line", CharSet = CharSet.Unicode,
            CallingConvention = CallingConvention.Cdecl)]
        internal static extern int ProcessLine(IntPtr state, string line, int length, long arrivalTicks);

        [DllImport(Library, EntryPoint = "tp_core_read", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int Read(
            IntPtr state,
            int foregroundProcessId,
            long nowTicks,
            [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U2, SizeParamIndex = 4)]
            char[] nameBuffer,
            int nameCapacity,
            out int nameLength);
    }
}
