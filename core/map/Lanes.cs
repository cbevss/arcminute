using Arcminute.Core.Audio;

namespace Arcminute.Core.Maps;

/// <summary>A place where someone can step out of cover in front of the player: from a spot that is fully hidden to one that is in the open.</summary>
public sealed record Lane(Vec3 Hid, Vec3 Out, double Az, double El, double M, string Name, int Room, int Portal) { public Vec3 Step => Out - Hid; /// <summary>Which way the step goes for the player: 1 to the right, -1 to the left.</summary>
    public int Side(Vec3 eye) => Ang.Wrap(Ang.YawOf(Out - eye) - Ang.YawOf(Hid - eye)) >= 0 ? 1 : -1; }
/// <summary>A walk that stays in view for most of its length.</summary>
public sealed record Run(List<Vec3> P, double Length, double Seen, double Climb, string Name);

/// <summary>What can be seen from one place. Everything is measured with the same geometry the exercise is played in.</summary>
public sealed class Sight
{
    public readonly EnvInst E; public readonly Nav N; public readonly Vec3 Foot, Eye; public readonly double Yaw; readonly Body body;
    public Sight(EnvInst e, Vec3 foot, double yaw, double eye) { E = e; N = Nav.Of(e.D.Id, e.Tweak, e.Mirrored); Foot = foot; Yaw = yaw; Eye = foot + Vec3.Up * eye; body = new(e, foot); }
    public double Az(Vec3 p) => Ang.Wrap(Ang.YawOf(p - Eye) - Yaw);
    public bool See(Vec3 from, Vec3 p) { var d = p - from; double l = d.Length; return l < .05 || !(E.Cast(from, d * (1 / l), l - .03) < l - .03); }
    public bool See(Vec3 p) => See(Eye, p);
    /// <summary>How much of a standing person can be seen, from 0 to 1, over head, chest, both shoulders, hips and knees.</summary>
    public double Share(Vec3 from, Vec3 foot, double tall = 1.72) { var f = foot - from; var r = Ang.Dir(Ang.YawOf(f) + 90, 0) * .2; int n = 0; if (See(from, foot + Vec3.Up * (tall - .14))) n++; if (See(from, foot + Vec3.Up * (tall * .72))) n++; if (See(from, foot + Vec3.Up * (tall * .78) + r)) n++; if (See(from, foot + Vec3.Up * (tall * .78) - r)) n++; if (See(from, foot + Vec3.Up * (tall * .5))) n++; if (See(from, foot + Vec3.Up * (tall * .28))) n++; return n / 6.0; }
    public bool HeadClear(Vec3 from, Vec3 foot, double h, double r = .14) { var p = foot + Vec3.Up * h; var s = Ang.Dir(Ang.YawOf(p - from) + 90, 0) * r; return See(from, p) && See(from, p + s) && See(from, p - s) && See(from, p + Vec3.Up * r) && See(from, p - Vec3.Up * r); }
    /// <summary>A name a player would use for a spot: the opening beside it, a named object, or the room.</summary>
    public (string Name, int Portal) NameOf(Vec3 p, double reach = 1.7) { double best = reach; int at = -1; foreach (var q in E.Portals) { var d = q.C - p; double off = Math.Max(0, new Vec3(d.X, 0, d.Z).Length - q.HalfU.Length * .6); if (Math.Abs(q.C.Y - p.Y - 1.1) > 2 || off >= best || q.Kind == "opening" && q.HalfU.Length > 3) continue; best = off; at = q.I; } if (at >= 0) return (E.Portals[at].Name, at); double near = 1.6; string? prop = null; foreach (var o in E.D.Props) if (o.Name != null) { var q = p - Vec3.Of(o.At); double c = Math.Cos(o.Yaw * Ang.D2R), s = Math.Sin(o.Yaw * Ang.D2R), x = Math.Max(0, Math.Abs(q.X * c - q.Z * s) - o.S[0] / 2), z = Math.Max(0, Math.Abs(q.X * s + q.Z * c) - o.S[2] / 2), y = Math.Max(0, Math.Abs(q.Y + .9 - o.S[1] / 2) - o.S[1] / 2 - .9); if (Math.Max(o.S[0], o.S[2]) > 7) continue; double m = Math.Sqrt(x * x + y * y + z * z); if (m < near) { near = m; prop = o.Name; } } int room = E.RoomAt(p + Vec3.Up * .5); return (prop ?? (room >= 0 ? E.Rooms[room].D.Name : "Open ground"), -1); }

