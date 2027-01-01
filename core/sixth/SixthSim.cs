using Arcminute.Core.Audio;
using Arcminute.Core.Maps;

namespace Arcminute.Core.Sixth;

public enum SixthPhase : byte { Countdown, Wait, Open, Done }
/// <summary>How a sound was answered. Void means it was not the player's fault, Over that the time ran out first.</summary>
public enum SixthEnd : byte { None, Hit, Wrong, Miss, Late, Void, Over }

/// <summary>One sound and everything that came of it. Times are seconds on the run clock or, for the four times, from hearing the sound.</summary>
public sealed class Call
{
    public int I { get; set; } public int Target { get; set; } public string Sound { get; set; } = ""; public int Take { get; set; } /// <summary>When it was due and how much later the output really played it.</summary>
    public double T { get; set; } public double Lag { get; set; } /// <summary>Where the target was when the sound began: degrees to the right of the view, degrees up, metres, and the whole turn needed.</summary>
    public double Az { get; set; } public double El { get; set; } public double M { get; set; } public double Turn { get; set; }
    public SixthEnd End { get; set; } public int Shot { get; set; } = -1; public double? ShotT { get; set; }
    /// <summary>First movement because of the sound, crosshair on the target, from there to the shot, and sound to shot.</summary>
    public double? React { get; set; } public double? Acquire { get; set; } public double? Confirm { get; set; } public double? Total { get; set; } /// <summary>The view was already turning when the sound began.</summary>
    public bool Moving { get; set; } /// <summary>Distance of the shot from the centre of the target it hit, in radii.</summary>
    public double? Off { get; set; } public double Base { get; set; } public double Speed { get; set; } public double Aim { get; set; } public double Times { get; set; } = 1; public int Points { get; set; } public int Streak { get; set; } public double Penalty { get; set; } public int Early { get; set; }
    /// <summary>The player's feet, the view and where the shot went when it was answered.</summary>
    public double[] Foot { get; set; } = Array.Empty<double>(); public double Yaw { get; set; } public double Pitch { get; set; } public double[] Hit { get; set; } = Array.Empty<double>();
    [System.Text.Json.Serialization.JsonIgnore] public bool Counts => End is SixthEnd.Hit or SixthEnd.Wrong or SixthEnd.Miss or SixthEnd.Late; [System.Text.Json.Serialization.JsonIgnore] public double Heard => T + Lag;
}

/// <summary>Chooses which target sounds next. It depends only on the seed and the number of the sound, so everyone with the same seed gets the same row.</summary>
public sealed class SixthDraw
{
    readonly Rng r; readonly int n; readonly double turn; readonly int[] count; readonly List<int> past = new(); public SixthDraw(ulong seed, int targets, double wide) { r = new(Rng.Hash(seed, 0x6E)); n = targets; turn = wide; count = new int[n]; }
    /// <summary>busy are targets that still show an answer. A wish wins when it is given and free.</summary>
    public int Next(Func<int, bool> busy, int wish = -1)
    {
        double u = r.Unit(), v = r.Unit(); if (wish >= 0 && v < .6 && !busy(wish)) return Take(wish); var w = new double[n]; for (int pass = 0; pass < 3; pass++)
        {
            double sum = 0; int least = count.Min(); for (int i = 0; i < n; i++) { w[i] = busy(i) && pass < 2 || pass == 0 && Pattern(i) || pass < 2 && n > 1 && past.Count > 0 && past[^1] == i && wish < 0 ? 0 : Math.Exp(-1.1 * (count[i] - least)) * (past.Count > 0 && turn > 0 ? 1 + turn * Steps(past[^1], i) : 1); sum += w[i]; }
            if (sum <= 0) continue; u *= sum; for (int i = 0; i < n; i++) if (w[i] > 0 && (u -= w[i]) <= 0) return Take(i); for (int i = n - 1; i >= 0; i--) if (w[i] > 0) return Take(i);
        }
        return Take(0);
    }
    int Take(int i) { count[i]++; past.Add(i); if (past.Count > 8) past.RemoveAt(0); return i; } int Steps(int a, int b) { int d = Math.Abs(a - b); return Math.Min(d, n - d); } int Step(int a, int b) => (b - a + n) % n;
    /// <summary>Whether this choice would finish something a player could foresee: three neighbours in a row round the circle, four even steps, swinging between two, or a row of three again.</summary>
    bool Pattern(int i)
    {
        int c = past.Count; if (n < 4 || c < 2) return false; int a = past[^1], b = past[^2], step = Step(a, i); if (step == Step(b, a) && (step == 1 || step == n - 1 || c >= 3 && Step(past[^3], b) == step)) return true;
        if (c >= 3 && i == b && a == past[^3]) return true; return c >= 5 && i == past[^3] && a == past[^4] && b == past[^5];
    }
}

