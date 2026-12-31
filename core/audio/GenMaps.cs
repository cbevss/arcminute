using System.Collections.Concurrent;

namespace Arcminute.Core.Audio;

/// <summary>Rounds that use a map: its rooms, stairs, doors, ground and the corners someone can step out from.</summary>
public static partial class Gen
{
    /// <summary>What can and cannot be seen from one place on a map. Worked out once for each place.</summary>
    sealed class View { public bool[] Seen = Array.Empty<bool>(); /// <summary>How much of a sound at one metre is left at the ear, in dB, for every place.</summary>
        public double[] Reach = Array.Empty<double>(); public List<Maps.Lane> Lanes = new(); public int Home; /// <summary>For corners someone can walk to unseen: the last place on that walk.</summary>
        public Dictionary<Maps.Lane, int> Into = new(); }
    static readonly ConcurrentDictionary<(EnvInst, Vec3), Lazy<View>> views = new();
    static View Look(Ctx c)
    {
        if (views.Count > 60) views.Clear(); var e = c.E; var foot = c.T.Foot; return views.GetOrAdd((e, foot), k => new(() => { var eye = foot + Vec3.Up * 1.65; var v = new View { Seen = e.Nodes.AsParallel().AsOrdered().Select(p => e.Sees(eye, p + Vec3.Up * .3) || e.Sees(eye, p + Vec3.Up * 1) || e.Sees(eye, p + Vec3.Up * 1.6)).ToArray(), Reach = e.Nodes.AsParallel().AsOrdered().Select(p => { var (_, _, a, b) = new Acoustics(e).Heard(p + Vec3.Up * .1, eye); return Math.Max(a, b); }).ToArray(), Home = e.NearestNode(foot) }; var s = new Maps.Sight(e, foot, 0, 1.65); bool Shown(Maps.Lane l) => Whole(e, eye, l.Out); int Into(Vec3 p) => Enumerable.Range(0, e.Nodes.Count).Where(i => !v.Seen[i] && Math.Abs(e.Nodes[i].Y - p.Y) < .5 && (e.Nodes[i] - p).Length < 9 && e.Clear(e.Nodes[i], p)).OrderBy(i => (e.Nodes[i] - p).Length).DefaultIfEmpty(-1).First(); foreach (var l in s.Lanes(2.6, 34, 180, 1.45, null, 1.7)) if (Shown(l)) { v.Lanes.Add(l); int n = Into(l.Hid); if (n >= 0) v.Into[l] = n; } return v; })).Value;
    }
    static int Rel(Ctx c, double y) => y > c.T.Foot.Y + 1.2 ? 1 : y < c.T.Foot.Y - 1.2 ? -1 : 0;
    /// <summary>
    /// Makes sure every round on a map can be heard. The loudest moment of each source is lifted, as a whole, until it stands clear of
    /// the background. Distances are judged by loudness, so those rounds all get the same lift instead.
    /// </summary>
    static void Audible(Ctx c)
    {
        var h = c.T.Hears; if (c.K.Base == "nearfar") { for (int i = 0; i < h.Count; i++) { var x = h[i]; x.Gain *= (float)Db.Gain(18); h[i] = x; } return; }
        double floor = Core.Num.Lerp(9, 3, Math.Min(1, c.D)); var ac = new Acoustics(c.E); double noise = c.E.Noise + c.T.Noise * .6; foreach (var g in Enumerable.Range(0, h.Count).Where(i => !h[i].Ref).GroupBy(i => h[i].Emit)) { double best = -200; foreach (int i in g) { var (_, _, a, b) = ac.Heard(h[i].Path?.At(h[i].T) ?? h[i].At, c.Eye); best = Math.Max(best, Db.Of(h[i].Gain) - 20 + Math.Max(a, b) - noise); } if (best >= floor || best < -150) continue; float up = (float)Db.Gain(floor - best); foreach (int i in g) { var x = h[i]; x.Gain *= up; h[i] = x; } }
    }
    /// <summary>Only the ways in where someone stepping through can be seen from the player's place.</summary>
    static List<Portal> Showing(Ctx c, List<Portal> l, int home) { var e = c.E; var mid = (e.Rooms[home].Lo + e.Rooms[home].Hi) * .5; var o = l.Where(p => { var at = e.Nodes[e.DoorNode[p.Id]]; var inn = at + (new Vec3(mid.X, at.Y, mid.Z) - at).Normalised * .56; return Whole(e, c.Eye, inn); }).ToList(); return o.Count >= 2 ? o : throw new InvalidDataException($"Only {o.Count} ways in can be seen from {c.K.Stand}."); }
    /// <summary>Whether everything from the hips up can be seen.</summary>
    static bool Whole(EnvInst e, Vec3 eye, Vec3 foot) { for (double h = .75; h < 1.72; h += .06) if (!e.Sees(eye, foot + Vec3.Up * h)) return false; return true; }
    static double Flat(Vec3 a, Vec3 b) { var d = a - b; return Math.Sqrt(d.X * d.X + d.Z * d.Z); }
    /// <summary>The floor covering is the same on every level in some runs, so the surface does not give the height away. Chosen once for a run.</summary>
    static EnvTweak? Level(Ctx c) { var r = new Rng(Rng.Hash(c.S.Seed, 41)); if (r.Unit() > .35 + .6 * c.V("similar")) return c.Room; string f = new[] { "wood", "concrete", "tile", "metal" }[r.Int(4)]; return Ctx.With(c.Room, x => x.Floor ??= f); }
    static string Words(string s) => s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s[1..];

