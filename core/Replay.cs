using System.IO.Compression;
using System.Text;

namespace Arcminute.Core;

/// <summary>What is needed to rebuild a scenario exactly. Drills from imported packs carry their own definition.</summary>
public sealed class RunSpec
{
    public string Drill { get; set; } = ""; public int DrillV { get; set; } = 1; public Level Level { get; set; } = Level.Standard; public ulong Seed { get; set; } public string Variant { get; set; } = "full"; public bool Mirror { get; set; } public DrillDef? Custom { get; set; } public LevelDef? Tune { get; set; } /// <summary>The gun and sight the player chose, or nothing for the drill's own.</summary>
    public Kit? Kit { get; set; }
    /// <summary>For a retry: the run it came from, the opportunity, and the view the player had.</summary>
    public RunSpec? Source { get; set; } public int SourceOpp { get; set; } public double[]? SourceStart { get; set; }
    /// <summary>The same run with another gun or sight. A finished run keeps its own description.</summary>
    public RunSpec With(Kit? k) { var s = (RunSpec)MemberwiseClone(); s.Kit = k; return s; }
    public DrillDef Def => Custom ?? Catalogue.Find(Drill)?.Drill ?? throw new InvalidDataException($"The drill '{Drill}' is not installed.");
    public Scenario Build()
    {
        if (Source != null) { var a = SourceStart ?? new double[4]; return Scenario.Retry(Source.Build(), SourceOpp, (a[0], a[1], a[2], a[3]), floor: a.Length > 4 ? a[4] : null); }
        var d = Def; if (d.V != DrillV) throw new InvalidDataException($"This run used version {DrillV} of the drill. Version {d.V} is installed."); return Scenario.Build(Guns.Fit(d, Kit), Level, Seed, Variant, Mirror, Tune);
    }
}

/// <summary>
/// A recorded run. Playback re-simulates the original inputs, so every frame, shot and target is the real one.
/// Snapshots taken during play are compared with the re-simulation to detect a replay this version cannot reproduce.
/// </summary>
public sealed class Replay
{
    public const int Format = 1, Engine = 3; const uint Magic = 0x31524D41; public const double SnapEvery = 1.0;
    public RunSpec Spec = new(); public AimSettings Aim = new(); public List<InEvent> Events = new(); public List<double[]> Snaps = new(); public double Length; public string When = ""; public double Score; public int EngineV = Engine;

