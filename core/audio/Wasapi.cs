using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Arcminute.Core.Audio;

/// <summary>Counts jumps of an output's clock. One jump counts once, however long it takes to settle, and the first moments after opening do not count.</summary>
public sealed class ClockWatch
{
    public const double LimitMs = 5, SettledMs = 2; public const int Warm = 60; bool off; public int Slips { get; private set; }
    public void See(double errMs, int updates) { if (updates < Warm) return; if (!off && errMs > LimitMs) { off = true; Slips++; } else if (off && errMs < SettledMs) off = false; }
}


/// <summary>What the output can say about delay. Anything it cannot know is null, never a guess.</summary>
public sealed record OutputInfo(string Device, string Id, int DeviceRate, int Channels, int PeriodFrames, int BufferFrames, double BufferMs, double? DriverMs, string Backend, bool Exclusive);
public sealed record OutputDevice(string Id, string Name, bool Default);

public interface IAudioOut : IDisposable
{
    OutputInfo? Info { get; } string? Error { get; } bool Running { get; } int Underruns { get; } int Reopened { get; }
    /// <summary>Engine frame that leaves the output at a stopwatch time, or null while the device clock is not known yet.</summary>
    string? Note { get; } double? FrameAt(long qpc); double? QpcAt(long frame);
}

