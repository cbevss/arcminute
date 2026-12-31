namespace Arcminute.Core.Audio;

/// <summary>
/// Everyday objects made of a few blocks. The look is simple, the size is not: gaps under tables, seats, armrests and backrests are
/// where they would be, so cover, sightlines, shots and sound all meet the same shape.
/// </summary>
public static class PropShapes
{
    public static readonly string[] All = { "box", "table", "shelf", "tree", "chair", "sofa", "bed", "desk", "counter", "rail", "car", "van", "barrel", "steps", "ramp", "pallet", "screen", "stool", "rack", "locker", "machine", "sandbag", "bench" };
    public static string Name(string p) => p switch { "box" => "Box", "tree" => "Tree or post", "rail" => "Railing", "rack" => "Pallet rack", "steps" => "Steps", _ => char.ToUpperInvariant(p[0]) + p[1..] };
    /// <summary>Typical size of each object, for the editor: width, height, depth in metres.</summary>
    public static double[] Usual(string p) => p switch { "table" => new[] { 1.6, .75, .8 }, "shelf" => new[] { 1.2, 2, .4 }, "tree" => new[] { .4, 5, .4 }, "chair" => new[] { .46, .9, .48 }, "sofa" => new[] { 2, .85, .9 }, "bed" => new[] { 1.6, 1.1, 2.05 }, "desk" => new[] { 1.4, .74, .7 }, "counter" => new[] { 2.4, .92, .62 }, "rail" => new[] { 2.4, 1.05, .06 }, "car" => new[] { 1.8, 1.45, 4.4 }, "van" => new[] { 2, 2.3, 5.2 }, "barrel" => new[] { .6, .9, .6 }, "steps" => new[] { 1.6, .72, 1.12 }, "ramp" => new[] { 1.6, .6, 3 }, "pallet" => new[] { 1.2, .15, .8 }, "screen" => new[] { 1.6, 1.5, .06 }, "stool" => new[] { .36, .66, .36 }, "rack" => new[] { 2.7, 3.6, 1 }, "locker" => new[] { .9, 1.9, .45 }, "machine" => new[] { 1.4, 1.8, 1.1 }, "sandbag" => new[] { 1.8, .9, .5 }, "bench" => new[] { 1.8, .46, .42 }, _ => new[] { 1.0, 1, 1 } };

