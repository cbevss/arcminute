namespace Arcminute.Core;

public enum Role { Hostile, Marked, Protected, Decoy, Beacon, Unknown }
public enum Shape { Plate, Orb, Pill }
public enum Level { Beginner, Standard, Advanced }
public enum Trigger { Time, Hit, Hp, Fire, Cue }

public sealed class TargetSpec
{
    public Shape Shape; public double A, B; public Role Role; public int Hp = 1; public double At; public Trigger On; public int OnIndex, OnCount;
    public double TurnAt = double.PositiveInfinity; public Role TurnTo; public int Parent = -1; public Vec3 Offset; public double Spin; public int Prio; public double[]? Band;
    public double Stay = double.PositiveInfinity; public bool Extra; public Track Path = Track.Still(Vec3.Zero);
    public double Radius => Shape == Shape.Plate ? Math.Min(A, B) : A;
    public bool ValidEver => !Extra && (Valid(Role) || (TurnAt < 1e6 && Valid(TurnTo)));
    public static bool Valid(Role r) => r is Role.Hostile or Role.Marked or Role.Beacon;
    public TargetSpec Copy() => (TargetSpec)MemberwiseClone();
}

public sealed class Opportunity
{
    public int Index, Wave; public bool Mirrored; public string Tag = ""; public double Delay, Window, Light = 1;
    public TargetSpec[] Targets = Array.Empty<TargetSpec>(); public Box[] Arena = Array.Empty<Box>(), Props = Array.Empty<Box>();
    public Track? Ride; public double[]? Shove; public double[]? Swap; public CueDef? Cue; public double CueAt;
    /// <summary>Yaw, pitch and radius in degrees that the view must rest inside before the delay begins.</summary>
    public (double Yaw, double Pitch, double R)? Gate;
    /// <summary>Set for retries: the opportunity starts from this view and position.</summary>
    public (double Yaw, double Pitch, double X, double Z)? Start; public double StartY;
    /// <summary>The environment around this opportunity, and where the player begins in it. Flat targets face that spot.</summary>
    public Audio.EnvInst? Env; public Vec3? Home;
    public bool NoShoot; public double RigYaw;
}

/// <summary>A fully resolved run: every position, delay and window is fixed before play starts.</summary>
public sealed class Scenario
{
    public required DrillDef Def; public Level Level; public ulong Seed; public bool Mirror; public Opportunity[] Opps = Array.Empty<Opportunity>();
    public Box[] Arena = Array.Empty<Box>(); public Track? Ride; public string Variant = "full";
    public RigDef Rig => Def.Rig; public double StartYaw; public Vec3 StartPos;
    /// <summary>Seconds every player spends: waits, gates, and windows that always run to their end.</summary>
    public double FixedSeconds => Opps.Sum(o => o.Delay + (FullWindow(o) ? o.Window : 0) + Def.Task.Gap + (o.Gate != null ? 0.45 : 0)) + 0.5;
    /// <summary>Seconds of windows that end early once the player succeeds.</summary>
    public double OpenSeconds => Opps.Where(o => !FullWindow(o)).Sum(o => o.Window);
    bool FullWindow(Opportunity o) => Def.Task.Mode == "track" || o.NoShoot;
    public double EstimatedSeconds => FixedSeconds + OpenSeconds * Catalogue.WindowShare(Def.Id);

    public static LevelDef Tune(DrillDef d, Level l) => l switch
    {
        Level.Beginner => d.Beginner ?? new() { Size = 1.35, Speed = 0.75, Window = 1.35, Delay = 1.1 },
        Level.Advanced => d.Advanced ?? new() { Size = 0.72, Speed = 1.25, Window = 0.8, Delay = 1 },
        _ => new(),
    };