    public byte[] ToBytes()
    {
        using var body = new MemoryStream(); using (var z = new DeflateStream(body, CompressionLevel.Optimal, true)) using (var w = new BinaryWriter(z, Encoding.UTF8, true))
        {
            w.Write(Json.Write(Spec)); w.Write(Json.Write(Aim)); w.Write(When); w.Write(Score); w.Write(Length); w.Write(Events.Count); double last = 0;
            foreach (var e in Events) { w.Write((byte)e.K); w.Write((float)(e.T - last)); last += (float)(e.T - last); if (e.K is InKind.Move) { w.Write7BitEncodedInt(Zig((int)e.A)); w.Write7BitEncodedInt(Zig((int)e.B)); } else if (e.K == InKind.Frame) w.Write((float)(last - e.P)); else { w.Write(e.A); w.Write(e.B); } }
            w.Write(Snaps.Count); foreach (var s in Snaps) foreach (var v in s) w.Write(v);
        }
        var data = body.ToArray(); using var o = new MemoryStream(); using (var w = new BinaryWriter(o)) { w.Write(Magic); w.Write(Format); w.Write(Engine); w.Write(data.Length); w.Write(Crc(data)); w.Write(data); } return o.ToArray();
    }
    static int Zig(int v) => (v << 1) ^ (v >> 31); static int Zag(int v) => (int)((uint)v >> 1) ^ -(v & 1);
    static uint Crc(byte[] d) { uint c = ~0u; foreach (var b in d) { c ^= b; for (int i = 0; i < 8; i++) c = (c >> 1) ^ (0xEDB88320 & (uint)-(int)(c & 1)); } return ~c; }
    /// <summary>Throws InvalidDataException with a readable reason for damaged, truncated or newer files.</summary>
    /// <param name="most">How many inputs and unpacked bytes to accept. Files from other people get a lower limit than the player's own.</param>
    public static Replay FromBytes(byte[] file, int most = 40_000_000, long raw = 2L << 30, int text = 64 << 20)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(file)); if (r.ReadUInt32() != Magic) throw new InvalidDataException("This is not a replay file."); int f = r.ReadInt32(); if (f > Format) throw new InvalidDataException("This replay was made by a newer version."); int eng = r.ReadInt32(), len = r.ReadInt32(); uint crc = r.ReadUInt32(); if (len < 0 || len > 256 << 20 || len != file.Length - 20) throw new InvalidDataException("This replay is incomplete."); var data = r.ReadBytes(len); if (Crc(data) != crc) throw new InvalidDataException("This replay is damaged.");
            using var b = new BinaryReader(new Capped(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress), raw), Encoding.UTF8); var o = new Replay { EngineV = eng, Spec = Json.Parse<RunSpec>(Capped.Text(b, text)), Aim = Json.Parse<AimSettings>(Capped.Text(b, text)), When = Capped.Text(b, text), Score = b.ReadDouble(), Length = b.ReadDouble() }; int n = b.ReadInt32(); if (n < 0 || n > most) throw new InvalidDataException("This replay is damaged."); double last = 0; o.Events.Capacity = Math.Min(n, 1 << 20);
            for (int i = 0; i < n; i++) { var k = (InKind)b.ReadByte(); if (k > InKind.Stall) throw new InvalidDataException("This replay is damaged."); last += b.ReadSingle(); o.Events.Add(k == InKind.Move ? new(last, k, Zag(b.Read7BitEncodedInt()), Zag(b.Read7BitEncodedInt())) : k == InKind.Frame ? new(last, k, 0, 0, last - b.ReadSingle()) : new(last, k, b.ReadSingle(), b.ReadSingle())); }
            int m = b.ReadInt32(); if (m is < 0 or > 100000) throw new InvalidDataException("This replay is damaged."); for (int i = 0; i < m; i++) { var s = new double[6]; for (int j = 0; j < 6; j++) s[j] = b.ReadDouble(); o.Snaps.Add(s); } return o;
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or System.Text.Json.JsonException or FormatException or ArgumentException) { throw new InvalidDataException("This replay is damaged.", e); }
    }

    /// <summary>
    /// Events are rounded to the precision they are stored at before they reach the live simulation,
    /// so the run being played and the run being saved are bit-identical.
    /// </summary>
    public sealed class Recorder
    {
        double last; public readonly List<InEvent> Events = new(1 << 16);
        public InEvent Add(InEvent e) { if (e.T < last) e = e with { T = last }; double t = last + (float)(e.T - last); e = e with { T = t }; if (e.K == InKind.Frame) e = e with { P = t - (float)(t - e.P) }; last = t; Events.Add(e); return e; }
    }
    /// <summary>State after the simulation was advanced to the given time.</summary>
    public static double[] Snap(Sim s, double advancedTo) => new[] { advancedTo, s.Yaw, s.Pitch, s.Foot.X, s.Foot.Z, s.Results.Count * 1e6 + s.Shots.Count * 1e3 + s.TotalHits };
}

