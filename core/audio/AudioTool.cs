using System.Diagnostics;
using System.Globalization;

namespace Arcminute.Core.Audio;

/// <summary>Developer commands for the sound engine: device report, library export and offline timing.</summary>
public static class AudioTool
{
    /// <summary>Opens the real output but sends silence, then reports what the device says and how well the clock map holds.</summary>
    public static int Device(double seconds, bool trace = false, string pick = "", int buffer = 0)
    {
        if (!OperatingSystem.IsWindows()) return 1; if (pick == "" && buffer == 0) foreach (var d in Wasapi.Devices()) Console.WriteLine($"{(d.Default ? "*" : " ")} {d.Name}"); int tr = 0; ulong q0 = 0; if (trace) Wasapi.Trace = x => { if (q0 == 0) q0 = x.Q; if (tr++ < 12 || tr % 100 == 0) Console.WriteLine($"{(x.Q - q0) / 1e4:0.0} ms played {x.Played * 1000:0.0} written {x.Written * 1000:0.0} gap {(x.Written - x.Played) * 1000:0.0} waiting {x.Pad} now-lag {(System.Diagnostics.Stopwatch.GetTimestamp() - (long)x.Q) / 1e4:0.0}"); }; Engine.WarmUp(); var e = new Engine(new()); using var w = new Wasapi(e, Wasapi.Devices().FirstOrDefault(d => pick != "" && d.Name.Contains(pick))?.Id ?? "", buffer, true); var until = Stopwatch.StartNew(); while (w.Info == null && w.Error == null && until.Elapsed.TotalSeconds < 3) Thread.Sleep(10); if (w.Info == null) { Console.WriteLine("no output: " + w.Error); return 1; }
        Console.WriteLine($"{w.Info.Device}: {w.Info.DeviceRate} Hz, {w.Info.Channels} channels, period {w.Info.PeriodFrames}, buffer {w.Info.BufferFrames}. {Wasapi.PeriodNote}"); var env = EnvLibrary.All.FirstOrDefault(); if (env != null) e.Use(EnvInst.Get(env.Id)); Thread.Sleep(300); var asked = new Dictionary<int, long>(); var r = new Rng(3); int tag = 0; var late = new List<double>(); double worst = 0;
        while (until.Elapsed.TotalSeconds < seconds) { long now = Stopwatch.GetTimestamp(), at = now + (long)(Stopwatch.Frequency * r.Range(.03, .06)); if (w.FrameAt(at) is double f) { asked[++tag] = (long)f; e.Play(new() { Tag = tag, Emitter = 0, Data = Sounds.Get("step.concrete.walk", tag), Gain = .5f, Rate = 1, At = new(r.Range(-3, 3), .1, r.Range(-3, 3)), Frame = (long)f }); } Thread.Sleep(7); while (e.TryBegun(out var b)) late.Add((b.Actual - b.Asked) / 48.0); worst = Math.Max(worst, w.ClockJitterMs); }
        double lead = (e.Frames - w.FrameAt(Stopwatch.GetTimestamp()) ?? 0) / 48.0; Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"sounds {late.Count}, late {late.Count(x => x > 0.03)}, worst lateness {(late.Count > 0 ? late.Max() : 0):0.00} ms, rendered ahead of the endpoint {lead:0.0} ms, clock error now {w.ClockJitterMs:0.000} ms worst {worst:0.000} ms, jumps {w.Slips}, underruns {w.Underruns}, {w.Note} render load {e.Load * 100:0.00}% peak {e.PeakLoad * 100:0.0}%, allocated {e.AllocBytes} bytes")); return 0;
    }
    public static int Library(string dir)
    {
        Directory.CreateDirectory(dir); int n = 0; double sec = 0; var sw = Stopwatch.StartNew(); foreach (var k in Sounds.All) for (int t = 0; t < k.Takes; t++) { var x = Sounds.Get(k.Id, t); n++; sec += x.Length / 48000.0; if (t == 0) Wav(Path.Combine(dir, k.Id + ".wav"), x, 1); } Console.WriteLine($"{Sounds.All.Count()} sounds, {n} takes, {sec:0} seconds, made in {sw.Elapsed.TotalSeconds:0.0} s, {Sounds.CacheBytes >> 20} MB when all are loaded"); return 0;
    }
    public static void Wav(string path, float[] x, int channels) { using var w = new BinaryWriter(File.Create(path)); w.Write("RIFF"u8); w.Write(36 + x.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(48000); w.Write(48000 * 2 * channels); w.Write((short)(2 * channels)); w.Write((short)16); w.Write("data"u8); w.Write(x.Length * 2); foreach (var v in x) w.Write((short)Math.Round(Math.Clamp(v, -1, 1) * 32767)); }
    /// <summary>Renders a crowded scene as fast as possible and reports how much of real time it takes.</summary>
    public static int Bench(double seconds)
    {
        foreach (var q in new[] { "high", "medium", "low" }) { var e = new Engine(new() { Quality = q }); var id = EnvLibrary.All[0].Id; var env = EnvInst.Get(id); e.Use(env); e.Bed("indoor", -46); var r = new Rng(2); var o = new float[Engine.Block * 2]; for (int t = 0; t < Sounds.StepTakes; t++) Sounds.Get("step.wood.run", t); int blocks = (int)(seconds * 48000 / Engine.Block), tag = 0; var times = new double[blocks]; e.Render(o); e.ResetPeaks(); var sw = new Stopwatch(); for (int i = 0; i < blocks; i++) { e.Listen(new() { Eye = Vec3.Of(env.D.Stands[0].At) + Vec3.Up * 1.65, Yaw = i * .3 }); if (i % 9 == 0) e.Play(new() { Tag = tag++, Data = Sounds.Get("step.wood.run", tag), Gain = .3f, Rate = 1, At = env.Nodes[r.Int(env.Nodes.Count)] + Vec3.Up * .1, Frame = 0 }); sw.Restart(); e.Render(o); times[i] = sw.Elapsed.TotalMilliseconds; } Array.Sort(times); double b = Engine.Block / 48.0; Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{q}: block of {b:0.00} ms takes median {times[blocks / 2]:0.000} ms, 99.9% {times[(int)(blocks * .999)]:0.000} ms, load {times.Average() / b * 100:0.0}%, voices {e.Active}, dropped {e.Dropped}, allocated {e.AllocBytes} bytes")); } return 0;
    }
}