    public static Scenario Build(DrillDef d, Level level, ulong seed, string variant = "full", bool mirror = false, LevelDef? tune = null)
    {
        var k = tune ?? Tune(d, level); var rng = new Rng(Rng.Hash(d.Id, seed));
        var env = d.Env == null ? null : Audio.EnvInst.Get(d.Env, d.Room); var arena = new List<Box>(); foreach (var p in d.Arena) arena.AddRange(Parts.Expand(p, new Rng(Rng.Hash(p.Seed, 5))));
        var s = new Scenario { Def = d, Level = level, Seed = seed, Mirror = mirror, Variant = variant, StartPos = Vec3.Of(d.Rig.At), StartYaw = d.Rig.Yaw };
        int count = Rounds(d, variant);
        var slots = Schedule(d, level, count, rng);
        if (d.Rig.Ride != null) s.Ride = Paths.Build(d.Rig.Ride, new Rng(Rng.Hash(seed, 91)), 600, k.Speed, Vec3.Zero);
        s.Opps = new Opportunity[slots.Count];
        for (int i = 0; i < slots.Count; i++)
        {
            var o = MakeOpp(d, env, slots[i].Wave, slots[i].Mirror, k, new Rng(Rng.Hash(Rng.Hash(d.Id, seed), (ulong)i + 1000)), arena); o.Index = i; s.Opps[i] = o;
        }
        s.Arena = arena.ToArray();
        if (mirror) s = s.Mirrored();
        return s;
    }

    /// <summary>Rounds in each kind of run. Test blocks are a little shorter than a short run, and settling runs last about five seconds.</summary>
    static int Rounds(DrillDef d, string variant)
    {
        int n = d.Task.Short; bool track = d.Task.Mode == "track"; double each = d.Task.Delay.Mid * 0.45 + d.Task.Gap + (d.Task.Gate != null ? 0.45 : 0) + d.Waves.Average(w => w.Window) * Catalogue.WindowShare(d.Id);
        return variant switch { "short" => n, "test" => track ? 1 : Math.Max(Math.Min(3, n), Math.Min((int)Math.Ceiling(n * 0.8), (int)(10.2 / each))), "quick" => track ? 1 : Math.Max(Math.Min(2, n), Math.Min((int)Math.Ceiling(n * 0.6), (int)(8.2 / each))), "warm" => track ? 1 : Math.Clamp((int)Math.Ceiling(4.5 / each), 2, 5), _ => d.Task.Count };
    }

    /// <summary>Even rotation of every wave and its mirror, shuffled, with no kind three times in a row.</summary>
    static List<(int Wave, bool Mirror)> Schedule(DrillDef d, Level level, int count, Rng r)
    {
        var bag = new List<(int, bool)>();
        for (int i = 0; i < d.Waves.Count; i++) { var w = d.Waves[i]; if (w.Lv > (int)level) continue; for (int j = 0; j < w.W; j++) { bag.Add((i, false)); if (w.Mirror) bag.Add((i, true)); } }
        if (bag.Count == 0) throw new FormatException(d.Id + ": no waves at this level");
        var all = new List<(int, bool)>();
        while (all.Count < count)
        {
            // Every wave comes once, half of them mirrored, before each comes again on its other side. One that has no other side repeats as it is. Short runs then stay balanced left and right.
            var order = new List<int>(); for (int i = 0; i < d.Waves.Count; i++) if (d.Waves[i].Lv <= (int)level) for (int j = 0; j < d.Waves[i].W; j++) order.Add(i);
            r.Shuffle(order); bool m = r.Unit() < 0.5; var flip = order.Select(w => { if (!d.Waves[w].Mirror) return false; m = !m; return m; }).ToList();
            all.AddRange(order.Select((w, i) => (w, flip[i]))); var again = Enumerable.Range(0, order.Count).ToList(); r.Shuffle(again); all.AddRange(again.Select(i => (order[i], d.Waves[order[i]].Mirror && !flip[i])));
        }
        all = all.Take(count).ToList();
        if (bag.Distinct().Count() > 1)
            for (int i = 2; i < all.Count; i++) if (all[i].Equals(all[i - 1]) && all[i].Equals(all[i - 2]))
                    for (int j = 0; j < all.Count; j++) if (!all[j].Equals(all[i])) { (all[i], all[j]) = (all[j], all[i]); break; }
        return all;
    }

