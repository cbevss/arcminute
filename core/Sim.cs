namespace Arcminute.Core;

public enum Btn : byte { Fire, Ads, LeanLeft, LeanRight, Forward, Back, Left, Right, Crouch, Jump, Reload, ZeroUp, ZeroDown, Sprint, Walk }
public enum InKind : byte { Move, Down, Up, Frame, StickLook, StickMove, Interrupt, Stall, Heard = 16, Pick, Value }

/// <summary>One timestamped input. T is seconds on the run clock. Move carries mouse counts, Frame carries the simulation time that was drawn.</summary>
public readonly record struct InEvent(double T, InKind K, float A, float B, double P = 0)
{
    public static InEvent Move(double t, double dx, double dy) => new(t, InKind.Move, (float)dx, (float)dy);
    public static InEvent Down(double t, Btn b) => new(t, InKind.Down, (float)b, 0);
    public static InEvent Up(double t, Btn b) => new(t, InKind.Up, (float)b, 0);
    public static InEvent Frame(double submitted, double simTime) => new(submitted, InKind.Frame, 0, 0, simTime);
}

public sealed class SightGain { public double Zoom { get; set; } = 1; public double RatioH { get; set; } = 1; public double RatioV { get; set; } = 1; }

/// <summary>Everything about the player's setup that affects a run. Gains are degrees per hardware count.</summary>
public sealed class AimSettings
{
    public double GainH { get; set; } = 0.025;
    public double GainV { get; set; } = 0.025;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    /// <summary>True projected field of view of the hipfire camera, in degrees.</summary>
    public double HFov { get; set; } = 90;
    public double VFov { get; set; } = 58.7155;
    /// <summary>Gain ratios for sights. A zoom far from every listed sight scales gain with the image size (1 / zoom).</summary>
    public List<SightGain> Sights { get; set; } = new();
    public double StickYaw { get; set; } = 220;
    public double StickPitch { get; set; } = 150;
    public double StickDead { get; set; } = 0.08;
    public double StickOuter { get; set; } = 0.98;
    public double StickCurve { get; set; } = 1.8;
    public (double H, double V) SightRatio(double zoom)
    {
        // The closest sight the player has set up, adjusted for the small difference in magnification.
        SightGain? b = null; foreach (var s in Sights) if (Math.Abs(Math.Log(s.Zoom / zoom)) < 0.2 && (b == null || Math.Abs(s.Zoom - zoom) < Math.Abs(b.Zoom - zoom))) b = s;
        if (b != null) return (b.RatioH * b.Zoom / zoom, b.RatioV * b.Zoom / zoom);
        return (1 / zoom, 1 / zoom);
    }
    public AimSettings Scaled(double k) { var c = Json.Clone(this); c.GainH *= k; c.GainV *= k; return c; }
}

public enum FxKind : byte { Shot, DryFire, Hit, CoreHit, Done, WrongHit, Blocked, MissWorld, Cue, Appear, Clear, Timeout, OppStart, GateOpen, Reload, Swap, Bump, Splash, Finish }
public readonly record struct Fx(FxKind K, double T, int Target, Vec3 At);

public enum Phase : byte { Gate, Delay, Live, Gap, Done }

public struct Shot
{
    public double T, PoseT; public float Yaw, Pitch; public int Target; public bool Valid, Early, Blocked, Wrong, NoShoot, OutOfBand; public float ErrH, ErrV, ErrRadii; public Vec3 At; public int Opp; public double SinceVisible;
}

public sealed class TargetState
{
    public TargetSpec S = null!; public double ActiveAt = double.PositiveInfinity, DoneAt = double.PositiveInfinity, GoneAt = double.PositiveInfinity;
    public int Hits; public Role Role; public bool Clear, OnScreen, Announced; public double FirstClear = double.PositiveInfinity, FirstOnScreen = double.PositiveInfinity, FirstShown = double.PositiveInfinity;
    public double HiddenSince = double.PositiveInfinity, ReappearedAt = double.PositiveInfinity, ValidAt = double.PositiveInfinity;
    public bool Alive(double t) => t >= ActiveAt && t < DoneAt && t < GoneAt;
    public bool Valid => TargetSpec.Valid(Role);
}

/// <summary>What happened in one opportunity. Times are seconds, angles degrees. NaN means the measurement did not occur.</summary>
public sealed class OppResult
{
    public int Index { get; set; } public int Wave { get; set; } public bool Mirrored { get; set; } public string Tag { get; set; } = ""; public bool NoShoot { get; set; }
    public double Start { get; set; } public double End { get; set; } public double Window { get; set; }
    public double Score { get; set; } public bool Success { get; set; } public bool TimedOut { get; set; } public string? Invalid { get; set; }
    public int Need { get; set; } public int Hits { get; set; } public int Shots { get; set; } public int Misses { get; set; } public int Early { get; set; } public int Wrong { get; set; } public int NoShootHits { get; set; } public int Blocked { get; set; } public int Bumps { get; set; }
    public bool FirstShotHit { get; set; } public bool Fired { get; set; }
    /// <summary>Seconds from first visibility to the first valid hit, and to clearing everything required.</summary>
    public double FirstHit { get; set; } = double.NaN; public double ClearTime { get; set; } = double.NaN; public double React { get; set; } = double.NaN;
    /// <summary>Offset of the target from the crosshair at first visibility. Positive is right and up.</summary>
    public double InitH { get; set; } = double.NaN; public double InitV { get; set; } = double.NaN;
    /// <summary>End of the first large movement as a share of the distance needed. Above 1 is overshoot.</summary>
    public double FlickRatio { get; set; } = double.NaN; public double EndErr { get; set; } = double.NaN; public int Corrections { get; set; }
    public double VisibleTime { get; set; } public double OnTime { get; set; } public double ErrRadii { get; set; } = double.NaN; public double ErrDeg { get; set; } = double.NaN; public double TurnErrRadii { get; set; } = double.NaN;
    public List<double> Reacquire { get; set; } = new(); public List<double> Switches { get; set; } = new();
    public double SideX { get; set; } public double SideY { get; set; } public double MissH { get; set; } = double.NaN; public double MissV { get; set; } = double.NaN;
}

