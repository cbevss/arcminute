using Arcminute.Core.Audio;

namespace Arcminute.Core.Maps;

/// <summary>
/// Every spot a person can really stand on, found by walking a grid with the same body the player uses. Exercises, checks and the overhead map
/// all read from it, so nothing is placed where nobody could be.
/// </summary>
public sealed class Nav
{
    public const double Cell = .3; public readonly EnvInst E; public readonly List<Vec3> P = new(); public readonly List<int> Room = new(); readonly List<int>[] links; readonly Dictionary<(int, int), List<int>> at = new(); public readonly int[] Part; static readonly Dictionary<string, Lazy<Nav>> cache = new();
    public static Nav Of(string env, EnvTweak? t = null, bool mirror = false) { var k = env + "|" + mirror + "|" + (t == null ? "" : Json.Write(t)); Lazy<Nav>? n; lock (cache) if (!cache.TryGetValue(k, out n)) { if (cache.Count > 24) cache.Clear(); cache[k] = n = new(() => new(EnvInst.Get(env, t, mirror))); } return n.Value; }
    public static void Forget(string id) { lock (cache) foreach (var k in cache.Keys.Where(k => k.StartsWith(id + "|")).ToList()) cache.Remove(k); }
    public Nav(EnvInst e)
    {
        E = e; var b = new Body(e, Vec3.Zero); Vec3 lo = new(1e9, 0, 1e9), hi = new(-1e9, 0, -1e9); foreach (var r in e.Rooms) { lo = new(Math.Min(lo.X, r.Lo.X), 0, Math.Min(lo.Z, r.Lo.Z)); hi = new(Math.Max(hi.X, r.Hi.X), 0, Math.Max(hi.Z, r.Hi.Z)); }
        double step = Cell; while ((hi.X - lo.X) * (hi.Z - lo.Z) / (step * step) > 90000) step *= 1.25; int nx = (int)Math.Ceiling((hi.X - lo.X) / step), nz = (int)Math.Ceiling((hi.Z - lo.Z) / step); Size = step; ox = lo.X; oz = lo.Z;
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { double x = lo.X + (i + .5) * step, z = lo.Z + (j + .5) * step; List<int>? here = null; foreach (var r in e.Rooms) { if (x < r.Lo.X || x > r.Hi.X || z < r.Lo.Z || z > r.Hi.Z) continue; for (double top = r.Hi.Y + (Under(e, r, x, z) ? .19 : 0); top > r.Lo.Y;) { double y = b.Floor(new(x, top, z), 0, top - r.Lo.Y + .02); if (y < r.Lo.Y - .01) break; top = y - .3; var p = new Vec3(x, y, z); if (!b.Fits(p, b.M.Low + .12, null, Body.StepUp)) continue; if (here != null && here.Any(q => Math.Abs(P[q].Y - y) < .1)) continue; (here ??= new()).Add(P.Count); P.Add(p); Room.Add(r.I); } } if (here != null) at[(i, j)] = here; }
        links = new List<int>[P.Count]; for (int i = 0; i < P.Count; i++) links[i] = new(8); var rise = Body.StepUp + .01; foreach (var ((i, j), a) in at) foreach (var (di, dj) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) }) if (at.TryGetValue((i + di, j + dj), out var q)) foreach (int m in a) foreach (int n in q) if (Even(b, P[m], P[n], rise)) { var mid = (P[m] + P[n]) * .5; mid = new(mid.X, Math.Max(P[m].Y, P[n].Y), mid.Z); if (di * dj != 0 && !b.Fits(mid, b.M.Low + .12, .22, Body.StepUp)) continue; links[m].Add(n); links[n].Add(m); }
        Part = new int[P.Count]; Array.Fill(Part, -1); int part = 0; for (int i = 0; i < P.Count; i++) { if (Part[i] >= 0) continue; var s = new Stack<int>(); s.Push(i); Part[i] = part; while (s.TryPop(out int u)) foreach (int v in links[u]) if (Part[v] < 0) { Part[v] = part; s.Push(v); } part++; }
    }
    bool[]? walk, real; /// <summary>Whether a spot is joined to the floors by walking.</summary>
    public bool Walked(int i) { if (walk == null) Reach(); return walk![i]; }
    /// <summary>Whether someone could stand there in play: on the floors, or on something low enough to climb on from them.</summary>
    public bool Real(int i) { if (walk == null) Reach(); return real![i]; }
    void Reach()
    {
        var main = new HashSet<int>(); foreach (var p in E.D.Stands.Select(s => E.Mirrored ? Vec3.Of(s.At).MirrorX : Vec3.Of(s.At)).Concat(E.Nodes)) { int n = Near(p, .8); if (n >= 0) main.Add(Part[n]); } if (main.Count == 0) main.UnionWith(Part); var up = new HashSet<int>(main); foreach (var ((i, j), a) in at) foreach (int m in a) if (!up.Contains(Part[m])) for (int di = -2; di <= 2 && !up.Contains(Part[m]); di++) for (int dj = -2; dj <= 2; dj++) if (at.TryGetValue((i + di, j + dj), out var q) && q.Any(n => main.Contains(Part[n]) && Math.Abs(P[m].Y - P[n].Y) < 1.35)) { up.Add(Part[m]); break; }
        var w = new bool[P.Count]; var r = new bool[P.Count]; for (int i = 0; i < P.Count; i++) { w[i] = main.Contains(Part[i]); r[i] = up.Contains(Part[i]); } real = r; walk = w;
    }
    /// <summary>The last step under a floor lies between two rooms, so the search starts a little higher there.</summary>
    static bool Under(EnvInst e, Room r, double x, double z) { foreach (var s in e.StairRuns) if (s.D.A == r.D.Id && x > s.Lo.X && x < s.Hi.X && z > s.Lo.Z && z < s.Hi.Z) return true; return false; }
    /// <summary>Whether the ground between two neighbours rises in steps a foot can take. Stairs can climb more than one step from one spot to the next.</summary>
    static bool Even(Body b, Vec3 p, Vec3 q, double rise) { double d = Math.Abs(p.Y - q.Y); if (d <= rise) return true; if (d > rise * 2.4) return false; double last = p.Y, top = Math.Max(p.Y, q.Y); for (int i = 1; i <= 6; i++) { var c = Vec3.Lerp(p, q, i / 6.0); double y = i == 6 ? q.Y : b.Floor(new(c.X, top, c.Z), .02, d + .5); if (Math.Abs(y - last) > rise) return false; last = y; } return true; }
    public readonly double Size; readonly double ox, oz; public IReadOnlyList<int> Links(int i) => links[i];
    /// <summary>The nearest standable spot, or -1.</summary>
    public int Near(Vec3 p, double within = 1.5, int part = -1) { int ci = (int)Math.Floor((p.X - ox) / Size), cj = (int)Math.Floor((p.Z - oz) / Size), n = (int)Math.Ceiling(within / Size), best = -1; double d = within; for (int i = ci - n; i <= ci + n; i++) for (int j = cj - n; j <= cj + n; j++) if (at.TryGetValue((i, j), out var l)) foreach (int q in l) { double m = (P[q] - p).Length; if (m < d && (part < 0 || Part[q] == part)) { d = m; best = q; } } return best; }
    /// <summary>Shortest walk between two spots with the corners that are not needed taken out, or null.</summary>
    public List<Vec3>? Path(Vec3 a, Vec3 b)
    {
        int s = Near(a), g = Near(b, 1.5, s < 0 ? -1 : Part[s]); if (s < 0 || g < 0) return null; var cost = new Dictionary<int, double> { [s] = 0 }; var from = new Dictionary<int, int>(); var q = new PriorityQueue<int, double>(); q.Enqueue(s, 0); var done = new HashSet<int>(); while (q.TryDequeue(out int u, out _)) { if (u == g) break; if (!done.Add(u)) continue; foreach (int v in links[u]) { double d = cost[u] + (P[v] - P[u]).Length; if (!cost.TryGetValue(v, out var o) || d < o - 1e-9) { cost[v] = d; from[v] = u; q.Enqueue(v, d + (P[v] - P[g]).Length); } } } if (!cost.ContainsKey(g)) return null;
        var l = new List<Vec3>(); for (int c = g; ; c = from[c]) { l.Add(P[c]); if (c == s) break; } l.Reverse(); var o2 = new List<Vec3> { l[0] }; var body = new Body(E, l[0]); for (int i = 0; i < l.Count - 1;) { int j = Math.Min(l.Count - 1, i + 60); while (j > i + 1 && !Straight(body, l, i, j)) j--; o2.Add(l[j]); i = j; } return o2;
    }
    static bool Straight(Body b, List<Vec3> l, int i, int j) { for (int k = i + 1; k <= j; k++) if (Math.Abs(l[k].Y - l[i].Y) > .02) return false; var d = l[j] - l[i]; int n = (int)Math.Ceiling(d.Length / .15); for (int k = 1; k < n; k++) if (!b.Fits(l[i] + d * (k / (double)n), 1.6)) return false; return true; }
    public static double Length(List<Vec3> p) { double l = 0; for (int i = 1; i < p.Count; i++) l += (p[i] - p[i - 1]).Length; return l; }
}