    static Role ParseRole(string s) => Enum.TryParse<Role>(s, true, out var v) ? v : throw new FormatException($"unknown role '{s}'");

    static Opportunity MakeOpp(DrillDef d, Audio.EnvInst? env, int wi, bool mirrored, LevelDef k, Rng r, List<Box> arena)
    {
        var w = d.Waves[wi]; var origin = w.Stand != null ? Vec3.Of(w.Stand[..3]) : Vec3.Of(d.Rig.At); var eye = origin + Vec3.Up * d.Rig.Eye;
        var o = new Opportunity { Wave = wi, Tag = w.Tag ?? "", Window = w.Window * k.Window, Delay = (w.Delay ?? d.Task.Delay).Pick(r) * k.Delay, Light = w.Light, Arena = arena.ToArray(), RigYaw = w.Stand?[3] ?? d.Rig.Yaw, Env = env }; if (env != null) { o.Home = origin; if (w.Stand != null || d.Rig.K == "walk") { o.Start = (o.RigYaw, w.Stand?[4] ?? d.Rig.Pitch, origin.X, origin.Z); o.StartY = origin.Y; } }
        var jit = w.Jit != null ? new Vec3(r.Range(-1, 1) * w.Jit[0], r.Range(-1, 1) * w.Jit[1], r.Range(-1, 1) * w.Jit[2]) : Vec3.Zero;
        o.Targets = w.T.Select(t =>
        {
            var spec = new TargetSpec { Shape = t.Shape switch { "plate" => Shape.Plate, "orb" => Shape.Orb, "pill" => Shape.Pill, _ => throw new FormatException($"unknown shape '{t.Shape}'") }, Role = ParseRole(t.Role), Hp = Math.Max(1, t.Hp), At = t.At.Pick(r), Prio = t.Prio, Band = t.Band, Extra = t.Extra, Spin = t.Spin };
            if (t.Stay.Max > 0) spec.Stay = t.Stay.Pick(r);
            if (t.On != null)
            {
                var a = t.On.Split(':');
                spec.On = a[0] switch { "hit" => Trigger.Hit, "hp" => Trigger.Hp, "fire" => Trigger.Fire, "cue" => Trigger.Cue, _ => throw new FormatException($"unknown trigger '{t.On}'") };
                if (a.Length > 1) spec.OnIndex = int.Parse(a[1]); if (a.Length > 2) spec.OnCount = int.Parse(a[2]);
            }
            if (t.Turn != null) { spec.TurnAt = t.Turn.At.Pick(r); spec.TurnTo = ParseRole(t.Turn.To); }
            if (t.Parent is int pi) { if (pi < 0 || pi >= w.T.Count || w.T[pi].Parent != null) throw new FormatException("bad parent"); spec.Parent = pi; spec.Offset = Vec3.Of(t.Path.At); }
            else { var tr = Paths.Build(t.Path, r, o.Window + 1, k.Speed, origin); spec.Path = jit == Vec3.Zero ? tr : tr.Map(p => p + jit); }
            double s0 = t.S[0], s1 = t.S.Length > 1 ? t.S[1] : t.S[0];
            if (t.Deg) { var p = spec.Parent >= 0 ? Vec3.Of(w.T[spec.Parent].Path.At) : spec.Path.P[spec.Path.P.Length / 2]; double dist = Math.Max(1, (p - eye).Length), m = 2 * dist * Math.Tan(0.5 * Ang.D2R); s0 *= m; s1 *= m; }
            // Stored as half extents for plates, radius for orbs, radius and half straight length for pills.
            (spec.A, spec.B) = spec.Shape switch { Shape.Plate => (s0 / 2 * k.Size, s1 / 2 * k.Size), Shape.Orb => (s0 * k.Size, s0 * k.Size), _ => (s0 * k.Size, Math.Max(0, s1 / 2 - s0) * k.Size) };
            // An easier level makes targets larger. One that stands near the floor grows upward, so its feet stay where they were.
            if (k.Size > 1 && spec.Parent < 0) { double half = spec.Shape == Shape.Pill ? spec.A + spec.B : spec.Shape == Shape.Orb ? spec.A : spec.B, grow = half - half / k.Size; if ((env != null ? spec.Shape == Shape.Pill && half / k.Size > .5 : spec.Path.P.Min(p => p.Y) - half / k.Size < 0.4)) spec.Path = spec.Path.Map(p => p + Vec3.Up * grow); }
            return spec;
        }).ToArray();
        o.Props = w.Props.SelectMany(p => Parts.Expand(p, r)).ToArray();
        if (w.Ride != null) o.Ride = Paths.Build(w.Ride, r, o.Window + 1, 1, Vec3.Zero);
        o.Shove = w.Shove?.ToArray(); o.Swap = w.Swap?.ToArray(); if (w.Cue != null) { o.Cue = Json.Clone(w.Cue); o.CueAt = w.Cue.At.Pick(r); }
        if (d.Task.Gate is { } g && w.Gate != 0) { var dir = Vec3.Of(g[..3]) - eye; o.Gate = (Ang.YawOf(dir), Ang.PitchOf(dir), w.Gate ?? g[3]); }
        o.NoShoot = !o.Targets.Any(t => t.ValidEver && !(t.TurnAt < 1e6 && !TargetSpec.Valid(t.TurnTo)));
        return mirrored ? Flip(o, false) : o;
    }

