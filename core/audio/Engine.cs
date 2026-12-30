using System.Diagnostics;

namespace Arcminute.Core.Audio;

public enum OutMode { Hrtf, Stereo, Surround, External }
/// <summary>Everything that changes how a sound is presented. Saved with each result so scores made with different setups are never mixed up.</summary>
public sealed class SoundConfig
{
    public string Name { get; set; } = "My headphones"; public string Device { get; set; } = ""; public OutMode Mode { get; set; } = OutMode.Hrtf; public string Ears { get; set; } = "medium"; public bool Swap { get; set; }
    public double Master { get; set; } = 0.5; public double Train { get; set; } = 1; public double Steps { get; set; } = 1; public double Equip { get; set; } = 1; public double Env { get; set; } = 1; public double Bed { get; set; } = 1; public double Feedback { get; set; } = 0.7; public double Ui { get; set; } = 0.5;
    public string Range { get; set; } = "full"; public bool Reflections { get; set; } = true; public double Reverb { get; set; } = 1; public bool Occlusion { get; set; } = true; public bool Openings { get; set; } = true; public string Falloff { get; set; } = "standard"; public string Quality { get; set; } = "high"; public int Buffer { get; set; } /// <summary>Extra delay the player measured or was told about, in milliseconds. Never guessed.</summary>
    public double ExtraMs { get; set; }
    public double Exponent => Falloff switch { "free" => 1.0, "gentle" => 0.55, _ => 0.75 }; public int ReflectCount => !Reflections ? 0 : Quality switch { "low" => 0, "medium" => 3, _ => 6 };
    public SoundConfig Copy() => Json.Clone(this);
    /// <summary>The same presentation rules for everyone, keeping only what belongs to the player's own equipment.</summary>
    public SoundConfig ForBenchmark() { var c = Copy(); c.Range = "full"; c.Reflections = true; c.Reverb = 1; c.Occlusion = c.Openings = true; c.Falloff = "standard"; c.Quality = "high"; c.Train = c.Steps = c.Equip = c.Env = c.Bed = 1; return c; }
    /// <summary>What an output mode can present. Height and rear cues need a head model; plain stereo has neither.</summary>
    public static (bool Side, bool Rear, bool Height, string Note) Can(OutMode m) => m switch { OutMode.Hrtf => (true, true, true, "Left and right, front and behind, and height, for headphones. The head model is general, so height is the least certain and turning your head view helps."), OutMode.Surround => (true, true, false, "Left and right, front and behind, on a real surround speaker set. No height."), OutMode.External => (true, true, false, "Sends plain surround channels for your headset software to turn into headphone sound. What you hear depends on that software. Needs a device with more than two channels to carry front and behind."), _ => (true, false, false, "Left and right only. Front, behind and height cannot be told apart without turning.") };
}

public struct Pose { public Vec3 Eye; public double Yaw, Pitch; }
/// <summary>One sound to play. Frames count on the engine's own 48 kHz clock.</summary>
public struct PlayCmd { public int Tag, Emitter; public float[] Data; public float Gain, Rate; public Route? Path; public double PathAt; public Vec3 At; public long Frame; public bool Loop, Flat, Reach; public byte Bus; public float Pan; /// <summary>Which way the source points. Zero means it is as loud on every side.</summary>
    public Vec3 Face; }
public readonly record struct Started(int Tag, long Asked, long Actual);

