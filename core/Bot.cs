namespace Arcminute.Core;

/// <summary>
/// A simulated player that aims with a mouse. Used by tests and tools only. Hand noise grows with hand speed and distance,
/// steady tremor is fixed in mouse counts, and long hand movements take longer, so each bot has a genuine best sensitivity.
/// </summary>
public sealed class Bot
{
    public double React = 0.2, Tremor = 1.6, MoveNoise = 0.075, HandSpeed = 7000, CountNoise = 7, Care = 0.7, TrackLag = 0.085, Expect = 0.85; public bool Spam, Pacifist, Perfect; /// <summary>Turns first and aims down sights near the target, as people do with a magnified sight.</summary>
    public bool Late; public double PollHz = 250;
    readonly Rng r; readonly Sim sim; double next, moveStart, moveDur, planH, planV, sentH, sentV, restUntil, seenAt = -1, fireAt = -1, spamAt, poseUntil; int seen = -1; bool moving, firing; double carryX, carryY; readonly bool[] btn = new bool[16]; (double X, double Z, double Lean, bool Crouch)? goal; readonly List<(double X, double Z)> tried = new(); double fH, fV; readonly Queue<(double T, Vec3 P, Vec3 E)> memory = new(); double hiddenFor;
    public Bot(Sim s, ulong seed) { sim = s; r = new Rng(Rng.Hash(seed, 7)); }

    public static RunSummary Play(Scenario sc, AimSettings a, ulong seed, Action<Bot>? tune = null, Action<Sim>? tick = null, double maxSeconds = 600) => Scoring.Summarise(Run(sc, a, seed, tune, tick, maxSeconds).Results, sc.Def);
    public static Sim Run(Scenario sc, AimSettings a, ulong seed, Action<Bot>? tune = null, Action<Sim>? tick = null, double maxSeconds = 600, List<InEvent>? log = null)
    {
        var s = new Sim(sc, a) { OnTick = tick }; var b = new Bot(s, seed) { Log = log }; tune?.Invoke(b); double t = 0; while (!s.Finished && t < maxSeconds) { t += 1 / b.PollHz; b.Step(t); s.Advance(t); s.Fx.Clear(); } return s;
    }
    public List<InEvent>? Log; /// <summary>Receives events instead of the simulation when a caller owns the event order.</summary>
    public Action<InEvent>? Sink; void Send(InEvent e) { if (Sink != null) { Sink(e); return; } Log?.Add(e); sim.Push(e); }
    void Key(double t, Btn b, bool down) { if (btn[(int)b] == down) return; btn[(int)b] = down; Send(down ? InEvent.Down(t, b) : InEvent.Up(t, b)); }
    void Mouse(double t, double degH, double degV)
    {
        var a = sim.A; double rh = 1, rv = 1; if (sim.Ads > 0) { var q = a.SightRatio(sim.W.Zoom); rh = Num.Lerp(1, q.H, sim.Ads); rv = Num.Lerp(1, q.V, sim.Ads); } carryX += degH / (a.GainH * rh) * (a.InvertX ? -1 : 1); carryY += -degV / (a.GainV * rv) * (a.InvertY ? -1 : 1); double x = Math.Round(carryX), y = Math.Round(carryY); carryX -= x; carryY -= y; if (x != 0 || y != 0) Send(InEvent.Move(t, x, y));
    }
    double Gain => sim.A.GainH * (sim.Ads > 0.5 ? sim.A.SightRatio(sim.W.Zoom).H : 1);