    /// <summary>Reflect one opportunity left to right. The arena is reflected too when asked.</summary>
    public static Opportunity Flip(Opportunity o, bool arena) => new()
    {
        Index = o.Index, Wave = o.Wave, Mirrored = !o.Mirrored, Tag = o.Tag, Delay = o.Delay, Window = o.Window, Light = o.Light, CueAt = o.CueAt, NoShoot = o.NoShoot, Swap = o.Swap, RigYaw = arena ? -o.RigYaw : o.RigYaw,
        Arena = arena ? o.Arena.Select(b => b.Mirrored()).ToArray() : o.Arena, Props = o.Props.Select(b => b.Mirrored()).ToArray(), Ride = o.Ride?.Map(p => p.MirrorX),
        Shove = o.Shove == null ? null : new[] { o.Shove[0], -o.Shove[1], o.Shove[2] }, Cue = FlipCue(o.Cue),
        Gate = o.Gate is { } g ? (-g.Yaw, g.Pitch, g.R) : null, Start = o.Start is { } s ? (-s.Yaw, s.Pitch, -s.X, s.Z) : null, StartY = o.StartY, Env = arena ? o.Env?.Other : o.Env, Home = arena ? o.Home?.MirrorX : o.Home,
        Targets = o.Targets.Select(t => { var c = t.Copy(); c.Path = t.Path.Map(p => p.MirrorX); c.Offset = t.Offset.MirrorX; c.Spin = -t.Spin; return c; }).ToArray(),
    };
    static CueDef? FlipCue(CueDef? c)
    {
        if (c?.Text == null) return c; var n = Json.Clone(c);
        n.Text = c.Text.Contains("left", StringComparison.OrdinalIgnoreCase) ? c.Text.Replace("Left", "Right").Replace("left", "right") : c.Text.Replace("Right", "Left").Replace("right", "left"); return n;
    }

    public Scenario Mirrored() => new()
    {
        Def = Def, Level = Level, Seed = Seed, Mirror = !Mirror, Variant = Variant, StartYaw = -StartYaw, StartPos = StartPos.MirrorX, Ride = Ride?.Map(p => p.MirrorX),
        Arena = Arena.Select(b => b.Mirrored()).ToArray(), Opps = Opps.Select(o => Flip(o, true)).ToArray(),
    };