    /// <summary>The blocks of an object in world space. At is the middle of its foot, and it faces away from +z before it is turned.</summary>
    public static IEnumerable<(Vec3 Lo, Vec3 Hi, double Yaw)> Boxes(PropDef p)
    {
        var c = Vec3.Of(p.At); double w = p.S[0] / 2, h = p.S[1], d = p.S[2] / 2, yaw = Ang.Wrap(p.Yaw); double quarter = Math.Round(yaw / 90) * 90; bool square = Math.Abs(yaw - quarter) < 1e-6; double s = Math.Sin(yaw * Ang.D2R), k = Math.Cos(yaw * Ang.D2R); if (square) { s = Math.Round(s); k = Math.Round(k); }
        foreach (var (x0, y0, z0, x1, y1, z1) in Local(p.P, w, h, d))
        {
            if (x1 - x0 < 1e-4 || y1 - y0 < 1e-4 || z1 - z0 < 1e-4) continue; double mx = (x0 + x1) / 2, mz = (z0 + z1) / 2, hx = (x1 - x0) / 2, hz = (z1 - z0) / 2; var m = c + new Vec3(mx * k + mz * s, 0, -mx * s + mz * k); if (square && Math.Abs(k) < .5) (hx, hz) = (hz, hx); yield return (new(m.X - hx, c.Y + y0, m.Z - hz), new(m.X + hx, c.Y + y1, m.Z + hz), square ? 0 : yaw);
        }
    }
    static IEnumerable<(double, double, double, double, double, double)> Local(string p, double w, double h, double d)
    {
        IEnumerable<(double, double, double, double, double, double)> Legs(double top, double t) { yield return (-w, 0, -d, -w + t, top, -d + t); yield return (w - t, 0, -d, w, top, -d + t); yield return (-w, 0, d - t, -w + t, top, d); yield return (w - t, 0, d - t, w, top, d); }
        switch (p)
        {
            case "table": yield return (-w, h - .06, -d, w, h, d); foreach (var l in Legs(h - .06, .08)) yield return l; break;
            case "stool": yield return (-w, h - .05, -d, w, h, d); foreach (var l in Legs(h - .05, .04)) yield return l; break;
            case "bench": yield return (-w, h - .06, -d, w, h, d); yield return (-w + .1, 0, -d + .04, -w + .18, h - .06, d - .04); yield return (w - .18, 0, -d + .04, w - .1, h - .06, d - .04); break;
            case "chair": { double seat = Math.Min(.46, h * .6); yield return (-w, seat - .05, -d, w, seat, d); foreach (var l in Legs(seat - .05, .04)) yield return l; yield return (-w, seat + .12, d - .05, w, h, d); yield return (-w, seat, d - .05, -w + .04, seat + .12, d); yield return (w - .04, seat, d - .05, w, seat + .12, d); break; }
            case "sofa": { double seat = Math.Min(.43, h * .55), arm = Math.Min(.18, w * .3), back = Math.Min(.24, d * .6); yield return (-w + arm, .06, -d, w - arm, seat, d - back); yield return (-w + arm, .06, d - back, w - arm, h, d); yield return (-w, .06, -d, -w + arm, Math.Min(h, seat + .2), d); yield return (w - arm, .06, -d, w, Math.Min(h, seat + .2), d); break; }
            case "bed": { double top = Math.Min(.52, h * .6); yield return (-w, .16, -d, w, top, d - .06); yield return (-w, 0, d - .06, w, h, d); foreach (var l in Legs(.16, .08)) yield return l; break; }
            case "desk": yield return (-w, h - .04, -d, w, h, d); yield return (-w, 0, -d + .04, -w + .04, h - .04, d); yield return (w - .04, 0, -d + .04, w, h - .04, d); yield return (-w + .04, h * .35, d - .04, w - .04, h - .04, d); break;
            case "counter": yield return (-w, 0, -d + .04, w, h - .04, d); yield return (-w, h - .04, -d, w, h, d); break;
            case "shelf": for (int i = 0; i < 4; i++) yield return (-w, h * i / 3.2, -d, w, h * i / 3.2 + .05, d); yield return (-w, 0, -d, -w + .05, h, d); yield return (w - .05, 0, -d, w, h, d); break;
            case "rack": { int n = Math.Clamp((int)Math.Round(h / 1.4), 2, 6); for (int i = 1; i <= n; i++) yield return (-w, h * i / n - .1, -d, w, h * i / n, d); foreach (var l in Legs(h, .09)) yield return l; break; }
            case "locker": yield return (-w, .05, -d, w, h, d); yield return (-w + .03, 0, -d + .03, w - .03, .05, d - .03); break;
            case "rail": { double t = Math.Max(.02, Math.Min(d, .04)); yield return (-w, h - .05, -t, w, h, t); yield return (-w, h * .5 - .015, -t * .6, w, h * .5 + .015, t * .6); int n = Math.Max(1, (int)Math.Ceiling(2 * w / 1.2)); for (int i = 0; i <= n; i++) { double x = Math.Clamp(-w + 2 * w * i / n, -w + .02, w - .02); yield return (x - .02, 0, -t, x + .02, h - .05, t); } break; }
            case "car": { double g = h * .14, b = h * .58; yield return (-w, g, -d, w, b, d); yield return (-w * .84, b, -d * .42, w * .84, h, d * .62); foreach (var z in new[] { -d * .62, d * .62 }) { yield return (-w, 0, z - h * .22, -w + .22, h * .44, z + h * .22); yield return (w - .22, 0, z - h * .22, w, h * .44, z + h * .22); } break; }
            case "van": { double g = h * .13; yield return (-w, g, -d, w, h * .5, -d * .7); yield return (-w, g, -d * .7, w, h, d); foreach (var z in new[] { -d * .64, d * .62 }) { yield return (-w, 0, z - .34, -w + .24, g + .02, z + .34); yield return (w - .24, 0, z - .34, w, g + .02, z + .34); } break; }
            // Three crossed blocks follow a round outline to within a few centimetres.
            case "barrel": { yield return (-w, 0, -d * .41, w, h, d * .41); yield return (-w * .41, 0, -d, w * .41, h, -d * .41); yield return (-w * .41, 0, d * .41, w * .41, h, d); yield return (-w * .75, 0, -d * .72, -w * .41, h, -d * .41); yield return (w * .41, 0, -d * .72, w * .75, h, -d * .41); yield return (-w * .75, 0, d * .41, -w * .41, h, d * .72); yield return (w * .41, 0, d * .41, w * .75, h, d * .72); break; }
            case "steps": case "ramp": { int n = Math.Max(1, (int)Math.Ceiling(h / (p == "ramp" ? .06 : .185) - 1e-6)); for (int i = 0; i < n; i++) yield return (-w, 0, -d + 2 * d * i / n, w, h * (i + 1) / n, -d + 2 * d * (i + 1) / n); break; }
            case "pallet": yield return (-w, h - .03, -d, w, h, d); foreach (var x in new[] { -w, -.05, w - .1 }) yield return (x, 0, -d, x + .1, h - .03, d); break;
            case "screen": yield return (-w, .1, -d, w, h, d); yield return (-w + .1, 0, -Math.Max(d, .18), -w + .16, .1, Math.Max(d, .18)); yield return (w - .16, 0, -Math.Max(d, .18), w - .1, .1, Math.Max(d, .18)); break;
            case "machine": yield return (-w, 0, -d, w, h * .62, d); yield return (-w * .7, h * .62, -d * .1, w * .7, h, d); break;
            case "sandbag": { int n = Math.Max(1, (int)Math.Round(h / .15)); for (int i = 0; i < n; i++) { double t = d * .22 * i / n; yield return (-w + (i % 2) * .05, h * i / n, -d + t, w - (i % 2) * .05, h * (i + 1) / n, d - t); } break; }
            default: yield return (-w, 0, -d, w, h, d); break;
        }
    }
}
