#pragma warning disable CA1416 // The game is built for Windows only.
using System.Diagnostics;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;
using AE = Arcminute.Core.Audio.Engine;

namespace Arcminute.Game;

/// <summary>
/// The sound output for audio training. It is opened when an audio screen needs it and closed a few seconds after the last one is left.
/// Development runs open it silently, so nothing reaches the speakers.
/// </summary>
public static class Speaker
{
    public static AE? E { get; private set; } static Wasapi? w; static string dev = ""; static int buf; public static SoundConfig Cfg { get; private set; } = new(); static double idle = double.PositiveInfinity; public static bool Silent; static bool warmed; static EnvInst? room; static string bed = ""; static double bedDb;
    public static OutputInfo? Info => w?.Info; public static string? Error => w?.Error; public static string? Note => w?.Note; public static bool Running => w is { Running: true }; public static int Underruns => w?.Underruns ?? 0; public static int Reopened => w?.Reopened ?? 0; public static int Slips => w?.Slips ?? 0; public static double Jitter => w?.ClockJitterMs ?? 0;
    static readonly double F = Stopwatch.Frequency;
    /// <summary>Opens the output with a configuration, or applies the configuration to the output that is already open.</summary>
    public static void Open(SoundConfig c)
    {
        idle = double.PositiveInfinity; Cfg = c.Copy(); if (!warmed) { warmed = true; System.Threading.Tasks.Task.Run(AE.WarmUp); } if (w != null && dev == c.Device && buf == c.Buffer) { E!.Use(Cfg); E.Pause(false); return; }
        w?.Dispose(); dev = c.Device; buf = c.Buffer; E = new AE(Cfg); w = new Wasapi(E, dev, buf, Silent); if (room != null) E.Use(room); if (bed != "") E.Bed(bed, bedDb);
    }
    public static void Drop() => w?.Restart(); public static void Reopen() { var c = Cfg; Close(); Open(c); }
    public static void Close() { w?.Dispose(); w = null; E = null; room = null; bed = ""; idle = double.PositiveInfinity; }
    /// <summary>Called when an audio screen goes away. The output closes shortly after unless another one opens it again.</summary>
    public static void Rest() { if (w == null) return; E!.StopAll(); Bed("none", 0); idle = Time.GetTicksMsec() / 1000.0 + 6; }
    public static void Tick() { if (Time.GetTicksMsec() / 1000.0 > idle) Close(); }
    /// <summary>The engine frame that will be heard at a moment, or nothing while the output is still starting.</summary>
    public static double? FrameAt(long qpc) => w?.FrameAt(qpc); public static bool Ready => w is { Running: true } && w.FrameAt(Stopwatch.GetTimestamp()) != null;
    public static void Room(EnvInst? e) { if (ReferenceEquals(e, room)) return; room = e; E?.Use(e); }
    public static void Bed(string id, double db) { if (bed == id && Math.Abs(bedDb - db) < .01) return; bed = id; bedDb = db; E?.Bed(id, db); }
    /// <summary>Milliseconds between now and the last sound already handed to the device.</summary>
    public static double AheadMs => E is { } e && FrameAt(Stopwatch.GetTimestamp()) is { } f ? (e.Frames - f) / 48.0 : double.NaN;
    static int take; /// <summary>A plain sound without a place, as soon as possible.</summary>
    public static void Say(string id, float gain = 1, float pan = 0) { if (E == null || Sounds.Find(id) is not { } k) return; E.Play(new() { Tag = -1, Emitter = 60, Data = Sounds.Get(id, take++), Gain = (float)Db.Gain(k.Level) * gain, Rate = 1, Flat = true, Pan = pan, Bus = AE.Bus(k.Bus == "ui" ? "ui" : "feedback") }); }
    /// <summary>A sound at a place around the listener, now or a little later.</summary>
    public static void At(string id, Vec3 at, double delay = 0, float gain = 1, int emitter = 1, int tk = -1) { if (E == null || Sounds.Find(id) is not { } k) return; long frame = FrameAt(Stopwatch.GetTimestamp() + (long)((delay + .05) * F)) is { } f ? (long)f : 0; E.Play(new() { Tag = -1, Emitter = emitter, Data = Sounds.Get(id, tk < 0 ? take++ : tk), Gain = (float)Db.Gain(k.Level) * gain, Rate = 1, At = at, Frame = frame, Bus = AE.Bus(k.Bus) }); }
    public static PlayCmd Cmd(in Hear h, long frame, int tag, float rate = 1) { var k = Sounds.Find(h.Sound)!; return new() { Tag = tag, Emitter = h.Emit, Data = Sounds.Get(h.Sound, h.Take), Gain = h.Gain, Rate = rate, Path = h.Path, PathAt = h.T, At = h.At, Frame = frame, Loop = h.Loop, Face = h.Face, Bus = AE.Bus(k.Bus) }; }
    /// <summary>Known headset programs that add their own surround effect. Hearing both at once blurs direction.</summary>
    public static bool Doubled => Info is { } i && new[] { "sonar", "dts", "dolby", "nahimic", "thx", "voicemeeter", "wave link", "boom", "gsx", "surround" }.Any(n => i.Device.Contains(n, StringComparison.OrdinalIgnoreCase)); public static string DoubledText => $"\"{Info?.Device}\" may add its own surround effect. Turn that effect off for this device, or choose External in the audio settings, so two effects do not blur each other.";
}

/// <summary>What the player sees of a point in space, for marks drawn over a view.</summary>
public struct Lens
{
    public Vec3 Eye; public double Yaw, Pitch, TanH, TanV; public Vector2 Mid, Half; readonly Arcminute.Core.Basis b; public Lens(Vec3 eye, double yaw, double pitch, double hfov, double vfov, double zoom, Rect2 img, float k) { Eye = eye; Yaw = yaw; Pitch = pitch; TanH = Math.Tan(hfov / 2 * Ang.D2R) / zoom; TanV = Math.Tan(vfov / 2 * Ang.D2R) / zoom; Mid = ((img.Position + img.Size / 2) * k).Round(); Half = img.Size * k / 2; b = Arcminute.Core.Basis.Euler(yaw, pitch); }
    public readonly Vector2? Dir(Vec3 d) { var l = b.ToLocal(d); if (l.Z < .03) return null; return new((float)(Mid.X + l.X / l.Z / TanH * Half.X), (float)(Mid.Y - l.Y / l.Z / TanV * Half.Y)); }
    public readonly Vector2? P(Vec3 p) => Dir(p - Eye); public readonly Vec3 Local(Vec3 p) => b.ToLocal(p - Eye);
    public readonly bool Seen(Vector2 q, float m) => Math.Abs(q.X - Mid.X) < Half.X - m && Math.Abs(q.Y - Mid.Y) < Half.Y - m;
}