/// <summary>
/// One run of Sixth Sense. Like every other run it moves in fixed 2 ms steps and only sees timed events, so the picture rate changes nothing
/// and a recording plays back exactly. The clock runs through answers, penalties and pauses between sounds.
/// </summary>
public sealed class SixthSim
{
    public const double Dt = 0.002, Ready = 3; public const int Version = 1; public readonly SixthSpec S; public readonly SixthSetup Set; public readonly SixthScoring Rules; public readonly AimSettings A; public readonly EnvInst Env; public readonly Vec3[] Targets; public readonly Body Person; readonly Gait gait;
    public SixthPhase Phase = SixthPhase.Countdown; public double T; long tick; /// <summary>When the time starts to run and when it ends.</summary>
    public double Begin = Ready, Over; double left, owed; public readonly List<Call> Calls = new(); public Call? Cur; public int Score, Streak, Best, Right, Wrong, Misses, Late, Voids, Pauses; public double Times = 1, Top = 1, Lost; public double Yaw, Pitch, Ads; bool ads; double stickX, stickY, moveX, moveY; readonly bool[] held = new bool[16];
    public readonly List<Fx> Fx = new(); public readonly List<ScoreEvent> Events = new(); public Action<SixthSim>? OnTick; readonly Queue<InEvent> queue = new(); readonly SixthDraw draw; readonly Rng gaps, takes; /// <summary>Other noises around the place, timed from the start of the clock.</summary>
    public readonly List<Hear> Others = new();
    /// <summary>What each target shows: nothing, a right answer or a wrong one, and since when.</summary>
    public readonly (SixthEnd What, double At)[] Shown;
    readonly GunDef? arm; readonly Recoil? recoil; readonly Kick kick = new(); readonly Rng kickRng; double nextShot; readonly double zoom;
    // The view over the last steps, for telling a reaction from a movement that was already going on.
    const int Back = 12; readonly double[] wasYaw = new double[Back], wasPitch = new double[Back]; double baseY, baseP, onSince = double.NaN; bool based, onStart;

    public SixthSim(SixthSpec s, AimSettings a)
    {
        s.Validate(); S = s; Set = s.Set; Rules = SixthScoring.Of(s.V); A = a; Env = s.Place(); gait = Gait.For(s.Game); Person = new(Env, s.Centre, gait); Yaw = s.Yaw; Targets = Enumerable.Range(0, Set.Count).Select(s.Target).ToArray(); Shown = new (SixthEnd, double)[Set.Count]; draw = new(s.Seed, Set.Count, Set.Turn); gaps = new(Rng.Hash(s.Seed, 0x67)); takes = new(Rng.Hash(s.Seed, 0x74)); kickRng = new(Rng.Hash(s.Seed, 0x52)); Over = Begin + s.Seconds; left = s.Seconds;
        if (s.Kit is { } k) { arm = Guns.Find(k.Gun); if (arm != null) recoil = Guns.Of(arm, k.Barrel, k.Grip); } zoom = s.Kit is { Sight.Length: > 0 } q ? q.Zoom : 1; Array.Fill(wasYaw, Yaw); Noises();
    }
    public bool Finished => Phase == SixthPhase.Done; public Vec3 Foot => Person.Foot; public Vec3 Eye => Person.Eye(Yaw); public Vec3 Dir => Ang.Dir(Yaw, Pitch); public double Zoom => zoom; public double Roll => Person.Roll;
    /// <summary>Seconds left on the clock.</summary>
    public double Left => Phase == SixthPhase.Countdown ? left : Math.Max(0, Over - T); public int Answered => Right + Wrong + Misses + Late; public double Accuracy => Answered == 0 ? double.NaN : Right / (double)Answered;
    /// <summary>What a target shows at a moment.</summary>
    public SixthEnd Shows(int i, double t) => Shown[i].What != SixthEnd.None && t >= Shown[i].At && t < Shown[i].At + Set.Feedback ? Shown[i].What : SixthEnd.None;

