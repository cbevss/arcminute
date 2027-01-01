namespace Arcminute.Core.Audio;

/// <summary>Layers for building a sound: noise bands, ringing modes, grains and swept tones. Everything is seeded.</summary>
sealed class Clay
{
    public const int Rate = 48000; public readonly float[] B; readonly Rng r; public Clay(double seconds, Rng r) { B = new float[(int)(seconds * Rate)]; this.r = r; }
    double N() => r.Unit() * 2 - 1; static double Env(double t, double attack, double decay) => t < 0 ? 0 : (t < attack ? 0.5 - 0.5 * Math.Cos(Math.PI * t / attack) : 1) * Math.Exp(-Math.Max(0, t - attack) * 6.91 / decay);
    /// <summary>Filtered noise with a rise and an exponential fall. Decay is the time to fall 60 dB.</summary>
    public Clay Noise(double at, double lo, double hi, double level, double attack, double decay, double hold = 0)
    {
        var h = Biquad.High(lo, 0.7, Rate); var l = Biquad.Low(Math.Min(hi, 21000), 0.7, Rate); int i0 = (int)(at * Rate), n = Math.Min(B.Length - i0, (int)((attack + hold + decay * 1.1) * Rate)); double k = level * Math.Sqrt(12000 / Math.Max(300, hi - lo)) * 0.6;
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, e = t < attack + hold ? Env(Math.Min(t, attack), attack, decay) : Env(t - hold, attack, decay); B[i0 + i] += (float)(l.Run(h.Run(N())) * e * k); } return this;
    }
    /// <summary>Noise whose band moves from one frequency to another.</summary>
    public Clay Sweep(double at, double f0, double f1, double q, double level, double attack, double dur)
    {
        int i0 = (int)(at * Rate), n = Math.Min(B.Length - i0, (int)(dur * Rate)); double s1 = 0, s2 = 0; for (int i = 0; i < n; i++) { double k = i / (double)n, f = f0 * Math.Pow(f1 / f0, k), g = Math.Tan(Math.PI * Math.Min(f, 20000) / Rate), R = 1 / q, a1 = 1 / (1 + g * (g + R)), v3 = N() - s2, v1 = a1 * s1 + g * a1 * v3, v2 = s2 + g * v1; s1 = 2 * v1 - s1; s2 = 2 * v2 - s2; double t = i / (double)Rate, e = (t < attack ? t / attack : 1) * Math.Pow(1 - k, 1.4); B[i0 + i] += (float)(v1 * e * level); } return this;
    }
    /// <summary>A struck object: modes at the given frequencies, each with its own decay, detuned a little every time.</summary>
    public Clay Ring(double at, double[] f, double decay, double level, double detune = 0.03, double tilt = 0.7)
    {
        int i0 = (int)(at * Rate); for (int m = 0; m < f.Length; m++) { double hz = f[m] * (1 + N() * detune), d = decay * Math.Pow(f[0] / f[m], 0.45) * r.Range(0.8, 1.2), g = level * Math.Pow(tilt, m) * r.Range(0.6, 1.1), ph = r.Unit() * 6.28; int n = Math.Min(B.Length - i0, (int)(d * 1.2 * Rate)); if (hz > 21000) continue; for (int i = 0; i < n; i++) { double t = i / (double)Rate; B[i0 + i] += (float)(Math.Sin(2 * Math.PI * hz * t + ph) * Env(t, 0.0012, d) * g); } } return this;
    }
    /// <summary>A tone gliding between two pitches. Phase is integrated, so the glide lands on the right notes.</summary>
    public Clay Tone(double at, double f0, double f1, double level, double attack, double decay, double hold = 0, double h2 = 0, double h3 = 0) { int i0 = (int)(at * Rate), n = Math.Min(B.Length - i0, (int)((attack + hold + decay * 1.1) * Rate)); double ph = 0; for (int i = 0; i < n; i++) { double t = i / (double)Rate, k = Math.Min(1, t / Math.Max(0.004, attack + hold + decay * 0.5)); ph += 2 * Math.PI * f0 * Math.Pow(f1 / f0, k) / Rate; double e = t < attack + hold ? Env(Math.Min(t, attack), attack, decay) : Env(t - hold, attack, decay); B[i0 + i] += (float)((Math.Sin(ph) + h2 * Math.Sin(2 * ph) + h3 * Math.Sin(3 * ph)) * e * level); } return this; }
    /// <summary>Many small clicks spread over a time, for loose ground and broken things.</summary>
    public Clay Grains(double at, double span, int count, double lo, double hi, double level, double size = 0.006, double early = 1.6) { for (int i = 0; i < count; i++) { double t = at + span * Math.Pow(r.Unit(), early), f = lo * Math.Pow(hi / lo, r.Unit()), g = level * Math.Pow(r.Unit(), 1.5) * (1.1 - (t - at) / span * 0.7); int i0 = (int)(t * Rate), n = Math.Min(B.Length - i0, (int)(size * r.Range(0.5, 2) * Rate)); if (n <= 8) continue; var b = Biquad.Band(f, r.Range(1.5, 5), Rate); for (int j = 0; j < n; j++) { double k = j / (double)n; B[i0 + j] += (float)(b.Run(N()) * Math.Min(1, j / 12.0) * Math.Exp(-5 * k) * (1 - k) * g * 3.2); } } return this; }
    /// <summary>Cloth and strap movement.</summary>
    public Clay Cloth(double at, double dur, double level) { Noise(at, 700, 5200, level * 0.5, dur * 0.35, dur * 0.8); return Noise(at + dur * 0.3, 300, 2400, level * 0.35, dur * 0.25, dur * 0.7); }
    /// <summary>Joins the end to the start so a sound can repeat without a seam.</summary>
    public float[] Loop(double fade) { int f = (int)(fade * Rate), n = B.Length - f; var o = new float[n]; Array.Copy(B, o, n); for (int i = 0; i < f; i++) { double k = i / (double)f; o[i] = (float)(B[i] * Math.Sqrt(k) + B[n + i] * Math.Sqrt(1 - k)); } return o; }
    public Clay Each(Func<double, double, double> f) { for (int i = 0; i < B.Length; i++) B[i] = (float)f(i / (double)Rate, B[i]); return this; }
}

