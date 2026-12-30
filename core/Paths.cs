namespace Arcminute.Core;

/// <summary>Position over time as sampled points with linear interpolation. Holds at both ends.</summary>
public sealed class Track
{
    public readonly double[] T; public readonly Vec3[] P;
    /// <summary>Times at which the path reverses. Used to measure reaction to direction changes.</summary>
    public readonly double[] Turns;
    public Track(List<double> t, List<Vec3> p, List<double>? turns = null) { T = t.ToArray(); P = p.ToArray(); Turns = turns?.ToArray() ?? Array.Empty<double>(); }
    public static Track Still(Vec3 p) => new(new() { 0 }, new() { p });
    /// <summary>True when the movement has no random reversals, so a player who has seen it can expect where it leads.</summary>
    public bool Fixed { get; init; } = true;
    public double End => T[^1];
    public Vec3 At(double t)
    {
        if (t <= T[0]) return P[0]; int n = T.Length; if (t >= T[n - 1]) return P[n - 1];
        int lo = 0, hi = n - 1;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (T[m] <= t) lo = m; else hi = m; }
        return Vec3.Lerp(P[lo], P[hi], (t - T[lo]) / (T[hi] - T[lo]));
    }
    public Vec3 Velocity(double t) => (At(t + 0.004) - At(t - 0.004)) * 125;
    public Track Map(Func<Vec3, Vec3> f) => new(T.ToList(), P.Select(f).ToList(), Turns.ToList()) { Fixed = Fixed };
}

public static class Paths
{
    const double Dt = 1.0 / 120;
    public static readonly string[] Kinds = { "still", "peek", "line", "poly", "strafe", "orbit", "arc", "weave", "bob", "rush" };