    void Noises()
    {
        if (Set.Others <= 0) return; var r = new Rng(Rng.Hash(S.Seed, 0x6F)); string[] l = { "env.fall", "env.dooropen", "env.doorclose", "fight.far", "env.distant" }; var eye = S.Centre + Vec3.Up * 1.65; double t = r.Range(1, 4); int n = 0; while (t < S.Seconds && n < 400) { var id = l[r.Int(l.Length)]; var at = eye + Ang.Dir(r.Range(-180, 180), r.Range(0, 8)) * r.Range(14, 24); double db = Math.Clamp(4 - (Formation.Clear(Env, at, eye, Set.Noise) - SixthCue.Level), -12, 14); Others.Add(new() { T = t, Sound = id, Take = r.Int(6), Emit = 20 + n % 6, At = at, Gain = (float)Db.Gain(db) }); n++; t += 60 / Set.Others * r.Range(.5, 1.5); }
    }

    public void Push(in InEvent e) => queue.Enqueue(e);
    public void Advance(double to) { while (Phase != SixthPhase.Done) { double next = (tick + 1) * Dt; bool whole = next <= to + 1e-12; double lim = whole ? next : to; while (queue.Count > 0 && queue.Peek().T <= lim) Apply(queue.Dequeue()); if (!whole) break; Tick(next); } }
    void Apply(in InEvent e)
    {
        double t = Math.Max(e.T, T); switch (e.K)
        {
            case InKind.Move: { var (h, v) = Gains(); Look((A.InvertX ? -e.A : e.A) * h, (A.InvertY ? e.B : -e.B) * v); break; }
            case InKind.StickLook: stickX = e.A; stickY = e.B; break; case InKind.StickMove: moveX = e.A; moveY = e.B; break;
            case InKind.Down: { int b = (int)e.A; if (b < 0 || b >= held.Length || held[b]) break; held[b] = true; if (b == (int)Btn.Ads) ads = true; else if (b == (int)Btn.Fire) Press(t); break; }
            case InKind.Up: { int b = (int)e.A; if (b < 0 || b >= held.Length) break; held[b] = false; if (b == (int)Btn.Ads) ads = false; break; }
            case InKind.Heard: if (Cur is { } c && (int)e.A == c.I && float.IsFinite(e.B) && e.B >= 0) { if (e.B > .3) { if (Phase == SixthPhase.Open) Close(SixthEnd.Void, t); } else c.Lag = e.B; } break;
            case InKind.Stall: if (Phase == SixthPhase.Open) Close(SixthEnd.Void, t); break;
            case InKind.Interrupt: Array.Clear(held); ads = false; stickX = stickY = moveX = moveY = 0; if (Phase is SixthPhase.Open or SixthPhase.Wait) { if (Phase == SixthPhase.Open) Close(SixthEnd.Void, t); left = Math.Max(0, Over - t); owed = Phase == SixthPhase.Wait && Cur is { End: SixthEnd.None } n ? Math.Max(0, n.T - t) : 0; Pauses++; Phase = SixthPhase.Countdown; Begin = t + Ready; Over = Begin + left; } else if (Phase == SixthPhase.Countdown) { Begin = t + Ready; Over = Begin + left; } break;
        }
    }
    (double H, double V) Gains() { if (Ads <= 0 || zoom <= 1) return (A.GainH, A.GainV); var (rh, rv) = A.SightRatio(zoom); return (A.GainH * Num.Lerp(1, rh, Ads), A.GainV * Num.Lerp(1, rv, Ads)); }
    void Look(double dy, double dp) { if (recoil != null) { Kick.Pull(ref kick.Yaw, dy); Kick.Pull(ref kick.Pitch, dp); } Yaw += dy; Pitch = Math.Clamp(Pitch + dp, -89, 89); }

