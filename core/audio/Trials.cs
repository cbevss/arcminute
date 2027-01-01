namespace Arcminute.Core.Audio;

/// <summary>What is needed to rebuild an audio run exactly.</summary>
public sealed class AudioSpec
{
    public string Drill { get; set; } = ""; public int V { get; set; } = 1; public string Level { get; set; } = "beginner"; public double D { get; set; } = .15; public string Mode { get; set; } = "practice"; public ulong Seed { get; set; } public string Answer { get; set; } = "aim"; public string Env { get; set; } = ""; public EnvTweak? Room { get; set; } public AudioTune? Tune { get; set; } public string Preset { get; set; } = ""; public bool Adaptive { get; set; } public bool Assisted { get; set; } public int Trials { get; set; } public Dictionary<string, double>? Weights { get; set; }
    /// <summary>For repeats of one sound: the run it came from, which round, and the difficulty that round had.</summary>
    public AudioSpec? Source { get; set; } public int SourceTrial { get; set; } public double SourceD { get; set; } public Dictionary<string, double>? SourceW { get; set; } /// <summary>A player-made drill. Carried whole so a replay never depends on another file.</summary>
    public AudioScene? Scene { get; set; } public bool Mirror { get; set; } /// <summary>The gun and sight for rounds that end with a shot, or nothing for the plain weapon.</summary>
    public Kit? Kit { get; set; } /// <summary>Whether its rounds end with a shot at a target.</summary>
    public bool Shoots => Source?.Shoots ?? (Scene != null ? Scene.Ask == "shoot" : Def?.Num.ContainsKey("zoom") ?? false);
    public bool Bench => Mode == "benchmark"; public AudioDrill? Def => AudioDrills.Find(Drill); public string Title => Scene?.Name ?? Def?.Name ?? Drill;
    public AudioSpec Copy() => Json.Clone(this); /// <summary>Whether the player chose another number of rounds than the drill normally has. Such runs are not compared on a leaderboard.</summary>
    public bool Odd => Trials > 0 && (Scene?.Rounds ?? (Preset != "" && AudioGames.Preset(Preset) is { Trials: > 0 } p ? p.Trials : Bench ? Def?.Bench : Def?.Trials)) is { } n && n != Trials;
    public static AudioSpec For(string drill, string level, ulong seed, bool bench = false) { var k = AudioDrills.Find(drill)!; var s = new AudioSpec { Drill = drill, V = k.V, Level = level, D = AudioDrills.LevelOf(level), Mode = bench ? "benchmark" : "practice", Seed = seed, Trials = bench ? k.Bench : k.Trials }; if (!bench && k.Preset != "" && AudioGames.Preset(k.Preset) is { } p) { s.Preset = k.Preset; s.Tune = Json.Clone(p.Tune); s.Tune.Envs.Clear(); if (p.Trials > 0) s.Trials = p.Trials; } return s; }
    /// <summary>The official form of a drill: fixed difficulty, fixed environment, no presets, no help.</summary>
    public static AudioSpec Benchmark(string drill, ulong seed) { var s = For(drill, "advanced", seed, true); s.D = .5; s.Level = "benchmark"; s.Env = s.Def!.Envs[0]; return s; }
    public void Validate()
    {
        if (Scene != null) { var e = AudioScene.Check(Scene); if (e.Count > 0) throw new InvalidDataException(e[0]); } else { var k = Def ?? throw new InvalidDataException($"The audio drill '{Drill}' is not installed."); if (k.V != V) throw new InvalidDataException($"This run used version {V} of the drill. Version {k.V} is installed."); }
        if (Kit != null && (Bench || !Shoots ? "This drill has no gun to choose." : Guns.Problem(Kit)) is { } bad) throw new InvalidDataException(bad);
        if (Tune != null) { var e = AudioTune.Check(Tune); if (e.Count > 0) throw new InvalidDataException(e[0]); } if (Env != "" && EnvLibrary.Find(Env) == null) throw new InvalidDataException($"The environment '{Env}' is not installed."); if (!double.IsFinite(D) || D is < 0 or > 1.2 || Trials is < 0 or > 200) throw new InvalidDataException("The run settings are not valid."); if (Source is { } q) { if (q.Source != null) throw new InvalidDataException("A repeat cannot be made from another repeat."); q.Validate(); }
    }
}