    /// <summary>
    /// still: stays at At. peek: At to To, holds Every, returns. line: At to To at Speed. poly: At through Pts.
    /// strafe: back and forth along Axis within Amp, reversing after Every seconds, with optional hops.
    /// orbit: circles the point To (default the player) at radius R and Speed, bobbing by Amp.
    /// arc: launched from At with Vel under gravity G. weave: line plus sideways Amp every Period, starting on the line, or centred on it when Axis is given.
    /// bob: vertical Amp every Period around At. rush: At to To, a pause of Every, then back.
    /// </summary>
    public static Track Build(PathDef d, Rng r, double dur, double speedK, Vec3 player)
    {
        var a = Vec3.Of(d.At); var t = new List<double>(); var p = new List<Vec3>(); var turns = new List<double>();
        double speed = Math.Max(0.01, d.Speed.Pick(r) * speedK); dur = Math.Clamp(dur, 0.1, 600);
        void Add(double time, Vec3 v) { if (t.Count > 0 && time <= t[^1] + 1e-9) { p[^1] = v; return; } t.Add(time); p.Add(v); }
        switch (d.K)
        {
            case "still": return Track.Still(a);
            case "peek":
            case "rush":
                {
                    var b = Vec3.Of(d.To ?? throw new FormatException(d.K + " needs 'to'")); double leg = (b - a).Length / speed, hold = d.Every.Pick(r);
                    Add(0, a); double now = 0;
                    do { Add(now + leg, b); turns.Add(now + leg); Add(now + leg + hold, b); Add(now + 2 * leg + hold, a); now += 2 * leg + hold; if (d.Loop) { now += hold; Add(now, a); } } while (d.Loop && now < dur);
                    return new(t, p, turns);
                }
            case "line":
            case "poly":
            case "weave":
                {
                    var pts = new List<Vec3> { a };
                    if (d.K == "poly") pts.AddRange((d.Pts ?? throw new FormatException("poly needs 'pts'")).Select(Vec3.Of)); else pts.Add(Vec3.Of(d.To ?? throw new FormatException(d.K + " needs 'to'")));
                    var cum = new double[pts.Count]; for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + (pts[i] - pts[i - 1]).Length;
                    double len = cum[^1]; if (len < 1e-6) return Track.Still(a);
                    double period = Math.Max(0.1, d.Period.Pick(r)), phase = d.Amp != 0 ? r.Unit() * 2 * Math.PI : 0;
                    Vec3 On(double s) { int i = 1; while (i < pts.Count - 1 && s > cum[i]) i++; return Vec3.Lerp(pts[i - 1], pts[i], cum[i] > cum[i - 1] ? (s - cum[i - 1]) / (cum[i] - cum[i - 1]) : 0); }
                    double pos = 0, dir = 1;
                    for (double now = 0; now <= dur + Dt; now += Dt)
                    {
                        var v = On(pos);
                        if (d.K == "weave") { var f = (pts[1] - pts[0]).Normalised; var side = d.Axis != null ? Vec3.Of(d.Axis) : Vec3.Up.Cross(f).Normalised; v += side * (d.Amp * (Math.Sin(2 * Math.PI * now / period + phase) - (d.Axis != null ? 0 : Math.Sin(phase)))); }
                        else if (d.Amp != 0) v += Vec3.Up * (d.Amp * Math.Abs(Math.Sin(Math.PI * now / period + phase)));
                        Add(now, v);
                        pos += dir * speed * (pos > len / 2 ? d.Shift : 1) * Dt;
                        if (pos >= len) { if (!d.Loop) { Add(now + Dt, On(len)); break; } pos = 2 * len - pos; dir = -1; turns.Add(now); }
                        else if (pos <= 0 && dir < 0) { pos = -pos; dir = 1; turns.Add(now); }
                    }
                    return new(t, p, turns);
                }
            case "strafe":
                {
                    var ax = Vec3.Of(d.Axis ?? new double[] { 1, 0, 0 }).Normalised; double x = 0, dir = r.Coin() ? 1 : -1, v = 0, next = d.Every.Pick(r), y = 0, vy = 0, amp = d.Amp > 0 ? d.Amp : 3;
                    for (double now = 0; now <= dur + Dt; now += Dt)
                    {
                        Add(now, a + ax * x + Vec3.Up * y);
                        if (now >= next || x * dir > amp) { dir = x * dir > amp ? -Math.Sign(x) : -dir; next = now + d.Every.Pick(r); turns.Add(now); if (d.Hop > 0 && y == 0 && r.Unit() < d.Hop) vy = 4.5; }
                        double want = dir * speed, step = speed * 14 * Dt; v += Math.Clamp(want - v, -step, step); x += v * Dt;
                        if (vy != 0 || y > 0) { vy -= 14 * Dt; y += vy * Dt; if (y <= 0) { y = 0; vy = 0; } }
                    }
                    return new(t, p, turns) { Fixed = false };
                }
            case "orbit":
                {
                    var c = d.To != null ? Vec3.Of(d.To) : player; double dirn = r.Coin() ? 1 : -1, start = Math.Atan2(a.X - c.X, a.Z - c.Z), w = speed / Math.Max(0.2, d.R) * dirn, next = d.Every.Pick(r), ang = start, per = Math.Max(0.1, d.Period.Pick(r));
                    for (double now = 0; now <= dur + Dt; now += Dt)
                    {
                        Add(now, new(c.X + Math.Sin(ang) * d.R, a.Y + d.Amp * Math.Sin(2 * Math.PI * now / per), c.Z + Math.Cos(ang) * d.R));
                        if (d.Loop && now >= next) { w = -w; next = now + d.Every.Pick(r); turns.Add(now); }
                        ang += w * Dt;
                    }
                    return new(t, p, turns) { Fixed = !d.Loop };
                }
            case "arc":
                {
                    var v0 = Vec3.Of(d.Vel ?? throw new FormatException("arc needs 'vel'")) * Math.Sqrt(speedK); double g = d.G * speedK;
                    for (double now = 0; now <= dur + Dt; now += Dt) { var q = a + v0 * now - Vec3.Up * (0.5 * g * now * now); if (q.Y < 0.2) { Add(now, new(q.X, 0.2, q.Z)); break; } Add(now, q); }
                    return new(t, p);
                }
            case "bob":
                {
                    double per = Math.Max(0.1, d.Period.Pick(r)), ph = r.Unit() * 2 * Math.PI;
                    for (double now = 0; now <= dur + Dt; now += Dt) Add(now, a + Vec3.Up * (d.Amp * Math.Sin(2 * Math.PI * now / per + ph)));
                    return new(t, p);
                }
            default: throw new FormatException($"unknown path kind '{d.K}'");
        }
    }
}
