using Arcminute.Core.Audio;
using Arcminute.Core.Maps;

namespace Arcminute.Core.Sixth;

/// <summary>A place in an environment where the whole circle of targets fits around the player.</summary>
public sealed record Spot(string Env, string Room, string Name, string Zone, double[] At, double R);

/// <summary>Finds and checks places for the circle of targets. It reads the same blocks that shots, walking and sound meet.</summary>
public static class Formation
{
    public const double Least = 2.5; /// <summary>How far the player may walk from the middle. Targets always stay in front of arm's length and in view.</summary>
    public static double Reach(double r) => Math.Min(2, r * .36);

    /// <summary>Why the circle does not fit here, or nothing when it does.</summary>
    public static string? Problem(EnvInst e, Vec3 foot, double yaw, double r, SixthSetup s)
    {
        var body = new Body(e, foot, Gait.For("r6siege")); double tall = body.M.Eye + .12, low = body.M.Low + .12; double floor = body.Floor(foot + Vec3.Up * .05, .1, .5); if (!double.IsFinite(floor) || Math.Abs(floor - foot.Y) > .06) return "There is no floor in the middle."; if (!body.Fits(foot, tall)) return "There is no room to stand in the middle.";
        int n = s.Count; var at = new Vec3[n]; for (int i = 0; i < n; i++) { at[i] = foot + Ang.Dir(yaw + SixthSpec.Angle(i, n), 0) * r + Vec3.Up * s.Height; if (Blocked(e, at[i], s.Size + .04)) return "Something stands where a target belongs."; double under = body.Floor(at[i], 0, s.Height + 1.2); if (!double.IsFinite(under)) return "A target would hang over nothing."; }
        var eye = foot + Vec3.Up * body.M.Eye; foreach (var t in at) { if (!e.Sees(eye, t)) return "A target would be hidden."; var d = (t - eye).Normalised; var side = Ang.Dir(Ang.YawOf(d) + 90, 0) * s.Size * .92; foreach (var p in new[] { t + side, t - side, t + Vec3.Up * s.Size * .92, t - Vec3.Up * s.Size * .92 }) if (!e.Sees(eye, p)) return "A target would be partly hidden."; }
        // Everywhere the player may walk, the targets have to stay in view and the ground has to be open.
        double go = Reach(r); int ok = 0, all = 0; foreach (double k in new[] { .5, 1 }) for (int a = 0; a < 12; a++) { var p = foot + Ang.Dir(yaw + a * 30, 0) * go * k; all++; double f = body.Floor(p + Vec3.Up * .05, .3, .6); if (!double.IsFinite(f) || Math.Abs(f - foot.Y) > .35) continue; p = new(p.X, f, p.Z); if (!body.Fits(p, tall)) continue; ok++; foreach (var t in at) if (!e.Sees(p + Vec3.Up * body.M.Eye, t) || !e.Sees(p + Vec3.Up * body.M.Low, t)) return "A target could be hidden from inside the area."; }
        return ok < all * .85 ? "There is too little room to move." : null;
    }
    static bool Blocked(EnvInst e, Vec3 p, double pad) { var m = new Vec3(pad, pad, pad); var l = new List<int>(); e.Around(p - m, p + m, l); foreach (int i in l) { ref readonly var s = ref e.Solids[i]; var q = s.In(p); double x = Math.Max(0, Math.Max(s.Lo.X - q.X, q.X - s.Hi.X)), y = Math.Max(0, Math.Max(s.Lo.Y - q.Y, q.Y - s.Hi.Y)), z = Math.Max(0, Math.Max(s.Lo.Z - q.Z, q.Z - s.Hi.Z)); if (x * x + y * y + z * z < pad * pad) return true; } return e.Tri != null && e.Tri.Touches(p - m, p + m); }
    /// <summary>How far a sound from a target stands out from the background at the player's ear, in dB.</summary>
    public static double Clear(EnvInst e, Vec3 at, Vec3 eye, double noise) { var (_, _, a, b) = new Acoustics(e).Heard(at, eye); return SixthCue.Level - 20 + Math.Max(a, b) - (e.Noise + noise * .6); }

