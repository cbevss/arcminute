namespace Arcminute.Core.Audio;

/// <summary>How a surface treats sound. Absorb is the share of energy lost at each bounce, Block the loss in dB through 20 cm, both as low, mid, high.</summary>
public sealed record Material(string Id, string Name, double[] Absorb, double[] Block, string Color)
{
    public static readonly Material[] All =
    {
        new("concrete", "Concrete", new[] { .02, .03, .05 }, new[] { 14.0, 22, 33 }, "6E7072"), new("brick", "Brick", new[] { .03, .04, .06 }, new[] { 13.0, 20, 31 }, "7A625A"), new("plaster", "Plasterboard", new[] { .16, .07, .08 }, new[] { 5.0, 9, 16 }, "7F7E7A"),
        new("wood", "Wood", new[] { .14, .09, .09 }, new[] { 6.0, 10.5, 18 }, "80694F"), new("metal", "Metal", new[] { .04, .04, .05 }, new[] { 9.0, 14.5, 21 }, "5F6A72"), new("glass", "Glass", new[] { .16, .05, .03 }, new[] { 5.0, 8, 12.5 }, "6F8589"),
        new("carpet", "Carpet", new[] { .06, .28, .6 }, new[] { 6.0, 10, 18 }, "5C5560"), new("tile", "Ceramic tile", new[] { .01, .02, .03 }, new[] { 12.0, 18, 27 }, "8A8F8E"), new("gravel", "Gravel", new[] { .25, .6, .7 }, new[] { 20.0, 30, 40 }, "76726A"), new("grass", "Grass", new[] { .15, .4, .7 }, new[] { 20.0, 30, 40 }, "56674C"),
        new("sand", "Sand", new[] { .2, .5, .75 }, new[] { 20.0, 30, 40 }, "8E8166"), new("dirt", "Dirt", new[] { .2, .45, .65 }, new[] { 20.0, 30, 40 }, "665746"), new("mud", "Mud", new[] { .2, .4, .6 }, new[] { 20.0, 30, 40 }, "55493C"), new("snow", "Snow", new[] { .45, .8, .95 }, new[] { 20.0, 30, 40 }, "A9B0B4"),
        new("water", "Shallow water", new[] { .01, .01, .02 }, new[] { 20.0, 30, 40 }, "4B626E"), new("plastic", "Plastic", new[] { .1, .08, .08 }, new[] { 4.0, 8, 14 }, "6D7780"), new("rubber", "Rubber", new[] { .05, .08, .14 }, new[] { 8.0, 14, 24 }, "4A4C4E"), new("debris", "Debris", new[] { .12, .25, .4 }, new[] { 14.0, 22, 33 }, "7A7268"),
        new("hollow", "Hollow boards", new[] { .3, .14, .1 }, new[] { 5.0, 9, 16 }, "8B7355"), new("metalstair", "Metal stairs", new[] { .05, .05, .06 }, new[] { 6.0, 10, 15 }, "58636B"), new("woodstair", "Wooden stairs", new[] { .16, .1, .1 }, new[] { 6.0, 10, 17 }, "7C6448"), new("foam", "Acoustic foam", new[] { .35, .9, .98 }, new[] { 7.0, 12, 22 }, "3E4144"),
    };
    static readonly Dictionary<string, int> index = All.Select((m, i) => (m.Id, i)).ToDictionary(x => x.Id, x => x.i);
    public static int Index(string id) => index.TryGetValue(id, out var i) ? i : throw new FormatException($"unknown material '{id}'"); public static bool Known(string id) => index.ContainsKey(id); public static Material Get(string id) => All[Index(id)];
}

// ---- Environment files. Data only: numbers, names from fixed lists and nothing that can run. ----
public sealed class RoomDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; /// <summary>x0, y0, z0, x1, y1, z1 in metres.</summary>
    public double[] Box { get; set; } = new double[6]; public string Wall { get; set; } = "plaster"; public string Floor { get; set; } = "wood"; public string Ceil { get; set; } = "plaster"; /// <summary>Sides without a wall: x0, x1, z0, z1, top.</summary>
    public List<string> Open { get; set; } = new(); public List<PatchDef> Patches { get; set; } = new(); }
public sealed class PatchDef { public double[] Box { get; set; } = new double[4]; public string Mat { get; set; } = "carpet"; }
public sealed class DoorDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Kind { get; set; } = "door"; public double[] At { get; set; } = new double[3]; public string N { get; set; } = "z"; public double W { get; set; } = 1; public double H { get; set; } = 2.1; public string A { get; set; } = ""; public string B { get; set; } = ""; /// <summary>1 is fully open, 0 is shut.</summary>
    public double Open { get; set; } = 1; public string Leaf { get; set; } = "wood"; public bool Walk { get; set; } = true; }