    /// <summary>Which way someone walks a route that ends at a node, out of sight, taking about as long as asked.</summary>
    static List<Vec3> Way(Ctx c, View v, int end, double len, Func<int, bool>? also = null, bool hidden = true)
    {
        var e = c.E; for (int slack = 0; slack < 5; slack++) { var l = new List<int>(); for (int n = 0; n < e.Nodes.Count; n++) { if (n == end) continue; double q = e.PathLength(end, n); if (q < len * (.55 - slack * .1) || q > len * (1.4 + slack * .5) || slack < 4 && also != null && !also(n) || (e.Nodes[n] - c.Eye).Length > c.V("far") * (1.6 + slack)) continue; l.Add(n); } c.R.Shuffle(l); foreach (int n in l.Take(24)) { var p = e.PathNodes(n, end)!; if (hidden && slack < 4 && p.Count(x => v.Seen[x]) > slack) continue; var w = p.Select(x => e.Nodes[x]).ToList(); if (!Crosses(e, w, c.T.Foot)) return w; } }
        var at = e.Nodes[end]; return new() { at + new Vec3(.5, 0, 0), at - new Vec3(.5, 0, 0), at };
    }
    static Emit Walks(Ctx c, int emit, double from, List<Vec3> path, string move, double speed, string name) { var w = new Walker(c.E, c.R, c.T.Hears, emit, from); w.Go(path, move, speed); var em = w.Finish(); em.Name = name; em.Main = emit == 0; c.T.Emits.Add(em); return em; }
    static void PickAsk(Ctx c, string key, string text, string[] options, int right, double open, double window, Vec3 at) => c.T.Asks.Add(new() { K = AskKind.Pick, Key = key, Text = text, Options = options, Right = right, Open = open, Window = window, Emit = 0, Lo = at, Hi = at });
    static (string[] O, int Right) Mixed(Ctx c, string right, IEnumerable<string> others, int n) { var l = others.Where(x => x != right).Distinct().ToList(); c.R.Shuffle(l); l = l.Take(n - 1).Append(right).OrderBy(x => x, StringComparer.Ordinal).ToList(); return (l.ToArray(), l.IndexOf(right)); }

    static void Mapped(Ctx c, string env)
    {
        switch (c.K.Kind)
        {
            case "locate": Locate(c, env, 0); break; case "levels": Locate(c, env, 1); break; case "room": InRoom(c, env); break; case "stair": OnStairs(c, env); break; case "heading": Heading(c, env); break; case "door": AtDoor(c, env); break; case "count": Count(c, env); break; case "ground": Ground(c, env); break; case "gear": Gear(c, env); break; case "order": Order(c, env); break;
            case "enter": Enter(c, env, false); break; case "knock": Enter(c, env, true); break; case "above": Above(c, env); break; case "compete": Compete(c, env); break; case "trail": Trail(c, env); break; case "noise": Noisy(c, env); break; case "sight": Heard(c, env); break; default: throw new InvalidDataException(c.K.Kind);
        }
    }

    // ---- Where was it? ----
    /// <summary>One sound at a real place on the map, near the floor or at hand height. Mode 1 keeps it off the player's own level.</summary>
    static void Locate(Ctx c, string env, int mode)
    {
        c.Place(env, mode == 1 ? Level(c) : c.Room); var e = c.E; double az = c.Side8() * 45 + c.R.Range(-20, 20); var floors = e.Nodes.Select(n => Rel(c, n.Y)).Distinct().Where(f => f != 0).OrderBy(f => f).ToArray(); int fl = mode == 0 ? 0 : floors.Length == 0 ? 0 : floors[c.Deck(floors.Length, 12)]; bool shut = c.R.Unit() < c.V("block"); int n = Spot(c, az, c.V("near"), c.V("far"), fl, shut, 0, mode == 0 && !shut ? i => e.Sees(c.Eye, e.Nodes[i] + Vec3.Up) : null); if (n < 0) n = Spot(c, double.NaN, 1, 60, fl, false, 20);
        var id = Brief(c, c.Snd, c.V("length")); if (id == "step") id = $"step.{e.SurfaceAt(e.Nodes[n])}.walk"; bool low = id.StartsWith("step") || id is "env.fall"; var at = e.Nodes[n] + Vec3.Up * (low ? .1 : c.R.Range(.7, 1.5)); int rep = c.N("repeats"); double gap = Math.Max(.5, Secs(id) * .7 + .15), db = Math.Clamp(Core.Num.Lerp(9, 3, c.D) - Clear(c, at, Sounds.Find(id)!.Level), 0, 14); for (int i = 0; i < rep; i++) c.Sound(i * gap, id, 0, at, db); c.T.Emits.Add(new() { Main = true, Name = Sounds.Find(id)!.Name, Sound = id, Path = Route.Still(at), Till = (rep - 1) * gap }); int dn = c.Mix("distract"); for (int i = 0; i < dn; i++) Distract(c, i + 1, -.4, Math.Max(1.4, rep * gap), .4);
        c.T.Lead = c.R.Range(c.V("delay0"), Math.Max(c.V("delay0") + .1, c.V("delay1"))); c.T.Zone = Sector(c.Az(at)); c.T.Info["room"] = Named(e, at); c.T.Tag = (Rel(c, e.Nodes[n].Y) is var q && q > 0 ? "Above, " : q < 0 ? "Below, " : "") + Named(e, at); c.AskAim("direction", mode == 1 ? "Aim at the sound on the other floor and shoot" : "Turn to the sound and shoot", at, at, 0, c.V("window"), 0);
    }
    static string Named(EnvInst e, Vec3 p) { int r = e.RoomAt(p + Vec3.Up * .3); return r < 0 ? "Outside" : e.Rooms[r].D.Name; }