/// <summary>
/// The spatial mixer. Render runs on the audio thread and never allocates or waits. The game sends sounds and the listener's pose; the
/// position of a moving source is worked out here from its route, so motion is equally smooth at any frame rate.
/// </summary>
public sealed class Engine
{
    public const int Rate = 48000, Block = 128, MaxVoices = 48, MaxTaps = 8; static readonly string[] buses = { "steps", "equip", "env", "train", "feedback", "bed", "ui" }; public static byte Bus(string b) => (byte)Math.Max(0, Array.IndexOf(buses, b));
    sealed class Tap { public readonly float[] Line = new float[96 + Block], EarL = new float[Hrtf.Taps + Block], EarR = new float[Hrtf.Taps + Block], HL = new float[Hrtf.Taps], HR = new float[Hrtf.Taps]; public float G0, G1, G2, Lo, Mid; public double DL, DR; public bool Fresh = true, On; public readonly float[] Ch = new float[8]; public void Reset() { Array.Clear(Line); Array.Clear(EarL); Array.Clear(EarR); G0 = G1 = G2 = Lo = Mid = 0; Fresh = true; On = false; } }
    sealed class Voice { public PlayCmd C; public bool Live; public double Pos; public long Begun; public float Fade = 1, FadeStep; public int Age; public readonly Arrival[] Ar = new Arrival[MaxTaps]; public readonly Tap[] Taps = Enumerable.Range(0, MaxTaps).Select(_ => new Tap()).ToArray(); public int N, Tail; public double Room; }
    enum Op : byte { Play, StopAll, StopEmitter, Env, Bed, Config, Mute, Pause }
    struct Cmd { public Op K; public PlayCmd P; public object? O; public int I; public float F; }
    readonly Cmd[] ring = new Cmd[1024]; int wr, rd; readonly Started[] begun = new Started[1024]; int bw, br; readonly Voice[] voices = Enumerable.Range(0, MaxVoices).Select(_ => new Voice()).ToArray();
    SoundConfig cfg; Hrtf hrtf; Acoustics? ac; readonly Reverb verb = new(Rate); Limiter lim; long frames; readonly float[] mixL = new float[Block], mixR = new float[Block], src = new float[Block], tmp = new float[Block], send = new float[Block], fl = new float[Block], fr = new float[Block]; readonly float[][] ch = Enumerable.Range(0, 8).Select(_ => new float[Block]).ToArray(); readonly float[] hl = new float[Hrtf.Taps], hr = new float[Hrtf.Taps], spk = new float[8]; float[]? bed, bedOld; float bedGain, bedWant, bedOldGain; float master, comp = 1; ulong muted; bool paused; float pauseGain = 1; float wet;
    Pose pose, pose2; int seq; public int Channels { get; private set; } = 2; public long Frames => Interlocked.Read(ref frames); public int Active { get; private set; } public int Dropped, Late; public double Load { get; private set; } public double PeakLoad; public float LimiterLowest => lim.Lowest; public float PeakOut; public long AllocBytes; public int Underflow; int solved;
    static int warm;
    /// <summary>Runs the mixer once over every path before anything is heard, so the first real sound is not the one that waits for compilation.</summary>
    public static void WarmUp() { if (Interlocked.Exchange(ref warm, 1) == 1) return; var env = EnvLibrary.All.Count > 0 ? EnvInst.Get(EnvLibrary.All[0].Id) : null; foreach (var m in new[] { OutMode.Hrtf, OutMode.Surround }) { var e = new Engine(new() { Mode = m }, m == OutMode.Hrtf ? 2 : 8); e.Use(env); var o = new float[Block * e.Channels]; for (int i = 0; i < 220; i++) { if (i % 20 == 0) e.Play(new() { Data = Sounds.Get("tone.beep", 0), Gain = .1f, Rate = 1, At = new(2, 1, 1), Path = i % 40 == 0 ? Route.Still(new(1, 1, 2)) : null }); e.Listen(new() { Eye = new(0, 1.6, 0), Yaw = i }); e.Render(o); } } }
    public Engine(SoundConfig c, int channels = 2) { cfg = c; hrtf = Hrtf.Get(c.Ears); Channels = channels; lim = new(channels, Rate); master = 0; }

