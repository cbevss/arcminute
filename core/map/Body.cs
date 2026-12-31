using Arcminute.Core.Audio;

namespace Arcminute.Core.Maps;

/// <summary>How a person moves. The speeds are Arcminute's own round numbers in the range tactical shooters use, not measured from any game.</summary>
public sealed class Gait
{
    public double Walk { get; set; } = 1.9; public double Run { get; set; } = 3.8; public double Sprint { get; set; } = 5.6; public double Crouch { get; set; } = 1.7; public double Aim { get; set; } = .7; public double Accel { get; set; } = 32; public double Stop { get; set; } = 40; public double Jump { get; set; } = 3.6; public double Eye { get; set; } = 1.65; public double Low { get; set; } = 1.1; public double Radius { get; set; } = .3; public double Lean { get; set; } = .42; public double Vault { get; set; } = 1.25; public bool CanLean { get; set; } = true; public bool CanJump { get; set; } = true; public bool CanSprint { get; set; } = true; public bool CanVault { get; set; } = true;
    /// <summary>What each supported game lets a player do. Only which moves exist and rough pace differ.</summary>
    public static Gait For(string game) => game switch { "r6siege" => new() { CanJump = false }, "cs2" => new() { Run = 4.9, Sprint = 4.9, Walk = 2.5, Crouch = 1.7, CanLean = false, CanSprint = false, CanVault = false, Jump = 4.4, Accel = 40 }, "valorant" => new() { Run = 5.2, Sprint = 5.2, Walk = 2.8, Crouch = 1.9, CanLean = false, CanSprint = false, CanVault = false, Jump = 4.3, Accel = 44 }, "apex" => new() { Run = 4.4, Sprint = 7.2, Walk = 2.4, Crouch = 2, CanLean = false, Jump = 5, Vault = 1.7 }, "cod" => new() { Run = 4.6, Sprint = 6.6, Walk = 2.3, CanLean = false, Jump = 4.2, Vault = 1.4 }, "fortnite" => new() { Run = 4.8, Sprint = 6.8, Walk = 2.4, CanLean = false, Jump = 4.8, Vault = 1.7 }, "overwatch2" => new() { Run = 5.5, Sprint = 5.5, Walk = 2.8, Crouch = 2.8, CanLean = false, CanSprint = false, CanVault = false, Jump = 4.8, Accel = 44 }, "hunt" => new() { Run = 4, Sprint = 5.8, Walk = 1.9, CanLean = false, Jump = 3.8, Vault = 1.4 }, _ => new() };
}
/// <summary>What the player wants during one step.</summary>
public struct Wish { public double Forward, Right, Yaw; public bool Walk, Sprint, Crouch, Jump, Aim; public double Lean; }

/// <summary>
/// One person moving through an environment in fixed steps. It meets the same blocks and triangles that shots, sight and sound meet, and
/// keeps no clock of its own, so the same input always gives the same walk.
/// </summary>
public sealed class Body
{
    public const double StepUp = .32, G = 12; public readonly Gait M; public EnvInst E; public Vec3 Foot, Vel; public double Crouch, Lean, Lift; public bool Ground = true, Sprinting, Bumped; public double Fall; bool jumpHeld; readonly List<int> near = new();
    // A climb in progress.
    double climb = -1, climbFor; Vec3 climbA, climbB, climbC; public bool Climbing => climb >= 0; public double Distance;
    public Body(EnvInst e, Vec3 foot, Gait? m = null) { E = e; Foot = foot; M = m ?? new(); }
    public double Height => (M.Eye + (M.Low - M.Eye) * Crouch) + .12;
    /// <summary>Where the eye is, with crouch, lean and the smoothing of steps.</summary>
    public Vec3 Eye(double yaw) { double h = M.Eye + (M.Low - M.Eye) * Crouch - Lift; var top = Foot + Vec3.Up * h; if (Lean == 0) return top; var side = Ang.Dir(yaw + 90, 0) * Math.Sign(Lean); double want = Math.Abs(Lean) * M.Lean, free = Math.Min(E.Cast(top, side, want + .14), Math.Min(E.Cast(top + Vec3.Up * .09, side, want + .14), Math.Min(E.Cast(top - Vec3.Up * .15, side, want + .14), E.Cast(top - Vec3.Up * .06, side, want + .14)))); if (free < want + .14) want = Math.Max(0, free - .14); var eye = top + side * want - Vec3.Up * (Math.Abs(Lean) * .06); while (want > 0 && Close(eye, .06)) { want = Math.Max(0, want - .03); eye = top + side * want - Vec3.Up * (Math.Abs(Lean) * .06); } return eye; }
    /// <summary>Whether anything solid is within this distance of a point. Lines sent from the head can slip past a sharp corner; this cannot.</summary>
    bool Close(Vec3 p, double by) { var m = new Vec3(by, by, by); E.Around(p - m, p + m, near); foreach (int i in near) if (E.Solids[i].Inside(p, by)) return true; return E.Tri != null && E.Tri.Touches(p - m, p + m); }
    public double Roll => -Lean * 12;