/// <summary>A re-simulated replay with everything sampled, so any moment can be shown at once.</summary>
public sealed class Playback
{
    public struct Sample { public float T, Yaw, Pitch, Crouch, Ads; public Vec3 Eye, Foot; public short Opp; public byte Phase, Weapon; public double T0; }
    public readonly Replay R; public readonly Scenario S; public readonly Sample[] Samples; public readonly List<Shot> Shots; public readonly List<OppResult> Results; public readonly bool Matches; public readonly string? Problem; public readonly List<(double ActiveAt, double DoneAt, double GoneAt)[]> Targets = new(); public readonly double Length; public readonly List<Fx> Events = new(); /// <summary>When each opportunity opened, or NaN.</summary>
    public readonly List<double> StartTimes = new(); /// <summary>The score at every moment.</summary>
    public readonly ScoreTrack Score = new();
    public Playback(Replay r)
    {
        R = r; S = r.Spec.Build(); var l = new List<Sample>(1 << 14); int snap = 0; bool ok = r.EngineV == Replay.Engine; string? why = ok ? null : "This replay was recorded by a different simulation version."; var sim = new Sim(S, r.Aim); int curOpp = -1; TargetState[] tg = sim.Targets;
        void Keep() { if (curOpp >= 0) { while (Targets.Count <= curOpp) Targets.Add(Array.Empty<(double, double, double)>()); Targets[curOpp] = tg.Select(q => (q.ActiveAt, q.DoneAt, q.GoneAt)).ToArray(); } }
        var live = new AimLive(sim); sim.OnTick = s => { Score.Look(live, s.T); if (s.Opp != curOpp) { Keep(); curOpp = s.Opp; tg = s.Targets; } if (l.Count % 1 == 0) { var v = s.ViewAt(s.T); l.Add(new() { T = (float)s.T, Yaw = (float)v.Yaw, Pitch = (float)v.Pitch, Eye = s.CameraFor(s.T), Opp = (short)s.Opp, Phase = (byte)s.Phase, Ads = (float)s.Ads, Weapon = (byte)s.Weapon, T0 = s.T0, Crouch = (float)s.Crouch, Foot = s.Foot }); } };
        int i = 0; while (i < r.Events.Count) { double upto = snap < r.Snaps.Count ? r.Snaps[snap][0] : double.PositiveInfinity; while (i < r.Events.Count && r.Events[i].T <= upto) sim.Push(r.Events[i++]); double to = Math.Min(upto, i < r.Events.Count ? r.Events[i].T : r.Length); if (double.IsInfinity(to)) to = r.Length; sim.Advance(to); Drain(); if (snap < r.Snaps.Count && upto <= to) { var a = r.Snaps[snap]; var b = Replay.Snap(sim, a[0]); if (ok && (Math.Abs(a[1] - b[1]) > 1e-6 || Math.Abs(a[2] - b[2]) > 1e-6 || Math.Abs(a[3] - b[3]) > 1e-6 || Math.Abs(a[4] - b[4]) > 1e-6 || a[5] != b[5])) { ok = false; why = $"Playback stopped matching the recording at {a[0]:0.0} seconds."; } snap++; } else if (i >= r.Events.Count) break; }
        sim.Advance(r.Length); Drain(); Keep(); Score.Look(live, sim.T, true); Samples = l.ToArray(); foreach (var a in l) if (a.Phase == (byte)Phase.Live && a.Opp >= 0) { while (StartTimes.Count <= a.Opp) StartTimes.Add(double.NaN); if (double.IsNaN(StartTimes[a.Opp])) StartTimes[a.Opp] = a.T0; } Shots = sim.Shots; Results = sim.Results; Matches = ok; Problem = why; Length = r.Length;
        void Drain() { Events.AddRange(sim.Fx); sim.Fx.Clear(); }
    }
    public Sample At(double t)
    {
        if (Samples.Length == 0) return default; double k = t / Sim.Dt - 1; int i = Math.Clamp((int)Math.Floor(k), 0, Samples.Length - 1), j = Math.Min(i + 1, Samples.Length - 1); var a = Samples[i]; var b = Samples[j]; float f = (float)Num.Clamp01(k - i); if (a.Opp != b.Opp) return a; a.Yaw += (b.Yaw - a.Yaw) * f; a.Pitch += (b.Pitch - a.Pitch) * f; a.Eye = Vec3.Lerp(a.Eye, b.Eye, f); a.T = (float)t; return a;
    }
    /// <summary>Position, role and visibility of one target at a moment in an opportunity that opened at t0.</summary>
    public (bool Alive, Vec3 Pos, Role Role) TargetAt(int opp, int i, double t, double t0)
    {
        var o = S.Opps[opp]; var s = o.Targets[i]; if (opp >= Targets.Count || i >= Targets[opp].Length) return (false, Vec3.Zero, s.Role); var a = Targets[opp][i]; bool alive = t >= a.ActiveAt && t < a.DoneAt && t < a.GoneAt; Vec3 pos;
        if (s.Parent >= 0) { var pp = TargetAt(opp, s.Parent, t, t0).Pos; double g = s.Spin * (t - t0) * Ang.D2R, c = Math.Cos(g), n = Math.Sin(g); var off = new Vec3(s.Offset.X * c - s.Offset.Y * n, s.Offset.X * n + s.Offset.Y * c, s.Offset.Z); pos = pp + Basis.Euler(Ang.YawOf(pp - (o.Home ?? S.StartPos))).ToWorld(off); }
        else pos = s.Path.At(Math.Max(0, t - (double.IsFinite(a.ActiveAt) ? a.ActiveAt : t0)));
        return (alive, pos, t - a.ActiveAt >= s.TurnAt ? s.TurnTo : s.Role);
    }
    /// <summary>State needed to restart one opportunity the way the player met it.</summary>
    public double[] StartOf(int opp) { foreach (var s in Samples) if (s.Opp == opp && s.Phase == (byte)Phase.Delay) return new[] { s.Yaw, s.Pitch, s.Eye.X, (double)0 }; return new double[] { S.StartYaw, S.Rig.Pitch, S.StartPos.X, S.StartPos.Z }; }
    public RunSpec RetrySpec(int opp) { double[] st; int i = Array.FindIndex(Samples, s => s.Opp == opp && s.Phase == (byte)Phase.Delay); if (i < 0) i = Array.FindIndex(Samples, s => s.Opp == opp); st = i >= 0 && S.Opps[opp].Env != null ? new[] { Samples[i].Yaw, Samples[i].Pitch, Samples[i].Foot.X, Samples[i].Foot.Z, Samples[i].Foot.Y } : i >= 0 ? new[] { Samples[i].Yaw, Samples[i].Pitch, FootAt[i].X, FootAt[i].Z } : new[] { S.StartYaw, S.Rig.Pitch, S.StartPos.X, S.StartPos.Z }; return new() { Drill = R.Spec.Drill, DrillV = R.Spec.DrillV, Level = R.Spec.Level, Seed = R.Spec.Seed, Custom = R.Spec.Custom, Kit = R.Spec.Kit, Source = R.Spec, SourceOpp = opp, SourceStart = st }; }
    Vec3[] FootAt => foot ??= Samples.Select(s => new Vec3(s.Eye.X, 0, s.Eye.Z)).ToArray(); Vec3[]? foot;
}

/// <summary>Reads from another stream and stops with an error once more than a set number of bytes has come out, so a small file cannot unpack into a huge one.</summary>
public sealed class Capped : Stream
{
    /// <summary>A text whose length is looked at before it is read, because a short file can unpack into a very long one.</summary>
    public static string Text(BinaryReader b, int most) { int n = b.Read7BitEncodedInt(); if (n < 0 || n > most) throw new InvalidDataException("This replay is damaged."); var t = b.ReadBytes(n); return t.Length == n ? Encoding.UTF8.GetString(t) : throw new EndOfStreamException(); }
    readonly Stream s; long left; public Capped(Stream from, long most) { s = from; left = most; }
    public override int Read(byte[] b, int at, int n) => Read(b.AsSpan(at, n)); public override int Read(Span<byte> b) { int n = s.Read(b); left -= n; return left >= 0 ? n : throw new InvalidDataException("This file unpacks to more than it should."); }
    public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); } public override void Flush() { } public override long Seek(long o, SeekOrigin w) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int n) => throw new NotSupportedException(); protected override void Dispose(bool d) { if (d) s.Dispose(); base.Dispose(d); }
}