    void Tick(double next)
    {
        tick++; T = next; if (stickX != 0 || stickY != 0) { double m = Math.Sqrt(stickX * stickX + stickY * stickY), k = m <= A.StickDead ? 0 : Math.Pow(Num.Clamp01((m - A.StickDead) / (A.StickOuter - A.StickDead)), A.StickCurve) / Math.Max(m, 1e-9); var (rh, rv) = Ads > 0 && zoom > 1 ? A.SightRatio(zoom) : (1, 1); Look((A.InvertX ? -1 : 1) * stickX * k * A.StickYaw * Num.Lerp(1, rh, Ads) * Dt, (A.InvertY ? -1 : 1) * stickY * k * A.StickPitch * Num.Lerp(1, rv, Ads) * Dt); }
        Ads = Num.Clamp01(Ads + (ads ? Dt : -Dt) / (arm?.Ads ?? .2)); if (arm != null) { if (held[(int)Btn.Fire] && arm.Auto && T >= nextShot) { Fx.Add(new(FxKind.Shot, T, -2, Vec3.Zero)); Bang(T); } double y = kick.Yaw, p = kick.Pitch; kick.Settle(recoil!, T, Dt); Yaw += kick.Yaw - y; Pitch = Math.Clamp(Pitch + kick.Pitch - p, -89, 89); }
        if (S.Free) Walk();
        switch (Phase)
        {
            case SixthPhase.Countdown: if (T >= Begin - 1e-9) { Phase = SixthPhase.Wait; if (left <= 0) End(); else if (Cur is { End: SixthEnd.None }) Cur.T = Math.Max(Due(Begin, 0), Math.Ceiling((Begin + owed) / Dt - 1e-6) * Dt); else Plan(Begin, 0); } break;
            case SixthPhase.Wait: if (T >= Over - 1e-9) End(); else if (T >= Cur!.T - 1e-9) Open(); break;
            case SixthPhase.Open: if (T >= Over - 1e-9) { Close(SixthEnd.Over, Over); End(); } else { Watch(); if (T >= Cur!.Heard + Set.Window) Close(SixthEnd.Late, T); } break;
        }
        for (int i = Back - 1; i > 0; i--) { wasYaw[i] = wasYaw[i - 1]; wasPitch[i] = wasPitch[i - 1]; } wasYaw[0] = Yaw; wasPitch[0] = Pitch; OnTick?.Invoke(this);
    }
    void Walk()
    {
        double On(Btn b) => held[(int)b] ? 1 : 0; var w = new Wish { Yaw = Yaw, Forward = Math.Clamp(On(Btn.Forward) - On(Btn.Back) + moveY, -1, 1), Right = Math.Clamp(On(Btn.Right) - On(Btn.Left) + moveX, -1, 1), Walk = held[(int)Btn.Walk], Sprint = held[(int)Btn.Sprint], Crouch = Set.Crouch && held[(int)Btn.Crouch], Aim = Ads > .5, Lean = Set.Lean ? On(Btn.LeanRight) - On(Btn.LeanLeft) : 0 };
        var was = Person.Foot; Person.Step(Dt, w); var c = S.Centre; double x = Person.Foot.X - c.X, z = Person.Foot.Z - c.Z, d = Math.Sqrt(x * x + z * z), reach = S.Reach; if (d <= reach) return;
        // Past the edge of the area only the part of the step along the edge is kept.
        var on = new Vec3(c.X + x / d * reach, Person.Foot.Y, c.Z + z / d * reach); Person.Foot = Person.Fits(on, Person.Height) ? on : was; Person.Vel = (Person.Foot - was) * (1 / Dt); if (Person.Vel.Length > gait.Sprint) Person.Vel = Person.Vel.Normalised * gait.Sprint;
    }

    double Due(double from, double extra) => Math.Ceiling((from + gaps.Range(Set.Gap0, Set.Gap1) + extra) / Dt - 1e-6) * Dt;
    /// <summary>Decides the next sound as soon as the last one is answered, so the output can have it ready in time.</summary>
    void Plan(double from, double extra)
    {
        double at = Due(from, extra); int wish = -1; if (S.Focus >= 0) { wish = S.Focus; if (S.ByView) { double want = Yaw + 360.0 * S.Focus / Set.Count, best = 1e9; for (int i = 0; i < Targets.Length; i++) { double q = Math.Abs(Ang.Wrap(Ang.YawOf(Targets[i] - Eye) - want)); if (q < best) { best = q; wish = i; } } } }
        int k = draw.Next(i => Shows(i, at) != SixthEnd.None, wish); var kinds = S.Cue == "custom" ? new[] { S.Sound } : SixthCue.Kinds.First(q => q.Id == S.Cue).Sounds; double u = takes.Unit(); int take = takes.Int(840); Cur = new() { I = Calls.Count, Target = k, T = at, Sound = kinds[(int)(u * kinds.Length)], Take = take }; Calls.Add(Cur); Phase = SixthPhase.Wait;
    }
    void Open() { Phase = SixthPhase.Open; based = false; onSince = double.NaN; onStart = false; seen = false; var d = Targets[Cur!.Target] - Eye; Cur.Az = R1(Ang.Wrap(Ang.YawOf(d) - Yaw)); Cur.El = R1(Ang.PitchOf(d) - Pitch); Cur.M = R2(d.Length); Cur.Turn = R1(Ang.Between(Dir, d)); Cur.Moving = Math.Sqrt(Sq((Yaw - wasYaw[^1]) / (Back * Dt)) + Sq((Pitch - wasPitch[^1]) / (Back * Dt))) > 12; }
    bool seen; static double Sq(double v) => v * v;

