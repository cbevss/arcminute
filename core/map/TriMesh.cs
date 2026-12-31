namespace Arcminute.Core.Audio;

/// <summary>The triangles of an imported model with a tree over them, so shots, sight and walking use the very surfaces that are drawn.</summary>
public sealed class TriMesh
{
    public readonly Vec3[] V; public readonly int[] I; /// <summary>One material number for every triangle.</summary>
    public readonly byte[] M; public readonly Vec3 Lo, Hi; public int Count => I.Length / 3;
    struct Knot { public Vec3 Lo, Hi; public int A, N; } readonly Knot[] tree; readonly int[] order;
    static Vec3 Min(Vec3 a, Vec3 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)); static Vec3 Max(Vec3 a, Vec3 b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
    static double Ax(Vec3 v, int k) => k == 0 ? v.X : k == 1 ? v.Y : v.Z;
    public TriMesh(Vec3[] v, int[] i, byte[]? m = null)
    {
        V = v; I = i; int n = i.Length / 3; M = m ?? new byte[n]; var lo = new Vec3[n]; var hi = new Vec3[n]; for (int t = 0; t < n; t++) { var (a, b, c) = Tri(t); lo[t] = Min(a, Min(b, c)); hi[t] = Max(a, Max(b, c)); }
        order = Enumerable.Range(0, n).ToArray(); var l = new List<Knot>(); void Make(int at, int a, int b)
        {
            Vec3 x = new(1e9, 1e9, 1e9), y = new(-1e9, -1e9, -1e9); for (int k = a; k < b; k++) { x = Min(x, lo[order[k]]); y = Max(y, hi[order[k]]); } if (b - a <= 4) { l[at] = new() { Lo = x, Hi = y, A = a, N = b - a }; return; }
            var s = y - x; int ax = s.X >= s.Y && s.X >= s.Z ? 0 : s.Z >= s.Y ? 2 : 1; var keys = new double[b - a]; for (int k = a; k < b; k++) keys[k - a] = Ax(lo[order[k]] + hi[order[k]], ax); var part = order.AsSpan(a, b - a); keys.AsSpan().Sort(part); int mid = (a + b) / 2, c = l.Count; l.Add(default); l.Add(default); l[at] = new() { Lo = x, Hi = y, A = c, N = 0 }; Make(c, a, mid); Make(c + 1, mid, b);
        }
        l.Add(default); if (n > 0) Make(0, 0, n); tree = l.ToArray(); if (n > 0) { Lo = tree[0].Lo; Hi = tree[0].Hi; }
    }
    public (Vec3 A, Vec3 B, Vec3 C) Tri(int t) => (V[I[t * 3]], V[I[t * 3 + 1]], V[I[t * 3 + 2]]);
    public Vec3 Normal(int t) { var (a, b, c) = Tri(t); return (b - a).Cross(c - a).Normalised; }
    public TriMesh Changed(bool mirror, double size) { var v = V.Select(p => new Vec3((mirror ? -p.X : p.X) * size, p.Y * size, p.Z * size)).ToArray(); var i = (int[])I.Clone(); if (mirror) for (int t = 0; t < i.Length; t += 3) (i[t + 1], i[t + 2]) = (i[t + 2], i[t + 1]); return new(v, i, M); }
    static double Box(in Knot k, Vec3 o, Vec3 inv, double max) { double a = (k.Lo.X - o.X) * inv.X, b = (k.Hi.X - o.X) * inv.X, t0 = Math.Min(a, b), t1 = Math.Max(a, b); a = (k.Lo.Y - o.Y) * inv.Y; b = (k.Hi.Y - o.Y) * inv.Y; t0 = Math.Max(t0, Math.Min(a, b)); t1 = Math.Min(t1, Math.Max(a, b)); a = (k.Lo.Z - o.Z) * inv.Z; b = (k.Hi.Z - o.Z) * inv.Z; t0 = Math.Max(t0, Math.Min(a, b)); t1 = Math.Min(t1, Math.Max(a, b)); return t1 >= Math.Max(t0, 0) - 1e-9 && t0 <= max ? Math.Max(t0, 0) : double.PositiveInfinity; }
    static double Inv(double v) => Math.Abs(v) < 1e-12 ? v < 0 ? -1e12 : 1e12 : 1 / v;
    public double Cast(Vec3 o, Vec3 d, double max) => Cast(o, d, max, out _);
    /// <summary>Distance to the first triangle, from either side, or infinity.</summary>
    public double Cast(Vec3 o, Vec3 d, double max, out int tri)
    {
        tri = -1; double best = double.PositiveInfinity, lim = max; if (I.Length == 0) return best; var inv = new Vec3(Inv(d.X), Inv(d.Y), Inv(d.Z)); Span<int> st = stackalloc int[96]; int n = 0; st[n++] = 0;
        while (n > 0) { ref readonly var k = ref tree[st[--n]]; if (double.IsInfinity(Box(k, o, inv, lim))) continue; if (k.N == 0) { st[n++] = k.A; st[n++] = k.A + 1; continue; } for (int q = k.A; q < k.A + k.N; q++) { var (a, b, c) = Tri(order[q]); var e1 = b - a; var e2 = c - a; var p = d.Cross(e2); double det = e1.Dot(p); if (Math.Abs(det) < 1e-14) continue; double f = 1 / det; var s = o - a; double u = s.Dot(p) * f; if (u < -1e-9 || u > 1 + 1e-9) continue; var w = s.Cross(e1); double v = d.Dot(w) * f; if (v < -1e-9 || u + v > 1 + 1e-9) continue; double t = e2.Dot(w) * f; if (t >= 0 && t < lim) { lim = best = t; tri = order[q]; } } }
        return best;
    }
    /// <summary>Whether any triangle touches an upright box.</summary>
    public bool Touches(Vec3 lo, Vec3 hi)
    {
        if (I.Length == 0) return false; var m = (lo + hi) * .5; var h = (hi - lo) * .5; Span<int> st = stackalloc int[96]; int n = 0; st[n++] = 0;
        while (n > 0) { ref readonly var k = ref tree[st[--n]]; if (k.Lo.X > hi.X || k.Hi.X < lo.X || k.Lo.Y > hi.Y || k.Hi.Y < lo.Y || k.Lo.Z > hi.Z || k.Hi.Z < lo.Z) continue; if (k.N == 0) { st[n++] = k.A; st[n++] = k.A + 1; continue; } for (int q = k.A; q < k.A + k.N; q++) { var (a, b, c) = Tri(order[q]); if (Meets(a - m, b - m, c - m, h)) return true; } }
        return false;
    }
    static bool Meets(Vec3 a, Vec3 b, Vec3 c, Vec3 h)
    {
        bool Apart(Vec3 x) { double p = a.Dot(x), q = b.Dot(x), r = c.Dot(x), e = h.X * Math.Abs(x.X) + h.Y * Math.Abs(x.Y) + h.Z * Math.Abs(x.Z); return Math.Min(p, Math.Min(q, r)) > e || Math.Max(p, Math.Max(q, r)) < -e; }
        var u = b - a; var v = c - b; var w = a - c; if (Apart(new(1, 0, 0)) || Apart(new(0, 1, 0)) || Apart(new(0, 0, 1)) || Apart(u.Cross(v))) return false; foreach (var e in new[] { u, v, w }) if (Apart(new(0, -e.Z, e.Y)) || Apart(new(e.Z, 0, -e.X)) || Apart(new(-e.Y, e.X, 0))) return false; return true;
    }
    public bool Near(Vec3 p, double pad, double low, double high) => Touches(p + new Vec3(-pad, low, -pad), p + new Vec3(pad, high, pad));
}