    // ---- Which room? ----
    static void InRoom(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var v = Look(c); int here = e.NodeRoom[v.Home]; double far = c.V("far"); var rooms = Enumerable.Range(0, e.Nodes.Count).Where(n => !v.Seen[n] && e.NodeRoom[n] != here && double.IsFinite(e.PathLength(v.Home, n)) && (e.Nodes[n] - c.Eye).Length < far && (c.D > .35 || Rel(c, e.Nodes[n].Y) == 0)).GroupBy(n => e.NodeRoom[n]).Where(g => g.Count() >= 1).Select(g => (R: g.Key, N: g.ToList(), M: g.Min(n => (e.Nodes[n] - c.Eye).Length))).OrderBy(g => g.M).ToList();
        if (rooms.Count < 3) rooms = Enumerable.Range(0, e.Nodes.Count).Where(n => e.NodeRoom[n] != here && double.IsFinite(e.PathLength(v.Home, n))).GroupBy(n => e.NodeRoom[n]).Select(g => (R: g.Key, N: g.ToList(), M: g.Min(n => (e.Nodes[n] - c.Eye).Length))).OrderBy(g => g.M).Take(5).ToList(); rooms = rooms.GroupBy(g => e.Rooms[g.R].D.Name).Select(g => g.First()).Take(8).ToList(); var pick = rooms[c.Deck(rooms.Count, 13)]; int end = pick.N.OrderBy(n => c.R.Unit()).First(); var move = c.Move(); double sp = c.Speed; var path = Way(c, v, end, c.V("length") * Walker.Gait(move).Speed * sp, n => e.NodeRoom[n] != pick.R); var em = Walks(c, 0, 0, path, move, sp, "Footsteps"); var at = path[^1]; string name = e.Rooms[pick.R].D.Name; var near = rooms.Where(r => r.R != pick.R).OrderBy(r => r.N.Min(n => (e.Nodes[n] - at).Length)).Select(r => e.Rooms[r.R].D.Name).ToList(); var (o, k) = Mixed(c, name, c.D > .5 ? near.Take(4) : near, Math.Min(rooms.Count, c.D < .3 ? 3 : c.D < .7 ? 4 : 5));
        PickAsk(c, "room", "Which room did they stop in?", o, k, 0, em.Till + c.V("window"), at + Vec3.Up * .9); if (c.V("exact") >= .5) c.AskAim("direction", "Now aim at where they stand and shoot", at, Head(at), em.Till, c.V("window"), 0); c.T.Zone = Sector(c.Az(at)); c.T.Tag = name; c.T.Info["move"] = move; c.T.Info["map"] = "names";
    }

    // ---- On the stairs ----
    static readonly string[] Climbs = { "Going up", "Staying on their floor", "Going down" };
    static void OnStairs(Ctx c, string env)
    {
        c.Place(env, Level(c)); var e = c.E; var v = Look(c); var runs = e.StairRuns.Where(s => ((s.Lo + s.Hi) * .5 - c.Eye).Length < Math.Max(c.V("far"), 14)).ToList(); if (runs.Count == 0) runs = e.StairRuns.OrderBy(s => ((s.Lo + s.Hi) * .5 - c.Eye).Length).Take(1).ToList(); int want = c.Deck(3, 14); var move = c.Move(); double sp = c.Speed; List<Vec3> path; string by = ""; if (want == 1 || runs.Count == 0) { want = 1; int end = Spot(c, double.NaN, c.V("near"), c.V("far"), c.R.Unit() < .4 ? 9 : 0, true, WalkLevel(move)); if (end < 0) end = v.Home; path = Way(c, v, end, c.V("length") * Walker.Gait(move).Speed * sp, n => Math.Abs(e.Nodes[n].Y - e.Nodes[end].Y) < .4); if (path.Any(p => Math.Abs(p.Y - path[0].Y) > 1)) { var a = e.Nodes[end]; path = new() { a + new Vec3(.6, 0, 0), a - new Vec3(.6, 0, 0), a + new Vec3(.4, 0, .2), a }; } }
        else { var s = runs[c.R.Int(runs.Count)]; int lo = e.DoorNode[s.D.Id], hi = lo + 1, a = want == 0 ? lo : hi, b = want == 0 ? hi : lo; double run = c.V("length") * Walker.Gait(move).Speed * sp * .3; int Off(int from, int not) => Enumerable.Range(0, e.Nodes.Count).Where(n => Math.Abs(e.Nodes[n].Y - e.Nodes[from].Y) < .3 && e.PathLength(from, n) is > .5 and var q && q < Math.Max(3.5, run) && e.PathLength(not, n) > q).OrderBy(_ => c.R.Unit()).DefaultIfEmpty(from).First(); int p0 = Off(a, b), p1 = Off(b, a); path = (e.Path(p0, a) ?? new()).Concat(e.Path(b, p1) ?? new()).ToList(); by = $", {e.Rooms.First(r => r.D.Id == s.D.A).D.Name} stairs"; }
        var em = Walks(c, 0, 0, path, move, sp, "Footsteps"); var at = path[^1]; PickAsk(c, "stairs", "Which way did they go?", Climbs, want, 0, em.Till + c.V("window"), at + Vec3.Up * .9); if (c.V("exact") >= .5) c.AskAim("direction", "Now aim at where they ended and shoot", at, Head(at), em.Till, c.V("window"), 0); c.T.Zone = Sector(c.Az(at)); c.T.Tag = Climbs[want] + by; c.T.Info["move"] = move;
    }

