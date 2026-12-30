namespace Arcminute.Core;

public sealed class Box
{
    public Vec3 C, Half; public Basis B = Basis.Identity; public MoveDef? Move; public double MoveAt; public bool Hazard, Ghost;
    public string Kind = "box"; Vec3 axis; public double Yaw, Pitch;
    public Box(Vec3 c, Vec3 size, double yaw = 0, double pitch = 0) { C = c; Half = size * 0.5; Yaw = yaw; Pitch = pitch; B = Basis.Euler(yaw, pitch); }
    public Box With(MoveDef? m, double at) { Move = m; MoveAt = at; axis = m != null ? Vec3.Of(m.Axis) : Vec3.Zero; return this; }
    public Vec3 Pos(double t)
    {
        if (Move == null) return C;
        double k = Move.K switch
        {
            "sway" => Math.Sin(2 * Math.PI * (t / Move.Period + Move.Phase)),
            "slide" => Tri(t / Move.Period + Move.Phase),
            "open" => Num.Clamp01((t - MoveAt) / Math.Max(0.02, Move.Dur)),
            "loop" => Frac(t / Move.Period + Move.Phase),
            _ => 0,
        };
        return C + axis * k;
    }
    static double Frac(double x) => x - Math.Floor(x);
    static double Tri(double x) { x = Frac(x); return x < 0.25 ? 4 * x : x < 0.75 ? 2 - 4 * x : 4 * x - 4; }
    public double Hit(Vec3 o, Vec3 d, double t) => Ghost ? double.PositiveInfinity : Ray.Box(o, d, Pos(t), Half, B);
    public bool Contains(Vec3 p, double t, double pad) { var l = B.ToLocal(p - Pos(t)); return Math.Abs(l.X) < Half.X + pad && Math.Abs(l.Y) < Half.Y + pad && Math.Abs(l.Z) < Half.Z + pad; }
    public Box Mirrored()
    {
        var b = new Box(C.MirrorX, Half * 2, -Yaw, Pitch) { Hazard = Hazard, Ghost = Ghost, Kind = Kind };
        if (Move != null) { var m = Json.Clone(Move); m.Axis = new[] { -m.Axis[0], m.Axis[1], m.Axis[2] }; b.With(m, MoveAt); }
        return b;
    }
}

public static class Parts
{
    public static readonly string[] Kinds = { "box", "gapwall", "doorway", "slats", "stairs", "ramp", "pillar", "clutter", "rail", "ledge", "window", "corridor" };

    /// <summary>At is the bottom centre of the part. Boxes are produced in the part's own frame, then turned by Yaw.</summary>
    public static IEnumerable<Box> Expand(PartDef d, Rng r)
    {
        var at = Vec3.Of(d.At); if (d.S.Length != 3) throw new FormatException("a part needs s: [width, height, depth]");
        double w = d.S[0], h = d.S[1], dep = d.S[2]; var turn = Basis.Euler(d.Yaw); double moveAt = d.Move?.At.Pick(r) ?? 0;
        Box Mk(double x, double y, double z, double bw, double bh, double bd, double yaw = 0, double pitch = 0) =>
            new Box(at + turn.ToWorld(new(x, y, z)), new(Math.Max(0.01, bw), Math.Max(0.01, bh), Math.Max(0.01, bd)), d.Yaw + yaw, pitch) { Hazard = d.Hazard, Ghost = d.Ghost, Kind = d.P }.With(d.Move, moveAt);
        switch (d.P)
        {
            case "box": case "pillar": case "ledge": case "rail": yield return Mk(0, h / 2, 0, w, h, dep, 0, d.Pitch); break;
            case "ramp": yield return Mk(0, h / 2, 0, w, 0.2, dep, 0, d.Pitch != 0 ? d.Pitch : Math.Atan2(h, dep) * Ang.R2D); break;
            case "gapwall":
                {
                    // Solid wall with rectangular openings, cut into columns between and above/below each gap.
                    var gaps = (d.Gaps ?? throw new FormatException("gapwall needs 'gaps'")).OrderBy(g => g[0]).ToArray(); double x = -w / 2;
                    foreach (var g in gaps)
                    {
                        double l = g[0] - g[1] / 2, rr = g[0] + g[1] / 2, b = g.Length > 2 ? g[2] : 0, top = g.Length > 3 ? g[3] : h;
                        if (l > x + 1e-6) yield return Mk((x + l) / 2, h / 2, 0, l - x, h, dep);
                        if (b > 0.01) yield return Mk(g[0], b / 2, 0, g[1], b, dep);
                        if (top < h - 0.01) yield return Mk(g[0], (top + h) / 2, 0, g[1], h - top, dep);
                        x = rr;
                    }
                    if (x < w / 2 - 1e-6) yield return Mk((x + w / 2) / 2, h / 2, 0, w / 2 - x, h, dep);
                    break;
                }
            case "doorway":
                {
                    double g = d.Gap, top = Math.Min(h, 2.2), side = (w - g) / 2;
                    yield return Mk(-(g + side) / 2, h / 2, 0, side, h, dep); yield return Mk((g + side) / 2, h / 2, 0, side, h, dep);
                    if (h > top) yield return Mk(0, (top + h) / 2, 0, g, h - top, dep); break;
                }
            case "window":
                {
                    double g = d.Gap, sill = d.Rise, side = (w - g) / 2, open = Math.Max(0.2, d.N > 0 ? d.N / 10.0 : 0.8);
                    yield return Mk(-(g + side) / 2, h / 2, 0, side, h, dep); yield return Mk((g + side) / 2, h / 2, 0, side, h, dep);
                    yield return Mk(0, sill / 2, 0, g, sill, dep); if (h > sill + open) yield return Mk(0, (sill + open + h) / 2, 0, g, h - sill - open, dep); break;
                }
            case "slats":
                {
                    int n = Math.Clamp(d.N, 2, 24); double pitch = w / n, sw = Math.Max(0.05, pitch - d.Gap);
                    for (int i = 0; i < n; i++) yield return Mk(-w / 2 + pitch * (i + 0.5), h / 2, 0, sw, h, dep); break;
                }
            case "stairs":
                {
                    int n = Math.Clamp(d.N, 2, 16); double run = dep / n;
                    for (int i = 0; i < n; i++) { double sh = d.Rise * (i + 1); yield return Mk(0, sh / 2, -dep / 2 + run * (i + 0.5), w, sh, run); }
                    break;
                }
            case "corridor": yield return Mk(-w / 2, h / 2, 0, 0.2, h, dep); yield return Mk(w / 2, h / 2, 0, 0.2, h, dep); break;
            case "clutter":
                {
                    var q = new Rng(d.Seed + 77); int n = Math.Clamp(d.N, 1, 24);
                    for (int i = 0; i < n; i++)
                    {
                        double bw = q.Range(0.3, 0.9), bh = q.Range(0.25, 1) * h, bd = q.Range(0.3, 0.9);
                        yield return Mk(-w / 2 + w * (i + q.Range(0.2, 0.8)) / n, bh / 2, q.Range(-dep / 2, dep / 2), bw, bh, bd, q.Range(-25, 25));
                    }
                    break;
                }
            default: throw new FormatException($"unknown part '{d.P}'");
        }
    }
}