    static readonly Dictionary<string, Lazy<List<Spot>>> cache = new();
    /// <summary>Every room or open place of an environment that holds the circle, best first. Searched once and then remembered.</summary>
    public static IReadOnlyList<Spot> Spots(string env, SixthSetup s)
    {
        var key = FormattableString.Invariant($"{env}|{s.Size}|{s.Dist}|{s.Height}|{s.Count}"); Lazy<List<Spot>>? l; lock (cache) if (!cache.TryGetValue(key, out l)) { if (cache.Count > 200) cache.Clear(); cache[key] = l = new(() => Search(env, s)); } return l.Value;
    }
    public static void Forget(string env) { lock (cache) foreach (var k in cache.Keys.Where(k => k.StartsWith(env + "|")).ToList()) cache.Remove(k); }
    static List<Spot> Search(string env, SixthSetup s)
    {
        var e = EnvInst.Get(env); int n = s.Count; double step = 360.0 / n, want = s.Dist; var found = new List<(double Rank, Spot S)>();
        if (e.D.Outdoor && e.D.Map == null && e.D.Stands.Count > 0) { var at = Vec3.Of(e.D.Stands[0].At); if (Problem(e, at, e.D.Stands[0].Yaw, want, s) == null) found.Add((1e6, new(env, e.Rooms[0].D.Id, e.Rooms[0].D.Name, "", new[] { at.X, at.Y, at.Z, e.D.Stands[0].Yaw }, want))); }
        var nav = Nav.Of(env); var body = Enumerable.Range(0, nav.P.Count).Where(i => nav.Walked(i)).ToArray();
        // First a quick look: how far away the nearest wall is along the lines the targets lie on.
        var quick = body.AsParallel().AsOrdered().Select(i => { var p = nav.P[i]; var eye = p + Vec3.Up * s.Height; double best = 0, turn = 0; for (double off = 0; off < step - 1; off += 15) { double free = 1e9; for (int k = 0; k < n && free > Least; k++) free = Math.Min(free, e.FirstHit(eye, Ang.Dir(off + SixthSpec.Angle(k, n), 0), want + 1) - s.Size - .1); if (free > best + 1e-9) { best = free; turn = off; } } return (I: i, R: Math.Min(want, best), Turn: turn); }).Where(q => q.R >= Math.Min(want, Math.Max(Least, want * .6))).ToList();
        foreach (var g in quick.GroupBy(q => nav.Room[q.I]))
        {
            var room = e.Rooms[g.Key]; var mid = (room.Lo + room.Hi) * .5; var l = g.OrderByDescending(q => Math.Round(q.R, 1)).ThenBy(q => (new Vec3(nav.P[q.I].X, 0, nav.P[q.I].Z) - new Vec3(mid.X, 0, mid.Z)).Length).ThenBy(q => q.I).ToList(); int tries = 0; var used = new List<Vec3>();
            foreach (var q in l)
            {
                if (tries++ > 260 || used.Count >= 3) break; var p = nav.P[q.I]; if (used.Any(u => (u - p).Length < 6)) continue; double r = Math.Round(Math.Floor(q.R * 10) / 10, 1); if (r < Least) continue; var foot = new Vec3(Math.Round(p.X, 2), p.Y, Math.Round(p.Z, 2)); if (Problem(e, foot, q.Turn, r, s) != null) continue;
                // The way the player starts is the one with the longest view. Every way is the same circle.
                double yaw = Enumerable.Range(0, n).Select(k => Ang.Wrap(q.Turn + k * step)).OrderByDescending(y => Math.Round(e.FirstHit(foot + Vec3.Up * 1.65, Ang.Dir(y, 0), 40), 1)).First(); if (Problem(e, foot, yaw, r, s) != null || Enumerable.Range(0, n).Any(k => Clear(e, foot + Ang.Dir(yaw + SixthSpec.Angle(k, n), 0) * r + Vec3.Up * s.Height, foot + Vec3.Up * 1.65, s.Noise) < 6)) continue;
                used.Add(foot); found.Add((-Math.Abs(r - want) - (used.Count - 1) * .2, new(env, room.D.Id, room.D.Name + (used.Count > 1 ? $" {used.Count}" : ""), room.D.Zone ?? "", new[] { foot.X, foot.Y, foot.Z, yaw }, r)));
            }
        }
        return found.OrderByDescending(f => f.Rank).Select(f => f.S).ToList();
    }
}