    // ---- Which way are they moving? ----
    public static readonly string[] Headings = { "Towards you", "Away from you", "To your left", "To your right" };
    static void Heading(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var v = Look(c); int want = c.Deck(4, 15); var move = c.Move(); double sp = c.Speed, len = Math.Max(3.5, c.V("length") * Walker.Gait(move).Speed * sp); double near = c.V("near"), far = c.V("far"), sure = Core.Num.Lerp(2.4, 1.4, c.D); List<Vec3>? path = null; (double In, double Side) Of(List<Vec3> p) { double r0 = Flat(p[0], c.T.Foot), r1 = Flat(p[^1], c.T.Foot), turn = Ang.Wrap(Ang.YawOf(p[^1] - c.Eye) - Ang.YawOf(p[0] - c.Eye)); return (r0 - r1, turn * Ang.D2R * (r0 + r1) / 2); }
        var l = Enumerable.Range(0, e.Nodes.Count).Where(n => Rel(c, e.Nodes[n].Y) == 0 && (e.Nodes[n] - c.Eye).Length is var m && m > near && m < far * 1.3 && double.IsFinite(e.PathLength(v.Home, n))).ToList(); for (int k = 0; k < 900 && l.Count > 1; k++) { int a = l[c.R.Int(l.Count)], b = l[c.R.Int(l.Count)]; double q = e.PathLength(a, b), loose = 1 + k / 300 * .5; if (a == b || q > len * 1.35 * loose || q < Math.Min(len * .6 / loose, 6)) continue; var pn = e.PathNodes(a, b)!; if (k < 700 && pn.Any(x => v.Seen[x])) continue; var p = pn.Select(x => e.Nodes[x]).ToList(); if (q > Flat(p[0], p[^1]) * 1.25 || Crosses(e, p, c.T.Foot)) continue; var (i, s) = Of(p); int got = Math.Abs(i) > Math.Abs(s) * sure ? i > 0 ? 0 : 1 : Math.Abs(s) > Math.Abs(i) * sure ? s < 0 ? 2 : 3 : -1; if (got != want) continue; path = p; break; }
        if (path == null) { var d = Ang.Dir(c.T.Yaw + c.R.Range(-40, 40), 0); path = new() { c.T.Foot + d * 7, c.T.Foot + d * 3 }; want = 0; }
        var em = Walks(c, 0, 0, path, move, sp, "Footsteps"); var mid = path[^1]; double az0 = c.Az(path[0]); PickAsk(c, "heading", "Which way are they going, as seen when you face them?", Headings, want, 0, em.Till + c.V("window"), mid + Vec3.Up * .9); if (c.V("exact") >= .5) c.AskAim("direction", "Now aim at where they are and shoot", mid, Head(mid), em.Till, c.V("window"), 0); c.T.Zone = Sector(az0); c.T.Tag = Headings[want]; c.T.Info["move"] = move;
    }

    // ---- Which opening? ----
    static void AtDoor(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var l = e.Portals.Where(p => p.Kind is "door" or "window" or "panel" or "hatch" && (p.C - c.Eye).Length is var m && m > c.V("near") && m < c.V("far")).ToList(); if (l.Count < 3) l = e.Portals.Where(p => p.Kind != "stairs").OrderBy(p => (p.C - c.Eye).Length).Take(5).ToList(); int side = c.Side8(); var g = l.Where(p => Math.Abs(Ang.Wrap(c.Az(p.C) - side * 45)) < 40).ToList(); if (g.Count == 0) g = l; if (c.D < .5) { var same = g.Where(p => Rel(c, p.C.Y - 1) == 0).ToList(); if (same.Count > 0) g = same; } var q = g[c.R.Int(g.Count)]; string id = q.Kind == "window" ? c.R.Coin() ? "env.window" : "env.glass" : q.Kind is "panel" or "hatch" ? "env.break" : c.R.Coin() ? "env.dooropen" : "env.doorclose"; if (Sounds.Find(id) == null) id = "env.dooropen"; int rep = c.N("repeats"); double gap = Math.Max(.7, Secs(id) + .15), db = Math.Clamp(Core.Num.Lerp(9, 3, c.D) - Clear(c, q.C, Sounds.Find(id)!.Level), 0, 14); for (int i = 0; i < rep; i++) c.Sound(i * gap, id, 0, q.C, db); c.T.Emits.Add(new() { Main = true, Name = Sounds.Find(id)!.Name, Sound = id, Path = Route.Still(q.C), Till = (rep - 1) * gap }); foreach (var p in l) c.T.Marks.Add(new() { At = p.C, Name = p.Name, Id = p.Id });
        c.T.Zone = Sector(c.Az(q.C)); c.T.Tag = q.Name; c.T.Info["entrance"] = q.Name; c.AskAim("opening", "Aim at the door, window or wall that made the sound", q.C - q.HalfV * .6, q.C + q.HalfV * .6, 0, c.V("window"), 0);
    }

    // ---- How many? ----
    static readonly string[] Heads = { "One", "Two", "Three", "Four" };
    static void Count(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var v = Look(c); int most = c.D < .35 ? 3 : 4, n = 1 + c.Deck(most, 16); bool alike = c.R.Unit() < c.V("similar"); var first = c.Move(); double len = c.V("length"); var used = new List<Vec3>(); for (int k = 0; k < n; k++) { var move = alike ? first : c.Moves[k % c.Moves.Length]; int end = Spot(c, c.R.Range(-180, 180), c.V("near"), c.V("far"), c.D > .5 ? 9 : 0, true, WalkLevel(move), i => used.All(u => (u - e.Nodes[i]).Length > Core.Num.Lerp(7, 3.5, c.D))); if (end < 0) end = Spot(c, double.NaN, 1, 60, 9, false, 20); used.Add(e.Nodes[end]); double sp = c.Speed * c.R.Range(.9, 1.1); var path = Way(c, v, end, len * Walker.Gait(move).Speed * sp); Walks(c, k, k * Core.Num.Lerp(1.1, .3, c.D), path, move, sp, n == 1 ? "The only person" : $"Person {k + 1}"); }
        PickAsk(c, "count", "How many people are moving?", Heads[..most], n - 1, 0, c.T.Emits.Max(x => x.Till) + c.V("window"), used[0] + Vec3.Up * .9); c.T.Tag = $"{Heads[n - 1]}{(n > 1 && alike ? ", all alike" : "")}"; c.T.Zone = "several";
    }

