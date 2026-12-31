namespace Arcminute.Core.Audio;

/// <summary>A position over time, as straight lines between timed points.</summary>
public sealed class Route
{
    public readonly double[] T; public readonly Vec3[] P; public Route(double[] t, Vec3[] p) { T = t; P = p; } public static Route Still(Vec3 p) => new(new[] { 0.0 }, new[] { p }); public double End => T[^1];
    public Vec3 At(double t) { if (t <= T[0]) return P[0]; int n = T.Length; if (t >= T[n - 1]) return P[n - 1]; int lo = 0, hi = n - 1; while (hi - lo > 1) { int m = (lo + hi) >> 1; if (T[m] <= t) lo = m; else hi = m; } double d = T[hi] - T[lo]; return d < 1e-9 ? P[hi] : Vec3.Lerp(P[lo], P[hi], (t - T[lo]) / d); }
    public Vec3 Velocity(double t) => (At(t + 0.02) - At(t - 0.02)) * 25; public Route Raised(double h) => new(T, P.Select(p => p + new Vec3(0, h, 0)).ToArray());
}

/// <summary>One way a sound reaches the listener. At is where it seems to come from, Dist how far it travelled, and the gains are per band.</summary>
public struct Arrival { public Vec3 At; public double Dist; public float L, M, H; public bool On; public int Portal; }
public enum Via { Open, Through, Opening }

/// <summary>
/// Works out how sound gets from a source to the listener: straight through the air, through walls, or around by doorways and stairs.
/// Walls lose more high than low sound. A sound that bends round openings is placed at the opening, because that is where it is heard from.
/// </summary>
public sealed class Acoustics
{
    public readonly EnvInst E; readonly double[,] dist, loss; readonly int[,] next; readonly int[][] ofRoom; public Acoustics(EnvInst e)
    {
        E = e; int n = e.Portals.Length; dist = new double[n, n]; loss = new double[n, n]; next = new int[n, n]; ofRoom = e.Rooms.Select(r => e.Portals.Where(p => p.A == r.I || p.B == r.I).Select(p => p.I).ToArray()).ToArray();
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { var a = e.Portals[i]; var b = e.Portals[j]; bool share = a.A == b.A || a.A == b.B || a.B == b.A || a.B == b.B; dist[i, j] = i == j ? 0 : share ? (a.C - b.C).Length + 1.2 : double.PositiveInfinity; loss[i, j] = i == j ? 0 : Leaf(b); next[i, j] = j; }
        for (int k = 0; k < n; k++) for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { double d = dist[i, k] + dist[k, j]; if (d < dist[i, j] - 1e-9) { dist[i, j] = d; loss[i, j] = loss[i, k] + loss[k, j]; next[i, j] = next[i, k]; } }
    }
    static double Leaf(Portal p) => (p.Kind == "stairs" ? 1.5 : 2.0) + (1 - p.Open) * (1 - p.Open) * Material.All[p.Leaf].Block[1] * 0.8;

    static readonly double[] offH = { 0, 0.34, -0.34, 0, 0 }, offV = { 0, 0, 0, 0.3, -0.3 };
    /// <summary>Loss in dB along one straight line, per band, and whether it was clear.</summary>
    void Line(Vec3 a, Vec3 b, ref double l, ref double m, ref double h, ref int clear) { var d = b - a; double len = d.Length; if (len < 1e-6) { clear++; return; } d *= 1 / len; double x = 0, y = 0, z = 0; bool any = false; var s = E.Solids; for (int i = 0; i < s.Length; i++) { double t = s[i].Through(a, d, len); if (t <= 1e-4) continue; any = true; double k = s[i].Prop ? Math.Clamp(t / 0.2, 0.28, 1.4) * 0.55 * s[i].Stop : s[i].Door >= 0 ? Math.Clamp(t / 0.2, 0.28, 1.4) : Math.Clamp(t * E.Tweak.Thick / 0.2, 0.2, 2.4); var q = Material.All[s[i].Mat].Block; x += q[0] * k; y += q[1] * k; z += q[2] * k; if (y > 70) break; } if (!any) clear++; l += x; m += y; h += z; }