public sealed class StairDef { public string Id { get; set; } = ""; public string A { get; set; } = ""; public string B { get; set; } = ""; public double[] At { get; set; } = new double[3]; public int Yaw { get; set; } public double Run { get; set; } = 4; public double W { get; set; } = 1.2; public string Mat { get; set; } = "woodstair"; }
public sealed class PropDef { public string P { get; set; } = "box"; public double[] At { get; set; } = new double[3]; public double[] S { get; set; } = { 1, 1, 1 }; public string Mat { get; set; } = "wood"; /// <summary>How much sound it stops, against what its material and size would.</summary>
    public double Stop { get; set; } = 1; public string Group { get; set; } = ""; }
public sealed class StandDef { public string Id { get; set; } = ""; public double[] At { get; set; } = new double[3]; public double Yaw { get; set; } }
public sealed class EnvDef
{
    public string Schema { get; set; } = "arcminute.room/1"; public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string About { get; set; } = ""; public string Ambience { get; set; } = "indoor"; public double Noise { get; set; } = -46; public double Light { get; set; } = 1; public bool Outdoor { get; set; }
    public List<RoomDef> Rooms { get; set; } = new(); public List<DoorDef> Doors { get; set; } = new(); public List<StairDef> Stairs { get; set; } = new(); public List<PropDef> Props { get; set; } = new(); public List<StandDef> Stands { get; set; } = new();
}
/// <summary>Changes a player or preset can make to any environment without editing its file.</summary>
public sealed class EnvTweak { public double Size { get; set; } = 1; public string? Wall { get; set; } public string? Floor { get; set; } public string? Ceil { get; set; } public double Reverb { get; set; } = 1; public string? Ambience { get; set; } public double? Noise { get; set; } public double? Light { get; set; } public double? Doors { get; set; } /// <summary>Gives every door its own state, open, ajar or shut, picked by this number.</summary>
    public int? DoorMix { get; set; } public bool NoProps { get; set; } /// <summary>How thick walls, floors and ceilings are for sound, against the usual 10 cm, and how much of a sound their surfaces swallow against the normal amount.</summary>
    public double Thick { get; set; } = 1; /// <summary>Stretches every floor upwards.</summary>
    public double Tall { get; set; } = 1; public double Soft { get; set; } = 1; public List<PropDef>? Extra { get; set; }
    static bool Ok(double v, double lo, double hi) => double.IsFinite(v) && v >= lo && v <= hi;
    /// <summary>What is wrong with a set of room settings, in words.</summary>
    public static List<string> Check(EnvTweak r)
    {
        var e = new List<string>(); string Short(string s) => new(s.Where(c => !char.IsControl(c)).Take(40).ToArray()); if (!Ok(r.Thick, .3, 4) || !Ok(r.Tall, .9, 2) || !Ok(r.Soft, .25, 4) || !Ok(r.Size, .6, 1.8) || !Ok(r.Reverb, 0, 3) || r.Noise is { } n && !Ok(n, -80, -20) || r.Light is { } l && !Ok(l, 0, 2) || r.Doors is { } d && !Ok(d, 0, 1)) e.Add("A room setting is out of range."); foreach (var m in new[] { r.Wall, r.Floor, r.Ceil }) if (m != null && !Material.Known(m)) e.Add($"Unknown material '{Short(m)}'."); if (r.Ambience != null && !Sounds.Beds.Contains(r.Ambience)) e.Add($"Unknown background '{Short(r.Ambience)}'."); if (r.Extra is { Count: > 80 }) e.Add("A drill can add up to 80 walls and objects.");
        foreach (var p in r.Extra ?? new()) if (p == null || p.At is not { Length: 3 } || p.S is not { Length: 3 } || p.At.Any(v => !Ok(v, -200, 200)) || p.S.Any(v => !Ok(v, .05, 60)) || p.Mat == null || !Material.Known(p.Mat) || p.P == null || p.P.Length > 20 || p.Group == null || p.Group.Length > 40 || !Ok(p.Stop, 0, 4)) { e.Add("An added wall or object is not valid."); break; } return e;
    }
}

public struct Solid
{
    public Vec3 Lo, Hi; public int Mat; public int Door; public bool Prop; public float Stop;
    /// <summary>Length of the segment from a to b inside this block.</summary>
    public readonly double Through(Vec3 a, Vec3 d, double len)
    {
        double t0 = 0, t1 = len; if (!Slab(a.X, d.X, Lo.X, Hi.X, ref t0, ref t1) || !Slab(a.Y, d.Y, Lo.Y, Hi.Y, ref t0, ref t1) || !Slab(a.Z, d.Z, Lo.Z, Hi.Z, ref t0, ref t1)) return 0; return t1 - t0;
    }
    static bool Slab(double p, double d, double lo, double hi, ref double t0, ref double t1) { if (Math.Abs(d) < 1e-12) return p >= lo && p <= hi; double a = (lo - p) / d, b = (hi - p) / d; if (a > b) (a, b) = (b, a); if (a > t0) t0 = a; if (b < t1) t1 = b; return t0 < t1; }
    public readonly bool Inside(Vec3 p, double pad) => p.X > Lo.X - pad && p.X < Hi.X + pad && p.Z > Lo.Z - pad && p.Z < Hi.Z + pad && p.Y > Lo.Y && p.Y < Hi.Y;
}
public sealed class Room { public int I; public RoomDef D = null!; public Vec3 Lo, Hi; public bool Open; public double[] Rt = new double[3]; public double Volume; public bool Has(Vec3 p, double m = 0.02) => p.X >= Lo.X - m && p.X <= Hi.X + m && p.Y >= Lo.Y - 0.15 && p.Y <= Hi.Y + 0.15 && p.Z >= Lo.Z - m && p.Z <= Hi.Z + m; }
/// <summary>An opening between two rooms: door, window, plain gap or stairwell.</summary>
public sealed class Portal { public int I, A, B; public string Id = "", Name = "", Kind = ""; public Vec3 C, HalfU, HalfV, N; public double Open; public int Leaf; public Vec3 Near(Vec3 p) { var d = p - C; double lu = HalfU.Length, lv = HalfV.Length; var u = HalfU * (1 / lu); var v = HalfV * (1 / lv); return C + u * Math.Clamp(d.Dot(u), -lu * 0.8, lu * 0.8) + v * Math.Clamp(d.Dot(v), -lv * 0.8, lv * 0.8); } }