    /// <summary>
    /// Every cover edge in view within a range and an angle to either side. Each edge is kept once, with the shortest honest step from
    /// fully hidden to in the open.
    /// </summary>
    public List<Lane> Lanes(double near, double far, double spread, double headAt = 1.58, Func<Vec3, bool>? only = null, double most = 1.5, double open = .8)
    {
        var o = new List<Lane>(); var vis = new Dictionary<int, double>(); double V(int i) { if (vis.TryGetValue(i, out var v)) return v; return vis[i] = Share(Eye, N.P[i]); }
        var l = new List<(double Cost, int H, int V)>(); for (int i = 0; i < N.P.Count; i++)
        {
            var p = N.P[i]; double m = (p + Vec3.Up * 1.4 - Eye).Length; if (m < near || m > far || !N.Real(i) || Math.Abs(Az(p)) > spread || only != null && !only(p)) continue; if (V(i) < open || !HeadClear(Eye, p, headAt)) continue;
            int best = -1; double bd = most; foreach (int h in Around(i, most)) { double d = (N.P[h] - p).Length; if (d >= bd || Math.Abs(N.P[h].Y - p.Y) > .05 || V(h) > 0) continue; bd = d; best = h; } if (best < 0 || !Clear(N.P[best], p)) continue; l.Add((Math.Abs(bd - .8) + .02 * m / 10, best, i));
        }
        foreach (var (_, h, v) in l.OrderBy(x => x.Cost)) { var a = N.P[h]; var b = N.P[v]; double az = Az(b), el = Ang.PitchOf(b + Vec3.Up * headAt - Eye), m = (b - Eye).Length; if (o.Any(q => Math.Abs(Ang.Wrap(q.Az - az)) < 3.5 && Math.Abs(q.El - el) < 5 && Math.Abs(q.M - m) < Math.Max(1.6, m * .2))) continue; var (name, portal) = NameOf(b); o.Add(new(a, b, az, el, m, name, N.Room[v], portal)); if (o.Count >= 90) break; } return o;
    }
    IEnumerable<int> Around(int i, double reach) { var seen = new HashSet<int> { i }; var q = new Queue<int>(); q.Enqueue(i); while (q.TryDequeue(out int u)) { if (u != i) yield return u; foreach (int v in N.Links(u)) if ((N.P[v] - N.P[i]).Length <= reach && seen.Add(v)) q.Enqueue(v); } }
    /// <summary>Whether a person can go straight from one spot to the other on level ground.</summary>
    public bool Clear(Vec3 a, Vec3 b, double tall = 1.7) { var d = b - a; int n = Math.Max(1, (int)Math.Ceiling(d.Length / .12)); for (int k = 0; k <= n; k++) if (!body.Fits(a + d * (k / (double)n), tall, .24)) return false; return true; }
    /// <summary>Spots in the open, spread out so that no two are close together.</summary>
    public List<(Vec3 P, double Az, double El, double M, string Name)> Spots(double near, double far, double spread, double headAt, int most, Rng r, Func<Vec3, bool>? only = null, double apart = 5) { var l = new List<int>(); for (int i = 0; i < N.P.Count; i++) { var p = N.P[i]; double m = (p + Vec3.Up * 1.4 - Eye).Length; if (m < near || m > far || !N.Real(i) || Math.Abs(Az(p)) > spread || only != null && !only(p)) continue; l.Add(i); } r.Shuffle(l); var o = new List<(Vec3, double, double, double, string)>(); foreach (int i in l) { var p = N.P[i]; double az = Az(p), el = Ang.PitchOf(p + Vec3.Up * headAt - Eye), m = (p - Eye).Length; if (o.Any(q => { double da = Ang.Wrap(q.Item2 - az), de = q.Item3 - el; return Math.Sqrt(da * da + de * de) < apart; }) || !HeadClear(Eye, p, headAt, .2) || Share(Eye, p) < .6 || !body.Fits(p, 1.7, .26)) continue; o.Add((p, az, el, m, NameOf(p).Name)); if (o.Count >= most) break; } return o; }
    /// <summary>Walks through the view between two spots, following the ground.</summary>
    public List<Run> Runs(double near, double far, double spread, double min, double max, int most, Rng r, double seen = .8, Func<List<Vec3>, bool>? only = null, int tries = 260, double climb = 0)
    {
        var l = new List<int>(); for (int i = 0; i < N.P.Count; i++) { var p = N.P[i]; double m = (p + Vec3.Up - Eye).Length; if (m >= near && m <= far && N.Real(i) && Math.Abs(Az(p)) <= spread) l.Add(i); } var o = new List<Run>(); if (l.Count < 4) return o; int paths = 0; for (int k = 0; k < tries && o.Count < most; k++)
        {
            int a = l[r.Int(l.Count)], b = l[r.Int(l.Count)]; double d = (N.P[a] - N.P[b]).Length; if (d < min * .6 || d > max || N.Part[a] != N.Part[b] || climb > 0 && Math.Abs(N.P[a].Y - N.P[b].Y) < climb || o.Any(q => (q.P[0] - N.P[a]).Length < 2.5 && (q.P[^1] - N.P[b]).Length < 2.5) || !See(N.P[a] + Vec3.Up * 1.2) || paths++ > 160) continue; var path = N.Path(N.P[a], N.P[b]); if (path == null) continue; double len = Nav.Length(path); if (len < min || len > max || only != null && !only(path)) continue; int n = 0, ok = 0; bool wide = false; foreach (var p in Along(path, .4)) { n++; if (See(p + Vec3.Up * 1.2) && See(p + Vec3.Up * 1.5)) ok++; if (Math.Abs(Az(p)) > spread + 12 || (p - Foot).Length < near * .7) wide = true; } if (wide || ok < seen * n || !See(path[0] + Vec3.Up * 1.2)) continue; o.Add(new(path, len, ok / (double)n, path[^1].Y - path[0].Y, NameOf(path[^1], 2.4).Name));
        } return o;
    }
    public static IEnumerable<Vec3> Along(List<Vec3> p, double step) { for (int i = 1; i < p.Count; i++) { var d = p[i] - p[i - 1]; int n = Math.Max(1, (int)(d.Length / step)); for (int k = 0; k < n; k++) yield return p[i - 1] + d * (k / (double)n); } yield return p[^1]; }
}
