using Arcminute.Core.Audio;

namespace Arcminute.Core.Sixth;

/// <summary>How an answer turns into points. Each version stays here for good, so an old result always means what it meant.</summary>
public sealed class SixthScoring
{
    public int V { get; init; } = 1; public double Base { get; init; } = 100;
    /// <summary>Seconds from hearing the sound to the shot, and the points for it. Values in between lie on straight lines.</summary>
    public (double At, double Points)[] Speed { get; init; } = { (.2, 300), (.4, 270), (.6, 240), (.8, 210), (1, 180), (1.5, 120), (2, 60), (3, 0) };
    /// <summary>Distance of the shot from the centre as a share of the target's radius.</summary>
    public (double At, double Points)[] Aim { get; init; } = { (0, 100), (.1, 90), (.25, 75), (.5, 50), (.75, 25), (1, 0) };
    public (int From, double Times)[] Streak { get; init; } = { (1, 1), (5, 1.05), (10, 1.1), (15, 1.15), (20, 1.2) };
    /// <summary>Nobody answers a sound this fast. An earlier press was meant for nothing and is not an answer.</summary>
    public double Soonest { get; init; } = .08;
    static readonly SixthScoring[] all = { new() }; public static SixthScoring Current => all[^1]; public static SixthScoring Of(int v) => Array.Find(all, s => s.V == v) ?? throw new InvalidDataException("This run used scoring rules that are not installed.");

    public static double Line((double At, double Points)[] t, double x) { if (!(x > t[0].At)) return t[0].Points; for (int i = 1; i < t.Length; i++) if (x <= t[i].At) return Num.Lerp(t[i - 1].Points, t[i].Points, (x - t[i - 1].At) / (t[i].At - t[i - 1].At)); return t[^1].Points; }
    public double SpeedFor(double secs) => Line(Speed, secs); public double AimFor(double off) => Line(Aim, off);
    public double Times(int streak) { double m = 1; foreach (var (from, times) in Streak) if (streak >= from) m = times; return m; }
    public double Most => (Base + Speed[0].Points + Aim[0].Points) * Streak[^1].Times;
}

/// <summary>Everything about the targets, the sounds and the penalties that a difficulty decides and a custom game can change.</summary>
public sealed class SixthSetup
{
    /// <summary>Radius of a target, distance from the start and height above the floor, in metres.</summary>
    public double Size { get; set; } = .3; public double Dist { get; set; } = 5; public double Height { get; set; } = 1.65; public int Count { get; set; } = 6;
    public double Window { get; set; } = 3; /// <summary>Longest a sound plays, in seconds. Zero plays all of it.</summary>
    public double CueLen { get; set; } public double Gap0 { get; set; } = 1.05; public double Gap1 { get; set; } = 1.3; public double Wrong { get; set; } = 1; public double Miss { get; set; } = .5; public double Feedback { get; set; } = 1; public bool Streak { get; set; } = true;
    public bool Crouch { get; set; } = true; public bool Lean { get; set; } = true; /// <summary>Background sound by name. Empty keeps the place's own.</summary>
    public string Bed { get; set; } = ""; /// <summary>How much louder the background is than usual, in dB, and other noises per minute.</summary>
    public double Noise { get; set; } public double Others { get; set; } public double Echo { get; set; } = 1; /// <summary>How much more often the next sound comes from far round the circle.</summary>
    public double Turn { get; set; } /// <summary>Colours of a resting, a right and a wrong target. Empty uses the usual ones.</summary>
    public string Idle { get; set; } = ""; public string Good { get; set; } = ""; public string Bad { get; set; } = "";