    /// <summary>Follows the view while a sound waits for its answer.</summary>
    void Watch()
    {
        var c = Cur!; double t = T - c.Heard; if (t < 0) return; bool on = Near(c.Target) <= 1; if (!seen) { seen = true; onStart = on; } if (on) { if (double.IsNaN(onSince)) { onSince = T; if (!onStart && c.Acquire == null) c.Acquire = R3(t); } } else onSince = double.NaN;
        double vy = (Yaw - wasYaw[^1]) / (Back * Dt), vp = (Pitch - wasPitch[^1]) / (Back * Dt); if (t < Rules.Soonest || !based) { baseY = vy; baseP = vp; based = true; if (t < Rules.Soonest) return; } if (c.React != null || onStart) return;
        // A reaction is a change of movement towards the target, whatever the view was doing before. Turning that was already going on is never one.
        var d = Targets[c.Target] - Eye; double ty = Ang.Wrap(Ang.YawOf(d) - wasYaw[^1]), tp = Ang.PitchOf(d) - wasPitch[^1], l = Math.Sqrt(ty * ty + tp * tp); if (l < 1e-6) return; double ay = vy - baseY, ap = vp - baseP, towards = (ay * ty + ap * tp) / l, was = Math.Sqrt(baseY * baseY + baseP * baseP); if (Math.Abs(ty) > 130) towards = Math.Abs(ay); if (towards > Math.Max(25, was * .5)) c.React = R3(Math.Max(Rules.Soonest, t - Back * Dt / 2));
    }
    /// <summary>How far the crosshair is from the centre of a target, in radii, whatever stands in between. Infinite behind the view.</summary>
    double Near(int i) { var to = Targets[i] - Eye; var d = Dir; double along = to.Dot(d); if (along <= 0) return double.PositiveInfinity; return (to - d * along).Length / Set.Size; }

    void Press(double t)
    {
        if (t < nextShot) { Fx.Add(new(FxKind.DryFire, t, -1, Vec3.Zero)); return; } if (Phase == SixthPhase.Done || t >= Over && Phase != SixthPhase.Countdown) return; var eye = Eye; var d = Dir;
        // The nearest target on the line stops the shot, and so does a wall in front of it.
        int hit = -1; double at = 1e9, off = 0; for (int i = 0; i < Targets.Length; i++) { var to = Targets[i] - eye; double along = to.Dot(d); if (along <= 0) continue; double miss = (to - d * along).Length; if (miss > Set.Size) continue; double enter = along - Math.Sqrt(Set.Size * Set.Size - miss * miss); if (enter < at) { at = enter; hit = i; off = miss / Set.Size; } }
        double wall = Env.FirstHit(eye, d, 200); if (hit >= 0 && wall < at - 1e-6) hit = -1; var end = eye + d * (hit >= 0 ? Math.Max(0, at) : wall); bool open = Phase == SixthPhase.Open && t - Cur!.Heard >= Rules.Soonest; Fx.Add(new(FxKind.Shot, t, hit, end)); if (open) Answer(t, hit, off, end); else if (Cur != null && Phase == SixthPhase.Open) Cur.Early++; Bang(t);
    }
    void Answer(double t, int hit, double off, Vec3 end)
    {
        var c = Cur!; c.Shot = hit; c.ShotT = R4(t); c.Hit = new[] { R3(end.X), R3(end.Y), R3(end.Z) }; c.Total = t - c.Heard; if (hit >= 0) c.Off = off;
        if (hit < 0) Close(SixthEnd.Miss, t); else if (hit != c.Target) Close(SixthEnd.Wrong, t); else { if (!onStart) { c.Acquire ??= R3(t - c.Heard); c.Confirm = R3(double.IsNaN(onSince) ? 0 : t - onSince); } Close(SixthEnd.Hit, t); }
    }
    /// <summary>The gun's own part of a shot: its kick and the time until it can fire again.</summary>
    void Bang(double t) { if (arm == null) return; double due = nextShot; nextShot = (t - due < Dt ? due : t) + 60 / arm.Rpm; double y = kick.Yaw, p = kick.Pitch; kick.Shot(recoil!, t, Pitch, kickRng); Yaw += kick.Yaw - y; Pitch = Math.Clamp(Pitch + kick.Pitch - p, -89, 89); }