public sealed record SoundKind(string Id, string Name, string Group, string Bus, double Level, int Takes, bool Loop = false);

/// <summary>
/// The sound library. Every sound is computed here from a seed, so there are no recordings to license and no files to load.
/// Ids are group.name, and footsteps are step.surface.movement. Each id has several takes so one recording cannot be memorised.
/// </summary>
public static class Sounds
{
    public static readonly (string Id, string Name)[] Surfaces = { ("concrete", "Concrete"), ("wood", "Wood"), ("metal", "Metal"), ("carpet", "Carpet"), ("glass", "Broken glass"), ("gravel", "Gravel"), ("grass", "Grass"), ("sand", "Sand"), ("dirt", "Dirt"), ("mud", "Mud"), ("snow", "Snow"), ("water", "Shallow water"), ("tile", "Ceramic tile"), ("plastic", "Plastic"), ("rubber", "Rubber"), ("debris", "Debris"), ("hollow", "Hollow boards"), ("metalstair", "Metal stairs"), ("woodstair", "Wooden stairs") };
    /// <summary>Movement kinds: level against a walk, brightness, heel to toe gap in seconds, weight.</summary>
    public static readonly (string Id, string Name, double Db, double Bright, double Gap, double Weight)[] Moves =
    {
        ("walk", "Walking", 0, 1, .075, 1), ("run", "Running", 4, 1.15, .045, 1.2), ("sprint", "Sprinting", 7, 1.3, .028, 1.35), ("crouch", "Crouch walking", -8, .7, .11, .6), ("slow", "Slow movement", -11, .6, .14, .5), ("heavy", "Heavy movement", 4, .8, .085, 1.8), ("light", "Light movement", -5, 1.1, .05, .45), ("stop", "Stopping", -1, .95, .06, .9), ("start", "Starting", 0, 1, .05, 1), ("turn", "Changing direction", 0, 1, .05, .9),
        ("up", "Going up stairs", 1, .95, .05, 1.1), ("down", "Going down stairs", 2, 1.1, .035, 1.3), ("jump", "Jumping", 2, 1, .04, 1.2), ("land", "Landing", 9, 1.05, .02, 2.2), ("slide", "Sliding", 5, 1, 0, .8), ("vault", "Vaulting", 4, 1, 0, 1.2),
    };
    static readonly SoundKind[] fixedKinds =
    {
        K("eq.reload", "Reloading", "Equipment", "equip", -3, 6), K("eq.magout", "Magazine removal", "Equipment", "equip", -5, 6), K("eq.magin", "Magazine insertion", "Equipment", "equip", -3, 6), K("eq.swap", "Weapon switching", "Equipment", "equip", -5, 6), K("eq.ads", "Aiming down sights", "Equipment", "equip", -10, 6), K("eq.gear", "Equipment movement", "Equipment", "equip", -8, 6), K("eq.click", "Mechanical click", "Equipment", "equip", -6, 6), K("eq.rattle", "Gear rattling", "Equipment", "equip", -7, 6), K("eq.deploy", "Equipment deployment", "Equipment", "equip", -2, 6), K("eq.activate", "Equipment activation", "Equipment", "equip", -4, 6), K("eq.throw", "Equipment being thrown", "Equipment", "equip", -6, 6), K("eq.interact", "Interaction", "Equipment", "equip", -7, 6),
        K("env.dooropen", "Door opening", "Surroundings", "env", -2, 6), K("env.doorclose", "Door closing", "Surroundings", "env", 1, 6), K("env.window", "Window breaking", "Surroundings", "env", 4, 6), K("env.glass", "Glass shattering", "Surroundings", "env", 3, 6), K("env.fall", "Object falling", "Surroundings", "env", 1, 6), K("env.wallhit", "Wall impact", "Surroundings", "env", 2, 6), K("env.break", "Destruction", "Surroundings", "env", 6, 6), K("env.thunder", "Thunder", "Surroundings", "env", 6, 4), K("env.distant", "Distant activity", "Surroundings", "env", -4, 6), K("env.metal", "Metallic impact", "Surroundings", "env", 1, 6),
        K("env.hum", "Electrical hum", "Surroundings", "env", -12, 3, true), K("env.vent", "Ventilation", "Surroundings", "env", -10, 3, true), K("env.machine", "Machinery", "Surroundings", "env", -5, 3, true), K("env.wind", "Wind", "Surroundings", "env", -9, 3, true), K("env.rain", "Rain", "Surroundings", "env", -8, 3, true), K("env.water", "Moving water", "Surroundings", "env", -8, 3, true), K("env.vehicle", "Vehicle", "Gameplay", "env", 4, 3, true),
        K("fight.close", "Close weapon fire", "Gameplay", "train", 16, 6), K("fight.far", "Distant weapon fire", "Gameplay", "train", 8, 6), K("fight.quiet", "Suppressed weapon fire", "Gameplay", "train", 4, 6), K("fight.burst", "Burst fire", "Gameplay", "train", 14, 6), K("fight.auto", "Automatic fire", "Gameplay", "train", 13, 4), K("fight.impact", "Projectile impact", "Gameplay", "train", 2, 6), K("fight.ricochet", "Ricochet", "Gameplay", "train", 1, 6), K("fight.explosion", "Distant explosion", "Gameplay", "train", 12, 4), K("fight.mech", "Mechanical movement", "Gameplay", "train", -3, 6),
        K("tone.short", "Short tone", "Training", "train", 0, 1), K("tone.long", "Long tone", "Training", "train", -2, 1), K("tone.low", "Low tone", "Training", "train", 1, 1), K("tone.high", "High tone", "Training", "train", -2, 1), K("tone.warble", "Rising tone", "Training", "train", -1, 1), K("tone.beep", "Directional beep", "Training", "train", 0, 6), K("tone.burst", "Noise burst", "Training", "train", 0, 6),
        K("ui.good", "Success", "Feedback", "feedback", -8, 1), K("ui.bad", "Failure", "Feedback", "feedback", -9, 1), K("ui.confirm", "Target confirmed", "Feedback", "feedback", -8, 1), K("ui.tick", "Timing signal", "Feedback", "ui", -12, 1), K("ui.shot", "Your shot", "Feedback", "ui", -8, 4), K("ui.left", "Left channel", "Feedback", "feedback", 0, 1), K("ui.right", "Right channel", "Feedback", "feedback", 0, 1),
    };
    static SoundKind K(string id, string n, string g, string b, double l, int t, bool loop = false) => new(id, n, g, b, l, t, loop);
    public static readonly string[] Beds = { "none", "indoor", "outdoor", "vent", "machine", "rain", "wind", "forest", "city", "underground" }; public const int StepTakes = 8;
    static readonly Dictionary<string, SoundKind> kinds = Build();
    static Dictionary<string, SoundKind> Build() { var d = fixedKinds.ToDictionary(k => k.Id); foreach (var s in Surfaces) foreach (var m in Moves) { var id = $"step.{s.Id}.{m.Id}"; d[id] = new(id, $"{m.Name} on {s.Name.ToLowerInvariant()}", "Footsteps", "steps", -4 + m.Db + (s.Id is "carpet" or "rubber" ? -3 : s.Id is "gravel" or "glass" or "metalstair" or "debris" or "water" ? 2 : 0), StepTakes); } foreach (var b in Beds) if (b != "none") d["bed." + b] = new("bed." + b, b, "Ambience", "bed", 0, 1, true); return d; }
    public static IEnumerable<SoundKind> All => kinds.Values; public static SoundKind? Find(string id) => kinds.GetValueOrDefault(id); public static bool Known(string id) => kinds.ContainsKey(id);
    public static string Group(string id) => id.StartsWith("step") ? "step" : id.StartsWith("eq.") ? "eq" : id.StartsWith("fight.") ? "fight" : id.StartsWith("env.") ? "env" : "tone";

    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int), float[]> cache = new(); static long bytes; public static long CacheBytes => Interlocked.Read(ref bytes); public static int Cached => cache.Count;
    /// <summary>Samples at 48 kHz, levelled so the loudest 50 ms sit at the same strength for every sound. Safe to call from any thread.</summary>
    public static float[] Get(string id, int take)
    {
        var k = Find(id) ?? throw new InvalidDataException($"unknown sound '{id}'"); take = ((take % k.Takes) + k.Takes) % k.Takes; if (cache.TryGetValue((id, take), out var b)) return b; b = Level(Trim(Make(id, take), k.Loop), k.Loop); if (cache.TryAdd((id, take), b)) Interlocked.Add(ref bytes, b.Length * 4L); return cache[(id, take)];
    }
    public static bool Ready(string id, int take) => cache.ContainsKey((id, take));
    /// <summary>Drops near silence at the front, so a sound starts when it is told to.</summary>
    static float[] Trim(float[] x, bool loop) { if (loop) return x; float pk = x.Max(Math.Abs); int i = Array.FindIndex(x, v => Math.Abs(v) > pk * 0.03f); i = Math.Max(0, i - 40); return i > 0 ? x[i..] : x; }
    static float[] Level(float[] x, bool loop)
    {
        double dc = 0; foreach (var v in x) dc += v; dc /= Math.Max(1, x.Length); if (loop) for (int i = 0; i < x.Length; i++) x[i] -= (float)dc; else { var hp = Biquad.High(28, 0.7, Clay.Rate); for (int i = 0; i < x.Length; i++) x[i] = (float)hp.Run(x[i]); }
        double l = Loud(x, loop); float g = (float)(0.1 / Math.Max(1e-6, l)); float pk = 0; foreach (var v in x) pk = MathF.Max(pk, MathF.Abs(v)); if (pk * g > 0.98f) g = 0.98f / pk; for (int i = 0; i < x.Length; i++) x[i] *= g;
        if (!loop) { int f = Math.Min(240, x.Length / 4); for (int i = 0; i < f; i++) x[^(i + 1)] *= i / (float)f; for (int i = 0; i < 8 && i < x.Length; i++) x[i] *= i / 8f; } return x;
    }
    /// <summary>Strength of the loudest 50 ms after a simple hearing weight, or of the whole sound when it loops.</summary>
    public static double Loud(float[] x, bool loop) { var hp = Biquad.High(110, 0.6, Clay.Rate); var hs = Biquad.HighShelf(1700, 4, Clay.Rate); int w = 2400; var y = new double[x.Length]; for (int i = 0; i < x.Length; i++) { double v = hs.Run(hp.Run(x[i])); y[i] = v * v; } if (loop) return Math.Sqrt(y.Average()); double s = 0, best = 0; for (int i = 0; i < y.Length; i++) { s += y[i]; if (i >= w) s -= y[i - w]; if (s > best) best = s; } return Math.Sqrt(best / Math.Min(w, Math.Max(1, y.Length))); }

    static float[] Make(string id, int take)
    {
        var r = new Rng(Rng.Hash(id, (ulong)take + 101)); var p = id.Split('.'); if (p[0] == "step") return Step(p[1], Moves.First(m => m.Id == p[2]), r); if (p[0] == "bed") return Bed(p[1], r); double J(double v, double s = 0.12) => v * r.Range(1 - s, 1 + s);
        Clay C(double s) => new(s, r); void Snap(Clay c, double at, double f, double lv) => c.Noise(at, f, f * 4, lv, .0006, J(.018)).Ring(at, new[] { J(f * 1.1), J(f * 1.9), J(f * 3.1) }, J(.045), lv * .5, .06);
        switch (id)
        {
            case "eq.magout": { var c = C(.34); Snap(c, 0, 1500, .8); c.Sweep(.03, 1800, 3600, 2, .5, .02, J(.14)).Cloth(.1, .15, .3); return c.B; }
            case "eq.magin": { var c = C(.32); c.Sweep(0, 2600, 1500, 2, .4, .02, .07); Snap(c, J(.075), 900, 1); c.Tone(.075, 190, 120, .5, .001, .07); return c.B; }
            case "eq.reload": { var c = C(1.35); Snap(c, 0, 1500, .7); c.Sweep(.03, 1800, 3400, 2, .35, .02, .13).Cloth(.18, .3, .3); double a = J(.62, .08); c.Sweep(a - .07, 2600, 1500, 2, .3, .02, .07); Snap(c, a, 900, 1); double b = a + J(.38, .1); c.Sweep(b - .06, 1200, 2600, 2, .5, .01, .07); Snap(c, b, 1250, 1); return c.B; }
            case "eq.swap": { var c = C(.5); c.Cloth(0, .28, .8); Snap(c, J(.24), 1100, .7); Snap(c, J(.33), 2100, .35); return c.B; }
            case "eq.ads": { var c = C(.24); c.Cloth(0, .16, .8); Snap(c, J(.1), 2300, .3); return c.B; }
            case "eq.gear": { var c = C(.45); c.Cloth(0, .2, .9).Cloth(J(.17), .2, .6).Grains(.04, .3, 6, 2500, 7000, .25); return c.B; }
            case "eq.click": { var c = C(.09); Snap(c, 0, J(2100), 1); Snap(c, J(.035), 2900, .5); return c.B; }
            case "eq.rattle": { var c = C(.5); for (int i = 0; i < 7; i++) c.Ring(J(.02 + i * .06, .3), new[] { J(2300), J(3900), J(5700) }, .07, r.Range(.2, .7), .08); c.Cloth(0, .4, .3); return c.B; }
            case "eq.deploy": { var c = C(.75); Snap(c, 0, 700, 1); c.Tone(0, 160, 90, .7, .001, .1).Sweep(.09, 500, 1900, 3, .5, .02, .26); Snap(c, J(.36), 1300, .9); Snap(c, J(.45), 1900, .5); return c.B; }
            case "eq.activate": { var c = C(.6); Snap(c, 0, 1800, .5); c.Tone(.06, 880, 1320, .35, .004, .12, .06, .2).Tone(.24, 1320, 1320, .35, .004, .2, .05, .2); return c.B; }
            case "eq.throw": { var c = C(.45); Snap(c, 0, 2400, .4); c.Cloth(.02, .14, .7).Sweep(.05, 500, 1500, 1.4, .8, .06, .28); return c.B; }
            case "eq.interact": { var c = C(.4); c.Cloth(0, .12, .5).Noise(.1, 400, 2600, .5, .002, .05); Snap(c, J(.19), 1300, .6); return c.B; }
            case "env.dooropen": { var c = C(1.0); Snap(c, 0, 900, .8); double f = J(420, .25); c.Sweep(.08, f, f * J(1.7), 14, 1.3, .1, J(.6)).Noise(.08, 150, 700, .3, .15, .5); return c.B; }
            case "env.doorclose": { var c = C(.7); c.Sweep(0, 500, 380, 9, .4, .03, .14).Tone(.13, 130, 62, 1.1, .001, .2).Noise(.13, 120, 1500, 1, .001, .12); Snap(c, J(.145), 1100, .6); c.Ring(.13, new[] { J(170), J(290), J(430) }, .22, .5); return c.B; }
            case "env.window": case "env.glass": { bool w = id == "env.window"; var c = C(1.25); c.Noise(0, 1500, 14000, 1, .0008, .1).Grains(.01, w ? .8 : .6, w ? 90 : 60, 2600, 12000, .8, .012, 1.8); for (int i = 0; i < (w ? 22 : 14); i++) c.Ring(.015 + .75 * Math.Pow(r.Unit(), 1.7), new[] { r.Range(2800, 6400), r.Range(6500, 11000) }, r.Range(.05, .25), r.Range(.08, .35), .05); if (w) c.Tone(0, 210, 120, .5, .001, .1); return c.B; }
            case "env.fall": { var c = C(.9); double f = J(210, .35); foreach (var (t, g) in new[] { (0.0, 1.0), (J(.2), .5), (J(.33), .28), (J(.41), .15) }) c.Ring(t, new[] { f, f * 1.7, f * 2.6, f * 4.1 }, .14, g, .04).Noise(t, 200, 3500, g * .8, .0008, .04); return c.B; }
            case "env.wallhit": { var c = C(.5); c.Tone(0, J(120), 58, 1.2, .001, .16).Noise(0, 100, 2200, 1, .0008, .08).Grains(.02, .25, 14, 900, 5000, .35); return c.B; }
            case "env.break": { var c = C(1.5); c.Tone(0, 95, 42, 1, .002, .32).Noise(0, 80, 4000, 1.1, .001, .28).Grains(.02, 1.2, 110, 350, 6000, .9, .014, 1.7); for (int i = 0; i < 9; i++) c.Ring(.1 + r.Unit() * .9, new[] { J(260, .5), J(510, .5), J(900, .4) }, .1, r.Range(.1, .4)); return c.B; }
            case "env.metal": { var c = C(.5); double f = J(760, .1); c.Noise(0, 700, 14000, .9, .0005, .02).Ring(0, new[] { f, f * 1.72, f * 2.83, f * 4.31, f * 6.4, f * 9.1 }, J(.16), .9, .05).Tone(0, 210, 130, .35, .0008, .05); return c.B; }
            case "env.thunder": { var c = C(4); for (int i = 0; i < 9; i++) c.Noise(i == 0 ? 0 : r.Unit() * 2.2, 25, r.Range(160, 700), r.Range(.4, 1), r.Range(.03, .3), r.Range(.7, 1.7)); return c.B; }
            case "env.distant": { var c = C(1.6); for (int i = 0; i < 4; i++) c.Noise(r.Unit() * .9, 90, 700, r.Range(.3, .8), .02, r.Range(.2, .5)).Tone(r.Unit() * .8, J(150, .4), 70, .4, .01, .3); return c.B; }
            case "env.hum": { double h = J(100, .02), a = r.Unit() * 6; var c = C(4.5); c.Each((t, _) => { double s = 0; for (int n = 1; n < 14; n++) s += Math.Sin(2 * Math.PI * h * n * t + n * a) * (n % 2 == 1 ? 1 : .5) / Math.Pow(n, .8); return s * (.9 + .1 * Math.Sin(2 * Math.PI * 1.5 * t)); }).Noise(0, 2000, 9000, .05, .01, 400, 4.4); return c.Loop(.5); }
            case "env.vent": { var c = C(5); c.Noise(0, 90, 900, .8, .01, 900, 5).Noise(0, 1200, 6000, .12, .01, 900, 5); double f = J(6.2); c.Each((t, v) => v * (1 + .13 * Math.Sin(2 * Math.PI * f * t))); return c.Loop(.6); }
            case "env.machine": { var c = C(4.8); double beat = 4.8 / 12; for (int i = 0; i < 12; i++) c.Tone(i * beat, J(85, .04), 60, .7, .004, .2).Noise(i * beat, 500, 3000, .4, .002, .07).Ring(i * beat + beat * .5, new[] { J(410, .02), J(980, .02) }, .12, .25); c.Noise(0, 60, 500, .3, .01, 900, 4.8); return c.Loop(.4); }
            case "env.wind": { var c = C(7); c.Noise(0, 120, 900, .9, .01, 900, 7); double a = r.Unit() * 6; c.Each((t, v) => v * (.55 + .3 * Math.Sin(2 * Math.PI * t / 6.4 + a) + .15 * Math.Sin(2 * Math.PI * t / 2.1))); return c.Loop(.6); }
            case "env.rain": { var c = C(5); c.Noise(0, 900, 12000, .5, .01, 900, 5).Grains(0, 5, 900, 1800, 9000, .5, .004, 1); return c.Loop(.5); }
            case "env.water": { var c = C(5); c.Noise(0, 300, 3000, .35, .01, 900, 5); for (int i = 0; i < 90; i++) { double f = r.Range(350, 1500); c.Tone(r.Unit() * 4.9, f, f * r.Range(1.2, 1.9), r.Range(.05, .3), .004, r.Range(.03, .09)); } return c.Loop(.5); }
            case "env.vehicle": { var c = C(4.2); double f = J(46); c.Each((t, _) => { double s = 0; for (int n = 1; n < 16; n++) s += Math.Sin(2 * Math.PI * f * n * t + n * n * .7) / Math.Pow(n, .7) * (n % 3 == 0 ? 1.3 : 1); return s * .5 * (1 + .12 * Math.Sin(2 * Math.PI * f / 2 * t)); }).Noise(0, 150, 1800, .4, .01, 900, 4.2); return c.Loop(.4); }
            case "fight.close": return Shot(C(.75), 0, r, 1); case "fight.quiet": { var c = C(.35); c.Noise(0, 250, 3200, 1, .0006, J(.07)).Tone(0, 260, 110, .5, .0008, .07); Snap(c, J(.045), 1700, .4); return c.B; }
            case "fight.far": { var c = C(1.3); c.Noise(0, 70, J(1000), 1, .004, .35).Tone(0, 120, 55, .7, .003, .22).Noise(J(.17), 70, 600, .4, .03, .7); return c.B; }
            case "fight.burst": { var c = C(1.0); double g = J(.075, .06); for (int i = 0; i < 3; i++) Shot(c, i * g, r, .9); return c.B; }
            case "fight.auto": { var c = C(1.7); double g = J(.092, .1); int n = 7 + r.Int(4); for (int i = 0; i < n; i++) Shot(c, i * g, r, .85); return c.B; }
            case "fight.impact": { var c = C(.35); c.Noise(0, 500, 7000, 1, .0005, .05).Tone(0, J(300), 140, .5, .0008, .05).Grains(.01, .2, 12, 1500, 7000, .4); return c.B; }
            case "fight.ricochet": { var c = C(.8); c.Noise(0, 1500, 9000, .8, .0005, .03); double f = J(2900, .2); c.Tone(.004, f, f * .42, .7, .004, .5, 0, .2, .1).Sweep(.004, f, f * .42, 9, .7, .01, .45); return c.B; }
            case "fight.explosion": { var c = C(2.6); c.Tone(0, 70, 30, 1, .008, .7).Noise(0, 30, 600, 1.2, .006, .9).Noise(.15, 40, 300, .7, .1, 1.8); return c.B; }
            case "fight.mech": { var c = C(.9); c.Tone(0, J(210), J(290), .4, .05, .3, .4, .5, .4).Sweep(0, 700, 1300, 4, .6, .08, .75); Snap(c, .8 * J(.9), 800, .8); return c.B; }
            case "tone.short": return C(.12).Tone(0, 1000, 1000, 1, .0012, .05, .06, .25, .12).B; case "tone.long": return C(.62).Tone(0, 1000, 1000, 1, .002, .08, .52, .25, .12).B; case "tone.low": return C(.2).Tone(0, 420, 420, 1, .0012, .06, .12, .5, .35).B; case "tone.high": return C(.2).Tone(0, 2100, 2100, 1, .0012, .06, .12, .2, .1).B; case "tone.warble": return C(.24).Tone(0, 700, 1500, 1, .0012, .06, .16, .3, .15).B;
            // Broadband cues carry the ear's height and rear colouring, which a single tone cannot.
            case "tone.beep": { var c = C(.2); double f = J(620, .2); foreach (var m in new[] { 1.0, 2, 3, 5, 8, 12, 17 }) c.Tone(0, f * m, f * m, .5 / Math.Sqrt(m), .0015, .06, .1); c.Noise(0, 3000, 15000, .35, .001, .05, .09); return c.B; }
            case "tone.burst": { var c = C(.26); for (int i = 0; i < 3; i++) c.Noise(i * .07, 250, 16000, 1, .001, .02, .03); return c.B; }
            case "ui.good": return C(.32).Tone(0, 660, 660, .7, .003, .14, 0, .15).Tone(.07, 990, 990, .7, .003, .2, 0, .15).B; case "ui.bad": return C(.3).Tone(0, 240, 180, .8, .003, .2, .03, .3, .2).B; case "ui.confirm": return C(.14).Tone(0, 1320, 1320, .7, .002, .1, 0, .2).B; case "ui.tick": return C(.05).Noise(0, 1800, 5000, .8, .0006, .02).B; case "ui.shot": return C(.14).Noise(0, 180, 3400, .8, .0006, .07).Tone(0, 170, 90, .7, .001, .06).B;
            case "ui.left": return C(.7).Tone(0, 330, 330, .8, .01, .2, .12, .3).Tone(.34, 330, 330, .8, .01, .2, .12, .3).B; case "ui.right": return C(.4).Tone(0, 660, 660, .8, .01, .25, .12, .3).B;
        }
        throw new InvalidDataException($"unknown sound '{id}'");
        static float[] Shot(Clay c, double at, Rng r, double g) { double J(double v) => v * r.Range(.9, 1.1); c.Noise(at, 300, 12000, g, .0004, J(.05)).Noise(at, 90, 1500, g * .9, .0006, J(.16)).Tone(at, J(190), 52, g, .0008, J(.13)).Noise(at + .03, 200, 2600, g * .22, .02, J(.45)); return c.B; }
    }

    static float[] Step(string s, (string Id, string Name, double Db, double Bright, double Gap, double Weight) m, Rng r)
    {
        double J(double v, double a = .14) => v * r.Range(1 - a, 1 + a); bool scuff = m.Id is "stop" or "turn" or "slide" or "start"; var c = new Clay(m.Id == "slide" ? 1.0 : m.Id is "vault" ? 1.0 : m.Id == "land" ? .6 : .52, r); double b = m.Bright;
        void Hit(double at, double g, bool toe)
        {
            double w = m.Weight * (toe ? .55 : 1), t = toe ? 1.25 : 1; void Thump(double f, double k, double d) => c.Tone(at, J(f) * t, J(f * .6), g * k * w, .002, d);
            switch (s)
            {
                case "concrete": Thump(105, .75, .06); c.Noise(at, 900, 5200 * b, g * .85, .0008, J(.035)).Grains(at, .06, 7, 2000, 6500, g * .35); break;
                case "tile": Thump(120, .55, .045); c.Noise(at, 1400, 7500 * b, g * .75, .0005, J(.024)).Ring(at, new[] { J(1750), J(3150), J(4700) }, .035, g * .4); break;
                case "wood": Thump(98, .7, .07); c.Ring(at, new[] { J(185), J(312), J(540), J(830) }, J(.12), g * .75).Noise(at, 500, 3400 * b, g * .55, .0008, .03); break;
                case "hollow": Thump(80, .8, .1); c.Ring(at, new[] { J(96), J(158), J(247), J(410) }, J(.24), g).Noise(at, 350, 2400 * b, g * .4, .001, .035); break;
                case "woodstair": Thump(92, .6, .08); c.Ring(at, new[] { J(140), J(236), J(395), J(690) }, J(.17), g * .85).Noise(at, 500, 3000 * b, g * .5, .0008, .03); if (!toe && r.Unit() < .45) c.Sweep(at + .05, J(480, .3), J(690, .3), 16, g * .5, .04, .2); break;
                case "metal": Thump(110, .5, .06); c.Ring(at, new[] { J(415), J(905), J(1490), J(2280), J(3370) }, J(.4), g * .6, .05, .8).Noise(at, 1200, 7000 * b, g * .45, .0006, .02); break;
                case "metalstair": Thump(100, .5, .07); c.Ring(at, new[] { J(265), J(620), J(1130), J(1890), J(2950), J(4300) }, J(.55), g * .65, .05, .82).Noise(at, 1200, 8000 * b, g * .4, .0006, .02).Ring(at + J(.05), new[] { J(1500), J(3600) }, .12, g * .2); break;
                case "carpet": Thump(88, 1, .08); c.Noise(at, 150, 1100 * b, g * .55, .004, .06); break;
                case "rubber": Thump(96, 1, .06); c.Noise(at, 250, 1700 * b, g * .5, .002, .04); if (!toe && r.Unit() < .3) c.Sweep(at + .03, J(1400), J(1900), 18, g * .3, .02, .08); break;
                case "plastic": Thump(125, .6, .05); c.Ring(at, new[] { J(345), J(705), J(1180), J(1930) }, J(.06), g * .7).Noise(at, 700, 4500 * b, g * .45, .0007, .025); break;
                case "glass": Thump(110, .35, .05); c.Grains(at, .15, 30, 3000, 12000, g * .8, .006).Ring(at + r.Unit() * .03, new[] { J(4300, .3), J(7100, .3) }, .06, g * .3); break;
                case "gravel": Thump(95, .4, .06); c.Grains(at, .17, 42, 900, 6500 * b, g * .85, .009, 1.3); break;
                case "debris": Thump(105, .5, .07); c.Grains(at, .18, 24, 600, 6000, g * .8, .012, 1.4).Ring(at + r.Unit() * .05, new[] { J(480, .4), J(960, .4), J(1700, .4) }, .06, g * .35); break;
                case "sand": Thump(80, .5, .08); c.Noise(at, 350, 2900 * b, g * .7, .02, .11).Grains(at, .1, 14, 1500, 5000, g * .2, .005); break;
                case "dirt": Thump(90, .8, .08); c.Noise(at, 250, 2000 * b, g * .65, .004, .07).Grains(at, .09, 9, 900, 3500, g * .3, .007); break;
                case "grass": Thump(82, .55, .08); c.Noise(at, 1500, 8000 * b, g * .55, .025, .12).Noise(at, 300, 1500, g * .35, .008, .07); break;
                case "mud": Thump(76, .8, .1); c.Sweep(at, 300, 950, 5, g * 1.1, .02, .15).Noise(at, 150, 900, g * .5, .006, .1); if (toe) c.Tone(at + .05, 260, 620, g * .5, .004, .05); break;
                case "snow": Thump(78, .5, .08); c.Grains(at, .19, 60, 700, 3600, g * .7, .01, 1.05).Noise(at, 500, 2600, g * .3, .03, .12); break;
                case "water": Thump(84, .35, .07); c.Noise(at, 700, 6500 * b, g * .7, .006, .15); for (int i = 0; i < 6; i++) { double f = r.Range(420, 1500); c.Tone(at + .02 + r.Unit() * .16, f, f * r.Range(1.3, 2), g * r.Range(.1, .35), .003, .05); } break;
                default: throw new InvalidDataException($"unknown surface '{s}'");
            }
        }
        (double lo, double hi) = s switch { "carpet" or "rubber" => (200, 1600), "metal" or "metalstair" or "tile" or "glass" => (1200, 8000), "grass" or "water" => (800, 7000), "wood" or "hollow" or "woodstair" or "plastic" => (400, 3600), _ => (600, 5000) };
        if (m.Id == "slide") { Hit(0, .6, false); c.Noise(.01, lo, hi, .8, .05, .4, .3).Cloth(.05, .5, .3); return c.B; }
        if (m.Id == "vault") { c.Noise(0, 250, 2600, .8, .002, .05).Cloth(.03, .4, .8); Hit(J(.55, .06), 1.1, false); Hit(J(.6, .05), .7, true); return c.B; }
        Hit(0, 1, false); if (m.Gap > 0) Hit(J(m.Gap, .2), m.Id == "land" ? .9 : .62, true); if (scuff) c.Noise(J(.05), lo, hi, m.Id == "start" ? .35 : .6, .02, m.Id == "turn" ? .16 : .11, .03); if (m.Id == "jump") c.Cloth(.03, .2, .5); if (m.Id == "land") c.Tone(0, 85, 45, 1, .002, .16).Cloth(.02, .2, .4); if (m.Id == "up") c.Noise(.09, lo, hi, .12, .02, .06); return c.B;
    }

    static float[] Bed(string id, Rng r)
    {
        var c = new Clay(9, r); double a = r.Unit() * 6; switch (id)
        {
            case "indoor": c.Noise(0, 50, 320, .8, .01, 2000, 9).Noise(0, 500, 3000, .06, .01, 2000, 9); break; case "vent": c.Noise(0, 80, 800, .8, .01, 2000, 9).Noise(0, 1200, 5000, .1, .01, 2000, 9); break; case "underground": c.Noise(0, 35, 180, 1, .01, 2000, 9); for (int i = 0; i < 5; i++) c.Tone(r.Unit() * 8, r.Range(900, 1700), r.Range(1500, 2300), .25, .003, .09); break;
            case "machine": c.Noise(0, 50, 700, .6, .01, 2000, 9); c.Each((t, v) => v * (1 + .3 * Math.Sin(2 * Math.PI * 3.111 * t)) + .06 * Math.Sin(2 * Math.PI * 100 * t) + .03 * Math.Sin(2 * Math.PI * 200 * t)); break; case "rain": c.Noise(0, 900, 11000, .5, .01, 2000, 9).Grains(0, 8.9, 1500, 1800, 9000, .4, .004, 1); break;
            case "wind": case "outdoor": c.Noise(0, 90, id == "wind" ? 900 : 600, .8, .01, 2000, 9).Noise(0, 1500, 6000, .06, .01, 2000, 9); c.Each((t, v) => v * (.6 + .28 * Math.Sin(2 * Math.PI * t / 8.4 + a) + .12 * Math.Sin(2 * Math.PI * t / 2.8))); break;
            case "forest": c.Noise(0, 1200, 7000, .3, .01, 2000, 9).Noise(0, 100, 700, .5, .01, 2000, 9); c.Each((t, v) => v * (.6 + .35 * Math.Sin(2 * Math.PI * t / 8.4 + a))); for (int i = 0; i < 9; i++) { double f = r.Range(2600, 4300), t0 = r.Unit() * 8; for (int j = 0; j < 3; j++) c.Tone(t0 + j * .12, f, f * r.Range(.8, 1.2), .06, .01, .06); } break;
            case "city": c.Noise(0, 45, 420, 1, .01, 2000, 9).Noise(0, 600, 2600, .08, .01, 2000, 9); for (int i = 0; i < 3; i++) c.Noise(r.Unit() * 5, 80, 700, .4, 1, 2.5); break; default: throw new InvalidDataException($"unknown ambience '{id}'");
        }
        return c.Loop(.6);
    }
}