    // ---- What are they walking on? ----
    static void Ground(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var by = Enumerable.Range(0, e.Nodes.Count).Where(n => (e.Nodes[n] - c.Eye).Length is var m && m > c.V("near") && m < c.V("far") * 1.5 && double.IsFinite(e.PathLength(Look(c).Home, n))).GroupBy(n => e.SurfaceAt(e.Nodes[n])).Where(g => Sounds.Known($"step.{g.Key}.walk")).ToDictionary(g => g.Key, g => g.ToList()); var kinds = by.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(); string want = kinds[c.Deck(kinds.Count, 17)]; var spots = by[want].OrderBy(n => (e.Nodes[n] - c.Eye).Length).Take(6).ToList(); var a = e.Nodes[spots[c.R.Int(spots.Count)]]; var move = c.Move(); double sp = c.Speed, len = Math.Max(2.5, c.V("length") * Walker.Gait(move).Speed * sp); var dir = c.R.Coin() ? new Vec3(.8, 0, 0) : new Vec3(0, 0, .8); var path = new List<Vec3> { a }; for (double q = 0; q < len; q += .8) path.Add(path.Count % 2 == 1 && e.Free(a + dir, .2) && e.SurfaceAt(a + dir) == want ? a + dir : path.Count % 2 == 1 ? a + dir * .35 : a); var em = Walks(c, 0, 0, path, move, sp, "Footsteps");
        string N(string id) => Material.Get(id).Name; var (o, k) = Mixed(c, N(want), kinds.Concat(new[] { "concrete", "wood", "metal", "gravel", "tile" }).Where(x => x != want).Select(N), c.D < .35 ? 3 : c.D < .7 ? 4 : 5); PickAsk(c, "ground", "What are they walking on?", o, k, 0, em.Till + c.V("window"), a + Vec3.Up * .1); c.T.Zone = Sector(c.Az(a)); c.T.Tag = N(want); c.T.Info["room"] = Named(e, a); c.T.Info["move"] = move;
    }

    // ---- What was that? ----
    static void Gear(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var all = c.Snd.Distinct().ToList(); string id = all[c.Deck(all.Count, 18)], group = Sounds.Group(id); int n = Spot(c, c.Side8() * 45, c.V("near"), c.V("far"), 0, c.R.Unit() < c.V("block"), 0); if (n < 0) n = Spot(c, double.NaN, 1, 60, 9, false, 20); var at = e.Nodes[n] + Vec3.Up * 1.1; double db = Math.Clamp(Core.Num.Lerp(10, 4, c.D) - Clear(c, at, Sounds.Find(id)!.Level), 0, 16); int rep = c.N("repeats"); double gap = Math.Max(.9, Secs(id) + .2); for (int i = 0; i < rep; i++) c.Sound(i * gap, id, 0, at, db); c.T.Emits.Add(new() { Main = true, Name = Sounds.Find(id)!.Name, Sound = id, Path = Route.Still(at), Till = (rep - 1) * gap }); int dn = c.Mix("distract"); for (int i = 0; i < dn; i++) Distract(c, i + 1, -.4, Math.Max(1.6, rep * gap), .5);
        var others = all.Where(x => x != id); if (c.D > .5) others = others.OrderByDescending(x => Sounds.Group(x) == group).Take(5); var (o, k) = Mixed(c, Sounds.Find(id)!.Name, others.Select(x => Sounds.Find(x)!.Name), c.D < .35 ? 3 : c.D < .7 ? 4 : 5); PickAsk(c, "gear", "What did you hear?", o, k, 0, (rep - 1) * gap + c.V("window"), at); if (c.V("exact") >= .5) c.AskAim("direction", "Now aim at it and shoot", at, at, 0, c.V("window"), 0); c.T.Zone = Sector(c.Az(at)); c.T.Tag = Sounds.Find(id)!.Name;
    }

    // ---- In order ----
    static void Order(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; int most = Math.Max(2, c.N("seq")), n = Math.Clamp(2 + (int)Math.Floor(c.I / (double)Math.Max(1, c.S.Trials) * (most - 1) + 1e-9), 2, 6); bool alike = c.R.Unit() < c.V("similar"); string one = c.Snd[c.R.Int(c.Snd.Length)]; double t = 0; var used = new List<double>(); int rep = c.N("repeats"); for (int k = 0; k < n; k++) { int q = -1; for (int j = 0; j < 40; j++) { int s = Spot(c, c.R.Range(-180, 180), c.V("near"), c.V("far"), 0, false, 5); if (s < 0) continue; q = s; if (used.All(a => Math.Abs(Ang.Wrap(a - c.Az(e.Nodes[s]))) > (j < 28 ? 24 : 12))) break; } var at = e.Nodes[Math.Max(0, q)] + Vec3.Up * 1; used.Add(c.Az(at)); string id = alike ? one : c.Snd[c.R.Int(c.Snd.Length)]; double db = Math.Clamp(8 - Clear(c, at, Sounds.Find(id)!.Level), 0, 14); for (int i = 0; i < rep; i++) { c.Sound(t, id, k, at, db); t += rep > 1 ? Math.Max(.35, Secs(id) * .6) : 0; } c.T.Emits.Add(new() { I = k, Main = k == 0, Name = $"Sound {k + 1}, {Named(e, at)}", Sound = id, Path = Route.Still(at), From = t, Till = t }); c.T.Marks.Add(new() { At = at, Name = (k + 1).ToString() }); t += Math.Max(.6, Secs(id) * .7 + .2); }
        double open = t + c.V("delay0"); string[] ord = { "first", "second", "third", "fourth", "fifth", "sixth" }; for (int k = 0; k < n; k++) { var at = c.T.Emits[k].Path.P[0]; c.AskAim("order", $"Shoot where the {ord[k]} sound was", at, at, open, c.V("window") / 2 + 1, k, k); } c.T.Tag = $"{n} sounds{(alike ? ", all the same" : "")}"; c.T.Zone = "sequence"; c.T.Info["n"] = n.ToString();
    }