    /// <summary>
    /// Fills the first slot with the straight path and the second with the way round by openings, then first reflections. Allocates nothing.
    /// </summary>
    public int Solve(Vec3 src, Vec3 ear, Span<Arrival> o, int reflections, bool walls, bool openings)
    {
        for (int i = 0; i < o.Length; i++) o[i].On = false; var d = src - ear; double len = Math.Max(0.05, d.Length), l = 0, m = 0, h = 0; int clear = 0; double seen = 1;
        if (walls) { var side = new Vec3(d.Z, 0, -d.X); double sl = side.Length; side = sl < 1e-6 ? new(1, 0, 0) : side * (1 / sl); for (int k = 0; k < 5; k++) Line(ear, src + side * offH[k] + Vec3.Up * offV[k], ref l, ref m, ref h, ref clear); seen = clear / 5.0; l /= 5 - Math.Min(4, clear); m /= 5 - Math.Min(4, clear); h /= 5 - Math.Min(4, clear); }
        float G(double db, double open) => (float)Num.Lerp(Db.Gain(-Math.Min(db, 90)), 1, open); o[0] = new() { At = src, Dist = len, On = true, Portal = -1, L = G(l, seen), M = G(m, seen), H = G(h, seen) };
        int ra = E.RoomAt(ear), rb = E.RoomAt(src); if (openings && walls && seen < 0.99 && ra != rb && o.Length > 1) Round(src, ear, ra, rb, 1 - seen, ref o[1]);
        if (reflections > 0 && ra == rb) { var r = E.Rooms[ra]; var f = Material.Get(r.D.Floor); var w = Material.Get(r.D.Wall); var c = Material.Get(r.D.Ceil); int n = 2; void Image(Vec3 at, Material q, Span<Arrival> z) { if (n >= z.Length || n - 2 >= reflections) return; double g = seen * 0.75; z[n++] = new() { At = at, Dist = Math.Max(0.1, (at - ear).Length), On = true, Portal = -1, L = (float)(g * Math.Sqrt(1 - q.Absorb[0])), M = (float)(g * Math.Sqrt(1 - q.Absorb[1]) * 0.85), H = (float)(g * Math.Sqrt(1 - q.Absorb[2]) * 0.6) }; }
            Image(new(src.X, 2 * r.Lo.Y - src.Y, src.Z), f, o); if (!r.Open) Image(new(src.X, 2 * r.Hi.Y - src.Y, src.Z), c, o); if (!r.D.Open.Contains("x0")) Image(new(2 * r.Lo.X - src.X, src.Y, src.Z), w, o); if (!r.D.Open.Contains("x1")) Image(new(2 * r.Hi.X - src.X, src.Y, src.Z), w, o); if (!r.D.Open.Contains("z0")) Image(new(src.X, src.Y, 2 * r.Lo.Z - src.Z), w, o); if (!r.D.Open.Contains("z1")) Image(new(src.X, src.Y, 2 * r.Hi.Z - src.Z), w, o); return n; }
        return 2;
    }
    void Round(Vec3 src, Vec3 ear, int ra, int rb, double hidden, ref Arrival o)
    {
        double best = 1e9, len = 0, db = 0; int bp = -1; Vec3 at = default; double bend = 0; foreach (var p in ofRoom[ra]) foreach (var q in ofRoom[rb]) { double mid = dist[p, q]; if (!double.IsFinite(mid)) continue; var P = E.Portals[p]; var Q = E.Portals[q]; var near = P.Near(ear + (src - ear) * 0.5); var far = p == q ? near : Q.Near(src); double total = (near - ear).Length + mid + (far - src).Length, lo = Leaf(P) + loss[p, q]; double cost = total + lo * 1.4; if (cost >= best) continue; best = cost; bp = p; len = total; db = lo; at = near; var on = p == q ? src : E.Portals[next[p, q]].C; bend = Ang.Between(near - ear, on - near) / 90 + (p == q ? 0 : Ang.Between(on - near, src - far) / 180); }
        if (bp < 0) return; var dir = at - ear; double gap = dir.Length; dir = gap < 1e-6 ? Vec3.Up : dir * (1 / gap); double g = Math.Sqrt(hidden); o = new() { At = ear + dir * Math.Max(len, 0.3), Dist = Math.Max(0.3, len), On = true, Portal = bp, L = (float)(g * Db.Gain(-db * 0.6 - 1.2 * bend)), M = (float)(g * Db.Gain(-db - 3.5 * bend)), H = (float)(g * Db.Gain(-db * 1.4 - 8 * bend)) };
    }
    /// <summary>The way round by openings, from the source to the listener, chosen by the same rule the sound itself uses. Empty when both are in one room or no opening joins them.</summary>
    public List<Vec3> Track(Vec3 src, Vec3 ear)
    {
        int ra = E.RoomAt(ear), rb = E.RoomAt(src); var o = new List<Vec3>(); if (ra == rb) return o; double best = 1e9; int bp = -1, bq = -1; foreach (var p in ofRoom[ra]) foreach (var q in ofRoom[rb]) { double mid = dist[p, q]; if (!double.IsFinite(mid)) continue; var near = E.Portals[p].Near(ear + (src - ear) * 0.5); var far = p == q ? near : E.Portals[q].Near(src); double cost = (near - ear).Length + mid + (far - src).Length + (Leaf(E.Portals[p]) + loss[p, q]) * 1.4; if (cost < best) { best = cost; bp = p; bq = q; } }
        if (bp < 0) return o; o.Add(src); var back = new List<Vec3> { E.Portals[bp].Near(ear + (src - ear) * 0.5) }; for (int k = bp, n = 0; k != bq && n < 64; n++) { k = next[k, bq]; back.Add(k == bq ? E.Portals[k].Near(src) : E.Portals[k].C); } back.Reverse(); o.AddRange(back); o.Add(ear); return o;
    }
    /// <summary>How a still source is mostly heard, with the opening when there is one, and the level of each way in dB before distance.</summary>
    public (Via Way, int Portal, double DirectDb, double RoundDb) Heard(Vec3 src, Vec3 ear) { Span<Arrival> a = stackalloc Arrival[2]; Solve(src, ear, a, 0, true, true); double E1(in Arrival x) => x.On ? Db.Of(Math.Sqrt((x.L * x.L + 2 * x.M * x.M + x.H * x.H) / 4) * Falloff(x.Dist, 0.75)) : -180; double d = E1(a[0]), r = E1(a[1]); if (a[0].M > 0.8) return (Via.Open, -1, d, r); return r > d ? (Via.Opening, a[1].Portal, d, r) : (Via.Through, -1, d, r); }
    /// <summary>Gain with distance. Exponent 1 is a free field, 6 dB for each doubling. The standard 0.75 is 4.5 dB, closer to an enclosed space.</summary>
    public static double Falloff(double d, double exponent) => Math.Pow(Math.Max(d, 0.5), -exponent);
}
