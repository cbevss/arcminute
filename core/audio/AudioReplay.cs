using System.IO.Compression;
using System.Text;

namespace Arcminute.Core.Audio;

/// <summary>A recorded audio run. Playback runs the same rounds with the same inputs, so every sound, answer and score is the original one.</summary>
public sealed class AudioReplay
{
    const uint Magic = 0x55414D41; public const int Format = 1; public AudioSpec Spec = new(); public AimSettings Aim = new(); public SoundConfig Sound = new(); public List<InEvent> Events = new(); public List<double[]> Snaps = new(); public double Length, Score; public string When = "", Id = "", Out = ""; public int SimV = AudioSim.Version;
    public byte[] ToBytes()
    {
        using var body = new MemoryStream(); using (var z = new DeflateStream(body, CompressionLevel.Optimal, true)) using (var w = new BinaryWriter(z, Encoding.UTF8, true)) { w.Write(Json.Write(Spec)); w.Write(Json.Write(Aim)); w.Write(Json.Write(Sound)); w.Write(When); w.Write(Id); w.Write(Out); w.Write(Score); w.Write(Length); Put(w, Events); w.Write(Snaps.Count); foreach (var s in Snaps) foreach (var v in s) w.Write(v); }
        return Pack(Magic, Format, SimV, body.ToArray());
    }
    /// <summary>The frame every sound replay is written in: what it is, two versions, the length and a checksum.</summary>
    internal static byte[] Pack(uint magic, int format, int sim, byte[] data) { using var o = new MemoryStream(); using (var w = new BinaryWriter(o)) { w.Write(magic); w.Write(format); w.Write(sim); w.Write(data.Length); w.Write(Crc(data)); w.Write(data); } return o.ToArray(); }
    internal static byte[] Open(byte[] file, uint magic, int format, string not, out int sim) { using var r = new BinaryReader(new MemoryStream(file)); if (r.ReadUInt32() != magic) throw new InvalidDataException(not); int f = r.ReadInt32(); if (f > format) throw new InvalidDataException("This replay was made by a newer version."); sim = r.ReadInt32(); int len = r.ReadInt32(); uint crc = r.ReadUInt32(); if (len < 0 || len > 128 << 20 || len != file.Length - 20) throw new InvalidDataException("This replay is incomplete."); var data = r.ReadBytes(len); if (Crc(data) != crc) throw new InvalidDataException("This replay is damaged."); return data; }
    internal static void Put(BinaryWriter w, List<InEvent> l) { w.Write(l.Count); double last = 0; foreach (var e in l) { w.Write((byte)e.K); w.Write((float)(e.T - last)); last += (float)(e.T - last); if (e.K == InKind.Move) { w.Write7BitEncodedInt(Zig((int)e.A)); w.Write7BitEncodedInt(Zig((int)e.B)); } else { w.Write(e.A); w.Write(e.B); } } }
    internal static List<InEvent> Take(BinaryReader b, int most) { int n = b.ReadInt32(); if (n < 0 || n > most) throw new InvalidDataException("This replay is damaged."); var l = new List<InEvent>(); double last = 0; for (int i = 0; i < n; i++) { var k = (InKind)b.ReadByte(); if (!Known(k)) throw new InvalidDataException("This replay is damaged."); last += b.ReadSingle(); l.Add(k == InKind.Move ? new(last, k, Zag(b.Read7BitEncodedInt()), Zag(b.Read7BitEncodedInt())) : new(last, k, b.ReadSingle(), b.ReadSingle())); } return l; }
    static int Zig(int v) => (v << 1) ^ (v >> 31); static int Zag(int v) => (int)((uint)v >> 1) ^ -(v & 1); static uint Crc(byte[] d) { uint c = ~0u; foreach (var b in d) { c ^= b; for (int i = 0; i < 8; i++) c = (c >> 1) ^ (0xEDB88320 & (uint)-(int)(c & 1)); } return ~c; }
    static bool Known(InKind k) => k is <= InKind.Stall or InKind.Heard or InKind.Pick or InKind.Value;
    public static AudioReplay FromBytes(byte[] file, int most = 20_000_000, long raw = 1L << 30, int text = 64 << 20)
    {
        try
        {
            var data = Open(file, Magic, Format, "This is not an audio replay.", out int v);
            using var b = new BinaryReader(new Capped(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress), raw), Encoding.UTF8); var o = new AudioReplay { SimV = v, Spec = Json.Parse<AudioSpec>(Capped.Text(b, text)), Aim = Json.Parse<AimSettings>(Capped.Text(b, text)), Sound = Json.Parse<SoundConfig>(Capped.Text(b, text)), When = Capped.Text(b, text), Id = Capped.Text(b, text), Out = Capped.Text(b, text), Score = b.ReadDouble(), Length = b.ReadDouble() }; if (!double.IsFinite(o.Length) || o.Length is < 0 or > 7200) throw new InvalidDataException("This replay is damaged.");
            o.Events = Take(b, most); int m = b.ReadInt32(); if (m is < 0 or > 20000) throw new InvalidDataException("This replay is damaged."); for (int i = 0; i < m; i++) { var s = new double[6]; for (int j = 0; j < 6; j++) s[j] = b.ReadDouble(); o.Snaps.Add(s); } o.Spec.Validate(); return o;
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or System.Text.Json.JsonException or FormatException or ArgumentException) { throw new InvalidDataException("This replay is damaged.", e); }
    }
    /// <summary>
    /// Rounds events to the precision they are stored at before the live run sees them. An event may not fall on or before a step the run has already taken,
    /// because playback would then apply it one step earlier than the player's run did.
    /// </summary>
    public sealed class Recorder { double last; public readonly List<InEvent> Events = new(1 << 15); public InEvent Add(InEvent e, double done) { double want = Math.Max(e.T, last), t = last + (float)(want - last); for (double n = 1e-6; t <= done; n *= 2) t = last + (float)(done - last + n); e = e with { T = t }; last = t; Events.Add(e); return e; } }
}

