using System.IO.Compression;
using System.Text;
using Arcminute.Core.Audio;

namespace Arcminute.Core.Sixth;

/// <summary>A recorded run of Sixth Sense: the settings and every input. Everything else, from the targets to the last point, follows from them.</summary>
public sealed class SixthReplay
{
    const uint Magic = 0x36534D41; public const int Format = 1; public SixthSpec Spec = new(); public AimSettings Aim = new(); public SoundConfig Sound = new(); public List<InEvent> Events = new(); public List<double[]> Snaps = new(); public double Length; public int Score; public string When = "", Id = ""; public int SimV = SixthSim.Version;
    public byte[] ToBytes()
    {
        using var body = new MemoryStream(); using (var z = new DeflateStream(body, CompressionLevel.Optimal, true)) using (var w = new BinaryWriter(z, Encoding.UTF8, true)) { w.Write(Json.Write(Spec)); w.Write(Json.Write(Aim)); w.Write(Json.Write(Sound)); w.Write(When); w.Write(Id); w.Write(Score); w.Write(Length); AudioReplay.Put(w, Events); w.Write(Snaps.Count); foreach (var s in Snaps) foreach (var v in s) w.Write(v); }
        return AudioReplay.Pack(Magic, Format, SimV, body.ToArray());
    }
    public static SixthReplay FromBytes(byte[] file, int most = 20_000_000, long raw = 1L << 30, int text = 1 << 20)
    {
        try
        {
            var data = AudioReplay.Open(file, Magic, Format, "This is not a Sixth Sense replay.", out int v); using var b = new BinaryReader(new Capped(new DeflateStream(new MemoryStream(data), CompressionMode.Decompress), raw), Encoding.UTF8);
            var o = new SixthReplay { SimV = v, Spec = Json.Parse<SixthSpec>(Capped.Text(b, text)), Aim = Json.Parse<AimSettings>(Capped.Text(b, text)), Sound = Json.Parse<SoundConfig>(Capped.Text(b, text)), When = Capped.Text(b, text), Id = Capped.Text(b, text), Score = b.ReadInt32(), Length = b.ReadDouble() }; if (!double.IsFinite(o.Length) || o.Length is < 0 or > 7200) throw new InvalidDataException("This replay is damaged."); o.Events = AudioReplay.Take(b, most);
            int m = b.ReadInt32(); if (m is < 0 or > 20000) throw new InvalidDataException("This replay is damaged."); for (int i = 0; i < m; i++) { var s = new double[6]; for (int j = 0; j < 6; j++) s[j] = b.ReadDouble(); o.Snaps.Add(s); } o.Spec.Validate(); return o;
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or System.Text.Json.JsonException or FormatException or ArgumentException) { throw new InvalidDataException("This replay is damaged.", e); }
    }
}

/// <summary>A replay run through the simulation once, with the player sampled at every step so any moment can be shown.</summary>
public sealed class SixthPlayback
{
    public struct Sample { public float Yaw, Pitch, Ads, Roll, X, Y, Z; public short Call; public int Score; public byte Phase; public float Left; }
    public readonly SixthReplay R; public readonly SixthSim Sim; public readonly Sample[] Samples; public readonly bool Matches = true; public readonly string? Problem; public double Length => R.Length; public IReadOnlyList<Call> Calls => Sim.Calls;
    public SixthPlayback(SixthReplay r, bool samples = true)
    {
        R = r; if (r.SimV != SixthSim.Version) { Matches = false; Problem = "This replay was recorded by a different version."; } var sim = Sim = new SixthSim(r.Spec, r.Aim); var l = new List<Sample>(samples ? 1 << 15 : 0);
        if (samples) sim.OnTick = s => { var e = s.Eye; l.Add(new() { Yaw = (float)s.Yaw, Pitch = (float)s.Pitch, Ads = (float)s.Ads, Roll = (float)s.Roll, X = (float)e.X, Y = (float)e.Y, Z = (float)e.Z, Call = (short)(s.Phase == SixthPhase.Open ? s.Cur!.I : -1), Score = s.Score, Phase = (byte)s.Phase, Left = (float)s.Left }); };
        int k = 0; string? bad = null; foreach (var snap in r.Snaps) { while (k < r.Events.Count && r.Events[k].T <= snap[0]) sim.Push(r.Events[k++]); sim.Advance(snap[0]); var now = SixthSim.Snap(sim, snap[0]); for (int j = 1; j < 6 && bad == null; j++) if (!(Math.Abs(snap[j] - now[j]) <= 1e-6)) bad = $"Playback stopped matching the recording at {snap[0]:0.0} seconds."; }
        while (k < r.Events.Count) sim.Push(r.Events[k++]); sim.Advance(r.Length); Samples = l.ToArray(); if (bad == null && sim.Score != r.Score) bad = "The score does not follow from the recording."; if (bad != null) { Matches = false; Problem ??= bad; }
    }
    public Sample At(double t) { if (Samples.Length == 0) return default; double k = t / SixthSim.Dt - 1; int i = Math.Clamp((int)Math.Floor(k), 0, Samples.Length - 1), j = Math.Min(i + 1, Samples.Length - 1); var a = Samples[i]; var b = Samples[j]; float f = (float)Num.Clamp01(k - i); a.Yaw += (b.Yaw - a.Yaw) * f; a.Pitch += (b.Pitch - a.Pitch) * f; a.X += (b.X - a.X) * f; a.Y += (b.Y - a.Y) * f; a.Z += (b.Z - a.Z) * f; return a; }
    /// <summary>A run that repeats one sound: a short practice with the same place, sound and direction coming up most often.</summary>
    public static SixthSpec Again(SixthSpec s, Call c, ulong seed) { var n = s.Copy(); n.Seed = seed; n.Cue = "custom"; n.Sound = c.Sound; n.Focus = c.Target; n.ByView = false; n.Seconds = Math.Min(30, s.Seconds); return n; }
}