/// <summary>
/// Deterministic range simulation. The same scenario, settings and event list always give the same run.
///
/// Time rules. Mouse movement, buttons and shots act at their own timestamps. Player movement, tracking samples and
/// recoil recovery advance on a fixed 2 ms grid. A shot uses the view that includes every movement event before the click,
/// and the target and player positions from the last frame submitted before the click, which is the picture the player saw.
/// Without frame marks (tests and tools) positions are taken at the shot time itself.
/// </summary>
public sealed class Sim
{
    public const double Dt = 0.002; const double Eps = 1e-9; public const int Hist = 1024;
    public readonly Scenario S; public readonly AimSettings A; readonly Rng shotRng;
    public double T { get; private set; } public Phase Phase { get; private set; } = Phase.Gate; public int Opp { get; private set; } = -1; public double T0 { get; private set; } double phaseAt, gateHeld;
    public double Yaw, Pitch; public readonly Kick Kick = new(); readonly Rng kickRng; public double PunchY { get => Kick.Yaw; set => Kick.Yaw = value; } public double PunchP { get => Kick.Pitch; set => Kick.Pitch = value; } double lagYaw, lagPitch;
    public Vec3 Foot; Vec3 vel; double jumpY, jumpV; public double Crouch, Lean, Ads; Vec3 rideOff;
    readonly bool[] held = new bool[16]; double stickX, stickY, moveX, moveY;
    public int Weapon; double nextShot, bloom, lastShot = -9, reloadEnd = -1, chargeAt = double.NaN; int burstLeft, patternNo; public int Ammo; public int ZeroIndex; bool fireLatch;
    public TargetState[] Targets = Array.Empty<TargetState>(); public readonly List<Fx> Fx = new(64); public readonly List<Shot> Shots = new(256); public readonly List<OppResult> Results = new();
    public OppResult? Cur { get; private set; } long tick; readonly Vec3[] eyeHist = new Vec3[Hist]; readonly Queue<InEvent> queue = new(256);
    double shownPose = double.NaN, shownAt = double.NaN; public int LateEvents { get; private set; } public bool FramesSeen => !double.IsNaN(shownPose);
    double errSum, errDegSum, turnErrSum; int errN, turnErrN; /// <summary>Average distance from the target in its radii so far in this round.</summary>
    public double ErrNow => errN > 0 ? errSum / errN : double.NaN; double cueAt = double.PositiveInfinity; bool cued, swapped, shoved; public bool CueOn => T >= cueAt; int lastValidTarget = -1; double handoffAt = double.NaN; public bool Bumping;
    readonly List<float> trYaw = new(4096), trPitch = new(4096), trTY = new(4096), trTP = new(4096); int seenIdx = -1; double trStart; public Action<Sim>? OnTick;
    public struct Proj { public Vec3 P, V; public double Born; public int ShotIndex; public bool Live; }
    public readonly List<Proj> Projs = new(32);
    public readonly struct Snapshot { public readonly double T, Yaw, Pitch, X, Y, Z; public readonly int Opp, Shots, Hits; public Snapshot(Sim s) { T = s.T; Yaw = s.Yaw; Pitch = s.Pitch; X = s.Foot.X; Y = s.Foot.Y; Z = s.Foot.Z; Opp = s.Opp; Shots = s.Shots.Count; Hits = s.TotalHits; } }
    public int TotalHits; /// <summary>In an environment the player is a body that walks, climbs steps and meets walls.</summary>
    public readonly Maps.Body? Person; Maps.Wish wish;

    public Sim(Scenario s, AimSettings a)
    {
        S = s; A = a; shotRng = new Rng(Rng.Hash(s.Seed, 0x51)); kickRng = new Rng(Rng.Hash(s.Seed, 0x52)); Foot = s.StartPos; Yaw = s.StartYaw; Pitch = s.Rig.Pitch; lagYaw = Yaw; lagPitch = Pitch; Ammo = W.Mag; if (s.Opps.Length > 0 && s.Opps[0].Env is { } env) Person = new(env, s.StartPos, new() { Run = s.Rig.Speed, Walk = s.Rig.Speed * .5, Sprint = s.Rig.Speed * 1.45, Crouch = s.Rig.Speed * .45, Accel = s.Rig.Accel, Stop = s.Rig.Stop, Eye = s.Rig.Eye, Low = s.Rig.CrouchEye, CanLean = s.Rig.Lean, CanJump = s.Rig.Jump, CanVault = s.Rig.Jump });
        for (int i = 0; i < Hist; i++) eyeHist[i] = Eye; NextOpp();
    }

    public WeaponDef W => S.Def.Weapons[Math.Min(Weapon, S.Def.Weapons.Count - 1)];
    public Opportunity? O => Opp >= 0 && Opp < S.Opps.Length ? S.Opps[Opp] : null;
    public double LocalT(double t) => Phase == Phase.Live || Phase == Phase.Gap ? t - T0 : 0;
    public double PhaseTime => T - phaseAt;
    public bool Reloading => T < reloadEnd; public double ChargeK => double.IsNaN(chargeAt) ? 0 : Num.Clamp01((T - chargeAt) / W.Charge);
    double EyeH => Num.Lerp(S.Rig.Eye, S.Rig.CrouchEye, Crouch);
    public Vec3 Eye { get { if (Person != null) return Person.Eye(Yaw); var r = Basis.Euler(Yaw).R; return Foot + rideOff + new Vec3(0, EyeH + jumpY, 0) + r * (Lean * 0.48); } }
    Vec3 EyeAt(double t) { double k = t / Dt; long i = (long)Math.Floor(k); if (i >= tick) return eyeHist[tick & (Hist - 1)]; if (i < 0 || i <= tick - Hist + 1) return eyeHist[(tick + 1) & (Hist - 1)]; return Vec3.Lerp(eyeHist[i & (Hist - 1)], eyeHist[(i + 1) & (Hist - 1)], k - i); }
    /// <summary>Eye position for drawing at time t, interpolated between fixed steps.</summary>
    public Vec3 EyeFor(double t) => EyeAt(t);
    public Vec3 CameraFor(double t) => Shoulder(EyeAt(t));
    Vec3 Shoulder(Vec3 eye)
    {
        if (S.Rig.Shoulder is not { } o) return eye; var b = Basis.Euler(Yaw + PunchY, Pitch + PunchP); double side = S.Mirror ? -o[0] : o[0]; var want = b.R * side + Vec3.Up * o[1] - b.F * o[2]; var len = want.Length; var d = want.Normalised;
        // Pull the camera in when geometry sits behind the player.
        double hit = BlockDist(eye, d, T, len + 0.15); return eye + d * Math.Min(len, Math.Max(0.1, hit - 0.15));
    }
    public double ZoomNow => 1 + (W.Zoom - 1) * Ads;
    (double Y, double P) SwayAt(double t)
    {
        var w = W; double k = Crouch > 0.5 ? 0.5 : 1; double y = 0, p = 0;
        if (w.Sway > 0) { y += w.Sway * k * (Math.Sin(t * 1.7) + 0.5 * Math.Sin(t * 3.1 + 1)); p += w.Sway * k * (Math.Sin(t * 2.3 + 2) * 0.8); }
        if (w.Breath > 0) p += w.Breath * k * Math.Sin(t * 2 * Math.PI / 3.6); return (y, p);
    }
    /// <summary>Direction the camera points, including recoil and sway.</summary>
    public (double Yaw, double Pitch) ViewAt(double t) { var s = SwayAt(t); return (Yaw + PunchY + s.Y, Pitch + PunchP + s.P); }
    /// <summary>Direction shots travel before spread. Differs from the view only for weapons with a lagging marker.</summary>
    public (double Yaw, double Pitch) AimAt(double t) { var v = ViewAt(t); return W.Lag > 0 ? (v.Yaw - Yaw + lagYaw, v.Pitch - Pitch + lagPitch) : v; }
    public double SpreadNow { get { var w = W; double sp = w.Spread + bloom; double v = Math.Sqrt(vel.X * vel.X + vel.Z * vel.Z) / Math.Max(0.1, S.Rig.Speed); sp += w.MoveSpread * Num.Clamp01((v - 0.12) / 0.6); if (jumpY > 0.02) sp += w.AirSpread; sp += w.HipSpread * (1 - Ads); return Crouch > 0.5 ? sp * 0.75 : sp; } }
    public double SpeedNow => Math.Sqrt(vel.X * vel.X + vel.Z * vel.Z);