    /// <summary>Whether a person of this height fits with their feet here.</summary>
    public bool Fits(Vec3 foot, double height, double? radius = null, double from = StepUp) { double r = (radius ?? M.Radius) - 1e-4; E.Around(foot + new Vec3(-r, from, -r), foot + new Vec3(r, height, r), near); foreach (int i in near) { ref readonly var s = ref E.Solids[i]; if (s.Hi.Y <= foot.Y + from || s.Lo.Y >= foot.Y + height) continue; if (Gap(s, foot, out _) < r) return false; } return E.Tri == null || !E.Tri.Touches(foot + new Vec3(-r * .8, from, -r * .8), foot + new Vec3(r * .8, height, r * .8)); }
    /// <summary>Flat distance from a point to a block, and the way out.</summary>
    static double Gap(in Solid s, Vec3 p, out Vec3 push)
    {
        var q = s.In(p); double cx = Math.Clamp(q.X, s.Lo.X, s.Hi.X), cz = Math.Clamp(q.Z, s.Lo.Z, s.Hi.Z), dx = q.X - cx, dz = q.Z - cz, d = Math.Sqrt(dx * dx + dz * dz); if (d > 1e-9) { push = s.OutDir(new(dx / d, 0, dz / d)); return d; }
        double a = q.X - s.Lo.X, b = s.Hi.X - q.X, c = q.Z - s.Lo.Z, e = s.Hi.Z - q.Z, m = Math.Min(Math.Min(a, b), Math.Min(c, e)); push = s.OutDir(m == a ? new(-1, 0, 0) : m == b ? new(1, 0, 0) : m == c ? new(0, 0, -1) : new(0, 0, 1)); return -m;
    }
    /// <summary>Height of what is under the feet, within reach of a step up, or minus infinity.</summary>
    public double Floor(Vec3 foot, double reach = StepUp, double depth = 60)
    {
        double r = M.Radius * .55, best = double.NegativeInfinity; E.Around(foot + new Vec3(-r, -depth, -r), foot + new Vec3(r, reach, r), near); foreach (int i in near) { ref readonly var s = ref E.Solids[i]; if (s.Hi.Y > foot.Y + reach + 1e-6 || s.Hi.Y <= best) continue; if (Gap(s, foot, out _) < r) best = s.Hi.Y; }
        if (E.Tri != null) for (int k = 0; k < 5; k++) { var o = foot + new Vec3(k == 1 ? r : k == 2 ? -r : 0, reach, k == 3 ? r : k == 4 ? -r : 0); double h = E.Tri.Cast(o, new(0, -1, 0), depth + reach); if (double.IsFinite(h)) best = Math.Max(best, o.Y - h); }
        return best;
    }
    public void Step(double dt, in Wish w)
    {
        Bumped = false; double Toward(double v, double to, double rate) => v < to ? Math.Min(to, v + rate * dt) : Math.Max(to, v - rate * dt); Lift = Lift > 0 ? Math.Max(0, Lift - dt * (1.2 + Lift * 8)) : Math.Min(0, Lift + dt * (1.2 - Lift * 8));
        if (climb >= 0) { climb += dt / climbFor; double k = Num.Clamp01(climb); Foot = k < .5 ? Vec3.Lerp(climbA, climbB, k * 2) : Vec3.Lerp(climbB, climbC, k * 2 - 1); if (climb >= 1) { climb = -1; Foot = climbC; Vel = Vec3.Zero; Ground = true; Fall = 0; } return; }
        bool low = w.Crouch || Crouch > 0 && !Fits(Foot, M.Eye + .12); Crouch = Toward(Crouch, low ? 1 : 0, 5); Lean = Toward(Lean, M.CanLean ? Math.Clamp(w.Lean, -1, 1) : 0, 5);
        var f = Ang.Dir(w.Yaw, 0); var rt = Ang.Dir(w.Yaw + 90, 0); var want = f * w.Forward + rt * w.Right; if (want.Length > 1) want = want.Normalised; Sprinting = w.Sprint && M.CanSprint && w.Forward > .5 && !w.Aim && Crouch < .3 && Math.Abs(Lean) < .3; want *= (Crouch > .5 ? M.Crouch : Sprinting ? M.Sprint : w.Walk ? M.Walk : M.Run) * (w.Aim ? M.Aim : 1);
        var flat = new Vec3(Vel.X, 0, Vel.Z); var dv = want - flat; double most = (want.Length > .1 ? M.Accel : M.Stop) * dt * (Ground ? 1 : .15); flat = dv.Length <= most ? want : flat + dv.Normalised * most; double vy = Vel.Y;
        if (w.Jump && !jumpHeld && Ground) { if (M.CanVault && w.Forward > .3 && Vault(f)) { jumpHeld = true; return; } if (M.CanJump && Crouch < .3) { vy = M.Jump; Ground = false; } } jumpHeld = w.Jump;
        var before = Foot; var to = Foot + flat * dt; to = Slide(to); if (E.Tri != null && !Fits(to, Height)) { var x = new Vec3(to.X, Foot.Y, Foot.Z); var z = new Vec3(Foot.X, Foot.Y, to.Z); to = Fits(x, Height) ? x : Fits(z, Height) ? z : Foot; Bumped = true; }
        double floor = Floor(to); if (double.IsNegativeInfinity(floor) && !double.IsNegativeInfinity(Floor(before)))
        {
            // The world ends here. Slide along the edge instead of falling off it.
            Bumped = true; var x = new Vec3(to.X, to.Y, before.Z); var z = new Vec3(before.X, to.Y, to.Z); double fx = Floor(x), fz = Floor(z); bool Ok(Vec3 p, double f) => double.IsFinite(f) && Fits(p, Height); if (Ok(x, fx)) { to = x; floor = fx; } else if (Ok(z, fz)) { to = z; floor = fz; } else { to = before; floor = Floor(before); }
        }
        if (Ground)
        {
            if (floor >= to.Y - StepUp - 1e-6) { double rise = floor - to.Y; if (Math.Abs(rise) > 1e-9) { if (rise > 0 && !Fits(new(to.X, floor, to.Z), Height)) { to = before; Bumped = true; } else { Lift += rise; to = new(to.X, floor, to.Z); } } vy = 0; }
            else { Ground = false; Fall = to.Y; vy = 0; }
        }
        if (!Ground) { vy -= G * dt; double y = to.Y + vy * dt; if (vy > 0) { double head = E.Cast(to + Vec3.Up * (Height - .1), Vec3.Up, .1 + vy * dt); if (double.IsFinite(head)) { vy = 0; y = to.Y; } } double land = Floor(new(to.X, Math.Max(y, to.Y - .02), to.Z), .05 + Math.Max(0, -vy * dt)); if (vy <= 0 && y <= land) { y = land; vy = 0; Ground = true; } to = new(to.X, y, to.Z); if (to.Y < -200) { to = before; vy = 0; } }
        Foot = to; Vel = new Vec3((to.X - before.X) / dt, vy, (to.Z - before.Z) / dt); double sp = Math.Sqrt(Vel.X * Vel.X + Vel.Z * Vel.Z); if (sp > M.Sprint * 1.05) Vel = new(Vel.X / sp * M.Sprint, vy, Vel.Z / sp * M.Sprint); Distance += new Vec3(to.X - before.X, 0, to.Z - before.Z).Length;
    }
    Vec3 Slide(Vec3 to)
    {
        double h = Height, r = M.Radius; for (int pass = 0; pass < 4; pass++) { E.Around(to + new Vec3(-r, 0, -r), to + new Vec3(r, h, r), near); bool any = false; foreach (int i in near) { ref readonly var s = ref E.Solids[i]; if (s.Hi.Y <= to.Y + StepUp + 1e-6 || s.Lo.Y >= to.Y + h) continue; double g = Gap(s, to, out var push); if (g >= r - 1e-7) continue; to += push * (r - g); any = Bumped = true; } if (!any) return to; }
        return Fits(to, h) ? to : Foot;
    }
    /// <summary>Climbs over something low in front, or onto it when it is deep.</summary>
    bool Vault(Vec3 f)
    {
        double hit = E.Cast(Foot + Vec3.Up * (StepUp + .06), f, M.Radius + .55); if (!double.IsFinite(hit)) return false; var face = Foot + f * (hit + .08); double down = E.Cast(new(face.X, Foot.Y + M.Vault + .06, face.Z), new(0, -1, 0), M.Vault + .1); if (!double.IsFinite(down)) return false; double top = Foot.Y + M.Vault + .06 - down; if (top <= Foot.Y + StepUp || top > Foot.Y + M.Vault || double.IsFinite(E.Cast(new(Foot.X, top + .5, Foot.Z), f, hit + .3)) || double.IsFinite(E.Cast(Foot + Vec3.Up, Vec3.Up, Math.Max(.1, top - Foot.Y + .4)))) return false;
        for (double d = hit + M.Radius + .12; d < hit + 1.3; d += .08) { var p = Foot + f * d; double fl = Floor(new(p.X, top + .05, p.Z), .1, 8); if (fl < top - .25 && fl > Foot.Y - 3.2 && Fits(new(p.X, fl, p.Z), M.Low + .12, null, .05)) return Go(top, new(p.X, fl, p.Z), .42 + Math.Max(0, Foot.Y - fl) * .1); }
        var on = Foot + f * (hit + M.Radius + .05); if (Fits(new(on.X, top, on.Z), M.Low + .12, null, .05)) { if (!Fits(new(on.X, top, on.Z), M.Eye + .12)) Crouch = 1; return Go(top, new(on.X, top, on.Z), .45); } return false;
        bool Go(double y, Vec3 end, double secs) { climbA = Foot; climbC = end; climbB = new((Foot.X + end.X) / 2, Math.Max(y, end.Y) + .05, (Foot.Z + end.Z) / 2); climb = 0; climbFor = secs; if (!Fits(end, M.Eye + .12)) Crouch = 1; return true; }
    }
}