/// <summary>
/// Shared-mode Windows audio, event driven, at the shortest period the driver offers. The device's own clock tells when each frame
/// left the endpoint buffer, so sounds can be placed on the same timeline as mouse input. Other programs keep working, and the
/// system volume is never read or changed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class Wasapi : IAudioOut
{
    readonly Engine engine; readonly string want; readonly int buffer; Thread? th; volatile bool stop; volatile bool changed; readonly bool silent; bool safe; public OutputInfo? Info { get; private set; } public string? Error { get; private set; } public string? Note { get; private set; } public bool Running { get; private set; } public int Underruns { get; private set; } public int Reopened { get; private set; }
    // Clock map: engine frame = a + b * qpc, smoothed.
    readonly object gate = new(); double baseQ, baseF, perQ; int fixes; double lastErr; public double ClockJitterMs => lastErr; readonly ClockWatch watchClock = new(); /// <summary>Times the output's clock jumped by more than five milliseconds while running.</summary>
    public int Slips => watchClock.Slips;
    public Wasapi(Engine e, string device = "", int bufferFrames = 0, bool silent = false) { engine = e; want = device; buffer = bufferFrames; this.silent = silent; th = new Thread(Loop) { IsBackground = true, Name = "Audio out", Priority = ThreadPriority.Highest }; th.SetApartmentState(ApartmentState.MTA); th.Start(); }
    /// <summary>Raw clock readings for the developer tool: time, seconds played, seconds written, frames waiting.</summary>
    public static string PeriodNote = ""; public static Action<(ulong Q, double Played, double Written, uint Pad)>? Trace;
    /// <summary>Closes the output and opens it again, as happens when Windows switches to another device.</summary>
    public void Restart() => changed = true;
    public void Dispose() { stop = true; th?.Join(1500); th = null; }
    public double? FrameAt(long q) { lock (gate) return fixes < 3 ? null : baseF + (q - baseQ) * perQ; } public double? QpcAt(long f) { lock (gate) return fixes < 3 || perQ <= 0 ? null : baseQ + (f - baseF) / perQ; }

    public static List<OutputDevice> Devices()
    {
        var l = new List<OutputDevice>(); if (!OperatingSystem.IsWindows()) return l; try { var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); string def = ""; try { en.GetDefaultAudioEndpoint(0, 0, out var dd); dd.GetId(out def); } catch (COMException) { } en.EnumAudioEndpoints(0, 1, out var c); c.GetCount(out uint n); for (uint i = 0; i < n; i++) { c.Item(i, out var d); d.GetId(out var id); l.Add(new(id, NameOf(d), id == def)); } } catch (Exception e) when (e is COMException or InvalidCastException) { } return l;
    }
    static string NameOf(IMMDevice d) { try { d.OpenPropertyStore(0, out var s); var k = new PropKey { Fmt = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 }; s.GetValue(ref k, out var v); var t = v.Vt == 31 ? Marshal.PtrToStringUni(v.P) : null; PropVariantClear(ref v); return t ?? "Audio device"; } catch (COMException) { return "Audio device"; } }

    void Loop()
    {
        uint task = 0; nint mm = AvSetMmThreadCharacteristicsW("Pro Audio", ref task); try { while (!stop) { try { Session(); } catch (Exception e) when (e is COMException or InvalidCastException or InvalidOperationException) { Error = Words(e); } Running = false; lock (gate) fixes = 0; if (stop) break; Reopened++; for (int i = 0; i < 25 && !stop; i++) Thread.Sleep(20); } } finally { if (mm != 0) AvRevertMmThreadCharacteristics(mm); }
    }
    static string Words(Exception e) => (uint)e.HResult switch { 0x88890004 => "The audio device was disconnected.", 0x8889000A => "Another program has taken sole control of the audio device.", 0x80070490 or 0x88890003 => "No audio output device was found.", 0x88890010 => "The Windows audio service is not running.", _ => $"Windows audio could not start (0x{(uint)e.HResult:X8})." };

    sealed class Watch : IMMNotificationClient { readonly Wasapi o; public Watch(Wasapi o) => this.o = o; public int OnDeviceStateChanged(string id, uint s) => 0; public int OnDeviceAdded(string id) { return 0; } public int OnDeviceRemoved(string id) => 0; public int OnDefaultDeviceChanged(int flow, int role, string id) { if (flow == 0 && role == 0 && (o.want == "" || o.Info?.Id != o.want)) o.changed = true; return 0; } public int OnPropertyValueChanged(string id, PropKey k) => 0; }
    void Session()
    {
        changed = false; var en = (IMMDeviceEnumerator)new MMDeviceEnumerator(); IMMDevice dev; if (want != "") { try { en.GetDevice(want, out dev); dev.GetState(out uint st); if (st != 1) en.GetDefaultAudioEndpoint(0, 0, out dev); } catch (COMException) { en.GetDefaultAudioEndpoint(0, 0, out dev); } } else en.GetDefaultAudioEndpoint(0, 0, out dev);
        var watch = new Watch(this); en.RegisterEndpointNotificationCallback(watch); dev.GetId(out var id); var iid = typeof(IAudioClient3).GUID; nint fmt = 0, ev = CreateEventW(0, 0, 0, null); IAudioClient3? cl = null; Resampler? rs = null;
        try
        {
            dev.Activate(ref iid, 23, 0, out var o); cl = (IAudioClient3)o; Check(cl.GetMixFormat(out fmt)); var f = (WaveFormat*)fmt; int rate = (int)f->Rate, nch = f->Channels; bool isFloat = f->Tag == 3 || f->Tag == 0xFFFE && f->Bits == 32; if (!isFloat) throw new InvalidOperationException("the mix format is not floating point"); uint period = 0; bool low = false;
            if (cl.GetSharedModeEnginePeriod(fmt, out uint pd, out uint pf, out uint pmin, out uint pmax) == 0) { int goal = (safe ? (int)pd : (buffer > 0 ? buffer : 240) * rate / 48000); uint ask = (uint)Math.Clamp((goal + (int)pf - 1) / (int)pf * (int)pf, (int)pmin, (int)pmax); if (cl.InitializeSharedAudioStream(0x00040000, ask, fmt, 0) == 0) { period = ask; low = true; } else { Marshal.ReleaseComObject(cl); dev.Activate(ref iid, 23, 0, out o); cl = (IAudioClient3)o; } PeriodNote = $"default {pd}, step {pf}, shortest {pmin}, longest {pmax}, used {ask}"; }
            if (!low) { cl.GetDevicePeriod(out long dp, out _); Check(cl.Initialize(0, 0x00040000, 0, 0, fmt, 0)); period = (uint)(dp * rate / 10_000_000); }
            Check(cl.GetBufferSize(out uint size)); Check(cl.SetEventHandle(ev)); var irc = typeof(IAudioRenderClient).GUID; Check(cl.GetService(ref irc, out var ro)); var rc = (IAudioRenderClient)ro; var ick = typeof(IAudioClock).GUID; Check(cl.GetService(ref ick, out var co)); var ck = (IAudioClock)co; ck.GetFrequency(out ulong freq); double? drv = cl.GetStreamLatency(out long lat) == 0 && lat > 0 ? lat / 10000.0 : null;
            int ech = Math.Min(nch, 8); engine.SetChannels(ech); if (rate != Engine.Rate) rs = new Resampler(ech, Engine.Rate, rate, 8192); int per = Engine.Block * ech; var buf = new float[(size * 4 + 4096) * (uint)ech]; int have = 0; var small = new float[(size + 64) * (uint)ech];
            Info = new(NameOf(dev), id, rate, nch, (int)period, (int)size, 1000.0 * size / rate, drv, low ? "Windows audio, low-delay shared mode" : "Windows audio, shared mode", false); Error = null; long written = 0; double inFrames = 0; uint target = Math.Min(size, Math.Max(period * 2, (uint)(rate / 1000 * 3)));
            void Fill(uint frames)
            {
                Check(rc.GetBuffer(frames, out nint p)); var dst = new Span<float>((void*)p, (int)frames * nch); int need = rs != null ? rs.Need((int)frames) : (int)frames; while (have < need) { engine.Render(buf.AsSpan(have * ech, per)); have += Engine.Block; } ReadOnlySpan<float> s; if (rs != null) { rs.Run(buf.AsSpan(0, need * ech), small.AsSpan(0, (int)frames * ech)); s = small.AsSpan(0, (int)frames * ech); inFrames += frames * (double)Engine.Rate / rate; } else { s = buf.AsSpan(0, need * ech); inFrames += frames; }
                if (silent) dst.Clear(); else if (nch == ech) s.CopyTo(dst); else { dst.Clear(); for (int i = 0; i < frames; i++) for (int c = 0; c < ech; c++) dst[i * nch + c] = s[i * ech + c]; } int left = have - need; if (left > 0 && need > 0) buf.AsSpan(need * ech, left * ech).CopyTo(buf); have = left; written += frames; Check(rc.ReleaseBuffer(frames, silent ? 2u : 0u));
            }
            double f0 = engine.Frames; Fill(target); lock (gate) fixes = 0; Check(cl.Start()); Running = true; double limDelay = Limiter.Delay, gap0 = double.NaN; ulong lastPos = 0;
            while (!stop && !changed)
            {
                uint w = WaitForSingleObject(ev, 200); int hr = cl.GetCurrentPadding(out uint pad); if (hr != 0) Marshal.ThrowExceptionForHR(hr); if (w != 0) { if (w == 0x102) continue; break; } if (pad == 0 && written > target) Underruns++; if (pad < target) Fill(target - pad);
                if (ck.GetPosition(out ulong pos, out ulong q100) == 0 && pos > 0 && pos != lastPos) { lastPos = pos; Trace?.Invoke((q100, pos / (double)freq, written / (double)rate, pad)); 
                    // Some virtual devices take audio faster than their own clock runs when asked for a very short period. The gap then grows without end.
                    double gap = written / (double)rate - pos / (double)freq; if (double.IsNaN(gap0) && pos / (double)freq > 0.5) gap0 = gap; if (gap - gap0 > 0.03 && !safe) { safe = true; Note = "This device did not keep time at a short buffer, so its normal buffer is used."; break; }
                    double q = q100 * (Stopwatch.Frequency / 1e7), fr = f0 + pos / (double)freq * Engine.Rate - limDelay - (rs?.DelayIn ?? 0); lock (gate) { double k = Engine.Rate / (double)Stopwatch.Frequency; if (fixes == 0) { baseQ = q; baseF = fr; perQ = k; } else { double err = fr - (baseF + (q - baseQ) * perQ); lastErr = Math.Abs(err) / Engine.Rate * 1000; watchClock.See(lastErr, fixes); if (Math.Abs(err) > 960) { baseQ = q; baseF = fr; perQ = k; fixes = 0; } else { baseF += (q - baseQ) * perQ + err * 0.05; perQ = k + Math.Clamp(perQ - k + err * 0.05 / Math.Max(1, q - baseQ) * 0.02, -k * 2e-3, k * 2e-3); baseQ = q; } } fixes++; } }
            }
            _ = inFrames; cl.Stop(); if (changed) Error = null;
        }
        finally { Running = false; try { en.UnregisterEndpointNotificationCallback(watch); } catch (COMException) { } if (fmt != 0) Marshal.FreeCoTaskMem(fmt); if (cl != null) Marshal.ReleaseComObject(cl); CloseHandle(ev); }
    }
    static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    // ---- Windows interfaces, as documented in mmdeviceapi.h and audioclient.h ----
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct WaveFormat { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct PropKey { public Guid Fmt; public uint Pid; }
    [StructLayout(LayoutKind.Sequential)] struct PropVar { public ushort Vt, a, b, c; public nint P; public nint Q; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVar v); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint CreateEventW(nint a, int manual, int init, string? n); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h, uint ms); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h); [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern nint AvSetMmThreadCharacteristicsW(string n, ref uint i); [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(nint h);
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator { void EnumAudioEndpoints(int flow, uint mask, out IMMDeviceCollection c); void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice d); void RegisterEndpointNotificationCallback(IMMNotificationClient c); void UnregisterEndpointNotificationCallback(IMMNotificationClient c); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceCollection { void GetCount(out uint n); void Item(uint i, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice { void Activate(ref Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object o); void OpenPropertyStore(uint access, out IPropertyStore s); void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); void GetState(out uint s); }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out PropKey k); void GetValue(ref PropKey k, out PropVar v); void SetValue(ref PropKey k, ref PropVar v); void Commit(); }
    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface IMMNotificationClient { [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, uint s); [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string id); [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropKey k); }
    [ComImport, Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient3
    {
        [PreserveSig] int Initialize(int mode, uint flags, long dur, long period, nint fmt, nint session); [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n); [PreserveSig] int IsFormatSupported(int mode, nint fmt, out nint closest); [PreserveSig] int GetMixFormat(out nint fmt); [PreserveSig] int GetDevicePeriod(out long def, out long min); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(nint h); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [PreserveSig] int IsOffloadCapable(int cat, out int v); [PreserveSig] int SetClientProperties(nint p); [PreserveSig] int GetBufferSizeLimits(nint fmt, int ev, out long min, out long max); [PreserveSig] int GetSharedModeEnginePeriod(nint fmt, out uint def, out uint fund, out uint min, out uint max); [PreserveSig] int GetCurrentSharedModeEnginePeriod(out nint fmt, out uint cur); [PreserveSig] int InitializeSharedAudioStream(uint flags, uint period, nint fmt, nint session);
    }
    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioRenderClient { [PreserveSig] int GetBuffer(uint n, out nint p); [PreserveSig] int ReleaseBuffer(uint n, uint flags); }
    [ComImport, Guid("CD63314F-3FBA-4A1B-812C-EF96358728E7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioClock { [PreserveSig] int GetFrequency(out ulong f); [PreserveSig] int GetPosition(out ulong p, out ulong q); [PreserveSig] int GetCharacteristics(out uint c); }
}