    public Vec3 TargetPos(int i, double t)
    {
        var st = Targets[i]; var s = st.S;
        if (s.Parent >= 0) { var pp = TargetPos(s.Parent, t); double a = s.Spin * (t - T0) * Ang.D2R, c = Math.Cos(a), n = Math.Sin(a); var off = new Vec3(s.Offset.X * c - s.Offset.Y * n, s.Offset.X * n + s.Offset.Y * c, s.Offset.Z); return pp + FaceBasis(pp).ToWorld(off); }
        return s.Path.At(Math.Max(0, t - (double.IsFinite(st.ActiveAt) ? st.ActiveAt : T0)));
    }
    Basis FaceBasis(Vec3 p) => Basis.Euler(FaceYaw(p));
    public double FaceYaw(Vec3 p) => Ang.YawOf(p - (O?.Home ?? S.StartPos));
    double TargetHit(int i, Vec3 o, Vec3 d, double t)
    {
        var s = Targets[i].S; var p = TargetPos(i, t);
        return s.Shape switch { Shape.Plate => Ray.Box(o, d, p, new(s.A, s.B, 0.04), FaceBasis(p)), Shape.Orb => Ray.Sphere(o, d, p, s.A), _ => Ray.Capsule(o, d, p, s.B, s.A) };
    }
    public double BlockDist(Vec3 o, Vec3 d, double t, double max = 1e9)
    {
        var op = O; if (op == null) return double.PositiveInfinity; double best = double.PositiveInfinity;
        foreach (var b in op.Arena) { var h = b.Hit(o, d, t); if (h < best) best = h; }
        double lt = LocalT(t); foreach (var b in op.Props) { var h = b.Hit(o, d, lt); if (h < best) best = h; }
        if (op.Env != null) best = Math.Min(best, op.Env.Cast(o, d, Math.Min(Math.Min(best, max), 600))); return best;
    }
    /// <summary>True when the weapon sits apart from the camera and something stands between it and the point aimed at.</summary>
    public bool MuzzleBlocked(Vec3 eye, double yaw, double pitch, Vec3 at, double t)
    {
        if (S.Rig.Muzzle is not { } mz) return false; var b = Basis.Euler(yaw, pitch); var m = eye + b.R * (S.Mirror ? -mz[0] : mz[0]) + Vec3.Up * mz[1] + b.F * mz[2]; var to = at - m; double len = to.Length; return BlockDist(m, to * (1 / len), t) < len - 0.08;
    }
    static readonly (double, double)[] samples = { (0, 0), (0.8, 0.8), (-0.8, 0.8), (0.8, -0.8), (-0.8, -0.8), (0, 0.85), (0, -0.85), (0.85, 0), (-0.85, 0) };
    /// <summary>True when any part of the target can be seen from the eye. For offset cameras the camera decides.</summary>
    public bool CanSee(int i, Vec3 eye, double t)
    {
        var s = Targets[i].S; var p = TargetPos(i, t); var f = (p - eye).Normalised; var r = Vec3.Up.Cross(f).Normalised; var u = f.Cross(r); double hx = s.A, hy = s.Shape == Shape.Orb ? s.A : s.Shape == Shape.Plate ? s.B : s.B + s.A;
        foreach (var (a, b) in samples) { double q = s.Shape == Shape.Orb && a != 0 && b != 0 ? 0.7 : 1; var v = p + r * (a * hx * q) + u * (b * hy * q) - eye; double len = v.Length; if (BlockDist(eye, v * (1 / len), t, len) >= len - 0.05) return true; }
        return false;
    }
    /// <summary>The part of a target with a clear line from the eye, preferring its centre. Null when fully hidden.</summary>
    public Vec3? ClearPoint(int i, Vec3 eye, double t)
    {
        var s = Targets[i].S; var p = TargetPos(i, t); var f = (p - eye).Normalised; var r = Vec3.Up.Cross(f).Normalised; var u = f.Cross(r); double hx = s.A, hy = s.Shape == Shape.Orb ? s.A : s.Shape == Shape.Plate ? s.B : s.B + s.A;
        foreach (var (a, b) in samples) { double q = s.Shape == Shape.Orb && a != 0 && b != 0 ? 0.7 : 1, m = 0.75; var w = p + r * (a * hx * q * m) + u * (b * hy * q * m); var v = w - eye; double len = v.Length; if (BlockDist(eye, v * (1 / len), t, len) >= len - 0.05) return w; }
        return null;
    }
    bool InFrame(Vec3 p, Vec3 cam) { var v = ViewAt(T); var l = Basis.Euler(v.Yaw, v.Pitch).ToLocal(p - cam); if (l.Z <= 0.05) return false; double z = ZoomNow; return Math.Abs(l.X / l.Z) < Math.Tan(A.HFov / 2 * Ang.D2R) / z && Math.Abs(l.Y / l.Z) < Math.Tan(A.VFov / 2 * Ang.D2R) / z; }