    // ---- From the game thread ----
    bool Put(in Cmd c) { int w = wr, n = (w + 1) & 1023; if (n == Volatile.Read(ref rd)) { Interlocked.Increment(ref Dropped); return false; } ring[w] = c; Volatile.Write(ref wr, n); return true; }
    public bool Play(in PlayCmd p) => Put(new() { K = Op.Play, P = p }); public void StopAll() => Put(new() { K = Op.StopAll }); public void Stop(int emitter) => Put(new() { K = Op.StopEmitter, I = emitter }); public void Pause(bool on) => Put(new() { K = Op.Pause, I = on ? 1 : 0 });
    public void Use(EnvInst? e) => Put(new() { K = Op.Env, O = e == null ? null : new Acoustics(e) }); public void Use(SoundConfig c) { Hrtf.Get(c.Ears); Put(new() { K = Op.Config, O = c.Copy() }); } public void Bed(string id, double db) => Put(new() { K = Op.Bed, O = id == "none" ? null : Sounds.Get("bed." + id, 0), F = (float)Db.Gain(db + 20) });
    /// <summary>Silences the emitters whose bit is set, for listening to one source in a replay.</summary>
    public void Mute(ulong mask) => Put(new() { K = Op.Mute, P = new() { Frame = (long)mask } });
    public void Listen(in Pose p) { Interlocked.Increment(ref seq); pose = p; Interlocked.Increment(ref seq); }
    public bool TryBegun(out Started s) { int r = br; if (r == Volatile.Read(ref bw)) { s = default; return false; } s = begun[r]; Volatile.Write(ref br, (r + 1) & 1023); return true; }

    // ---- On the audio thread ----
    Pose Head() { for (int i = 0; i < 8; i++) { int a = Volatile.Read(ref seq); if ((a & 1) == 1) continue; var p = pose; if (Volatile.Read(ref seq) == a) { pose2 = p; break; } } return pose2; }
    void Pull()
    {
        int r = rd; while (r != Volatile.Read(ref wr))
        {
            ref var c = ref ring[r]; switch (c.K)
            {
                case Op.Play: Begin(c.P); break; case Op.StopAll: foreach (var v in voices) if (v.Live) { v.FadeStep = -1f / 480; if (v.C.Frame > frames) v.Live = false; } break; case Op.StopEmitter: foreach (var v in voices) if (v.Live && v.C.Emitter == c.I) v.FadeStep = -1f / 480; break;
                case Op.Env: ac = (Acoustics?)c.O; verb.Clear(); foreach (var v in voices) v.Age = 0; break; case Op.Bed: if (!ReferenceEquals(bed, c.O)) { bedOld = bed; bedOldGain = bedGain; bed = (float[]?)c.O; bedGain = 0; } bedWant = c.O == null ? 0 : c.F; break; case Op.Config: { var n = (SoundConfig)c.O!; cfg = n; hrtf = Hrtf.Get(n.Ears); foreach (var v in voices) v.Age = 0; break; } case Op.Mute: muted = (ulong)c.P.Frame; break; case Op.Pause: paused = c.I == 1; break;
            }
            c.O = null; c.P.Data = null!; c.P.Path = null; r = (r + 1) & 1023; Volatile.Write(ref rd, r);
        }
    }
    void Begin(in PlayCmd p) { Voice? f = null; foreach (var v in voices) if (!v.Live && v.Tail <= 0) { f = v; break; } if (f == null) foreach (var v in voices) if (!v.Live) { f = v; break; } if (f == null) { int old = -1; foreach (var v in voices) if (v.C.Bus is 2 or 5 && v.Age > old && !v.C.Loop) { old = v.Age; f = v; } } if (f == null) { Interlocked.Increment(ref Dropped); return; } f.C = p; f.Live = true; f.Pos = 0; f.Fade = 1; f.FadeStep = 0; f.Age = 0; f.Begun = -1; f.Tail = 0; foreach (var t in f.Taps) t.Reset(); }
    double Vol(byte b) => b switch { 0 => cfg.Steps, 1 => cfg.Equip, 2 => cfg.Env, 3 => cfg.Train, 4 => cfg.Feedback, 5 => cfg.Bed, _ => cfg.Ui };