public enum AskKind : byte { Aim, Pick, Track, React, Metres, Shoot }
/// <summary>One thing the player has to answer. Times count from the start of the sounds.</summary>
public sealed class Ask
{
    public AskKind K; public string Key = ""; public string Text = ""; public double Open, Window; public string[] Options = Array.Empty<string>(); public int Right = -1; /// <summary>The answer as a place. People stand from Lo to Hi, other sources are a point.</summary>
    public Vec3 Lo, Hi; public double Truth = double.NaN; public double To; public int Emit = -1; public int Place = -1; public bool Dial; public double[] Cuts = Array.Empty<double>();
}
/// <summary>One sound event, fully decided before it plays.</summary>
public struct Hear { public double T; public string Sound; public int Take, Emit; public Vec3 At; public float Gain; public Route? Path; public bool Loop; public double Stop; public bool Ghost; public bool Ref; /// <summary>Where the source points. Zero means it is as loud on every side.</summary>
    public Vec3 Face; }
public sealed class Emit { public int I; public string Name = "", Sound = "", Move = "", Surface = ""; public bool Main; public Route Path = Route.Still(default); public double From, Till; public List<double> Turns = new(); public List<(double A, double B)> Quiet = new(); public bool Person; /// <summary>Part of the surroundings, not of the task.</summary>
    public bool Back; }
public sealed class Mark { public Vec3 At; public string Name = ""; public string Id = ""; }
public sealed class Pop { public double At, Stay; public Route Path = Route.Still(default); public double R = .22, Half = .5; public Vec3 Pos(double t) => Path.At(t); public int Entrance = -1; /// <summary>How long after appearing the target reaches the spot the crosshair is judged against.</summary>
    public double Aim = double.NaN; public double Settle => double.IsNaN(Aim) ? Entrance >= 0 ? .55 : 0 : Aim; }
public sealed class Trial
{
    public int I; public double D; public string EnvId = "", Tag = "", Text = "", Brief = "", Stand = ""; public bool Mirror, Balanced; public EnvTweak? Room; public Vec3 Foot; public double Yaw; public double Lead = 1; public readonly List<Emit> Emits = new(); public readonly List<Hear> Hears = new(); public readonly List<Ask> Asks = new(); public Pop? Pop; public double Tol = 20, Noise, Zoom = 1; public bool Lock; public readonly List<Mark> Marks = new(); public Dictionary<string, string> Info = new(); public double Moving, Silent; public string Zone = "";
    public EnvInst Env => EnvInst.Get(EnvId, Room, Mirror); public Vec3 Eye => Foot + Vec3.Up * 1.65; public double End => Asks.Count == 0 ? 0 : Asks.Max(a => Math.Max(a.To, a.Open + a.Window)); public double SoundEnd => Hears.Count == 0 ? 0 : Hears.Where(h => !h.Loop).Select(h => h.T + .4).DefaultIfEmpty(0).Max();
    /// <summary>The same round with left and right exchanged.</summary>
    public Trial Flip()
    {
        Mirror = !Mirror; Foot = Foot.MirrorX; Yaw = -Yaw; Route F(Route r) => new(r.T, r.P.Select(p => p.MirrorX).ToArray()); foreach (var e in Emits) e.Path = F(e.Path); for (int i = 0; i < Hears.Count; i++) { var h = Hears[i]; h.At = h.At.MirrorX; h.Face = h.Face.MirrorX; if (h.Path != null) h.Path = F(h.Path); Hears[i] = h; } if (Pop != null) Pop.Path = F(Pop.Path); foreach (var m in Marks) m.At = m.At.MirrorX;
        foreach (var a in Asks) { a.Lo = a.Lo.MirrorX; a.Hi = a.Hi.MirrorX; if (a.Dial && a.Right >= 0) a.Right = (8 - a.Right) % 8; else if (a.Options.Length == 2 && a.Options[0] == "Left") a.Right = 1 - a.Right; else if (a.Key == "heading" && a.Right >= 2) a.Right = 5 - a.Right; } if (Room?.Extra != null) { Room = Json.Clone(Room); foreach (var p in Room.Extra!) p.At[0] = -p.At[0]; } Tag += ", mirrored"; return this;
    }
}

