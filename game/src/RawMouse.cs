using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Arcminute.Game;

/// <summary>
/// Windows Raw Input on its own thread. Every report is stamped with the high-resolution clock when it arrives, so timing does
/// not depend on the frame rate. Only registered while a run has captured the mouse, and reports are dropped unless one of
/// our windows is in front. While registered, Windows delivers mouse reports here and not to the engine, so there is one movement source.
/// </summary>
public sealed unsafe class RawMouse : IDisposable
{
    public struct Report { public long Qpc; public int Dx, Dy; public ushort Buttons; public short Wheel; public ushort Data; public nint Device; }
    const int Size = 1 << 14; readonly Report[] ring = new Report[Size]; long head, tail; Thread? thread; nint hwnd; uint tid; volatile bool active; volatile bool ready; WndProc? keep;
    public long Received, Dropped, Absolute; public string? Error { get; private set; } public bool Active => active; public nint LastDevice { get; private set; } readonly nint main;
    public RawMouse(nint mainWindow) => main = mainWindow;

    public bool Start()
    {
        if (!OperatingSystem.IsWindows()) { Error = "Raw Input is only available on Windows."; return false; } if (thread == null) { thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "raw-mouse" }; thread.Start(); var sw = Stopwatch.StartNew(); while (!ready && Error == null && sw.ElapsedMilliseconds < 1000) Thread.Sleep(1); }
        if (!ready) return false; Volatile.Write(ref tail, Volatile.Read(ref head)); if (!Register(hwnd, 0x100)) { Error = "Windows refused raw mouse input."; return false; } active = true; return true;
    }
    public void Stop() { if (!active) return; active = false; Register(main, 0); }
    /// <summary>The engine registers the mouse for itself when a window gains focus. Take it back if that happened.</summary>
    public void Ensure() { if (active && Target() != hwnd) Register(hwnd, 0x100); }
    static bool Register(nint target, uint flags) { var d = new RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = flags, Target = target }; return RegisterRawInputDevices(&d, 1, (uint)sizeof(RAWINPUTDEVICE)); }
    static nint Target() { uint n = 0; GetRegisteredRawInputDevices(null, &n, (uint)sizeof(RAWINPUTDEVICE)); if (n == 0) return 0; var a = stackalloc RAWINPUTDEVICE[(int)n]; if (GetRegisteredRawInputDevices(a, &n, (uint)sizeof(RAWINPUTDEVICE)) == uint.MaxValue) return 0; for (int i = 0; i < n; i++) if (a[i].UsagePage == 1 && a[i].Usage == 2) return a[i].Target; return 0; }
    /// <summary>Next report stamped no later than the given time.</summary>
    public bool TryRead(long before, out Report r) { long t = tail; if (t >= Volatile.Read(ref head)) { r = default; return false; } r = ring[t & (Size - 1)]; if (r.Qpc > before) return false; Volatile.Write(ref tail, t + 1); return true; }

    void Loop()
    {
        try
        {
            keep = Proc; string cls = "ArcRawMouse" + Environment.CurrentManagedThreadId; fixed (char* cn = cls) { var wc = new WNDCLASSEX { Size = (uint)sizeof(WNDCLASSEX), Proc = Marshal.GetFunctionPointerForDelegate(keep), Instance = GetModuleHandleW(null), Class = cn }; if (RegisterClassExW(&wc) == 0) { Error = "Could not create the input window."; return; } hwnd = CreateWindowExW(0, cn, cn, 0, 0, 0, 0, 0, -3, 0, wc.Instance, 0); }
            if (hwnd == 0) { Error = "Could not create the input window."; return; } tid = GetCurrentThreadId(); ready = true; MSG m; while (GetMessageW(&m, 0, 0, 0) > 0) DispatchMessageW(&m); DestroyWindow(hwnd);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { Error = e.Message; }
    }
    nint Proc(nint h, uint msg, nint w, nint l)
    {
        if (msg == 0x00FF)
        {
            long now = Stopwatch.GetTimestamp(); RAWINPUT r; uint n = (uint)sizeof(RAWINPUT); if (GetRawInputData(l, 0x10000003, &r, &n, (uint)sizeof(RAWINPUTHEADER)) != uint.MaxValue && r.Header.Type == 0 && active && Ours())
            {
                Received++; if ((r.Mouse.Flags & 1) != 0) Absolute++;
                else { long i = head; if (i - Volatile.Read(ref tail) >= Size) Dropped++; else { LastDevice = r.Header.Device; ring[i & (Size - 1)] = new() { Qpc = now, Dx = r.Mouse.LastX, Dy = r.Mouse.LastY, Buttons = r.Mouse.ButtonFlags, Wheel = (r.Mouse.ButtonFlags & 0x400) != 0 ? (short)r.Mouse.ButtonData : (short)0, Data = r.Mouse.ButtonData, Device = r.Header.Device }; Volatile.Write(ref head, i + 1); } }
            }
        }
        return DefWindowProcW(h, msg, w, l);
    }
    /// <summary>Raw reports name the physical button, so the Windows setting that swaps the main buttons has to be applied here.</summary>
    public static bool Swapped => OperatingSystem.IsWindows() && GetSystemMetrics(23) != 0;
    static bool Ours() { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), &pid); return pid == (uint)Environment.ProcessId; }
    public void Dispose() { Stop(); if (tid != 0) PostThreadMessageW(tid, 0x0012, 0, 0); }

    delegate nint WndProc(nint h, uint m, nint w, nint l);
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTHEADER { public uint Type, Size; public nint Device, WParam; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct RAWMOUSE { [FieldOffset(0)] public ushort Flags; [FieldOffset(4)] public ushort ButtonFlags; [FieldOffset(6)] public ushort ButtonData; [FieldOffset(8)] public uint RawButtons; [FieldOffset(12)] public int LastX; [FieldOffset(16)] public int LastY; [FieldOffset(20)] public uint Extra; }
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUT { public RAWINPUTHEADER Header; public RAWMOUSE Mouse; public long Pad0, Pad1, Pad2; }
    [StructLayout(LayoutKind.Sequential)] struct WNDCLASSEX { public uint Size, Style; public nint Proc; public int ClsExtra, WndExtra; public nint Instance, Icon, Cursor, Background; public char* Menu; public char* Class; public nint IconSm; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public int X, Y; public uint Private; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE* d, uint n, uint size); [DllImport("user32.dll")] static extern uint GetRegisteredRawInputDevices(RAWINPUTDEVICE* d, uint* n, uint size); [DllImport("user32.dll")] static extern uint GetRawInputData(nint h, uint cmd, void* data, uint* size, uint header);
    [DllImport("user32.dll")] static extern ushort RegisterClassExW(WNDCLASSEX* c); [DllImport("user32.dll")] static extern nint CreateWindowExW(uint ex, char* cls, char* name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param); [DllImport("user32.dll")] static extern bool DestroyWindow(nint h); [DllImport("user32.dll")] static extern int GetMessageW(MSG* m, nint h, uint a, uint b); [DllImport("user32.dll")] static extern nint DispatchMessageW(MSG* m); [DllImport("user32.dll")] static extern nint DefWindowProcW(nint h, uint m, nint w, nint l); [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint t, uint m, nint w, nint l); [DllImport("user32.dll")] static extern nint GetForegroundWindow(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, uint* pid); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("kernel32.dll")] static extern nint GetModuleHandleW(char* n);
}