/// <summary>An environment ready for use: solid blocks, rooms, openings, and places a person could walk.</summary>
public sealed class EnvInst
{
    public readonly EnvDef D; public readonly EnvTweak Tweak; public readonly bool Mirrored; public Solid[] Solids; public readonly Room[] Rooms; public readonly Portal[] Portals; public readonly List<Vec3> Nodes = new(); public readonly List<int> NodeRoom = new(); readonly List<List<int>> links = new(); double[,] reach = new double[0, 0]; int[,] via = new int[0, 0]; public readonly Dictionary<string, int> DoorNode = new();
    public readonly List<(Vec3 Lo, Vec3 Hi, int Mat, StairDef D)> StairRuns = new(); public double Noise => Tweak.Noise ?? D.Noise; public string Ambience => Tweak.Ambience ?? D.Ambience; public double Light => Tweak.Light ?? D.Light;
    static readonly Dictionary<string, EnvInst> cache = new(); public const double Wall = 0.1;
    public static EnvInst Get(string id, EnvTweak? t = null, bool mirror = false) { var key = id + "|" + mirror + "|" + (t == null ? "" : Json.Write(t)); lock (cache) { if (cache.TryGetValue(key, out var e)) return e; if (cache.Count > 60) cache.Clear(); return cache[key] = new(EnvLibrary.Find(id) ?? throw new InvalidDataException($"The environment '{id}' is not installed."), t, mirror); } }