    // ---- Listening, then shooting ----
    /// <summary>Puts a target behind cover at a corner and has it step out. The crosshair is judged against the spot where it stops.</summary>
    static void Step(Ctx c, Maps.Lane l, double at, int entrance = -1) { double size = c.V("size"), r = .24 * size, half = Math.Min(.87 - r, .6 * size), h = 1.74 - r - half, secs = l.Step.Length / 3.2; var pop = new Pop { At = at, Stay = c.V("window") + secs * .6, R = r, Half = half, Entrance = entrance, Aim = secs }; var a = l.Hid + Vec3.Up * h; var b = l.Out + Vec3.Up * h; bool back = c.R.Unit() < c.V("moving") * .6 && pop.Stay > secs * 2 + 1.1; pop.Path = back ? new(new[] { at, at + secs, at + pop.Stay - secs - .1, at + pop.Stay - .1 }, new[] { a, b, b, a }) : new(new[] { at, at + secs }, new[] { a, b }); c.T.Pop = pop; c.T.Zoom = c.V("zoom"); }
    static void ShootAsk(Ctx c, string text, Maps.Lane l, bool after = false) { var p = c.T.Pop!; c.T.Asks.Add(new() { K = AskKind.Shoot, Key = "shoot", Text = text, Open = after ? p.At : 0, Window = after ? p.Stay : p.At + p.Stay, Emit = 0, Lo = l.Out + Vec3.Up, Hi = l.Out + Vec3.Up }); }
    /// <summary>A corner to step out from, on the side this round asks for when there is one.</summary>
    static Maps.Lane Corner(Ctx c, View v, Func<Maps.Lane, bool>? also = null) { double az = c.Side8() * 45; var l = v.Lanes.Where(q => q.M > c.V("near") && q.M < c.V("far") && (also == null || also(q))).ToList(); if (l.Count == 0) l = v.Lanes.Where(q => also == null || also(q)).ToList(); if (l.Count == 0) l = v.Lanes; if (l.Count == 0) throw new InvalidDataException("Nobody can step into view at this place."); double Off(Maps.Lane q) => Math.Abs(Ang.Wrap(c.Az(q.Out) - az)); var near = l.Where(q => Off(q) < 32).ToList(); if (near.Count == 0) { double least = l.Min(Off); near = l.Where(q => Off(q) < least + 12).ToList(); } return near[c.R.Int(near.Count)]; }
    static List<Vec3> To(Ctx c, View v, Maps.Lane l, double len) { var e = c.E; int n = v.Into.GetValueOrDefault(l, -1); if (n < 0) { var d = l.Hid - l.Out; d = new Vec3(d.X, 0, d.Z).Normalised * .4; return new() { l.Hid + d, l.Hid, l.Hid + d, l.Hid, l.Hid + d, l.Hid }; } double first = (e.Nodes[n] - l.Hid).Length; var p = Way(c, v, n, Math.Max(1.5, len - first)); p.Add(l.Hid); return p; }
    static List<(string Name, Vec3 At)> Openings(View v) => v.Lanes.GroupBy(l => l.Name).Select(g => (g.Key, g.OrderBy(l => l.M).First().Out + Vec3.Up * 1.3)).ToList();
    static void Mark(Ctx c, View v, Maps.Lane l, out int entrance) { var o = Openings(v).Where(x => x.Name == l.Name || Ang.Between(x.At - c.Eye, l.Out + Vec3.Up * 1.3 - c.Eye) > 14).ToList(); entrance = o.FindIndex(x => x.Name == l.Name); foreach (var (n, at) in o) c.T.Marks.Add(new() { At = n == l.Name ? l.Out + Vec3.Up * 1.3 : at, Name = n, Id = n }); }