    /// <summary>Fills whole blocks of interleaved audio. Length must be a multiple of Block times Channels.</summary>
    public void Render(Span<float> o) { int step = Block * Channels; for (int i = 0; i + step <= o.Length; i += step) One(o.Slice(i, step)); }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void One(Span<float> o)
    {
        long t0 = Stopwatch.GetTimestamp(), a0 = GC.GetAllocatedBytesForCurrentThread(); Pull(); var p = Head(); bool two = cfg.Mode is OutMode.Hrtf or OutMode.Stereo || Channels < 6; Array.Clear(mixL); Array.Clear(mixR); Array.Clear(send); if (!two) for (int i = 0; i < 8; i++) Array.Clear(ch[i]); int act = 0; pauseGain += ((paused ? 0 : 1) - pauseGain) * 0.2f; solved = 0; if (!paused || pauseGain > 0.01f) { var b = Basis.Euler(p.Yaw, p.Pitch); foreach (var v in voices) if (v.Live || v.Tail > 0) { act++; Run(v, p, b, two); } } Active = act;
        if (ac != null && cfg.Reverb > 0.01) { var r = ac.E.Rooms[ac.E.RoomAt(p.Eye)]; verb.Set(r.Rt[0], r.Rt[1], r.Rt[2]); float w = (float)(cfg.Reverb * 9.8 / Math.Sqrt(Math.Max(12, r.Volume) * Math.Max(0.15, r.Rt[1]))) * (r.Open ? 0.25f : 1); wet += (w - wet) * 0.1f; if (two) verb.Add(send, mixL, mixR, wet); else { Array.Clear(fl); Array.Clear(fr); verb.Add(send, fl, fr, wet); for (int i = 0; i < Block; i++) { ch[0][i] += fl[i] * 0.6f; ch[1][i] += fr[i] * 0.6f; ch[4][i] += fl[i] * 0.6f; ch[5][i] += fr[i] * 0.6f; } } }
        BedMix(two ? mixL : ch[0], two ? mixR : ch[1]); float want = (float)(cfg.Master * cfg.Master) * 2f, ms = (want - master) / Block * 0.08f; int n = Channels; bool swap = cfg.Swap;
        for (int i = 0; i < Block; i++) { master += ms; float g = master * pauseGain; if (two) { float l = mixL[i] * g, r = mixR[i] * g; if (swap) (l, r) = (r, l); if (n == 1) o[i] = (l + r) * 0.5f; else { o[i * n] = l; o[i * n + 1] = r; for (int c = 2; c < n; c++) o[i * n + c] = 0; } } else for (int c = 0; c < n; c++) { int s = c; if (swap) s = c switch { 0 => 1, 1 => 0, 4 => 5, 5 => 4, 6 => 7, 7 => 6, _ => c }; o[i * n + c] = (s < 8 ? ch[s][i] : 0) * g; } }
        Squeeze(o, n); lim.Run(o); float pk = PeakOut; for (int i = 0; i < o.Length; i++) { float a = MathF.Abs(o[i]); if (a > pk) pk = a; } PeakOut = pk; Interlocked.Add(ref frames, Block); double ld = (Stopwatch.GetTimestamp() - t0) / (double)Stopwatch.Frequency * Rate / Block; Load += (ld - Load) * 0.02; if (ld > PeakLoad) PeakLoad = ld; AllocBytes += GC.GetAllocatedBytesForCurrentThread() - a0;
    }
    /// <summary>Optional narrower range for quiet listening. Quiet sound comes up, loud sound stays put, both ears move together.</summary>
    void Squeeze(Span<float> o, int n) { if (cfg.Range == "full") { comp = 1; return; } float amt = cfg.Range == "night" ? 0.6f : 0.35f; float pk = 1e-5f; for (int i = 0; i < o.Length; i++) pk = MathF.Max(pk, MathF.Abs(o[i])); float want = MathF.Pow(Math.Clamp(0.25f / pk, 1, 40), amt), c0 = comp; comp += (want - comp) * (want < comp ? 0.35f : 0.012f); for (int i = 0; i < o.Length; i++) o[i] *= c0 + (comp - c0) * (i / n) / (o.Length / n); }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void BedMix(float[] l, float[] r) { float vol = (float)cfg.Bed; if (bed != null) { var b = bed; int n = b.Length, h = n / 2; float w = bedWant * vol; for (int i = 0; i < Block; i++) { bedGain += (w - bedGain) * 0.00008f; int k = (int)((frames + i) % n); l[i] += b[k] * bedGain * 0.7f; r[i] += b[(k + h) % n] * bedGain * 0.7f; } } if (bedOld != null) { var b = bedOld; int n = b.Length, h = n / 2; for (int i = 0; i < Block; i++) { bedOldGain *= 0.9997f; int k = (int)((frames + i) % n); l[i] += b[k] * bedOldGain * 0.7f; r[i] += b[(k + h) % n] * bedOldGain * 0.7f; } if (bedOldGain < 1e-4f) bedOld = null; } }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Run(Voice v, in Pose p, in Basis head, bool two)
    {
        ref var c = ref v.C; Array.Clear(src); int i0 = 0; if (v.Live)
        {
            if (v.Begun < 0) { if (c.Frame >= frames + Block) return; i0 = (int)Math.Max(0, c.Frame - frames); v.Begun = Math.Max(frames, c.Frame); if (c.Frame > 0 && frames > c.Frame + 2) Late++; int n = (bw + 1) & 1023; if (n != Volatile.Read(ref br)) { begun[bw] = new(c.Tag, c.Frame, v.Begun); Volatile.Write(ref bw, n); } }
            var d = c.Data; int len = d.Length; float g = c.Gain * (float)Vol(c.Bus) * (c.Emitter is >= 0 and < 64 && (muted >> c.Emitter & 1) == 1 ? 0 : 1); if (v.Age == 0 && c.Frame > 0 && frames > c.Frame && c.Loop) v.Pos = (frames - c.Frame) * (double)c.Rate % len;
            for (int i = i0; i < Block; i++) { int k = (int)v.Pos; if (k >= len - 1) { if (c.Loop) { v.Pos -= len - 1; k = (int)v.Pos; } else { v.Live = false; v.Tail = Hrtf.Taps * 2; break; } } float f = (float)(v.Pos - k); src[i] = (d[k] + (d[k + 1] - d[k]) * f) * g * v.Fade; v.Pos += c.Rate; if (v.FadeStep != 0) { v.Fade += v.FadeStep; if (v.Fade <= 0) { v.Live = false; v.Tail = Hrtf.Taps * 2; break; } } }
        }
        else v.Tail -= Block;
        if (c.Flat) { float a = (c.Pan + 1) * MathF.PI / 4, gl = MathF.Cos(a) * 1.4142f, gr = MathF.Sin(a) * 1.4142f; if (c.Pan <= -1) { gl = 1; gr = 0; } else if (c.Pan >= 1) { gl = 0; gr = 1; } var l = two ? mixL : ch[0]; var r = two ? mixR : ch[1]; for (int i = 0; i < Block; i++) { l[i] += src[i] * gl; r[i] += src[i] * gr; } v.Age++; return; }
        var at = c.Path != null ? c.Path.At(c.PathAt + (frames - (v.Begun < 0 ? frames : v.Begun)) / (double)Rate) : c.At;
        // Walls and openings are worked out about every 10 ms and always for the first block of a sound.
        if (v.Age == 0 || (v.Age & 3) == 0 && (c.Path != null || (v.Age & 15) == 0 || !Same(v, p.Eye))) { solved++; if (ac != null) v.N = ac.Solve(at, p.Eye, v.Ar, cfg.ReflectCount, cfg.Occlusion && !c.Reach, cfg.Openings); else { v.Ar[0] = new() { At = at, Dist = Math.Max(0.05, (at - p.Eye).Length), On = true, L = 1, M = 1, H = 1, Portal = -1 }; for (int i = 1; i < MaxTaps; i++) v.Ar[i].On = false; v.N = 1; } v.Room = p.Eye.X * 3 + p.Eye.Z * 5 + p.Eye.Y; }
        double ex = cfg.Exponent; float sg = 0; for (int k = 0; k < MaxTaps; k++)
        {
            var t = v.Taps[k]; bool on = k < v.N && v.Ar[k].On; if (!on && !t.On) continue; ref var a = ref v.Ar[k]; var dir = (k == 0 ? at : a.At) - p.Eye; double dist = k == 0 ? Math.Max(0.05, dir.Length) : a.Dist; float fall = on ? (float)Acoustics.Falloff(dist, ex) : 0; float air = (float)Math.Exp(-dist * 0.0075), gL = a.L * fall, gM = a.M * fall, gH = a.H * fall * air; if (!on) gL = gM = gH = 0; else if (c.Face.Dot(c.Face) > .5) { var (bl, bm, bh) = Behind(c.Face.Dot(dir.Normalised)); gL *= bl; gM *= bm; gH *= bh; } if (k < 2) sg += (gM + gL) * 0.5f / MathF.Max(fall, 1e-6f) * (float)Acoustics.Falloff(Math.Max(1, dist * 0.35), ex) * (k == 0 ? 1 : 0.8f);
            if (t.Fresh) { t.G0 = gL; t.G1 = gM; t.G2 = gH; } if (MathF.Max(gL, gM) < 1e-5f && MathF.Max(t.G0, t.G1) < 1e-5f) { t.On = false; t.Fresh = true; continue; } t.On = on || t.G1 > 1e-5f; Bands(t, gL, gM, gH);
            var loc = head.ToLocal(dir.Normalised); if (two && cfg.Mode == OutMode.Hrtf) Ears(t, loc, k < 2 ? Hrtf.Taps : Hrtf.Short); else Speakers(t, loc, two); t.Fresh = false;
        }
        float s0 = MathF.Min(sg, 1.5f); for (int i = 0; i < Block; i++) send[i] += src[i] * s0; v.Age++;
    }
    /// <summary>What is left of a source that points somewhere, for the cosine between its direction and the way from the listener to it. Facing the listener is unchanged. Facing away loses 2 dB low, 8 dB mid and 16 dB high.</summary>
    public static (float L, float M, float H) Behind(double c) { double k = Math.Clamp((1 + c) / 2, 0, 1); return ((float)Db.Gain(-2 * k), (float)Db.Gain(-8 * k), (float)Db.Gain(-16 * k)); }
    static bool Same(Voice v, Vec3 e) => Math.Abs(v.Room - (e.X * 3 + e.Z * 5 + e.Y)) < 1e-3;
    /// <summary>Three-band gain with every change spread over the block.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Bands(Tap t, float l, float m, float h) { const float kl = 0.0510f, kh = 0.3250f; float dl = (l - t.G0) / Block, dm = (m - t.G1) / Block, dh = (h - t.G2) / Block, g0 = t.G0, g1 = t.G1, g2 = t.G2, a = t.Lo, b = t.Mid; for (int i = 0; i < Block; i++) { float x = src[i]; a += (x - a) * kl; b += (x - b) * kh; g0 += dl; g1 += dm; g2 += dh; tmp[i] = a * g0 + (b - a) * g1 + (x - b) * g2; } t.Lo = MathF.Abs(a) < 1e-20f ? 0 : a; t.Mid = MathF.Abs(b) < 1e-20f ? 0 : b; t.G0 = l; t.G1 = m; t.G2 = h; }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    void Ears(Tap t, Vec3 d, int taps)
    {
        hrtf.Pick(d, hl.AsSpan(0, taps), hr.AsSpan(0, taps), taps); double nl = hrtf.Delay(d, false), nr = hrtf.Delay(d, true); if (t.Fresh) { t.DL = nl; t.DR = nr; hl.AsSpan(0, taps).CopyTo(t.HL); hr.AsSpan(0, taps).CopyTo(t.HR); }
        t.Line.AsSpan(Block, 96).CopyTo(t.Line); tmp.CopyTo(t.Line, 96); int past = taps - 1; Read(t.Line, t.EarL.AsSpan(past, Block), t.DL, nl); Read(t.Line, t.EarR.AsSpan(past, Block), t.DR, nr); t.DL = nl; t.DR = nr;
        bool same = t.Fresh || Near(t.HL, hl, taps) && Near(t.HR, hr, taps); Fir.AddRamp(t.EarL, t.HL, hl, mixL, taps, same); Fir.AddRamp(t.EarR, t.HR, hr, mixR, taps, same); if (!same) { hl.AsSpan(0, taps).CopyTo(t.HL); hr.AsSpan(0, taps).CopyTo(t.HR); } t.EarL.AsSpan(Block, past).CopyTo(t.EarL); t.EarR.AsSpan(Block, past).CopyTo(t.EarR);
    }
    static bool Near(float[] a, float[] b, int n) { for (int i = n - 6; i < n; i++) if (a[i] != b[i]) return false; return a[n - 12] == b[n - 12]; }
    /// <summary>Reads a delayed copy with the delay sliding from one value to the next, using a four-point curve between samples.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    static void Read(float[] x, Span<float> o, double d0, double d1) { double st = (d1 - d0) / Block; for (int i = 0; i < Block; i++) { double q = 96 + i - 1 - (d0 + st * (i + 1)); int k = (int)q; float f = (float)(q - k), a = x[k - 1], b = x[k], c = x[k + 1], e = x[k + 2 < x.Length ? k + 2 : k + 1]; o[i] = b + 0.5f * f * (c - a + f * (2 * a - 5 * b + 4 * c - e + f * (3 * (b - c) + e - a))); } }