    public EnvInst(EnvDef def, EnvTweak? tweak = null, bool mirror = false)
    {
        Tweak = tweak ?? new(); Mirrored = mirror; double k = Math.Clamp(Tweak.Size, 0.6, 1.8); D = Json.Clone(def); Shape(D, k, mirror, Tweak); var solid = new List<Solid>(); Rooms = D.Rooms.Select((r, i) => new Room { I = i, D = r, Lo = new(r.Box[0], r.Box[1], r.Box[2]), Hi = new(r.Box[3], r.Box[4], r.Box[5]) }).ToArray(); var by = Rooms.ToDictionary(r => r.D.Id); var portals = new List<Portal>();
        foreach (var d in D.Doors) { bool nx = d.N == "x"; portals.Add(new() { I = portals.Count, Id = d.Id, Name = d.Name, Kind = d.Kind, A = by[d.A].I, B = by[d.B].I, C = new(d.At[0], d.At[1] + d.H / 2, d.At[2]), HalfU = nx ? new(0, 0, d.W / 2) : new(d.W / 2, 0, 0), HalfV = new(0, d.H / 2, 0), N = nx ? new(1, 0, 0) : new(0, 0, 1), Open = d.Kind != "door" ? d.Open : Tweak.DoorMix is { } mix ? (Rng.Hash((ulong)mix, (ulong)portals.Count) % 4) switch { 0 => 0, 1 => .15, _ => 1 } : Tweak.Doors ?? d.Open, Leaf = Material.Index(d.Leaf) }); }
        foreach (var s in D.Stairs) { var (lo, hi) = Foot(s, by[s.A], by[s.B]); portals.Add(new() { I = portals.Count, Id = s.Id, Name = "Stairs", Kind = "stairs", A = by[s.A].I, B = by[s.B].I, C = new((lo.X + hi.X) / 2, by[s.A].Hi.Y + 0.05, (lo.Z + hi.Z) / 2), HalfU = new((hi.X - lo.X) / 2, 0, 0), HalfV = new(0, 0, (hi.Z - lo.Z) / 2), N = Vec3.Up, Open = 1, Leaf = 0 }); StairRuns.Add((lo, hi, Material.Index(s.Mat), s)); }
        Portals = portals.ToArray();
        foreach (var r in Rooms) Shell(r, solid); foreach (var s in D.Stairs) Steps(s, by[s.A], by[s.B], solid);
        for (int i = 0; i < D.Doors.Count; i++) { var d = D.Doors[i]; double open = Portals[i].Open; if (open < 0.98 && d.Kind is "door" or "window") { bool nx = d.N == "x"; double shut = d.W * (1 - open); var c = Vec3.Of(d.At); var h = nx ? new Vec3(0.03, 0, shut / 2) : new Vec3(shut / 2, 0, 0.03); var off = nx ? new Vec3(0, 0, -d.W / 2 + shut / 2) : new Vec3(-d.W / 2 + shut / 2, 0, 0); if (shut > 0.05) solid.Add(new() { Lo = c + off - h, Hi = c + off + h + new Vec3(0, d.H, 0), Mat = Portals[i].Leaf, Door = i }); } }
        if (!Tweak.NoProps) foreach (var p in D.Props) Prop(p, solid); foreach (var p in Tweak.Extra ?? new()) Prop(p, solid);
        Solids = solid.ToArray(); foreach (var r in Rooms) Decay(r); Walks();
    }
    static void Shape(EnvDef d, double k, bool mirror, EnvTweak t)
    {
        double sx = mirror ? -k : k, ky = Math.Clamp(t.Tall, .9, 2); void P(double[] a) { a[0] *= sx; a[1] *= ky; a[2] *= k; }
        foreach (var r in d.Rooms) { var b = r.Box; double x0 = b[0] * sx, x1 = b[3] * sx; b[0] = Math.Min(x0, x1); b[3] = Math.Max(x0, x1); b[2] *= k; b[5] *= k; b[1] *= ky; b[4] *= ky; if (mirror) r.Open = r.Open.Select(s => s == "x0" ? "x1" : s == "x1" ? "x0" : s).ToList(); if (t.Wall != null) r.Wall = t.Wall; if (t.Floor != null) { r.Floor = t.Floor; r.Patches.Clear(); } if (t.Ceil != null) r.Ceil = t.Ceil; foreach (var q in r.Patches) { double p0 = q.Box[0] * sx, p1 = q.Box[2] * sx; q.Box = new[] { Math.Min(p0, p1), q.Box[1] * k, Math.Max(p0, p1), q.Box[3] * k }; } }
        foreach (var o in d.Doors) P(o.At); foreach (var s in d.Stairs) { P(s.At); s.Run *= k; if (mirror && s.Yaw is 90 or 270) s.Yaw = 360 - s.Yaw; } foreach (var p in d.Props) P(p.At); foreach (var s in d.Stands) { P(s.At); if (mirror) s.Yaw = -s.Yaw; }
    }
    static (Vec3 Lo, Vec3 Hi) Foot(StairDef s, Room a, Room b) { var at = Vec3.Of(s.At); var f = Ang.Dir(s.Yaw, 0); var e = at + f * s.Run; double hw = s.W / 2; bool alongX = Math.Abs(f.X) > 0.5; double x0 = Math.Min(at.X, e.X), x1 = Math.Max(at.X, e.X), z0 = Math.Min(at.Z, e.Z), z1 = Math.Max(at.Z, e.Z); if (alongX) { z0 -= hw; z1 += hw; } else { x0 -= hw; x1 += hw; } return (new(x0, a.Lo.Y, z0), new(x1, b.Lo.Y, z1)); }
    void Shell(Room r, List<Solid> o)
    {
        var d = r.D; int wall = Material.Index(d.Wall); r.Open = d.Open.Contains("top");
        foreach (var side in new[] { "x0", "x1", "z0", "z1" })
        {
            if (d.Open.Contains(side)) continue; bool nx = side[0] == 'x', hi = side[1] == '1'; double plane = nx ? hi ? r.Hi.X : r.Lo.X : hi ? r.Hi.Z : r.Lo.Z, u0 = nx ? r.Lo.Z : r.Lo.X, u1 = nx ? r.Hi.Z : r.Hi.X; double p0 = hi ? plane - Wall : plane, p1 = hi ? plane : plane + Wall;
            var gaps = D.Doors.Where(q => (q.A == d.Id || q.B == d.Id) && q.N == (nx ? "x" : "z") && Math.Abs((nx ? q.At[0] : q.At[2]) - plane) < 0.16).Select(q => (C: nx ? q.At[2] : q.At[0], q.W, Y0: q.At[1], Y1: q.At[1] + q.H)).OrderBy(g => g.C).ToList(); double u = u0; void Put(double a, double b, double y0, double y1) { if (b - a < 0.01 || y1 - y0 < 0.01) return; o.Add(nx ? new() { Lo = new(p0, y0, a), Hi = new(p1, y1, b), Mat = wall, Door = -1 } : new() { Lo = new(a, y0, p0), Hi = new(b, y1, p1), Mat = wall, Door = -1 }); }
            // Split at the edge of every opening, then fill each strip above, below and between the openings in it. A window may sit over a door.
            var cut = gaps.SelectMany(g => new[] { g.C - g.W / 2, g.C + g.W / 2 }).Append(u1).Where(x => x > u0 && x <= u1).Distinct().OrderBy(x => x).ToList();
            foreach (var e in cut) { double y = r.Lo.Y, m = (u + e) / 2; foreach (var g in gaps.Where(g => Math.Abs(m - g.C) < g.W / 2).OrderBy(g => g.Y0)) { Put(u, e, y, Math.Min(g.Y0, r.Hi.Y)); y = Math.Max(y, g.Y1); } Put(u, e, y, r.Hi.Y); u = e; }
        }
        var down = StairRuns.Where(s => s.D.B == d.Id).Select(s => (s.Lo, s.Hi)).ToList(); var up = StairRuns.Where(s => s.D.A == d.Id).Select(s => (s.Lo, s.Hi)).ToList();
        Slab(r, r.Lo.Y - Wall, r.Lo.Y, Material.Index(d.Floor), down, o); if (!r.Open) Slab(r, r.Hi.Y, r.Hi.Y + Wall, Material.Index(d.Ceil), up, o);
    }
    static void Slab(Room r, double y0, double y1, int mat, List<(Vec3 Lo, Vec3 Hi)> holes, List<Solid> o)
    {
        void Put(double x0, double z0, double x1, double z1, int n)
        {
            if (x1 - x0 < 0.01 || z1 - z0 < 0.01) return; if (n >= holes.Count) { o.Add(new() { Lo = new(x0, y0, z0), Hi = new(x1, y1, z1), Mat = mat, Door = -1 }); return; } var h = holes[n]; double a = Math.Clamp(h.Lo.X, x0, x1), b = Math.Clamp(h.Hi.X, x0, x1), c = Math.Clamp(h.Lo.Z, z0, z1), e = Math.Clamp(h.Hi.Z, z0, z1); if (b - a < 0.01 || e - c < 0.01) { Put(x0, z0, x1, z1, n + 1); return; }
            Put(x0, z0, a, z1, n + 1); Put(b, z0, x1, z1, n + 1); Put(a, z0, b, c, n + 1); Put(a, e, b, z1, n + 1);
        }
        Put(r.Lo.X, r.Lo.Z, r.Hi.X, r.Hi.Z, 0);
    }
    static void Steps(StairDef s, Room a, Room b, List<Solid> o) { double rise = b.Lo.Y - a.Lo.Y; int n = Math.Clamp((int)Math.Ceiling(rise / 0.2), 2, 30); var f = Ang.Dir(s.Yaw, 0); var at = Vec3.Of(s.At); int m = Material.Index(s.Mat); double run = s.Run / n; for (int i = 0; i < n; i++) { var c0 = at + f * (run * i); var c1 = at + f * (run * (i + 1)); double top = a.Lo.Y + rise * (i + 1) / n; bool ax = Math.Abs(f.X) > 0.5; double h = s.W / 2; o.Add(new() { Lo = new(Math.Min(c0.X, c1.X) - (ax ? 0 : h), Math.Max(a.Lo.Y, top - 0.24), Math.Min(c0.Z, c1.Z) - (ax ? h : 0)), Hi = new(Math.Max(c0.X, c1.X) + (ax ? 0 : h), top, Math.Max(c0.Z, c1.Z) + (ax ? h : 0)), Mat = m, Door = -1, Prop = true, Stop = 1 }); } }
    static void Prop(PropDef p, List<Solid> o) { var c = Vec3.Of(p.At); int m = Material.Index(p.Mat); double w = p.S[0] / 2, d = p.S[2] / 2; void B(double x0, double y0, double z0, double x1, double y1, double z1) => o.Add(new() { Lo = c + new Vec3(x0, y0, z0), Hi = c + new Vec3(x1, y1, z1), Mat = m, Door = -1, Prop = true, Stop = (float)p.Stop }); switch (p.P) { case "table": B(-w, p.S[1] - 0.06, -d, w, p.S[1], d); foreach (var (x, z) in new[] { (-w, -d), (w - 0.08, -d), (-w, d - 0.08), (w - 0.08, d - 0.08) }) B(x, 0, z, x + 0.08, p.S[1] - 0.06, z + 0.08); break; case "shelf": for (int i = 0; i < 4; i++) B(-w, p.S[1] * i / 3.2, -d, w, p.S[1] * i / 3.2 + 0.05, d); B(-w, 0, -d, -w + 0.05, p.S[1], d); B(w - 0.05, 0, -d, w, p.S[1], d); break; case "tree": B(-w, 0, -d, w, p.S[1], d); break; default: B(-w, 0, -d, w, p.S[1], d); break; } }