    public void Step(double t)
    {
        if (sim.Finished) return; double dt = t - next; next = t; if (dt > 0.05) dt = 0.004;
        if (Spam) { if (t >= spamAt) { Key(t, Btn.Fire, !btn[0]); spamAt = t + 0.05; } }
        if (!Perfect && r.Unit() < 0.5) Mouse(t, r.Gauss() * Tremor * Gain * 0.5, r.Gauss() * Tremor * Gain * 0.5);
        if (sim.Phase == Phase.Gate && sim.O!.Gate is { } g) { var v = sim.ViewAt(t); Glide(t, dt, Ang.Wrap(g.Yaw - sim.Yaw), g.Pitch - sim.Pitch); ResetOpp(t); if (sim.W.Ads) Key(t, Btn.Ads, true); _ = v; return; }
        if (sim.Phase != Phase.Live) { ResetOpp(t); if (sim.Phase == Phase.Delay && sim.W.Ads) Key(t, Btn.Ads, true); if (sim.Phase == Phase.Delay && sim.O!.Gate == null) { var h = Hold(); Glide(t, dt, h.H, h.V); } return; }
        if (sim.W.Ads) Key(t, Btn.Ads, !Late || Near(t)); else Key(t, Btn.Ads, false);
        int w = sim.Wanted(t); bool vis = w >= 0 && (sim.Targets[w].Clear); Vec3 offs = Vec3.Zero; bool centre = vis; if (vis) { var c0 = sim.TargetPos(w, sim.T); var cp = sim.ClearPoint(w, sim.CameraFor(sim.T), sim.T); if (cp is { } q0) { offs = q0 - c0; centre = offs.Length < 1e-6; } else vis = centre = false; } if (sim.S.Rig.K == "walk" || sim.S.Rig.Lean || sim.S.Rig.Crouch) Position(t, w, centre && InReach(w, sim.Eye, t));
        if (!vis) { hiddenFor += dt; memory.Clear(); Key(t, Btn.Fire, false); firing = false; fireAt = -1; moving = false; if (w != seen) seen = -1; if (hiddenFor > 0.05 && w >= 0) { var p0 = sim.TargetPos(w, t); var e0 = Err(p0, t); if (sim.Targets[w].FirstClear < 1e6) Glide(t, dt, e0.H * 0.5, e0.V * 0.5); } else if (w < 0 && !sim.O!.NoShoot) { var h = Hold(); Glide(t, dt, h.H * 0.3, h.V * 0.3); } return; }
        hiddenFor = 0; if (w != seen) { seen = w; seenAt = Math.Max(sim.T, sim.Targets[w].ValidAt < 1e6 ? sim.Targets[w].ValidAt : t); moving = false; fireAt = -1; memory.Clear(); restUntil = 0; }
        var pos = sim.TargetPos(w, t) + offs; memory.Enqueue((t, pos - offs, sim.Eye)); double react = Perfect ? 0.03 : React; if (t - seenAt < react * (0.85 + 0.3 * Rand(w))) return;
        // The bot sees where the target was a moment ago and extrapolates, as people do.
        double lag = Perfect ? 0 : TrackLag; (double T, Vec3 P, Vec3 E) old = memory.Peek(); while (memory.Count > 1 && memory.Peek().T < t - lag) old = memory.Dequeue(); while (memory.Count > 200) memory.Dequeue(); var velo = memory.Count > 4 ? (pos - offs - old.P) * (1 / Math.Max(0.004, t - old.T)) : Vec3.Zero; var own = memory.Count > 4 ? (sim.Eye - old.E) * (1 / Math.Max(0.004, t - old.T)) : Vec3.Zero; var drift = velo - own; var seenPos = Perfect ? pos : old.P + offs + velo * (lag * 0.8);
        var aim = Lead(seenPos, Perfect ? (sim.TargetPos(w, t + 0.02) - sim.TargetPos(w, t)) * 50 : velo, w); var e = Err(aim, t); double dist = (pos - sim.Eye).Length, rad = Math.Atan(sim.Targets[w].S.Radius / dist) * Ang.R2D, err = Math.Sqrt(e.H * e.H + e.V * e.V); double cos = Math.Max(0.2, Math.Cos(sim.Pitch * Ang.D2R));
        if (Perfect) { Mouse(t, e.H / cos, e.V); var m = MarkerErr(aim, t); Shoot(t, w, Math.Abs(m.H) < rad * 0.6 && Math.Abs(m.V) < rad * 0.6); return; }
        Vec3 Ahead(double s) => Learned(w) ? Lead(seenPos, velo, w, s) - own * s : aim + drift * s; bool chase = sim.S.Def.Task.Mode != "shoot" || drift.Length / dist * Ang.R2D > 6;
        if (!moving && t >= restUntil && err > Math.Max(rad * (chase ? 1.6 : 0.55), Gain * 1.5))
        {
            // One ballistic movement. Duration follows distance over tolerance plus the time the hand needs to travel.
            double counts = err / Gain; moveDur = 0.055 + 0.055 * Math.Log2(1 + err / Math.Max(0.15, rad)) + counts / HandSpeed; moveStart = t; moving = true; sentH = sentV = 0; double sh = MoveNoise * (0.75 + counts / 3500), end = CountNoise * Gain; planH = e.H * (1 + sh * r.Gauss()) + end * r.Gauss() + sh * 0.4 * Math.Abs(e.V) * r.Gauss(); planV = e.V * (1 + sh * r.Gauss()) + end * r.Gauss() + sh * 0.4 * Math.Abs(e.H) * r.Gauss();
            if (chase) { var a2 = Err(Ahead(moveDur), t); planH += a2.H - e.H; planV += a2.V - e.V; }
        }
        if (moving) { double k = Num.Clamp01((t - moveStart) / moveDur), q = k * k * k * (10 - 15 * k + 6 * k * k); Mouse(t, (planH * q - sentH) / cos, planV * q - sentV); sentH = planH * q; sentV = planV * q; if (k >= 1) { moving = false; restUntil = t + (chase ? 0.03 : 0.09); } }
        else if (chase) { var a3 = Err(Ahead(dt), t); fH = drift == Vec3.Zero ? 0 : a3.H - e.H; fV = drift == Vec3.Zero ? 0 : a3.V - e.V; double ns = MoveNoise * 1.6; Mouse(t, (e.H * 5 * dt + fH * (1 + ns * r.Gauss())) / cos, e.V * 5 * dt + fV * (1 + ns * r.Gauss())); }
        var now = MarkerErr(Lead(pos, velo, w), t); Shoot(t, w, Math.Sqrt(now.H * now.H + now.V * now.V) < rad * (chase ? 0.95 : Care) && (!moving || chase));
    }
    bool Near(double t) { int w = sim.Wanted(t); if (w < 0) return true; var e = Err(sim.TargetPos(w, t), t); return Math.Sqrt(e.H * e.H + e.V * e.V) < (btn[(int)Btn.Ads] ? 14 : 8); }
    double Rand(int i) => new Rng(Rng.Hash((ulong)sim.Opp * 31 + (ulong)i, 3)).Unit();
    void ResetOpp(double t) { seen = -1; moving = false; fireAt = -1; memory.Clear(); hiddenFor = 0; goal = null; tried.Clear(); if (!Spam) Key(t, Btn.Fire, false); firing = false; Key(t, Btn.LeanLeft, false); Key(t, Btn.LeanRight, false); Key(t, Btn.Crouch, false); foreach (var b in new[] { Btn.Left, Btn.Right, Btn.Forward, Btn.Back }) Key(t, b, false); }
    void Glide(double t, double dt, double h, double v) { double k = Math.Min(1, dt * 14); Mouse(t, h * k, v * k); }
    (double H, double V) Hold() => sim.O is { Env: not null } o ? (Ang.Wrap(o.RigYaw - sim.Yaw), (o.Start?.Pitch ?? sim.S.Rig.Pitch) - sim.Pitch) : (Ang.Wrap(sim.S.StartYaw - sim.Yaw), sim.S.Rig.Pitch - sim.Pitch);
    /// <summary>Offset from the hand to a point. A weapon with a trailing marker is steered by the hand and fired by the marker.</summary>
    (double H, double V) Err(Vec3 p, double t) { var a = sim.ViewAt(t); return Ang.Offset(a.Yaw, a.Pitch, p - sim.CameraFor(sim.T)); }
    (double H, double V) MarkerErr(Vec3 p, double t) { var a = sim.AimAt(t); return Ang.Offset(a.Yaw, a.Pitch, p - sim.CameraFor(sim.T)); }
    /// <summary>Slow shots at a target on a set path. After a few rounds a player expects the fall or the stop instead of a straight line.</summary>
    bool Learned(int w) => sim.W.Speed > 0 && sim.Targets[w].S.Parent < 0 && sim.Targets[w].S.Path.Fixed;
    bool InReach(int w, Vec3 eye, double t) { var p = sim.TargetPos(w, t); if (sim.Targets[w].S.Band is { } b && ((p - eye).Length < b[0] + 0.1 || (p - eye).Length > b[1] - 0.1)) return false; return !sim.MuzzleBlocked(eye, Ang.YawOf(p - eye), Ang.PitchOf(p - eye), p, t); }
    Vec3 Lead(Vec3 p, Vec3 v, int w, double ahead = 0)
    {
        var W = sim.W; if (W.Speed <= 0) return p; var e = sim.Eye; if (Learned(w)) { double f = (p - e).Length / W.Speed; for (int i = 0; i < 3; i++) f = (sim.TargetPos(w, next + ahead + f) - e).Length / W.Speed; var known = sim.TargetPos(w, next + ahead + f); double k = Perfect ? 1 : Expect; p = p + (known - p - v * (ahead + f)) * k + v * ahead; } double tt = (p - e).Length / W.Speed; for (int i = 0; i < 3; i++) tt = (p + v * tt - e).Length / W.Speed; double drop = 0.5 * W.Drop * tt * tt; if (W.Zero != null) { double z = W.Zero[Math.Min(sim.ZeroIndex, W.Zero.Length - 1)]; drop -= Math.Tan(Math.Asin(Math.Clamp(W.Drop * z / (W.Speed * W.Speed), -1, 1)) / 2) * (p - e).Length; } return p + v * tt + Vec3.Up * drop;
    }
    void Shoot(double t, int w, bool on)
    {
        var W = sim.W; var task = sim.S.Def.Task; if (Pacifist || Spam || task.Mode == "track") return; var tg = sim.Targets[w]; if (tg.S.Band is { } b) { double d = (sim.TargetPos(w, t) - sim.Eye).Length; if (d < b[0] || d > b[1]) on = false; } if (task.NeedAds && sim.Ads < 0.98) on = false; if (sim.Reloading) on = false; if (on && sim.MuzzleBlocked(sim.Eye, sim.AimAt(t).Yaw, sim.AimAt(t).Pitch, sim.TargetPos(w, t), t)) on = false; if (W.Lag > 0 && !on) fireAt = -1; if (W.Bloom > 0 && W.Mode != "auto" && W.Mode != "beam" && sim.SpreadNow > Math.Max(0.4, W.Spread * 2 + 0.1) && W.HipSpread == 0 && W.MoveSpread == 0) on = false; if (W.MoveSpread > 0 && sim.SpeedNow > 0.4 && (W.Mode is not ("auto" or "beam") || W.Recoil != null)) on = false; 
        if (W.Mode is "auto" or "beam") { Key(t, Btn.Fire, on || btn[0] && firing && t - seenAt > 0.1 && on); firing = on; return; }
        if (W.Mode == "charge") { Key(t, Btn.Fire, true); return; }
        if (!on) { if (btn[0]) Key(t, Btn.Fire, false); return; }
        if (btn[0]) { Key(t, Btn.Fire, false); return; }
        if (fireAt < 0) fireAt = t + (Perfect ? 0 : 0.03 + 0.03 * r.Unit()); if (t >= fireAt) { Key(t, Btn.Fire, true); fireAt = t + Math.Max(0.09, W.Mode == "burst" ? W.BurstGap + W.Burst * 60 / W.Rpm : 60 / W.Rpm); }
    }
    /// <summary>When the target is hidden, look for a reachable spot or lean with a clear line and go there. Also dodges hazards.</summary>
    void Position(double t, int w, bool vis)
    {
        if (w < 0) w = Array.FindIndex(sim.Targets, q => q.S.ValidEver && q.Alive(t)); var rig = sim.S.Rig; if (t >= poseUntil)
        {
            poseUntil = t + 0.12; double best = 1e9; (double, double, double, bool)? pick = null; var bd = rig.Bounds; double m = sim.S.Mirror ? -1 : 1; bool walk = rig.K == "walk"; var ride = sim.Eye - sim.Foot; bool gates = sim.O!.Props.Any(b => b.Hazard) || sim.O.Arena.Any(b => b.Hazard); if (!vis && goal is { } was && Math.Abs(was.X - sim.Foot.X) < 0.15 && Math.Abs(was.Z - sim.Foot.Z) < 0.15 && t > 0.5) tried.Add((was.X, was.Z)); if (vis && !gates) { goal = (sim.Foot.X, sim.Foot.Z, Math.Abs(sim.Lean) > 0.5 ? Math.Sign(sim.Lean) : 0, sim.Crouch > 0.5); }
            else if (sim.O!.Env != null) goal = Scout(t, w);
            else
            {
                foreach (int lean in rig.Lean ? new[] { 0, -1, 1 } : new[] { 0 }) foreach (bool cr in rig.Crouch ? new[] { false, true } : new[] { false }) for (int i = 0; i <= (walk ? 8 : 0); i++) for (int j = 0; j <= (walk ? 2 : 0); j++)
                            {
                                double x = walk ? Num.Lerp(bd[0], bd[1], i / 8.0) * m : sim.Foot.X, z = walk ? Num.Lerp(bd[2], bd[3], j / 2.0) : sim.Foot.Z; double cost = Math.Abs(x - sim.Foot.X) + Math.Abs(z - sim.Foot.Z) + Math.Abs(lean - sim.Lean) * 0.4 + (cr ? 0.3 : 0); foreach (var u in tried) if (Math.Abs(u.X - x) < 0.3 && Math.Abs(u.Z - z) < 0.3) cost += 2; if (cost >= best) continue; var foot = new Vec3(x, sim.Foot.Y, z); var baseOff = new Vec3(ride.X - Basis.Euler(sim.Yaw).R.X * sim.Lean * 0.48, 0, ride.Z - Basis.Euler(sim.Yaw).R.Z * sim.Lean * 0.48); var eye = foot + baseOff + Vec3.Up * (ride.Y - Num.Lerp(rig.Eye, rig.CrouchEye, sim.Crouch) + (cr ? rig.CrouchEye : rig.Eye)) + Basis.Euler(sim.Yaw).R * (lean * 0.48); double tp = t + Math.Min(0.3, cost / Math.Max(1, rig.Speed)); if (w >= 0 && (sim.ClearPoint(w, eye, tp) is not { } cpt || (cpt - sim.TargetPos(w, tp)).Length > 1e-6 && (cost += 1.5) >= best)) continue; if (w >= 0 && !InReach(w, eye, tp)) continue; if (gates && Danger(foot + baseOff, t)) continue; if (Inside(eye, tp)) continue; best = cost; pick = (x, z, lean, cr);
                            }
                goal = pick;
            }
        }
        if (goal is not { } g) return; Key(t, Btn.LeanLeft, g.Lean < 0); Key(t, Btn.LeanRight, g.Lean > 0); Key(t, Btn.Crouch, g.Crouch); if (rig.K != "walk") return; var to = new Vec3(g.X - sim.Foot.X, 0, g.Z - sim.Foot.Z); var l = Basis.Euler(sim.Yaw).ToLocal(to); double tol = 0.12; Key(t, Btn.Right, l.X > tol); Key(t, Btn.Left, l.X < -tol); Key(t, Btn.Forward, l.Z > tol); Key(t, Btn.Back, l.Z < -tol);
    }
    /// <summary>The nearest place inside an environment, or lean, from which the target can be hit.</summary>
    (double, double, double, bool)? Scout(double t, int w)
    {
        var rig = sim.S.Rig; var me = sim.Person!; var here = sim.Foot; double best = 1e9; (double, double, double, bool)? pick = null; var probe = new Maps.Body(me.E, here, me.M); double reach = rig.K == "walk" ? rig.Roam > 0 ? rig.Roam : 6 : 0; var home = sim.O!.Home ?? here; if (w < 0) return (here.X, here.Z, 0, false); double lead = reach > 0 ? .3 : 0; var goalAt = sim.TargetPos(w, t + lead);
        for (int ring = 0; ring <= (reach > 0 ? (int)(reach / .35) + 1 : 0); ring++) for (int k = 0; k < (ring == 0 ? 1 : 16); k++)
            {
                var to = here + Ang.Dir(k * 22.5, 0) * (ring * .35); double cost0 = ring * .35; if (cost0 >= best) return pick; if (reach > 0 && new Vec3(to.X - home.X, 0, to.Z - home.Z).Length > reach - .15) continue; foreach (var u in tried) if (Math.Abs(u.X - to.X) < 0.3 && Math.Abs(u.Z - to.Z) < 0.3) cost0 += 2; double y = here.Y; bool ok = true; int n = (int)Math.Ceiling(ring * .35 / .12); for (int i = 1; i <= n && ok; i++) { var p = here + (to - here) * (i / (double)n); double f = probe.Floor(new(p.X, y, p.Z)); ok = double.IsFinite(f) && Math.Abs(f - y) < .33 && probe.Fits(new(p.X, f, p.Z), me.M.Eye + .12); y = f; } if (!ok) continue;
                foreach (int lean in rig.Lean ? new[] { 0, -1, 1 } : new[] { 0 }) foreach (bool cr in rig.Crouch ? new[] { false, true } : new[] { false }) { double cost = cost0 + Math.Abs(lean - sim.Lean) * .4 + (cr ? .8 : 0); if (cost >= best) continue; probe.Foot = new(to.X, y, to.Z); probe.Lean = lean; probe.Crouch = cr ? 1 : 0; var eye = probe.Eye(sim.Yaw); probe.Lean = 0; probe.Crouch = 0; if (sim.ClearPoint(w, eye, t + lead) is not { } c || (c - goalAt).Length > 1e-6 && (cost += 1) >= best) continue; best = cost; pick = (to.X, to.Z, lean, cr); }
            }
        return pick;
    }
    bool Danger(Vec3 foot, double t) { for (double a = 0; a <= 1.0; a += 0.1) { foreach (var b in sim.O!.Props) if (b.Hazard && b.Contains(foot + Vec3.Up, sim.LocalT(t) + a, 0.45)) return true; foreach (var b in sim.O.Arena) if (b.Hazard && b.Contains(foot + Vec3.Up, t + a, 0.45)) return true; } return false; }
    bool Inside(Vec3 e, double t) { foreach (var b in sim.O!.Arena) if (!b.Ghost && b.Contains(e, t, 0.05)) return true; foreach (var b in sim.O.Props) if (!b.Ghost && b.Contains(e, sim.LocalT(t), 0.05)) return true; return false; }
}