    /// <summary>Steps, or only a door, tell where someone will step into view.</summary>
    static void Enter(Ctx c, string env, bool knock)
    {
        c.Place(env, c.Room); var e = c.E; var v = Look(c); var l = Corner(c, v, knock ? q => q.Portal >= 0 : v.Into.ContainsKey); Mark(c, v, l, out int en); double at; string tag = l.Name; if (knock) { var id = "env.dooropen"; var from = l.Portal >= 0 ? e.Portals[l.Portal].C : l.Hid + Vec3.Up; double db = Math.Clamp(Core.Num.Lerp(10, 4, c.D) - Clear(c, from, Sounds.Find(id)!.Level), 0, 14); int rep = c.N("repeats"); for (int i = 0; i < rep; i++) c.Sound(i * .8, id, 0, from, db); c.T.Emits.Add(new() { Main = true, Name = "Door", Sound = id, Path = Route.Still(from), Till = (rep - 1) * .8 }); int dn = c.Mix("distract"); for (int i = 0; i < dn; i++) Distract(c, i + 1, -.3, rep * .8 + 1, .45); at = (rep - 1) * .8 + c.R.Range(c.V("delay0"), Math.Max(c.V("delay0") + .1, c.V("delay1"))); }
        else { var move = c.Move(); double sp = c.Speed; var em = Walks(c, 0, 0, To(c, v, l, c.V("length") * Walker.Gait(move).Speed * sp), move, sp, "Footsteps"); at = em.Till; if (c.R.Unit() < c.V("fakes") * .6) { at += c.R.Range(.5, 1.6); tag += ", after a pause"; } c.T.Info["move"] = move; }
        Step(c, l, at + .05, en); c.T.Zone = Sector(c.Az(l.Out)); c.T.Tag = tag; c.T.Info["entrance"] = l.Name; ShootAsk(c, knock ? "Aim at the opening you heard" : "Aim where they will step out", l);
    }
    /// <summary>First the floor, then the target once they have reached the player's own level.</summary>
    static void Above(Ctx c, string env)
    {
        c.Place(env, Level(c)); var e = c.E; var v = Look(c); var move = c.Move(); double sp = c.Speed; var floors = new[] { 1, 0, -1 }.Where(f => Enumerable.Range(0, e.Nodes.Count).Any(n => Rel(c, e.Nodes[n].Y) == f && !v.Seen[n] && (e.Nodes[n] - c.Eye).Length < c.V("far") * 1.3)).ToList(); if (floors.Count == 0) floors.Add(0); int want = floors[c.Deck(floors.Count, 6)]; int end = Spot(c, c.Side8() * 45, Math.Max(1, c.V("near")), c.V("far"), want, true, WalkLevel(move)); if (end < 0) end = Spot(c, double.NaN, 0, 60, want, false, 30); var path = Way(c, v, Math.Max(0, end), c.V("length") * Walker.Gait(move).Speed * sp, n => Math.Abs(e.Nodes[n].Y - e.Nodes[end].Y) < .5); var em = Walks(c, 0, 0, path, move, sp, "Footsteps"); var here = path[^1]; double ask = em.Till + 2.2; PickAsk(c, "floor", "Which floor are they on?", new[] { "Above", "Same level", "Below" }, 1 - want, 0, ask, here + Vec3.Up * .9);
        // A second person then comes round a corner on the player's level, so the listening and the shot stay apart.
        var l = Corner(c, v, v.Into.ContainsKey); var w2 = new Walker(e, c.R, c.T.Hears, 1, ask + .2); w2.Go(To(c, v, l, 4 * sp), "run", 1); var e2 = w2.Finish(); e2.Name = "Second person"; c.T.Emits.Add(e2); Step(c, l, e2.Till + .05); ShootAsk(c, "Now they are on your level. Hit them as they step out", l, true); c.T.Zone = Sector(c.Az(l.Out)); c.T.Tag = (want > 0 ? "Above" : want < 0 ? "Below" : "Same level") + ", then " + l.Name; c.T.Info["move"] = move;
    }
    /// <summary>Several sounds at several corners. The one asked for tells where the target will step out.</summary>
    static void Compete(Ctx c, string env)
    {
        c.Place(env, c.Room); var v = Look(c); var all = c.Snd.Distinct().ToList(); string main = all[c.Deck(all.Count, 9)]; var l = Corner(c, v); var others = v.Lanes.Where(q => Math.Abs(Ang.Wrap(q.Az - l.Az)) > Core.Num.Lerp(60, 28, c.D)).ToList(); c.R.Shuffle(others); int n = Math.Max(1, c.Mix("distract")), rep = c.N("repeats"); double total = Math.Max(2.4, rep * 1.1); void Src(int k, string id, Vec3 p, double off) { var at = p + Vec3.Up * (id.StartsWith("step") ? .1 : 1.1); double db = Math.Clamp(Core.Num.Lerp(k == 0 ? 12 : 9, k == 0 ? 6 : 6, c.D) - Clear(c, at, Sounds.Find(id)!.Level), -8, 14); for (double q = off; q < total; q += Math.Max(1, Secs(id) + .1) * c.R.Range(.95, 1.15)) c.Sound(q, id, k, at, db); c.T.Emits.Add(new() { I = k, Main = k == 0, Name = Kind(id), Sound = id, Path = Route.Still(at), Till = total }); }
        Src(0, main, l.Hid, 0); var rest = all.Where(x => x != main).ToList(); c.R.Shuffle(rest); if (c.D > .6) rest = rest.OrderByDescending(x => Sounds.Group(x) == Sounds.Group(main)).ToList(); var kept = new List<Maps.Lane>(); foreach (var q in others) { if (kept.Count >= Math.Min(n, rest.Count)) break; if (kept.All(x => Math.Abs(Ang.Wrap(x.Az - q.Az)) > 25)) kept.Add(q); } for (int k = 0; k < kept.Count; k++) Src(k + 1, rest[k], kept[k].Hid, c.R.Range(0, .6)); Step(c, l, total + c.R.Range(c.V("delay0"), Math.Max(c.V("delay0") + .1, c.V("delay1")))); string name = Kind(main).ToLowerInvariant(); c.T.Brief = "Listen for: " + name; c.T.Lead = 1.8; c.T.Tag = Kind(main) + $", {kept.Count + 1} sounds"; c.T.Info["target"] = Kind(main); c.T.Zone = Sector(c.Az(l.Out)); ShootAsk(c, $"Aim at the {name}. The target steps out there", l);
    }
    /// <summary>Keep the crosshair on someone behind the walls until they step out.</summary>
    static void Trail(Ctx c, string env)
    {
        c.Place(env, c.Room); var v = Look(c); var l = Corner(c, v, v.Into.ContainsKey); var move = c.Move(); double sp = c.Speed; var em = Walks(c, 0, 0, To(c, v, l, Math.Max(5, c.V("length") * Walker.Gait(move).Speed * sp)), move, sp, "Footsteps"); c.T.Tol = c.V("tol"); c.T.Asks.Add(new() { K = AskKind.Track, Key = "track", Text = "Keep your crosshair on the steps", Open = 0, Window = em.Till, To = em.Till, Emit = 0 }); Step(c, l, em.Till + .05); ShootAsk(c, "They are stepping out", l, true); c.T.Zone = Sector(c.Az(l.Out)); c.T.Tag = l.Name; c.T.Info["move"] = move;
    }
    /// <summary>One corner to hold while other things go on around the player.</summary>
    static void Noisy(Ctx c, string env)
    {
        c.Place(env, c.Room); var e = c.E; var v = Look(c); var front = v.Lanes.Where(q => q.M > c.V("near") && q.M < c.V("far")).OrderBy(q => Math.Abs(c.Az(q.Out))).GroupBy(q => q.Name).Take(8).Select(g => g.First()).ToList(); var l = front.Count > 0 ? front[c.R.Int(front.Count)] : Corner(c, v); double wait = c.R.Range(c.V("delay0"), Math.Max(c.V("delay0") + .2, c.V("delay1"))) + 1.2; int n = Math.Max(1, c.Mix("distract")); for (int i = 0; i < n; i++) { int s = Spot(c, c.Az(l.Out) + c.R.Range(70, 290), 2.5, c.V("far"), 9, true, 5); if (s < 0) s = v.Home; string id = c.Snd[c.R.Int(c.Snd.Length)]; double t0 = wait * (i + c.R.Range(.05, .6)) / n; if (id == "step") { var w = new Walker(e, c.R, c.T.Hears, i + 1, t0); w.Go(Way(c, v, s, 5), c.Move(), c.Speed); var em = w.Finish(); em.Name = "Someone else"; em.Back = true; c.T.Emits.Add(em); } else { var at = e.Nodes[s] + Vec3.Up; c.Sound(t0, id, i + 1, at, Math.Clamp(10 - Clear(c, at, Sounds.Find(id)!.Level), -4, 14)); c.T.Emits.Add(new() { I = i + 1, Back = true, Name = Sounds.Find(id)!.Name, Sound = id, Path = Route.Still(at), From = t0, Till = t0 }); } }
        double last = wait - Math.Min(.8, wait * .4); var near = l.Hid + Vec3.Up * .1; string st = $"step.{e.SurfaceAt(l.Hid)}.walk"; for (int i = 0; i < 2; i++) c.Sound(last + i * .4, st, 0, near + new Vec3(i * .1, 0, 0), Math.Clamp(Core.Num.Lerp(6, 1, c.D) - Clear(c, near, Sounds.Find(st)!.Level), -2, 14)); c.T.Emits.Insert(0, new() { Main = true, Name = "The one you wait for", Sound = st, Move = "walk", Surface = e.SurfaceAt(l.Hid), Path = Route.Still(near), From = last, Till = last + .4 }); Step(c, l, wait + .1); c.T.Brief = $"Hold: {l.Name}"; c.T.Info["hold"] = l.Name; c.T.Marks.Add(new() { At = l.Out + Vec3.Up * 1.3, Name = l.Name, Id = "hold" }); c.T.Lead = 2.2; c.T.Zone = Sector(c.Az(l.Out)); c.T.Tag = $"{l.Name}, {n} distraction{(n == 1 ? "" : "s")}"; ShootAsk(c, "Hold the marked corner and ignore the rest", l);
    }
    /// <summary>A sound behind a corner, then the target steps out of it.</summary>
    static void Heard(Ctx c, string env)
    {
        c.Place(env, c.Room); var v = Look(c); var l = Corner(c, v); string id = c.Snd[c.R.Int(c.Snd.Length)]; double t = 0; int dn = c.Mix("distract"); for (int i = 0; i < dn; i++) { var q = Corner(c, v, x => Math.Abs(Ang.Wrap(x.Az - l.Az)) > 40).Hid + Vec3.Up; double tq = i * .55; c.Sound(tq, "tone.beep", i + 1, q, 2); c.T.Emits.Add(new() { I = i + 1, Name = "Decoy tone", Sound = "tone.beep", Path = Route.Still(q), From = tq, Till = tq }); t = tq + c.R.Range(.4, .8); } if (id == "step") { var move = c.Move(); var w = new Walker(c.E, c.R, c.T.Hears, 0, t); w.Go(To(c, v, l, 3), move, c.Speed); var em = w.Finish(); em.Main = true; em.Name = "Footsteps"; c.T.Emits.Insert(0, em); t = em.Till; } else { var at = l.Hid + Vec3.Up * 1.1; c.Sound(t, id, 0, at, Math.Clamp(Core.Num.Lerp(10, 4, c.D) - Clear(c, at, Sounds.Find(id)!.Level), 0, 14)); c.T.Emits.Insert(0, new() { Main = true, Name = Sounds.Find(id)!.Name, Sound = id, Path = Route.Still(at), From = t, Till = t }); t += Math.Min(1, Secs(id)); }
        double delay = c.R.Range(c.V("delay0"), Math.Max(c.V("delay0") + .1, c.V("delay1"))); Step(c, l, t + delay); c.T.Zone = Sector(c.Az(l.Out)); c.T.Tag = l.Name + (dn > 0 ? ", with a decoy" : ""); c.T.Info["delay"] = delay.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); ShootAsk(c, "Turn to the sound, then hit the target", l);
    }
}