    // ---- Opportunity flow ----
    void NextOpp()
    {
        Opp++; Projs.Clear(); if (Opp >= S.Opps.Length) { Phase = Phase.Done; Cur = null; Targets = Array.Empty<TargetState>(); Fx.Add(new(FxKind.Finish, T, -1, Vec3.Zero)); return; }
        var o = S.Opps[Opp]; phaseAt = T; gateHeld = 0; cueAt = double.PositiveInfinity; cued = swapped = shoved = false; lastValidTarget = -1; handoffAt = double.NaN;
        if (Person != null && o.Env != null) Person.E = o.Env; Targets = new TargetState[o.Targets.Length]; for (int i = 0; i < Targets.Length; i++) Targets[i] = new() { S = o.Targets[i], Role = o.Targets[i].Role };
        Cur = new() { Index = Opp, Wave = o.Wave, Mirrored = o.Mirrored, Tag = o.Tag, NoShoot = o.NoShoot, Window = o.Window, Start = T, Need = o.Targets.Where(t => t.ValidEver).Sum(t => t.Hp) };
        errSum = errDegSum = turnErrSum = 0; errN = turnErrN = 0; trYaw.Clear(); trPitch.Clear(); trTY.Clear(); trTP.Clear(); seenIdx = -1;
        if (o.Start is { } st) { Yaw = st.Yaw; Pitch = st.Pitch; lagYaw = Yaw; lagPitch = Pitch; Foot = new(st.X, Person != null ? o.StartY : Foot.Y, st.Z); vel = Vec3.Zero; if (Person != null) { Person.Foot = Foot; Person.Vel = Vec3.Zero; Person.Lift = 0; Person.Ground = true; Array.Fill(eyeHist, Eye); } Kick.Clear(); }
        if (S.Def.Weapons.Count > 1 && Weapon != 0) SetWeapon(0);
        // Every round starts with a loaded weapon that is ready to fire, however late the last round ended.
        Ammo = W.Mag; reloadEnd = -1; burstLeft = 0; nextShot = Math.Min(nextShot, T); Phase = o.Gate != null ? Phase.Gate : Phase.Delay;
    }
    void SetWeapon(int i) { Weapon = Math.Clamp(i, 0, S.Def.Weapons.Count - 1); Ammo = W.Mag; reloadEnd = -1; chargeAt = double.NaN; burstLeft = 0; bloom = 0; nextShot = T + 0.12; }
    void GoLive()
    {
        var o = O!; Phase = Phase.Live; phaseAt = T0 = T; Cur!.Start = T; trStart = T; Fx.Add(new(FxKind.OppStart, T, -1, Vec3.Zero)); if (o.Cue != null) cueAt = T0 + o.CueAt;
        for (int i = 0; i < Targets.Length; i++) if (Targets[i].S.On == Trigger.Time) Activate(i, T0 + Targets[i].S.At);
        // Where the lowest-numbered required target is, relative to the rig, for left/right and high/low breakdowns.
        int f = Array.FindIndex(o.Targets, t => t.ValidEver); if (f < 0) f = 0;
        if (Targets.Length > 0) { var p = TargetPos(f, T0 + Math.Min(0.2, o.Window / 2)); var d = p - Eye; Cur.SideX = Ang.Wrap(Ang.YawOf(d) - (o.Gate?.Yaw ?? o.RigYaw)); Cur.SideY = Ang.PitchOf(d) - (o.Gate?.Pitch ?? S.Rig.Pitch); }
    }
    void Activate(int i, double at) { var t = Targets[i]; if (double.IsFinite(t.ActiveAt)) return; t.ActiveAt = at; t.GoneAt = at + t.S.Stay; if (t.Valid) t.ValidAt = at; }
    void Fire(Trigger k, int idx, int count, double t)
    {
        for (int i = 0; i < Targets.Length; i++) { var s = Targets[i].S; if (s.On != k || double.IsFinite(Targets[i].ActiveAt)) continue; if (k is Trigger.Hit or Trigger.Hp && s.OnIndex != idx) continue; if (k == Trigger.Hp && count < s.OnCount) continue; Activate(i, t + s.At); }
    }
    void EndOpp(double t, bool timeout)
    {
        var r = Cur!; r.End = t; r.TimedOut = timeout && !r.NoShoot; r.ErrRadii = errN > 0 ? errSum / errN : double.NaN; r.ErrDeg = errN > 0 ? errDegSum / errN : double.NaN; r.TurnErrRadii = turnErrN > 0 ? turnErrSum / turnErrN : double.NaN;
        Flick(r); Scoring.Finish(r, S.Def.Task); Results.Add(r); Fx.Add(new(r.NoShoot ? FxKind.Clear : r.Success ? FxKind.Clear : FxKind.Timeout, t, -1, Vec3.Zero)); Phase = Phase.Gap; phaseAt = t;
    }

    /// <summary>Split the view trace after first visibility into submovements by angular speed.</summary>
    void Flick(OppResult r)
    {
        if (double.IsNaN(r.InitH)) return; int s = (int)Math.Round((firstSeen - trStart) / Dt), n = trYaw.Count; if (s < 0 || s >= n - 20) return;
        double need = Math.Sqrt(r.InitH * r.InitH + r.InitV * r.InitV); if (need < 0.8) return; double y0 = trYaw[s], p0 = trPitch[s]; double cos = Math.Cos(p0 * Ang.D2R);
        // Speed over 10 ms windows, smoothed enough for low polling rates.
        const int w = 6; double Sp(int i) { int a = Math.Max(s, i - w), b = Math.Min(n - 1, i + w); double dy = (trYaw[b] - trYaw[a]) * cos, dp = trPitch[b] - trPitch[a]; return Math.Sqrt(dy * dy + dp * dp) / ((b - a) * Dt + 1e-9); }
        int limit = double.IsNaN(r.FirstHit) ? n : Math.Min(n, s + (int)(r.FirstHit / Dt) + 2); double peak = 0; int i = s; bool moving = false; int end = -1, subs = 0, from = s; double onset = Math.Max(8, need * 0.8);
        for (; i < limit; i++)
        {
            double v = Sp(i); if (!moving && v > onset) { moving = true; peak = v; from = i; subs++; if (subs == 1) r.React = (i - s) * Dt; }
            else if (moving) { peak = Math.Max(peak, v); if (v < peak * 0.18 || v < 4)
                {
                    moving = false; peak = 0; double gy = (trYaw[i] - trYaw[from]) * cos, gp = trPitch[i] - trPitch[from];
                    // Hand tremor can be quick but goes nowhere. It is neither the first movement nor a correction.
                    if (Math.Sqrt(gy * gy + gp * gp) < (end < 0 ? Math.Max(0.4, need * 0.12) : 0.15)) { subs--; if (subs == 0) r.React = double.NaN; continue; }
                    if (end < 0) end = i; onset = 6;
                }
            }
        }
        // When the target travels to a waiting crosshair, holding still is right and there is no flick to judge.
        for (int j = s; j < limit; j++) { double gx = Ang.Wrap(trTY[j] - y0) * cos, gz = trTP[j] - p0; if (Math.Sqrt(gx * gx + gz * gz) < 0.5 * need) return; }
        if (subs == 0) return; if (end < 0) end = limit - 1; double mx = (trYaw[end] - y0) * cos, my = trPitch[end] - p0; // Judge the movement against where the target was when the movement ended, not where it first appeared.
        double tx = Ang.Wrap(trTY[end] - y0) * cos, ty = trTP[end] - p0, dist = Math.Sqrt(tx * tx + ty * ty); if (!(dist >= 0.8)) return; r.FlickRatio = (mx * tx + my * ty) / (dist * dist); double ex = tx - mx, ey = ty - my; r.EndErr = Math.Sqrt(ex * ex + ey * ey); r.Corrections = Math.Max(0, subs - 1);
    }
    double firstSeen;

    /// <summary>The target the player should be on: valid, alive, first in the required order, then nearest the crosshair.</summary>
    public int Wanted(double t)
    {
        int best = -1; double bs = double.PositiveInfinity; var ord = S.Def.Task.Order; var e = Eye; var v = Ang.Dir(Yaw + PunchY, Pitch + PunchP);
        for (int i = 0; i < Targets.Length; i++)
        {
            var q = Targets[i]; if (!q.Alive(t) || !q.Valid || q.S.Extra) continue; double key = ord == "listed" ? i * 1000 : ord == "prio" ? q.S.Prio * 1000 : q.Role == Role.Marked ? 0 : 1000; key += Ang.Between(v, TargetPos(i, t) - e); if (key < bs) { bs = key; best = i; }
        }
        return best;
    }
    /// <summary>Nobody can react to a new target at once. For this long after one appears mid-round, hits on the previous target still count.</summary>
    public const double OrderGrace = 0.35;
    bool InOrder(int i, double t) { var ord = S.Def.Task.Order; if (ord == "any") return true; for (int j = 0; j < Targets.Length; j++) { if (j == i || !Targets[j].Alive(t) || !Targets[j].Valid || Targets[j].S.Extra || Targets[j].ValidAt > T0 + 0.05 && t - Targets[j].ValidAt < OrderGrace) continue; if (ord == "listed" ? j < i : Targets[j].S.Prio < Targets[i].S.Prio) return false; } return true; }