    public static readonly (string Id, string Name, string About, SixthSetup S)[] Levels =
    {
        ("beginner", "Beginner", "Large targets, plenty of time, a quiet place.", new() { Size = .42, Window = 4.5, Noise = -4 }),
        ("intermediate", "Intermediate", "The standard game.", new()),
        ("advanced", "Advanced", "Smaller targets, shorter sounds, wider turns and other noises.", new() { Size = .21, Window = 2.2, CueLen = .14, Noise = 2, Others = 7, Echo = 1.15, Turn = .6 }),
        ("expert", "Expert", "Small targets, very short sounds and a loud, echoing place.", new() { Size = .14, Window = 1.6, CueLen = .09, Noise = 4, Others = 14, Echo = 1.4, Turn = 1 }),
    };
    public static SixthSetup? Of(string level) { foreach (var l in Levels) if (l.Id == level) return l.S; return null; } public static string NameOf(string level) { foreach (var l in Levels) if (l.Id == level) return l.Name; return "Custom"; }
    static bool In(double v, double lo, double hi) => double.IsFinite(v) && v >= lo && v <= hi; static bool Hue(string? s) => s != null && (s == "" || s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit));
    /// <summary>The first thing wrong with it, or nothing.</summary>
    public string? Problem() => !In(Size, .05, .8) ? "Targets can be 5 to 80 cm in radius." : !In(Dist, 2.5, 12) ? "Targets can stand 2.5 to 12 metres away." : !In(Height, .6, 2.6) ? "Targets can hang 0.6 to 2.6 metres high." : Count is < 2 or > 12 ? "There can be 2 to 12 targets." : 2 * Dist * Math.Sin(Math.PI / Count) < Size * 2 + .1 ? "The targets would touch each other." : !In(Window, .5, 15) ? "The time to answer can be 0.5 to 15 seconds." : !In(CueLen, 0, 3) || CueLen is > 0 and < .03 ? "A sound can last 0.03 to 3 seconds." : !In(Gap0, .4, 10) || !In(Gap1, .4, 10) || Gap1 < Gap0 ? "The pause before the next sound can be 0.4 to 10 seconds." : !In(Wrong, 0, 10) || !In(Miss, 0, 10) ? "A penalty can be up to 10 seconds." : !In(Feedback, .1, 5) ? "Targets can stay coloured for 0.1 to 5 seconds." : !In(Noise, -20, 12) || !In(Others, 0, 40) || !In(Echo, .3, 3) || !In(Turn, 0, 3) ? "The surroundings are out of range." : Bed == null || Bed != "" && !Sounds.Beds.Contains(Bed) ? "The background sound is not known here." : !Hue(Idle) || !Hue(Good) || !Hue(Bad) ? "A colour is not valid." : null;
}

/// <summary>The kinds of sound a target can make. All targets always make the same kind.</summary>
public static class SixthCue
{
    public static readonly (string Id, string Name, string[] Sounds)[] Kinds =
    {
        ("beep", "Short electronic beep", new[] { "tone.beep" }), ("metal", "Metallic impact", new[] { "env.metal" }), ("step", "Footstep", new[] { "step.concrete.run" }), ("click", "Mechanical click", new[] { "eq.click" }), ("gear", "Equipment", new[] { "eq.magin" }), ("gun", "Weapon", new[] { "fight.close" }),
        ("random", "A different kind each time", new[] { "tone.beep", "env.metal", "step.concrete.run", "eq.click", "eq.magin", "fight.close" }), ("custom", "One of your choice", Array.Empty<string>()),
    };
    public static bool Known(string id) => Kinds.Any(k => k.Id == id); public static string NameOf(string id) => Kinds.FirstOrDefault(k => k.Id == id).Name ?? id;
    /// <summary>Sounds that can be chosen by name: every single sound of the library that is not feedback or a loop.</summary>
    public static bool Allowed(string id) => Sounds.Find(id) is { Loop: false } k && k.Group is not ("Feedback" or "Ambience"); public static IEnumerable<SoundKind> Choices => Sounds.All.Where(k => Allowed(k.Id));
    /// <summary>Loudness at one metre, in dB. It is the same for every kind, so no kind is easier only because it is louder.</summary>
    public const double Level = 2;
    /// <summary>Seconds from the start of a repeating sound to its next start.</summary>
    public static double Every(SixthSetup s, string id, int take) => Math.Max(.55, Data(id, take, s.CueLen).Length / (double)Engine.Rate + .3);
    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, int, int), float[]> cut = new();
    /// <summary>The samples, cut to a length with a short fade so the cut makes no click.</summary>
    public static float[] Data(string id, int take, double len) { var x = Sounds.Get(id, take); int n = (int)(len * Engine.Rate); if (len <= 0 || n >= x.Length) return x; return cut.GetOrAdd((id, take, n), _ => { var y = x[..n]; int f = Math.Min(n / 3, Engine.Rate / 100); for (int i = 0; i < f; i++) y[^(i + 1)] *= i / (float)f; return y; }); }
}