/// <summary>Turns a path through a building into footsteps, each at its own place, on the material it lands on, at the right moment.</summary>
public sealed class Walker
{
    readonly EnvInst e; readonly Rng r; readonly List<double> t = new(); readonly List<Vec3> p = new(); public readonly Emit E; readonly List<Hear> o; public double Now; bool left; readonly string? surface; readonly double gain; int lastTake = -1; double carry; public string? Kit;
    public static (double Speed, double Stride) Gait(string m) => m switch { "run" or "heavy" => (3.6, 1.15), "sprint" => (5.2, 1.35), "crouch" => (1.1, .6), "slow" => (.8, .55), "light" => (2.2, .85), "slide" => (5.2, 1.35), "jump" or "land" => (4.2, 1.15), "vault" => (3.2, 1), _ => (1.5, .75) };
    /// <summary>Movements that are more than one kind of step: a run-up, then the move, each with the ground it covers.</summary>
    static (string M, double St)[]? Beats(string m) => m switch { "slide" => new[] { ("sprint", 1.35), ("sprint", 1.35), ("sprint", 1.35), ("slide", 3.6) }, "jump" or "land" => new[] { ("run", 1.15), ("run", 1.15), ("jump", 2.8), ("land", 1.1) }, "vault" => new[] { ("run", 1.15), ("run", 1.0), ("vault", 1.8) }, _ => null };
    public Walker(EnvInst env, Rng rng, List<Hear> to, int emit, double start, string? surface = null, double gainDb = 0) { e = env; r = rng; o = to; Now = start; this.surface = surface; gain = Db.Gain(gainDb); E = new() { I = emit, Person = true, From = start }; }
    public Vec3 At => p[^1];
    public void Begin(Vec3 at) { t.Add(Now); p.Add(at); }
    void Step(double when, Vec3 at, Vec3 dir, string move, bool quiet) { var side = new Vec3(dir.Z, 0, -dir.X) * (left ? -.09 : .09); left = !left; if (quiet) return; var q = at + side; var s = surface ?? e.SurfaceAt(at); int take = r.Int(Sounds.StepTakes); if (take == lastTake) take = (take + 1) % Sounds.StepTakes; lastTake = take; var id = $"step.{s}.{move}"; o.Add(new() { T = when, Sound = id, Take = take, Emit = E.I, At = q + Vec3.Up * .08, Gain = (float)(Db.Gain((Sounds.Find(id) ?? throw new InvalidDataException(id)).Level) * gain) }); if (E.Surface == "") E.Surface = s; }
    /// <summary>Walks along the points. Stairs slow a person down and use stair steps.</summary>
    public void Go(IReadOnlyList<Vec3> path, string move, double speed = 1, bool quiet = false, bool ends = true)
    {
        if (p.Count == 0) Begin(path[0]); if (E.Move == "") E.Move = move; var (v0, stride) = Gait(move); double q0 = Now, sinceStart = 0; if (carry > 0 && r.Unit() < 0) carry = 0; double next = stride * .5; double len = 0; for (int i = 1; i < path.Count; i++) len += (path[i] - path[i - 1]).Length; double gone = 0; Vec3 was = default; bool turn = false; var beats = Beats(move); int beat = 0;
        for (int i = 1; i < path.Count; i++)
        {
            var a = path[i - 1]; var b = path[i]; double l = (b - a).Length; if (l < 1e-6) continue; var dir = (b - a) * (1 / l); bool stair = Math.Abs(b.Y - a.Y) > .2; double v = v0 * speed * (stair ? .62 : 1), st = stair ? Math.Min(stride, .55) : stride; var flat = new Vec3(dir.X, 0, dir.Z).Normalised; if (i > 1 && was.Dot(flat) < .3) turn = true; was = flat;
            while (next <= l) { double at = Now + next / v; string pace = move; if (beats != null && !stair) { (pace, st) = beats[beat++ % beats.Length]; } string m = stair ? b.Y > a.Y ? "up" : "down" : turn && pace is "walk" or "run" ? "turn" : ends && gone + next > len - st * .8 && pace is "walk" or "run" or "sprint" ? "stop" : sinceStart == 0 && pace is "walk" ? "start" : pace; turn = false; sinceStart++; Step(at, a + dir * next, flat, m, quiet); next += st * r.Range(.96, 1.04); }
            next -= l; gone += l; Now += l / v; t.Add(Now); p.Add(b);
        }
        if (ends && next > stride * .25 && !quiet) Step(Now, p[^1], was, move is "crouch" or "slow" ? move : "stop", false); if (quiet && Now - q0 > .05) E.Quiet.Add((q0, Now)); if (Kit != null && !quiet && Now - q0 > 1.2) { var k = Sounds.Find(Kit)!; double w = r.Range(.3, .8) * (Now - q0); o.Add(new() { T = q0 + w, Sound = Kit, Take = r.Int(k.Takes), Emit = E.I, At = PosAt(q0 + w) + Vec3.Up * 1.1, Gain = (float)(Db.Gain(k.Level - 4) * gain) }); }
    }
    Vec3 PosAt(double q) => new Route(t.ToArray(), p.ToArray()).At(q); public void Wait(double s) { Now += s; t.Add(Now); p.Add(p[^1]); }
    public Emit Finish() { E.Path = new(t.ToArray(), p.ToArray()); E.Till = Now; for (int i = 0; i < o.Count; i++) if (o[i].Emit == E.I && o[i].Sound.EndsWith(".slide")) { var h = o[i]; h.Path = E.Path; o[i] = h; } return E; }
}