    // ---- Input ----
    public void Push(in InEvent e) => queue.Enqueue(e);
    /// <summary>Run up to the given time, applying queued events that fall before it.</summary>
    public void Advance(double to)
    {
        while (Phase != Phase.Done)
        {
            double next = (tick + 1) * Dt; bool wholeTick = next <= to + 1e-12; double lim = wholeTick ? next : to;
            while (queue.Count > 0 && queue.Peek().T <= lim) { Apply(queue.Dequeue()); if (Phase == Phase.Done) return; }
            if (!wholeTick) { break; }
            Tick(next);
        }
    }
    void Apply(in InEvent e)
    {
        double t = e.T; if (t < T - 1e-9) { LateEvents++; t = T; }
        switch (e.K)
        {
            case InKind.Move: { var (h, v) = Gains(); Turn((A.InvertX ? -e.A : e.A) * h, (A.InvertY ? e.B : -e.B) * v); break; }
            case InKind.Down: { var b = (Btn)(int)e.A; held[(int)b] = true; if (b == Btn.Fire) Trigger_(t); else if (b == Btn.Reload && W.Mag > 0 && Ammo < W.Mag && !Reloading) StartReload(t); else if (b == Btn.Jump && S.Rig.Jump && jumpY <= 0 && Person == null) jumpV = 4.4; else if (b == Btn.ZeroUp && W.Zero != null) ZeroIndex = Math.Min(ZeroIndex + 1, W.Zero.Length - 1); else if (b == Btn.ZeroDown && W.Zero != null) ZeroIndex = Math.Max(0, ZeroIndex - 1); break; }
            case InKind.Up: { var b = (Btn)(int)e.A; held[(int)b] = false; if (b == Btn.Fire) { fireLatch = false; chargeAt = double.NaN; } break; }
            case InKind.Frame: shownPose = e.P; shownAt = t; foreach (var q in Targets) if (double.IsInfinity(q.FirstShown) && q.FirstOnScreen <= e.P) q.FirstShown = t; break;
            case InKind.StickLook: stickX = e.A; stickY = e.B; break;
            case InKind.StickMove: moveX = e.A; moveY = e.B; break;
            case InKind.Interrupt: if (Cur != null && Phase is Phase.Live or Phase.Delay) Cur!.Invalid = e.A > 0 ? "Paused" : "Window lost focus"; Array.Clear(held); stickX = stickY = moveX = moveY = 0; chargeAt = double.NaN; break;
            case InKind.Stall: if (Cur != null && Phase == Phase.Live) Cur!.Invalid ??= "Frame stall"; break;
        }
    }
    (double H, double V) Gains() { if (Ads <= 0) return (A.GainH, A.GainV); var (rh, rv) = A.SightRatio(W.Zoom); return (A.GainH * Num.Lerp(1, rh, Ads), A.GainV * Num.Lerp(1, rv, Ads)); }
    void Turn(double dy, double dp) { if (W.Recoil != null) { dy = Kick.Pull(ref Kick.Yaw, dy); dp = Kick.Pull(ref Kick.Pitch, dp); } Yaw += dy; Pitch = Math.Clamp(Pitch + dp, -89, 89); }