/// <summary>What is needed to play a run of Sixth Sense again exactly.</summary>
public sealed class SixthSpec
{
    public const string Drill = "sixth"; public const string Title = "Sixth Sense"; public static readonly int[] Lengths = { 15, 30, 45, 60, 90, 120, 180, 300 };
    public int V { get; set; } = SixthScoring.Current.V; public string Level { get; set; } = "intermediate"; public double Seconds { get; set; } = 60; /// <summary>free or still.</summary>
    public string Move { get; set; } = "free"; public string Cue { get; set; } = "beep"; /// <summary>The sound when the kind is custom.</summary>
    public string Sound { get; set; } = ""; public bool Repeat { get; set; } public string Game { get; set; } = ""; public string Env { get; set; } = ""; /// <summary>Where the middle is: x, y, z and the starting direction in degrees.</summary>
    public double[] At { get; set; } = new double[4]; public double R { get; set; } = 5; public ulong Seed { get; set; } public Kit? Kit { get; set; } /// <summary>The settings of a custom game. Nothing for the fixed difficulties.</summary>
    public SixthSetup? Own { get; set; } /// <summary>Practice for one direction: which one, and whether it is counted from where the player looks instead of from the start.</summary>
    public int Focus { get; set; } = -1; public bool ByView { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public SixthSetup Set => Own ?? SixthSetup.Of(Level) ?? throw new InvalidDataException($"The difficulty '{Level}' is not known."); [System.Text.Json.Serialization.JsonIgnore] public bool Free => Move == "free";
    /// <summary>standard, custom or focus. Only standard runs are compared on leaderboards.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Kind => Focus >= 0 ? "focus" : Own != null ? "custom" : "standard";
    [System.Text.Json.Serialization.JsonIgnore] public Vec3 Centre => new(At[0], At[1], At[2]); [System.Text.Json.Serialization.JsonIgnore] public double Yaw => At[3]; [System.Text.Json.Serialization.JsonIgnore] public double Reach => Formation.Reach(R); public EnvTweak? Tweak() => Set.Echo == 1 ? null : new() { Reverb = Set.Echo }; public EnvInst Place() => EnvInst.Get(Env, Tweak()); public SixthSpec Copy() => Json.Clone(this);
    /// <summary>Direction of a target from the start, in degrees to the right.</summary>
    public static double Angle(int i, int n) => 180.0 / n + 360.0 * i / n; public Vec3 Target(int i) => Centre + Ang.Dir(Yaw + Angle(i, Set.Count), 0) * R + Vec3.Up * Set.Height;
    /// <summary>Which runs can be compared: the same rules, time, movement, sound and place.</summary>
    public string Like => $"{Kind}|{V}|{Level}|{Seconds:0.#}|{Move}|{Repeat}|{Cue}{(Cue == "custom" ? ":" + Sound : "")}|{Env}" + (Own == null ? "" : "|" + Rng.Hash(Json.Write(Own)).ToString("x")) + (Focus < 0 ? "" : $"|{Focus}|{ByView}") + (Kit is { Empty: false } k ? $"|{k.Gun}|{k.Sight}|{k.Zoom}|{k.Barrel}|{k.Grip}" : "");
    public void Validate()
    {
        void Bad(string s) => throw new InvalidDataException(s); SixthScoring.Of(V); if (Own == null && SixthSetup.Of(Level) == null || Own != null && Level != "custom") Bad("The difficulty is not known."); if (Set.Problem() is { } p) Bad(p); if (!double.IsFinite(Seconds) || Seconds is < 5 or > 1800) Bad("A run can last 5 seconds to 30 minutes."); if (Move is not ("free" or "still")) Bad("The way of moving is not known."); if (!SixthCue.Known(Cue) || Cue == "custom" && !SixthCue.Allowed(Sound ?? "")) Bad("The sound is not known here."); if (Kit != null && Guns.Problem(Kit) is { } k) Bad(k); if (Focus < -1 || Focus >= Set.Count) Bad("The direction to practise does not exist.");
        if (EnvLibrary.Find(Env) == null) Bad($"The environment '{Env}' is not installed."); if (At is not { Length: 4 } || At.Any(v => !double.IsFinite(v) || Math.Abs(v) > 5000) || !double.IsFinite(R) || R is < Formation.Least or > 12) Bad("The place for the targets is not valid."); if (Formation.Problem(EnvInst.Get(Env), Centre, Yaw, R, Set) is { } f) Bad(f);
    }
}