/// <summary>A replay run through the simulation once, with the view sampled at every step so any moment can be shown.</summary>
public sealed class AudioPlayback
{
    public struct Sample { public float Yaw, Pitch, Ads; public short Index; public byte Phase, Ask; }
    public sealed class Part { public Trial T = null!; public Round R = null!; public double Start, T0, End, RevealAt = double.NaN; public List<Given> Given = new(); public double[] Heard = Array.Empty<double>(); public double Hit = double.NaN; }
    public readonly AudioReplay R; public readonly Sample[] Samples; public readonly List<Part> Parts = new(); public readonly List<Fx> Fx = new(); public readonly bool Matches = true; public readonly string? Problem; public readonly double Length; public readonly List<Round> Rounds; /// <summary>The score at every moment.</summary>
    public readonly ScoreTrack Score = new();
    public AudioPlayback(AudioReplay r)
    {
        R = r; Length = r.Length; if (r.SimV != AudioSim.Version) { Matches = false; Problem = "This replay was recorded by a different version."; } var l = new List<Sample>(1 << 16); var sim = new AudioSim(r.Spec, r.Aim); int ix = -1; void Close() { if (Parts.Count > 0) { var p = Parts[^1]; if (sim.Rounds.Count > 0 && sim.Rounds[^1].I == p.T.I) p.R = sim.Rounds[^1]; } }
        void Open() { Close(); ix = sim.Index; Parts.Add(new() { T = sim.Cur, Start = sim.StartAt, T0 = sim.T0 }); } Open(); var live = new AudioLive(sim); sim.OnTick = s => { Score.Look(live, s.T); if (s.Index != ix) { if (Parts.Count > 0) { var q = Parts[^1]; q.End = s.T; if (s.Rounds.Count > 0) q.R = s.Rounds[^1]; } ix = s.Index; Parts.Add(new() { T = s.Cur, Start = s.StartAt, T0 = s.T0 }); } var p = Parts[^1]; p.End = s.T; p.T0 = s.T0; if (s.Phase >= AudioPhase.Reveal && double.IsNaN(p.RevealAt)) { p.RevealAt = s.PhaseAt; p.Given = s.Givens.ToList(); p.Heard = s.Heard.Take(p.T.Hears.Count).ToArray(); } l.Add(new() { Yaw = (float)s.Yaw, Pitch = (float)s.Pitch, Ads = (float)s.Ads, Index = (short)s.Index, Phase = (byte)s.Phase, Ask = (byte)Math.Min(255, s.AskAt) }); };
        int i = 0, snap = 0; while (i < r.Events.Count) { double upto = snap < r.Snaps.Count ? r.Snaps[snap][0] : double.PositiveInfinity; while (i < r.Events.Count && r.Events[i].T <= upto) sim.Push(r.Events[i++]); double to = Math.Min(upto, i < r.Events.Count ? r.Events[i].T : r.Length); sim.Advance(to); if (snap < r.Snaps.Count && upto <= to) { Cmp(ref snap); } else if (i >= r.Events.Count) break; } while (snap < r.Snaps.Count) { sim.Advance(r.Snaps[snap][0]); Cmp(ref snap); } sim.Advance(r.Length); Close(); Rounds = sim.Rounds; Samples = l.ToArray(); Fx = sim.Fx; foreach (var p in Parts) { p.R ??= Rounds.FirstOrDefault(x => x.I == p.T.I) ?? new Round { I = p.T.I, Valid = false, Why = "Not finished", Tag = p.T.Tag }; if (double.IsNaN(p.RevealAt)) p.RevealAt = p.End; }
        void Cmp(ref int k) { var a = r.Snaps[k++]; var b = AudioSim.Snap(sim, a[0]); if (!Matches || Problem != null) return; for (int j = 1; j < 6; j++) if (Math.Abs(a[j] - b[j]) > 1e-6) { bad = $"Playback stopped matching the recording at {a[0]:0.0} seconds."; break; } } if (bad != null) { Matches = false; Problem = bad; }
    }
    string? bad; public Sample At(double t) { if (Samples.Length == 0) return default; double k = t / AudioSim.Dt - 1; int i = Math.Clamp((int)Math.Floor(k), 0, Samples.Length - 1), j = Math.Min(i + 1, Samples.Length - 1); var a = Samples[i]; var b = Samples[j]; if (a.Index != b.Index) return a; float f = (float)Num.Clamp01(k - i); a.Yaw += (b.Yaw - a.Yaw) * f; a.Pitch += (b.Pitch - a.Pitch) * f; return a; }
    public Part PartAt(double t) { for (int i = Parts.Count - 1; i > 0; i--) if (t >= Parts[i].Start - 1e-9) return Parts[i]; return Parts[0]; }
}