    // ---- Weapons ----
    void StartReload(double t) { reloadEnd = t + W.Reload; Fx.Add(new(FxKind.Reload, t, -1, Vec3.Zero)); }
    void Trigger_(double t)
    {
        fireLatch = true; var w = W; if (t < reloadEnd) { Fx.Add(new(FxKind.DryFire, t, -1, Vec3.Zero)); return; }
        if (w.Mode == "charge") { chargeAt = Math.Max(t, nextShot); return; }
        if (t < nextShot) return;
        if (w.Mode == "burst") { burstLeft = w.Burst; }
        ShootAt(t);
    }
    void ShootAt(double t)
    {
        var w = W; if (w.Mag > 0 && Ammo <= 0) { if (reloadEnd < t) StartReload(t); burstLeft = 0; return; }
        if (w.Mag > 0) Ammo--; double step = 60 / Math.Max(1, w.Rpm); if (w.Mode == "burst") { burstLeft--; nextShot = burstLeft > 0 ? t + step : t + w.BurstGap; } else nextShot = t + step;
        if (t - lastShot > 0.4) patternNo = 0; lastShot = t; double poseT = double.IsNaN(shownPose) || W.Mode is "auto" or "beam" && t - shownAt > 0.05 ? t : Math.Min(shownPose, t); if (Phase == Phase.Live && poseT < T0) poseT = T0;
        var (ay, ap) = AimAt(t); var cam = Shoulder(EyeAt(poseT)); int hitIdx = -1; Fx.Add(new(FxKind.Shot, t, -1, cam)); Fire(Trigger.Fire, 0, 0, t);
        bool counted = Phase is Phase.Live or Phase.Delay; if (counted) { Cur!.Shots++; }
        int first = Shots.Count; bool any = false;
        for (int p = 0; p < Math.Max(1, w.Pellets); p++)
        {
            double sp = SpreadNow, rr = sp * Math.Sqrt(shotRng.Unit()), th = shotRng.Unit() * 2 * Math.PI; double y = ay + rr * Math.Cos(th) / Math.Max(0.2, Math.Cos(ap * Ang.D2R)), pi = ap + rr * Math.Sin(th);
            if (w.Speed > 0)
            {
                double up = 0; if (w.Zero != null && w.Drop > 0) { double z = w.Zero[Math.Min(ZeroIndex, w.Zero.Length - 1)]; up = Math.Asin(Math.Clamp(w.Drop * z / (w.Speed * w.Speed), -1, 1)) / 2 * Ang.R2D; }
                if (p == 0) Record(t, poseT, ay, ap, -1); Projs.Add(new() { P = cam, V = Ang.Dir(y, pi + up) * w.Speed, Born = t, ShotIndex = first, Live = true }); continue;
            }
            var d = Ang.Dir(y, pi); double wall = BlockDist(cam, d, poseT), best = wall; int idx = -1; double thr = double.PositiveInfinity;
            for (int i = 0; i < Targets.Length; i++) { if (Phase != Phase.Live || !Targets[i].Alive(poseT)) continue; var h = TargetHit(i, cam, d, poseT); if (h < thr && double.IsFinite(h)) thr = h; if (h < best || h == best && idx >= 0 && Targets[i].S.Parent == idx) { best = h; idx = i; } }
            idx = PreferCore(idx, cam, d, poseT, wall); var at = cam + d * Math.Min(best, 80); bool muzzle = false;
            if (idx >= 0 && MuzzleBlocked(EyeAt(poseT), ay, ap, at, poseT)) { muzzle = true; idx = -1; }
            if (p == 0) Record(t, poseT, y, pi, idx); var sh = Shots[first]; if (idx < 0 && (muzzle || double.IsFinite(thr))) { sh.Blocked = true; Shots[first] = sh; }
            if (idx >= 0) { if (hitIdx < 0) hitIdx = idx; bool ok = OnHit(idx, t, at, first, (at - cam).Length, p > 0); any |= ok; } else if (p == 0) Fx.Add(new(muzzle || sh.Blocked ? FxKind.Blocked : FxKind.MissWorld, t, -1, at));
            if (Phase != Phase.Live && p > 0) break;
        }
        if (counted && Phase != Phase.Delay && Cur != null && w.Speed <= 0 && !any) MissShot(first);
        if (counted && Phase == Phase.Delay) { Cur!.Early++; var s = Shots[first]; s.Early = true; Shots[first] = s; }
        if (w.Recoil is { } rc) Kick.Shot(rc, t, Pitch + PunchP, kickRng); var k = w.Kick; if (k[0] != 0 || k[1] != 0) { PunchP += k[0]; PunchY += k[1] * Math.Sin(patternNo * 0.83 + (S.Seed % 7) * 0.4) * (0.6 + 0.4 * Math.Cos(patternNo * 0.31)); }
        patternNo++; bloom = Math.Min(bloom + w.Bloom, w.Bloom * 6); if (w.Mag > 0 && Ammo == 0 && reloadEnd < t) StartReload(t);
        if (Phase == Phase.Live) CheckDone(t);
    }
    int PreferCore(int idx, Vec3 cam, Vec3 d, double t, double wall)
    {
        // An attached weak point wins over the body it sits on when the ray passes through both.
        for (int i = 0; i < Targets.Length && Phase == Phase.Live; i++) { if (Targets[i].S.Parent < 0 || !Targets[i].Alive(t)) continue; double h = TargetHit(i, cam, d, t); if (h < wall && (idx < 0 || idx == Targets[i].S.Parent || h < TargetHit(idx, cam, d, t))) return i; }
        return idx;
    }
    void Record(double t, double poseT, double y, double p, int idx)
    {
        var s = new Shot { T = t, PoseT = poseT, Yaw = (float)y, Pitch = (float)p, Target = idx, Opp = Opp, ErrH = float.NaN, ErrV = float.NaN, ErrRadii = float.NaN };
        int w = Phase == Phase.Live ? Wanted(poseT) : -1; if (w >= 0) { var cam = Shoulder(EyeAt(poseT)); var pos = TargetPos(w, poseT); var (h, v) = Ang.Offset(y, p, pos - cam); double r = Math.Atan(Targets[w].S.Radius / (pos - cam).Length) * Ang.R2D; s.ErrH = (float)-h; s.ErrV = (float)-v; s.ErrRadii = (float)(Math.Sqrt(h * h + v * v) / r); s.SinceVisible = t - Targets[w].FirstOnScreen; }
        Shots.Add(s); if (Phase == Phase.Live && !Cur!.Fired) { Cur.Fired = true; if (w >= 0) { Cur.MissH = s.ErrH; Cur.MissV = s.ErrV; } }
    }
    void MissShot(int i) { var s = Shots[i]; Cur!.Misses++; if (s.Blocked) Cur.Blocked++; }
    /// <summary>Apply one hit. Returns true when it advanced the objective.</summary>
    bool OnHit(int i, double t, Vec3 at, int shot, double dist, bool extraPellet)
    {
        var q = Targets[i]; var s = Shots[shot]; s.Target = i; var task = S.Def.Task;
        if (!q.Valid)
        {
            s.Wrong = true; if (q.Role is Role.Protected or Role.Unknown) { s.NoShoot = true; if (!extraPellet) Cur!.NoShootHits++; } if (!extraPellet) Cur!.Wrong++; Shots[shot] = s; Fx.Add(new(FxKind.WrongHit, t, i, at)); return false;
        }
        if (q.S.Band is { } bd && (dist < bd[0] || dist > bd[1])) { s.OutOfBand = true; Shots[shot] = s; Fx.Add(new(FxKind.Blocked, t, i, at)); return false; }
        if (task.NeedAds && Ads < 0.9) { Shots[shot] = s; Fx.Add(new(FxKind.Blocked, t, i, at)); return false; }
        if (!InOrder(i, t)) { s.Wrong = true; if (!extraPellet) Cur!.Wrong++; Shots[shot] = s; Fx.Add(new(FxKind.WrongHit, t, i, at)); return false; }
        s.Valid = true; Shots[shot] = s; q.Hits++; Cur!.Hits++; TotalHits++; if (Cur.Hits == 1) { Cur.FirstHit = t - Since(q); Cur.FirstShotHit = Cur.Shots == 1; }
        Fx.Add(new(q.S.Parent >= 0 ? FxKind.CoreHit : FxKind.Hit, t, i, at)); Fire(Trigger.Hp, i, q.Hits, t);
        if (q.Hits >= q.S.Hp) { q.DoneAt = t; Fx.Add(new(FxKind.Done, t, i, at)); if (!double.IsNaN(handoffAt)) Cur.Switches.Add(Math.Max(0, t - Math.Max(handoffAt, q.ValidAt))); handoffAt = t; Fire(Trigger.Hit, i, 0, t); }
        return true;
    }
    double Since(TargetState q) { double b = FramesSeen && double.IsFinite(q.FirstShown) ? q.FirstShown : double.IsFinite(q.FirstOnScreen) ? q.FirstOnScreen : T0; return double.IsFinite(q.ValidAt) ? Math.Max(b, q.ValidAt) : b; }
    void CheckDone(double t)
    {
        if (S.Def.Task.Mode == "track" || Cur!.NoShoot) return;
        for (int i = 0; i < Targets.Length; i++) { var q = Targets[i]; if (q.S.ValidEver && double.IsInfinity(q.DoneAt)) return; }
        Cur.Success = true; Cur.ClearTime = t - T0; EndOpp(t, false);
    }