    static readonly (int Ch, double Az)[] ring71 = { (2, 0), (1, 30), (7, 90), (5, 150), (4, 210), (6, 270), (0, 330) }, ring51 = { (2, 0), (1, 30), (5, 110), (4, 250), (0, 330) };
    /// <summary>Speaker gains for a direction. Pairs next to the direction share it at constant power; height spreads it, since no speaker is above.</summary>
    public static void Pan(Vec3 d, Span<float> g, bool two, int channels)
    {
        g.Clear(); if (two) { double x = Math.Clamp(d.X, -1, 1), a = (x + 1) * Math.PI / 4; g[0] = (float)Math.Cos(a); g[1] = (float)Math.Sin(a); return; }
        var r = channels >= 8 ? ring71 : ring51; double az = Ang.YawOf(d); if (az < 0) az += 360; double flat = Math.Sqrt(d.X * d.X + d.Z * d.Z), sum = 0; for (int i = 0; i < r.Length; i++) { var a = r[i]; var b = r[(i + 1) % r.Length]; double span = b.Az - a.Az; if (span <= 0) span += 360; double off = az - a.Az; if (off < 0) off += 360; if (off > span) continue; double k = off / span * Math.PI / 2; g[a.Ch] += (float)(Math.Cos(k) * flat); g[b.Ch] += (float)(Math.Sin(k) * flat); break; }
        float spread = (float)((1 - flat) / Math.Sqrt(r.Length)); foreach (var s in r) { g[s.Ch] += spread; sum += g[s.Ch] * g[s.Ch]; } float n = (float)(1 / Math.Sqrt(Math.Max(1e-9, sum))); for (int i = 0; i < g.Length; i++) g[i] *= n;
    }
    void Speakers(Tap t, Vec3 d, bool two) { Pan(d, spk, two, Channels); if (t.Fresh) spk.CopyTo(t.Ch, 0); int n = two ? 2 : Math.Min(8, Channels); for (int c = 0; c < n; c++) { float a = t.Ch[c], s = (spk[c] - a) / Block; if (a == 0 && s == 0) continue; var o = two ? c == 0 ? mixL : mixR : ch[c]; for (int i = 0; i < Block; i++) { a += s; o[i] += tmp[i] * a; } t.Ch[c] = spk[c]; } }
    /// <summary>Called by the output before it starts, when nothing is being rendered.</summary>
    public void SetChannels(int n) { if (n == Channels) return; Channels = n; lim = new(n, Rate); foreach (var v in voices) foreach (var t in v.Taps) t.Reset(); }
    public void ResetPeaks() { PeakLoad = 0; PeakOut = 0; Dropped = 0; Late = 0; lim.Lowest = 1; AllocBytes = 0; }
}