    /// <summary>Reverberation time from volume and surface absorption (Sabine), per band. An open sky takes the ceiling away.</summary>
    void Decay(Room r)
    {
        var s = r.Hi - r.Lo; r.Volume = s.X * s.Y * s.Z; double floor = s.X * s.Z, wx = s.Z * s.Y, wz = s.X * s.Y; var w = Material.Get(r.D.Wall); var f = Material.Get(r.D.Floor); var c = Material.Get(r.D.Ceil);
        for (int b = 0; b < 3; b++) { double A = floor * f.Absorb[b] + (r.Open ? floor : floor * c.Absorb[b]); foreach (var (side, area) in new[] { ("x0", wx), ("x1", wx), ("z0", wz), ("z1", wz) }) A += r.D.Open.Contains(side) ? area : area * w.Absorb[b]; foreach (var p in Portals) if (p.A == r.I || p.B == r.I) A += 4 * p.HalfU.Length * p.HalfV.Length * Math.Max(0.1, p.Open) * 0.7; A += floor * (b == 2 ? 0.12 : 0.07); r.Rt[b] = Math.Clamp(0.161 * r.Volume / A * Tweak.Reverb / Math.Clamp(Tweak.Soft, .25, 4), 0.06, 3.2); }
    }

    // ---- Walking ----
    void Walks()
    {
        void Add(Vec3 p, int room) { Nodes.Add(p); NodeRoom.Add(room); links.Add(new()); }
        foreach (var r in Rooms) { var s = r.Hi - r.Lo; double gap = Math.Clamp(Math.Min(Math.Sqrt(s.X * s.Z / 14), Math.Max(1.4, Math.Min(s.X, s.Z) / 2.2)), 1.2, 40); int nx = Math.Max(1, (int)Math.Round((s.X - 1.2) / gap) + 1), nz = Math.Max(1, (int)Math.Round((s.Z - 1.2) / gap) + 1); for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { var p = new Vec3(nx == 1 ? (r.Lo.X + r.Hi.X) / 2 : r.Lo.X + 0.6 + (s.X - 1.2) * i / (nx - 1), r.Lo.Y, nz == 1 ? (r.Lo.Z + r.Hi.Z) / 2 : r.Lo.Z + 0.6 + (s.Z - 1.2) * j / (nz - 1)); if (Free(p) && !StairRuns.Any(q => p.X > q.Lo.X - 0.3 && p.X < q.Hi.X + 0.3 && p.Z > q.Lo.Z - 0.3 && p.Z < q.Hi.Z + 0.3 && (q.D.A == r.D.Id || q.D.B == r.D.Id))) Add(p, r.I); } }
        int rooms = Nodes.Count; void Join(int n, int room, int most) { foreach (var m in Enumerable.Range(0, rooms).Where(m => NodeRoom[m] == room && Clear(Nodes[n], Nodes[m])).OrderBy(m => (Nodes[m] - Nodes[n]).Length).Take(most)) Link(n, m); }
        for (int i = 0; i < rooms; i++) for (int j = i + 1; j < rooms; j++) if (NodeRoom[i] == NodeRoom[j] && (Nodes[i] - Nodes[j]).Length < Math.Max(7.5, Math.Sqrt(Rooms[NodeRoom[i]].Volume / (Rooms[NodeRoom[i]].Hi.Y - Rooms[NodeRoom[i]].Lo.Y)) * 0.45) && Clear(Nodes[i], Nodes[j])) Link(i, j);
        foreach (var p in Portals) if (p.Kind is "door" or "opening" && p.Open > 0.4 && D.Doors[p.I].Walk) { int n = Nodes.Count; Add(new(p.C.X, D.Doors[p.I].At[1], p.C.Z), p.A); DoorNode[p.Id] = n; Join(n, p.A, 6); Join(n, p.B, 6); foreach (var q in DoorNode) if (q.Value != n && Clear(Nodes[n], Nodes[q.Value]) && Math.Abs(Nodes[n].Y - Nodes[q.Value].Y) < 0.1) Link(n, q.Value); }
        foreach (var s in StairRuns) { var f = Ang.Dir(s.D.Yaw, 0); var at = Vec3.Of(s.D.At); int a = Rooms.First(r => r.D.Id == s.D.A).I, b = Rooms.First(r => r.D.Id == s.D.B).I; int lo = Nodes.Count; Add(at - f * 0.35, a); Add(new Vec3(at.X, s.Hi.Y, at.Z) + f * (s.D.Run + 0.35), b); Link(lo, lo + 1); Join(lo, a, 6); Join(lo + 1, b, 6); DoorNode[s.D.Id] = lo; foreach (var q in DoorNode.ToList()) foreach (var e in new[] { lo, lo + 1 }) if (q.Value != lo && Math.Abs(Nodes[e].Y - Nodes[q.Value].Y) < 0.1 && Clear(Nodes[e], Nodes[q.Value])) Link(e, q.Value); }
        int N = Nodes.Count; reach = new double[N, N]; via = new int[N, N]; for (int i = 0; i < N; i++) Dijkstra(i);
    }
    void Link(int a, int b) { if (a == b || links[a].Contains(b)) return; links[a].Add(b); links[b].Add(a); }
    void Dijkstra(int s) { int n = Nodes.Count; var q = new PriorityQueue<int, double>(); for (int i = 0; i < n; i++) { reach[s, i] = double.PositiveInfinity; via[s, i] = -1; } reach[s, s] = 0; q.Enqueue(s, 0); while (q.TryDequeue(out int u, out double du)) { if (du > reach[s, u]) continue; foreach (var v in links[u]) { double d = du + (Nodes[u] - Nodes[v]).Length; if (d < reach[s, v] - 1e-9) { reach[s, v] = d; via[s, v] = u; q.Enqueue(v, d); } } } }
    /// <summary>Room for a person to stand here.</summary>
    public bool Free(Vec3 p, double pad = 0.32) { if (Solids == null) return true; foreach (var s in Solids) if (s.Hi.Y > p.Y + 0.3 && s.Lo.Y < p.Y + 1.7 && p.X > s.Lo.X - pad && p.X < s.Hi.X + pad && p.Z > s.Lo.Z - pad && p.Z < s.Hi.Z + pad) return false; return true; }
    /// <summary>A straight walk between two points on one level with nothing in the way.</summary>
    public bool Clear(Vec3 a, Vec3 b) { if (Math.Abs(a.Y - b.Y) > 0.3) return false; var d = b - a; double l = d.Length; if (l < 1e-6) return true; int n = Math.Max(2, (int)(l / 0.25)); for (int i = 0; i <= n; i++) { var p = a + d * (i / (double)n); if (!Free(p, 0.24)) return false; } return true; }
    public double PathLength(int a, int b) => reach[a, b];
    /// <summary>Shortest walk between two nodes, or null when they are not connected.</summary>
    public List<Vec3>? Path(int a, int b) { if (!double.IsFinite(reach[a, b])) return null; var l = new List<int>(); for (int c = b; c >= 0; c = via[a, c]) { l.Add(c); if (c == a) break; } l.Reverse(); return l.Select(i => Nodes[i]).ToList(); }
    public List<int>? PathNodes(int a, int b) { if (!double.IsFinite(reach[a, b])) return null; var l = new List<int>(); for (int c = b; c >= 0; c = via[a, c]) { l.Add(c); if (c == a) break; } l.Reverse(); return l; }
    /// <summary>Shortest walk that never enters one room, except to finish at a doorway of it.</summary>
    public List<Vec3>? PathAvoid(int a, int b, int room)
    {
        int n = Nodes.Count; var d = new double[n]; var from = new int[n]; Array.Fill(d, double.PositiveInfinity); Array.Fill(from, -1); var doors = DoorNode.Values.ToHashSet(); var q = new PriorityQueue<int, double>(); d[a] = 0; q.Enqueue(a, 0); bool Bad(int i) => i != b && i != a && (doors.Contains(i) ? Portals.Any(p => (p.A == room || p.B == room) && DoorNode.TryGetValue(p.Id, out var k) && k == i) : NodeRoom[i] == room);
        while (q.TryDequeue(out int u, out double du)) { if (du > d[u]) continue; if (u == b) break; foreach (var v in links[u]) { if (Bad(v)) continue; double e = du + (Nodes[u] - Nodes[v]).Length; if (e < d[v] - 1e-9) { d[v] = e; from[v] = u; q.Enqueue(v, e); } } } if (double.IsInfinity(d[b])) return null; var l = new List<Vec3>(); for (int c = b; c >= 0; c = from[c]) { l.Add(Nodes[c]); if (c == a) break; } l.Reverse(); return l;
    }
    public int NearestNode(Vec3 p) { int best = 0; double d = 1e9; for (int i = 0; i < Nodes.Count; i++) { double q = (Nodes[i] - p).Length + Math.Abs(Nodes[i].Y - p.Y) * 4; if (q < d) { d = q; best = i; } } return best; }
    public int RoomAt(Vec3 p) { for (int i = 0; i < Rooms.Length; i++) if (Rooms[i].Has(p)) return i; int best = 0; double d = 1e9; for (int i = 0; i < Rooms.Length; i++) { var r = Rooms[i]; var q = new Vec3(Math.Clamp(p.X, r.Lo.X, r.Hi.X), Math.Clamp(p.Y, r.Lo.Y, r.Hi.Y), Math.Clamp(p.Z, r.Lo.Z, r.Hi.Z)); double e = (q - p).Length; if (e < d) { d = e; best = i; } } return best; }
    public string SurfaceAt(Vec3 p) { foreach (var s in StairRuns) if (p.X >= s.Lo.X && p.X <= s.Hi.X && p.Z >= s.Lo.Z && p.Z <= s.Hi.Z && p.Y > s.Lo.Y + 0.05 && p.Y < s.Hi.Y - 0.02) return s.D.Mat; var r = Rooms[RoomAt(p + new Vec3(0, 0.1, 0))].D; foreach (var q in r.Patches) if (p.X >= q.Box[0] && p.X <= q.Box[2] && p.Z >= q.Box[1] && p.Z <= q.Box[3]) return q.Mat; return r.Floor; }
    /// <summary>True when a straight line between two points meets nothing solid.</summary>
    public bool Sees(Vec3 a, Vec3 b) { var d = b - a; double l = d.Length; if (l < 1e-9) return true; d *= 1 / l; foreach (var s in Solids) if (s.Through(a, d, l) > 1e-6) return false; return true; }
    public double FirstHit(Vec3 a, Vec3 dir, double max = 400) { double best = max; foreach (var s in Solids) { double t0 = 0, t1 = best; var b = Ray.Box(a, dir, (s.Lo + s.Hi) * 0.5, (s.Hi - s.Lo) * 0.5, Basis.Identity); _ = t0; _ = t1; if (b < best) best = b; } return best; }
}