    void Close(SixthEnd end, double t)
    {
        var c = Cur!; c.End = end; c.Foot = new[] { R3(Foot.X), R3(Foot.Y), R3(Foot.Z) }; c.Yaw = R2(Ang.Wrap(Yaw)); c.Pitch = R2(Pitch); double extra = 0; switch (end)
        {
            case SixthEnd.Hit:
                Right++; Streak++; Best = Math.Max(Best, Streak); double m = Set.Streak ? Rules.Times(Streak) : 1; if (m != Times) { Times = m; Top = Math.Max(Top, m); Events.Add(new(ScoreKind.Multiplier, t, m, Streak)); } c.Base = Rules.Base; c.Speed = R2(Rules.SpeedFor(c.Total!.Value)); c.Aim = R2(Rules.AimFor(c.Off!.Value)); c.Times = m; c.Points = (int)Math.Round((Rules.Base + Rules.SpeedFor(c.Total.Value) + Rules.AimFor(c.Off.Value)) * m, MidpointRounding.AwayFromZero); Score += c.Points; Shown[c.Target] = (SixthEnd.Hit, t);
                Fx.Add(new(FxKind.Hit, t, c.Target, Targets[c.Target])); Events.Add(new(ScoreKind.Correct, t)); Events.Add(new(ScoreKind.Points, t, c.Points)); Events.Add(new(ScoreKind.StreakUp, t, 0, Streak)); break;
            case SixthEnd.Wrong: Wrong++; extra = Set.Wrong; Shown[c.Shot] = (SixthEnd.Wrong, t); Fx.Add(new(FxKind.WrongHit, t, c.Shot, Targets[c.Shot])); Events.Add(new(ScoreKind.Incorrect, t)); Reset(t); break;
            case SixthEnd.Miss: Misses++; extra = Set.Miss; Fx.Add(new(FxKind.MissWorld, t, -1, Vec3.Zero)); Events.Add(new(ScoreKind.Miss, t)); Reset(t); break;
            case SixthEnd.Late: Late++; Fx.Add(new(FxKind.Timeout, t, c.Target, Vec3.Zero)); Events.Add(new(ScoreKind.Timeout, t)); Reset(t); break;
            case SixthEnd.Void: Voids++; break;
        }
        c.Streak = Streak; if (c.Total is { } tt) c.Total = R4(tt); if (c.Off is { } o) c.Off = R4(o); if (extra > 0) { c.Penalty = extra; Lost += extra; Events.Add(new(ScoreKind.Penalty, t, extra)); } if (end != SixthEnd.Over) Plan(t, extra);
    }
    void Reset(double t) { if (Streak > 0) Events.Add(new(ScoreKind.StreakReset, t, 0, Streak)); Streak = 0; if (Times != 1) { Times = 1; Events.Add(new(ScoreKind.Multiplier, t, 1)); } }
    void End() { if (Cur is { End: SixthEnd.None } c) { if (Phase == SixthPhase.Wait || c.T >= Over) Calls.Remove(c); } Cur = null; Phase = SixthPhase.Done; Events.Add(new(ScoreKind.Completed, T, Score)); Fx.Add(new(FxKind.Finish, T, -1, Vec3.Zero)); }
    static double R1(double v) => Math.Round(v, 1); static double R2(double v) => Math.Round(v, 2); static double R3(double v) => Math.Round(v, 3); static double R4(double v) => Math.Round(v, 4);
    /// <summary>The state playback is checked against.</summary>
    public static double[] Snap(SixthSim s, double t) => new[] { t, s.Yaw, s.Pitch, s.Foot.X, s.Foot.Z, s.Score };
}