    // ---- Fixed step ----
    void Tick(double t)
    {
        double prev = T; T = t; tick++; var w = W; var rig = S.Rig;
        // Stick look.
        if (stickX != 0 || stickY != 0) { double m = Math.Sqrt(stickX * stickX + stickY * stickY), k = Num.Clamp01((m - A.StickDead) / Math.Max(0.01, A.StickOuter - A.StickDead)); if (k > 0) { k = Math.Pow(k, A.StickCurve) / m; var z = Ads > 0 ? 1 + (1 / W.Zoom - 1) * Ads : 1; Turn((A.InvertX ? -1 : 1) * stickX * k * A.StickYaw * z * Dt, (A.InvertY ? -1 : 1) * stickY * k * A.StickPitch * z * Dt); } }
        // Stance and movement.
        double Toward(double v, double to, double rate) => v < to ? Math.Min(to, v + rate * Dt) : Math.Max(to, v - rate * Dt);
        Crouch = Toward(Crouch, rig.Crouch && held[(int)Btn.Crouch] ? 1 : 0, 5); Lean = Toward(Lean, rig.Lean ? (held[(int)Btn.LeanRight] ? 1 : 0) - (held[(int)Btn.LeanLeft] ? 1 : 0) : 0, 5);
        Ads = Toward(Ads, w.Ads && held[(int)Btn.Ads] && !Reloading ? 1 : 0, 1 / Math.Max(0.02, w.AdsTime));
        if (Person != null) { Walk(t); goto moved; }
        if (jumpV != 0 || jumpY > 0) { jumpV -= 12 * Dt; jumpY += jumpV * Dt; if (jumpY <= 0) { jumpY = 0; jumpV = 0; } }
        if (rig.K == "walk")
        {
            double f = Math.Clamp((held[(int)Btn.Forward] ? 1 : 0) - (held[(int)Btn.Back] ? 1 : 0) + moveY, -1, 1), sx = Math.Clamp((held[(int)Btn.Right] ? 1 : 0) - (held[(int)Btn.Left] ? 1 : 0) + moveX, -1, 1); var b = Basis.Euler(Yaw); var wish = b.F * f + b.R * sx; if (wish.Length > 1) wish = wish.Normalised; wish *= rig.Speed * (Crouch > 0.5 ? 0.45 : 1) * (Ads > 0.5 ? 0.7 : 1);
            var dv = wish - vel; double step = (wish.Length > 0.1 ? rig.Accel : rig.Stop) * Dt; vel = dv.Length <= step ? wish : vel + dv.Normalised * step; var nf = Foot + vel * Dt; Collide(ref nf, t); var bd = rig.Bounds; double x0 = S.Mirror ? -bd[1] : bd[0], x1 = S.Mirror ? -bd[0] : bd[1]; Foot = new(Math.Clamp(nf.X, x0, x1), Foot.Y, Math.Clamp(nf.Z, bd[2], bd[3]));
        }
        else if (rig.K == "stand") Bumping = false;
        var wantRide = S.Ride?.At(t) ?? Vec3.Zero; var o = O!; if (o.Ride != null && Phase == Phase.Live) rideOff = wantRide + o.Ride.At(t - T0); else if (o.Ride != null || (rideOff - wantRide).Length > 1e-6) rideOff = Vec3.Lerp(rideOff, wantRide, S.Ride != null && (rideOff - wantRide).Length < 0.05 ? 1 : 0.02); else rideOff = wantRide;
        moved:
        // Weapon recovery and automatic fire.
        double rec = Math.Exp(-w.KickBack * Dt); if (w.Recoil is { } rc) Kick.Settle(rc, t, Dt); else if (t - lastShot > 0.06) { PunchP *= rec; PunchY *= rec; } if (bloom > 0) bloom = Math.Max(0, bloom - w.Bloom * 6 / Math.Max(0.05, w.Settle) * Dt);
        if (w.Lag > 0) { double k = 1 - Math.Exp(-Dt * 3 / w.Lag); lagYaw += (Yaw - lagYaw) * k; lagPitch += (Pitch - lagPitch) * k; } else { lagYaw = Yaw; lagPitch = Pitch; }
        if (reloadEnd > 0 && t >= reloadEnd) { reloadEnd = -1; Ammo = w.Mag; }
        eyeHist[tick & (Hist - 1)] = Eye;
        if (!Reloading) { if (burstLeft > 0 && w.Mode == "burst") { while (burstLeft > 0 && nextShot <= t && Phase != Phase.Done) ShootAt(Math.Max(prev, nextShot)); } else if (fireLatch && w.Mode is "auto" or "beam") { if (fireLatch) while (nextShot <= t && fireLatch && !Reloading && Phase != Phase.Done) ShootAt(Math.Max(prev, nextShot)); } else if (!double.IsNaN(chargeAt) && t - chargeAt >= w.Charge) { double ts = chargeAt + w.Charge; chargeAt = double.NaN; ShootAt(ts); } }
        if (Phase == Phase.Done) return;
        MoveProjectiles(t); Flow(t); OnTick?.Invoke(this);
    }
    void Walk(double t)
    {
        var p = Person!; var rig = S.Rig; bool walk = rig.K == "walk"; double On(Btn b) => held[(int)b] ? 1 : 0; wish = new() { Yaw = Yaw, Forward = walk ? Math.Clamp(On(Btn.Forward) - On(Btn.Back) + moveY, -1, 1) : 0, Right = walk ? Math.Clamp(On(Btn.Right) - On(Btn.Left) + moveX, -1, 1) : 0, Walk = held[(int)Btn.Walk], Sprint = held[(int)Btn.Sprint], Crouch = rig.Crouch && held[(int)Btn.Crouch], Jump = rig.Jump && held[(int)Btn.Jump], Aim = Ads > .5, Lean = rig.Lean ? On(Btn.LeanRight) - On(Btn.LeanLeft) : 0 };
        var was = p.Foot; p.Step(Dt, wish); if (walk && rig.Roam > 0 && O?.Home is { } h) { var d = new Vec3(p.Foot.X - h.X, 0, p.Foot.Z - h.Z); if (d.Length > rig.Roam && d.Length > new Vec3(was.X - h.X, 0, was.Z - h.Z).Length) { p.Foot = was; p.Vel = Vec3.Zero; } }
        Foot = p.Foot; vel = p.Vel; Crouch = p.Crouch; Lean = p.Lean; jumpY = p.Ground ? 0 : .5; Bumping = false;
    }
    void Collide(ref Vec3 p, double t)
    {
        var o = O!; const double r = 0.3; double top = S.Rig.Eye, now = LocalT(t); bool bump = false; var foot = p + rideOff;
        for (int set = 0; set < 2; set++) foreach (var b in set == 0 ? o.Arena : o.Props)
            {
                if (b.Ghost && !b.Hazard) continue; var c = b.Pos(set == 0 ? t : now); if (c.Y - b.Half.Y > foot.Y + top || c.Y + b.Half.Y < foot.Y + 0.25) continue; var l = b.B.ToLocal(new Vec3(foot.X, c.Y, foot.Z) - c); double px = b.Half.X + r - Math.Abs(l.X), pz = b.Half.Z + r - Math.Abs(l.Z); if (px <= 0 || pz <= 0) continue;
                if (b.Hazard) { bump = true; continue; }
                var push = px < pz ? b.B.R * (Math.Sign(l.X) * px) : b.B.F * (Math.Sign(l.Z) * pz); p += new Vec3(push.X, 0, push.Z); foot = p + rideOff;
            }
        if (bump && !Bumping && Phase == Phase.Live) { Cur!.Bumps++; Fx.Add(new(FxKind.Bump, t, -1, p)); } Bumping = bump;
    }
    void MoveProjectiles(double t)
    {
        for (int n = Projs.Count - 1; n >= 0; n--)
        {
            var p = Projs[n]; var w = W; var from = p.P; p.V += Vec3.Up * (-w.Drop * Dt); var to = from + p.V * Dt; var seg = to - from; double len = seg.Length; var d = seg * (1 / Math.Max(1e-9, len)); double wall = BlockDist(from, d, t), best = Math.Min(wall, len); int idx = -1;
            for (int i = 0; i < Targets.Length && Phase == Phase.Live; i++) { if (!Targets[i].Alive(t)) continue; var h = TargetHit(i, from, d, t); if (h <= best) { best = h; idx = i; } }
            if (idx >= 0) idx = PreferCore(idx, from, d, t, wall); bool end = idx >= 0 || wall <= len || from.Y <= 0 && p.V.Y < 0 || t - p.Born > 4; p.P = to; Projs[n] = p; if (!end) continue; Projs.RemoveAt(n);
            var at = from + d * best; bool ok = false; if (idx >= 0) ok = OnHit(idx, t, at, p.ShotIndex, (at - Eye).Length, false);
            else if (w.Splash > 0) { Fx.Add(new(FxKind.Splash, t, -1, at)); for (int i = 0; i < Targets.Length && Phase == Phase.Live; i++) if (Targets[i].Alive(t) && Targets[i].Valid && (TargetPos(i, t) - at).Length < w.Splash + Targets[i].S.Radius) { ok = OnHit(i, t, at, p.ShotIndex, (at - Eye).Length, false); break; } }
            else Fx.Add(new(FxKind.MissWorld, t, -1, at));
            if (!ok && Cur != null && Phase == Phase.Live && Shots[p.ShotIndex].Opp == Opp && !Shots[p.ShotIndex].Early) MissShot(p.ShotIndex); if (Phase == Phase.Live) CheckDone(t); if (Phase != Phase.Live) return;
        }
    }
    void Flow(double t)
    {
        var o = O!; var r = Cur!;
        switch (Phase)
        {
            case Phase.Gate: { var g = o.Gate!.Value; double e = Ang.Between(Ang.Dir(Yaw, Pitch), Ang.Dir(g.Yaw, g.Pitch)); gateHeld = e <= g.R ? gateHeld + Dt : 0; if (gateHeld >= 0.16 || t - phaseAt > 8) { Phase = Phase.Delay; phaseAt = t; Fx.Add(new(FxKind.GateOpen, t, -1, Vec3.Zero)); } break; }
            case Phase.Delay: if (t - phaseAt >= o.Delay) GoLive(); break;
            case Phase.Live: Live(t, o, r); break;
            case Phase.Gap: if (t - phaseAt >= S.Def.Task.Gap) NextOpp(); break;
        }
    }
    void Live(double t, Opportunity o, OppResult r)
    {
        double lt = t - T0; trYaw.Add((float)Yaw); trPitch.Add((float)Pitch); { var td = seenIdx < 0 ? Vec3.Zero : TargetPos(seenIdx, t) - Eye; trTY.Add(seenIdx < 0 ? float.NaN : (float)Ang.YawOf(td)); trTP.Add(seenIdx < 0 ? float.NaN : (float)Ang.PitchOf(td)); }
        // Each moment is marked when it happens. Comparing with the previous step instead can miss one, because the times are rounded.
        if (!shoved && o.Shove is { } sh && lt >= sh[0] - Eps) { shoved = true; Turn(sh[1], sh[2]); }
        if (!swapped && o.Swap is { } sw && lt >= sw[0] - Eps) { swapped = true; SetWeapon((int)sw[1]); Ads = 0; Fx.Add(new(FxKind.Swap, t, -1, Vec3.Zero)); }
        if (!cued && t >= cueAt - Eps) { cued = true; Fx.Add(new(FxKind.Cue, t, o.Cue!.To, Vec3.Zero)); Fire(Trigger.Cue, 0, 0, t); }
        bool look = (tick & 1) == 0; var eye = Shoulder(Eye);
        for (int i = 0; i < Targets.Length; i++)
        {
            var q = Targets[i]; if (!q.Announced && t >= q.ActiveAt) { q.Announced = true; Fx.Add(new(FxKind.Appear, t, i, TargetPos(i, t))); } if (!q.Alive(t)) { q.Clear = q.OnScreen = false; continue; }
            if (t - q.ActiveAt >= q.S.TurnAt && q.Role != q.S.TurnTo) { q.Role = q.S.TurnTo; if (q.Valid) q.ValidAt = t; }
            if (!look && double.IsFinite(q.FirstClear)) continue; bool was = q.Clear; q.Clear = CanSee(i, eye, t); q.OnScreen = q.Clear && InFrame(TargetPos(i, t), eye);
            if (q.Clear && double.IsInfinity(q.FirstClear)) q.FirstClear = t; if (q.Clear && !was) { if (double.IsFinite(q.HiddenSince) && t - q.HiddenSince > 0.06) q.ReappearedAt = t; } if (!q.Clear && was) q.HiddenSince = t;
            if (q.OnScreen && double.IsInfinity(q.FirstOnScreen)) { q.FirstOnScreen = t; if (double.IsNaN(r.InitH) && q.S.ValidEver) { var (h, v) = Ang.Offset(Yaw + PunchY, Pitch + PunchP, TargetPos(i, t) - eye); r.InitH = h; r.InitV = v; firstSeen = t; seenIdx = i; } }
        }
        int wn = Wanted(t); if (S.Def.Task.Mode == "track" && wn >= 0 && wn != lastValidTarget) { if (lastValidTarget >= 0) handoffAt = t; lastValidTarget = wn; }
        if (wn >= 0 && Targets[wn].Clear)
        {
            var q = Targets[wn]; r.VisibleTime += Dt; var p = TargetPos(wn, t); var (vy, vp) = AimAt(t); var d = Ang.Dir(vy, vp); double dist = (p - eye).Length, e = Ang.Between(d, p - eye), rad = Math.Atan(q.S.Radius / dist) * Ang.R2D; double hit = TargetHit(wn, eye, d, t); bool on = double.IsFinite(hit) && BlockDist(eye, d, t) >= hit; if (S.Def.Task.NeedAds && Ads < 0.9) on = false;
            if (on) { r.OnTime += Dt; if (!double.IsNaN(handoffAt) && S.Def.Task.Mode == "track") { r.Switches.Add(t - handoffAt); handoffAt = double.NaN; } if (double.IsFinite(q.ReappearedAt)) { r.Reacquire.Add(t - q.ReappearedAt); q.ReappearedAt = double.PositiveInfinity; } }
            double er = e / rad; errSum += er; errDegSum += e; errN++; double pt = t - q.ActiveAt; var tn = q.S.Path.Turns; for (int i = 0; i < tn.Length; i++) if (pt >= tn[i] && pt < tn[i] + 0.35) { turnErrSum += er; turnErrN++; break; }
        }
        if (lt >= o.Window || AllGone(t)) { bool fail = S.Def.Task.Mode != "track"; if (!fail) { r.Success = r.VisibleTime > 0 && r.OnTime / r.VisibleTime >= 0.5; r.ClearTime = lt; } if (r.NoShoot) r.Success = r.NoShootHits == 0 && r.Wrong == 0 && r.Shots == 0; EndOpp(t, fail); }
    }
    bool AllGone(double t) { if (Cur!.NoShoot) return false; foreach (var q in Targets) if (q.S.ValidEver && double.IsInfinity(q.DoneAt) && !(t >= q.GoneAt) ) return false; return Projs.Count == 0; }
    public bool Finished => Phase == Phase.Done;
}