    /// <summary>The moment in a round when most of its targets can be seen at once. Used for still pictures.</summary>
    public double BestMoment(int opp)
    {
        var o = Opps[opp]; double best = 0.3, most = -1;
        for (double t = 0.1; t < Math.Min(o.Window, 6); t += 0.1)
        {
            var eye = (o.Home ?? StartPos) + Vec3.Up * Rig.Eye + (o.Ride?.At(t) ?? Vec3.Zero) + (Ride?.At(t) ?? Vec3.Zero); double n = 0;
            foreach (var q in o.Targets) { if (q.Parent >= 0 || q.On != Trigger.Time || t < q.At || t > q.At + q.Stay) continue; var v = q.Path.At(t - q.At) - eye; double len = v.Length; if (len < 0.5) continue; var dir = v * (1 / len); if (!(o.Env?.Cast(eye, dir, len) < len - .05) && !o.Arena.Concat(o.Props).Any(b => !b.Ghost && Ray.Box(eye, dir, b.Pos(t), b.Half, b.B) < len - 0.05)) n++; }
            if (n > most) { most = n; best = t; }
        }
        return best;
    }
    /// <summary>Share of a path that has a clear line to the eye, ignoring cover that moves.</summary>
    static double Seen(Opportunity o, Vec3 eye, Track path)
    {
        int clear = 0; foreach (var p in path.P) { var v = p - eye; double len = v.Length; if (len < 1e-6) { clear++; continue; } var dir = v * (1 / len); if (!(o.Env?.Cast(eye, dir, len) < len - .05) && !o.Arena.Concat(o.Props).Any(b => !b.Ghost && b.Move == null && Ray.Box(eye, dir, b.C, b.Half, b.B) < len - 0.05)) clear++; }
        return clear / (double)Math.Max(1, path.P.Length);
    }

    /// <summary>
    /// A drill built from one recorded opportunity. The first repeats are exact, including the view the player had.
    /// Later repeats change the side, the height, or the timing so the movement is learned rather than the answer.
    /// </summary>
    public static Scenario Retry(Scenario src, int index, (double Yaw, double Pitch, double X, double Z) start, int exact = 3, int varied = 5, double? floor = null)
    {
        var baseOpp = src.Opps[index]; var r = new Rng(Rng.Hash(src.Seed, (ulong)index + 4242)); var list = new List<Opportunity>();
        for (int i = 0; i < exact + varied; i++)
        {
            var o = Flip(Flip(baseOpp, true), true); o.Mirrored = baseOpp.Mirrored; o.Gate = null; o.Start = start; if (o.Env != null) o.StartY = floor ?? o.StartY; o.Index = i; o.Tag = "exact";
            if (i >= exact)
            {
                int kind = (i - exact) % 3;
                if (kind == 0) { o = Flip(o, true); o.Index = i; o.Tag = "other side"; }
                else if (kind == 1)
                {
                    double dy = r.Coin() ? 0.22 : -0.22; var eye = new Vec3(start.X, (o.Env != null ? o.StartY : src.StartPos.Y) + src.Rig.Eye, start.Z); var was = o.Targets.Select(t => t.Path).ToArray();
                    // A shift must not push the target behind cover. Try the other way, then less, and otherwise leave the height alone.
                    foreach (double d in new[] { dy, -dy, dy / 2, -dy / 2, 0 })
                    {
                        dy = d; for (int q = 0; q < was.Length; q++) if (o.Targets[q].Parent < 0) o.Targets[q].Path = was[q].Map(p => new(p.X, Math.Max(0.3, p.Y + d), p.Z));
                        if (d == 0 || Enumerable.Range(0, was.Length).All(q => o.Targets[q].Parent >= 0 || Seen(o, eye, o.Targets[q].Path) >= Seen(o, eye, was[q]) - 0.1)) break;
                    }
                    o.Tag = dy > 0 ? "higher" : dy < 0 ? "lower" : "exact";
                }
                else { o.Delay = Math.Max(0.25, o.Delay * r.Range(0.6, 1.6)); o.Tag = "different timing"; }
            }
            list.Add(o);
        }
        return new() { Def = src.Def, Level = src.Level, Seed = src.Seed, Mirror = src.Mirror, Variant = $"retry:{index}", Arena = src.Arena, Ride = src.Ride, StartYaw = src.StartYaw, StartPos = src.StartPos, Opps = list.ToArray() };
    }
}
