using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>Every sound is synthesised here at start-up. No recordings are used.</summary>
public static class Sfx
{
    const int Rate = 44100; static readonly Dictionary<string, AudioStreamWav> bank = new(); static readonly List<AudioStreamPlayer> pool = new(); static int next; static AudioSettings set = new();
    public static readonly (string Id, string Name)[] HitSounds = { ("tick", "Tick"), ("wood", "Wood block"), ("glass", "Glass"), ("low", "Low thud"), ("none", "None") };

    public static void Init(Node host, AudioSettings s)
    {
        foreach (var b in new[] { "Effects", "Hits", "Cues", "Ui" }) if (AudioServer.GetBusIndex(b) < 0) { AudioServer.AddBus(); int i = AudioServer.BusCount - 1; AudioServer.SetBusName(i, b); AudioServer.SetBusSend(i, "Master"); }
        for (int i = 0; i < 24; i++) { var p = new AudioStreamPlayer(); host.AddChild(p); pool.Add(p); }
        var r = new Rng(7); double N() => r.Unit() * 2 - 1; double S(double f, double t) => Math.Sin(2 * Math.PI * f * t); double E(double t, double k) => Math.Exp(-t * k);
        double lp = 0; Make("shot", 0.11, t => { lp += (N() - lp) * 0.35; return 0.55 * (lp * E(t, 60) + S(150 - 500 * t, t) * E(t, 45)); }); Make("dry", 0.04, t => 0.25 * S(1900, t) * E(t, 160)); lp = 0; Make("wall", 0.09, t => { lp += (N() - lp) * 0.16; return 0.5 * lp * E(t, 55); });
        Make("hit.tick", 0.06, t => 0.5 * (S(2350, t) + 0.4 * S(4700, t)) * E(t, 95)); Make("hit.wood", 0.09, t => 0.6 * (S(820, t) + 0.5 * S(1330, t)) * E(t, 70)); Make("hit.glass", 0.2, t => 0.35 * (S(3100, t) + 0.6 * S(5230, t) + 0.3 * S(7410, t)) * E(t, 26)); Make("hit.low", 0.12, t => 0.75 * S(190 - 300 * t, t) * E(t, 34));
        Make("core", 0.12, t => 0.42 * (S(1760, t) + 0.6 * S(2637, t)) * E(t, 42)); Make("done", 0.16, t => 0.36 * (S(t < 0.045 ? 1175 : 1568, t) + 0.25 * S(3136, t)) * E(t, 24)); Make("wrong", 0.2, t => 0.4 * (S(196, t) + 0.7 * S(208, t)) * E(t, 15)); Make("bump", 0.16, t => 0.6 * S(88, t) * E(t, 20)); Make("gate", 0.05, t => 0.2 * S(980, t) * E(t, 90)); Make("reload", 0.14, t => 0.25 * N() * (E(t, 120) + (t > 0.09 ? E(t - 0.09, 140) : 0))); Make("swap", 0.1, t => 0.25 * S(500 + 2400 * t, t) * E(t, 30)); Make("finish", 0.5, t => 0.3 * (S(587, t) * E(t, 7) + (t > 0.12 ? S(880, t) * E(t - 0.12, 7) : 0))); Make("click", 0.025, t => 0.22 * S(1300, t) * E(t, 220)); Make("splash", 0.3, t => { lp += (N() - lp) * 0.08; return 0.9 * lp * E(t, 13); });
        Apply(s);
    }
    static void Make(string n, double len, Func<double, double> f) { int c = (int)(len * Rate); var d = new byte[c * 2]; for (int i = 0; i < c; i++) { double fade = Math.Min(1, (c - i) / 200.0) * Math.Min(1, i / 12.0); short v = (short)(Math.Clamp(f(i / (double)Rate) * fade, -1, 1) * 32000); d[i * 2] = (byte)v; d[i * 2 + 1] = (byte)(v >> 8); } bank[n] = new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = d }; }
    public static void Apply(AudioSettings s) { set = s; void V(string b, double k) { int i = AudioServer.GetBusIndex(b); AudioServer.SetBusVolumeDb(i, k <= 0.001 ? -80 : (float)(20 * Math.Log10(k))); AudioServer.SetBusMute(i, k <= 0.001); } V("Master", s.Master); V("Effects", s.Effects); V("Hits", s.Hits); V("Cues", s.Cues); V("Ui", s.Ui); }
    static void Play(AudioStream s, string bus) { if (pool.Count == 0) return; var p = pool[next = (next + 1) % pool.Count]; p.Stream = s; p.Bus = bus; p.Play(); }
    public static void Click() => Play(bank["click"], "Ui"); public static void Effect(string n) => Play(bank[n], "Effects"); public static void Hit() { if (set.HitSound != "none" && bank.TryGetValue("hit." + set.HitSound, out var h)) Play(h, "Hits"); } public static void Mark(string n) => Play(bank[n], "Hits");
    /// <summary>A short direction cue. Side comes from level and arrival time, and sources behind are duller.</summary>
    public static void Bearing(double yaw)
    {
        int key = (int)Math.Round(Ang.Wrap(yaw) / 10) * 10; string n = "bearing" + key; if (!bank.TryGetValue(n, out var w))
        {
            double a = key * Ang.D2R, pan = Math.Sin(a), back = Math.Cos(a) < 0 ? 1 : 0; int c = (int)(0.32 * Rate), lag = (int)(Math.Abs(pan) * 0.00065 * Rate); var d = new byte[c * 4]; double lpf = 0; var q = new Rng(3); var src = new double[c]; for (int i = 0; i < c; i++) { double t = i / (double)Rate, g = t < 0.15 ? Math.Exp(-t * 26) : Math.Exp(-(t - 0.15) * 26); double v = (q.Unit() * 2 - 1) * 0.5 + 0.5 * Math.Sin(2 * Math.PI * 620 * t); lpf += (v - lpf) * (back > 0 ? 0.1 : 0.5); src[i] = lpf * g * Math.Min(1, i / 20.0); }
            for (int i = 0; i < c; i++) { double L = src[Math.Max(0, i - (pan > 0 ? lag : 0))] * Math.Sqrt(0.5 * (1 - 0.85 * pan)), R = src[Math.Max(0, i - (pan < 0 ? lag : 0))] * Math.Sqrt(0.5 * (1 + 0.85 * pan)); short l = (short)(Math.Clamp(L, -1, 1) * 30000), r = (short)(Math.Clamp(R, -1, 1) * 30000); d[i * 4] = (byte)l; d[i * 4 + 1] = (byte)(l >> 8); d[i * 4 + 2] = (byte)r; d[i * 4 + 3] = (byte)(r >> 8); } bank[n] = w = new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = true, Data = d };
        }
        Play(w, "Cues");
    }
}