/// <summary>Built-in environments, read from the files in data/audio/rooms.</summary>
public static class EnvLibrary
{
    static List<EnvDef>? all; public static readonly List<EnvDef> User = new();
    public static List<EnvDef> All { get { if (all != null) return all; var l = new List<EnvDef>(); var asm = typeof(EnvLibrary).Assembly; foreach (var n in asm.GetManifestResourceNames().Where(n => n.StartsWith("rooms/")).OrderBy(n => n, StringComparer.Ordinal)) { using var r = new StreamReader(asm.GetManifestResourceStream(n)!); l.Add(Json.Parse<EnvDef>(r.ReadToEnd())); } return all = l; } }
    public static EnvDef? Find(string id) => All.FirstOrDefault(e => e.Id == id) ?? User.FirstOrDefault(e => e.Id == id);
    /// <summary>Everything wrong with an environment file, in words. An empty list means it is safe to build.</summary>
    public static List<string> Check(EnvDef d)
    {
        var e = new List<string>(); void T(bool ok, string s) { if (!ok) e.Add($"{d.Name}: {s}"); } bool N(IEnumerable<double> v, double lim = 400) => v.All(x => double.IsFinite(x) && Math.Abs(x) <= lim); bool Id(string s) => s.Length is > 0 and <= 40 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');
        T(d.Schema == "arcminute.room/1", "made by a different version"); T(Id(d.Id), "the id is not valid"); T(d.Name.Length is > 0 and <= 60 && d.About.Length <= 400, "the name or description is missing or too long"); T(d.Rooms.Count is > 0 and <= 40, "needs 1 to 40 rooms"); T(d.Doors.Count <= 80 && d.Stairs.Count <= 12 && d.Props.Count <= 300 && d.Stands.Count <= 40, "has too many parts"); T(N(new[] { d.Noise, d.Light }), "noise or light is not a number"); T(Sounds.Beds.Contains(d.Ambience), $"unknown ambience '{d.Ambience}'"); if (e.Count > 0) return e;
        var ids = new HashSet<string>(); foreach (var r in d.Rooms) { T(Id(r.Id) && ids.Add(r.Id), $"room id '{r.Id}' is missing or used twice"); T(r.Box.Length == 6 && N(r.Box) && r.Box[3] - r.Box[0] >= 1 && r.Box[4] - r.Box[1] >= 1.8 && r.Box[5] - r.Box[2] >= 1, $"room '{r.Id}' is too small or not a box"); foreach (var m in new[] { r.Wall, r.Floor, r.Ceil }.Concat(r.Patches.Select(p => p.Mat))) T(Material.Known(m), $"unknown material '{m}'"); T(r.Open.All(s => s is "x0" or "x1" or "z0" or "z1" or "top"), $"room '{r.Id}' has an unknown open side"); T(r.Patches.Count <= 20 && r.Patches.All(p => p.Box.Length == 4 && N(p.Box)), $"room '{r.Id}' has a bad floor patch"); }
        foreach (var o in d.Doors) { T(Id(o.Id), "an opening has no id"); T(o.Kind is "door" or "opening" or "window", $"unknown opening '{o.Kind}'"); T(o.At.Length == 3 && N(o.At) && N(new[] { o.W, o.H, o.Open }) && o.W is >= 0.3 and <= 60 && o.H is >= 0.3 and <= 20 && o.Open is >= 0 and <= 1, $"opening '{o.Id}' has a size that cannot be built"); T(o.N is "x" or "z", $"opening '{o.Id}' faces an unknown way"); T(ids.Contains(o.A) && ids.Contains(o.B) && o.A != o.B, $"opening '{o.Id}' does not join two rooms"); T(Material.Known(o.Leaf), $"unknown material '{o.Leaf}'"); }
        T(d.Doors.Select(o => o.Id).Concat(d.Stairs.Select(s => s.Id)).Distinct().Count() == d.Doors.Count + d.Stairs.Count, "two openings share an id"); foreach (var s in d.Stairs) { T(ids.Contains(s.A) && ids.Contains(s.B) && s.A != s.B, $"stairs '{s.Id}' do not join two rooms"); T(s.At.Length == 3 && N(s.At) && s.Yaw is 0 or 90 or 180 or 270 && s.Run is >= 1 and <= 20 && s.W is >= 0.5 and <= 10 && Material.Known(s.Mat), $"stairs '{s.Id}' cannot be built"); }
        foreach (var p in d.Props) T(p.P is "box" or "table" or "shelf" or "tree" && p.At.Length == 3 && p.S.Length == 3 && N(p.At) && N(p.S) && p.S.All(v => v is > 0.01 and < 100) && Material.Known(p.Mat), "an object cannot be built"); T(d.Stands.Count > 0, "needs a place to stand"); foreach (var s in d.Stands) T(Id(s.Id) && s.At.Length == 3 && N(s.At) && N(new[] { s.Yaw }), "a standing place is not valid"); return e;
    }
}
