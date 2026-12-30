using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

/// <summary>Drawing in physical pixels over a view, with a dark edge so it reads on any wall.</summary>
public readonly struct Pen
{
    static readonly Font strong = Look.Font(560, 112), plain = Look.Font(480); readonly CanvasItem c; public readonly float K; public Pen(CanvasItem ci) { c = ci; K = Math.Max(.5f, ci.GetViewport().GetFinalTransform().Scale.X); c.DrawSetTransform(Vector2.Zero, 0, Vector2.One / K); }
    public static Font Face(bool bold) => bold ? strong : plain; public float Wide(string s, float size, bool bold = true) => Face(bold).GetStringSize(s, HorizontalAlignment.Left, -1, (int)(size * K)).X;
    /// <summary>Align is 0 for left, .5 for centred, 1 for right. Size is in interface points.</summary>
    public void Text(Vector2 at, string s, float size, Color col, float align = .5f, bool bold = true) { if (s == "") return; var f = Face(bold); int z = (int)(size * K); var p = at - new Vector2(Wide(s, size, bold) * align, 0); c.DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, z, Math.Max(2, z / 6), new(0, 0, 0, .75f * col.A)); c.DrawString(f, p, s, HorizontalAlignment.Left, -1, z, col); }
    /// <summary>Text on a dark plate, for labels that can land on anything.</summary>
    public void Tag(Vector2 at, string s, float size, Color col, float align = .5f, bool bold = true) { if (s == "") return; float w = Wide(s, size, bold), h = size * K; c.DrawRect(new(at.X - w * align - 8 * K, at.Y - h * .98f, w + 16 * K, h * 1.42f), new(Look.Ink, .84f * col.A)); int z = (int)(size * K); c.DrawString(Face(bold), at - new Vector2(w * align, 0), s, HorizontalAlignment.Left, -1, z, col); }
    /// <summary>Centred text broken into lines no wider than given. Returns the height used.</summary>
    public float Para(Vector2 at, string s, float size, Color col, float width, bool bold = false, bool plate = false)
    {
        float lh = size * K * 1.32f, most = 0; var l = new List<string>(); string line = ""; foreach (var w in s.Split(' ')) { var t = line == "" ? w : line + " " + w; if (line != "" && Wide(t, size, bold) > width) { l.Add(line); line = w; } else line = t; } l.Add(line); foreach (var x in l) most = Math.Max(most, Wide(x, size, bold));
        if (plate) Box(new(at.X - most / 2 - 14 * K, at.Y - size * K * 1.15f, most + 28 * K, lh * l.Count + 10 * K), new(Look.Ink, .84f)); for (int i = 0; i < l.Count; i++) Text(at + new Vector2(0, i * lh), l[i], size, col, .5f, bold); return lh * l.Count;
    }
    public void Frame(Rect2 r, Color col, float w) => c.DrawRect(r.Grow(-w * K / 2), col, false, w * K);
    public void Line(Vector2 a, Vector2 b, Color col, float w) { c.DrawLine(a, b, new(0, 0, 0, .55f * col.A), (w + 2) * K, true); c.DrawLine(a, b, col, w * K, true); } public void Ring(Vector2 p, float r, Color col, float w) { c.DrawArc(p, r * K, 0, MathF.Tau, 40, new(0, 0, 0, .55f * col.A), (w + 2.5f) * K, true); c.DrawArc(p, r * K, 0, MathF.Tau, 40, col, w * K, true); } public void Dot(Vector2 p, float r, Color col) { c.DrawCircle(p, (r + 1.3f) * K, new(0, 0, 0, .55f * col.A)); c.DrawCircle(p, r * K, col); } public void Arc(Vector2 p, float r, float a, float b, Color col, float w) { c.DrawArc(p, r * K, a, b, 24, new(0, 0, 0, .55f * col.A), (w + 3) * K, true); c.DrawArc(p, r * K, a, b, 24, col, w * K, true); } public void Box(Rect2 r, Color col) => c.DrawRect(r, col);
    public void Arrow(Vector2 p, Vector2 d, Color col, float r) { var n = new Vector2(-d.Y, d.X); r *= K; Line(p - d * r * .5f + n * r * .7f, p + d * r * .5f, col, 4); Line(p - d * r * .5f - n * r * .7f, p + d * r * .5f, col, 4); }
}

/// <summary>What was hidden in a round, drawn over the view after it is over: people, paths, answers and the distance between them.</summary>
public static class Reveal
{
    public static Color Source => Look.RoleColor(Role.Hostile, App.Store.Settings.Access.Palette); public static readonly Color Other = new("9FB4C4"), Mine = new("F3EEE4");
    /// <summary>Lets the figures stand in the room. At is seconds since the sounds began, or nothing for where everything ended.</summary>
    public static void People(RoomView v, Trial t, double at = double.NaN, bool pop = true, ulong hide = 0)
    {
        double q = double.IsNaN(at) ? 1e9 : at; foreach (var e in t.Emits) { if ((hide >> e.I & 1) != 0 || !double.IsNaN(at) && q < e.From - .3) continue; if (e.Person && e.Sound == "") v.Person(e.Path.At(q), e.Main ? Role.Hostile : Role.Decoy); else v.Put(e.Path.At(q), .16, 0, e.Main ? Role.Hostile : Role.Decoy); }
        if (pop && t.Pop is { } p && (double.IsNaN(at) || q >= p.At && q < p.At + p.Stay)) v.Put(p.Pos(double.IsNaN(at) ? p.At + .55 : q), p.R, p.Half, Role.Marked);
    }
    static Vec3 Body(Emit e, Vec3 p) => e.Person && e.Sound == "" ? p + Vec3.Up * .9 : p;
    public static void Draw(Pen g, in Lens l, Trial t, IReadOnlyList<Given> given, double at = double.NaN, ulong hide = 0, bool labels = true, double t0 = 0, string mine = "Your answer")
    {
        bool live = !double.IsNaN(at); double now = live ? at : 1e9; foreach (var e in t.Emits.OrderBy(x => x.Main)) { if ((hide >> e.I & 1) != 0) continue; var col = e.Main ? Source : Other; Path(g, l, e, now, col); foreach (var h in t.Hears) { if (h.Emit != e.I || h.T > now || h.Loop) continue; var p = l.P(h.Path?.At(h.T) ?? h.At); if (p is not { } q || !l.Seen(q, 0)) continue; double age = now - h.T; float a = live ? (float)Math.Clamp(1 - age / 6, .3, 1) : .7f; g.Dot(q, 2.4f, new(col, a)); if (live && age < .45) g.Ring(q, 5 + (float)age * 60, new(col, 1 - (float)(age / .45)), 2); } }
        foreach (var x in given)
        {
            if (live && x.T - t0 > at) continue; var a = x.A; if (x.Out || a.K is AskKind.Pick or AskKind.React or AskKind.Metres && !(a.Dial && live)) continue; if (a.K == AskKind.Track) continue; var dir = a.Dial ? Ang.Dir(t.Yaw + x.Pick * 45, 0) : Ang.Dir(x.Yaw, x.Pitch); var to = a.K == AskKind.Shoot && t.Pop != null ? t.Pop.Pos(x.T - t0) - t.Eye : Nearest(dir, a.Lo - t.Eye, a.Hi - t.Eye); if (a.K != AskKind.Shoot) Between(g, l, dir, to.Normalised, Mine); if (l.Dir(dir) is { } p && l.Seen(p, 0)) { g.Ring(p, 11, Mine, 2.5f); g.Dot(p, 2.2f, Mine); if (labels) g.Tag(p + new Vector2(0, -22 * g.K), a.Place >= 0 ? $"{mine} {a.Place + 1}" : mine, 16, Mine); }
        }
        foreach (var a in t.Asks) if (a.Place >= 0 && (!live || at >= a.Open) && l.P(a.Lo) is { } p && l.Seen(p, 0)) { g.Ring(p, 13, Source, 2.5f); g.Text(p + new Vector2(0, 6 * g.K), (a.Place + 1).ToString(), 17, Source); }
        foreach (var m in t.Marks) if (labels && t.Asks[0].Place < 0 && t.Asks[0].K != AskKind.Shoot && l.P(m.At) is { } p && l.Seen(p, 0)) { g.Ring(p, 8, Other, 2); g.Tag(p + new Vector2(0, -16 * g.K), m.Name, 15, Other); }
        // Behind the view, an edge arrow says which way to turn.
        if (t.Emits.FirstOrDefault(e => e.Main) is { } main && t.Asks[0].Place < 0 && t.Asks[0].K != AskKind.React) { var at3 = Body(main, main.Path.At(Math.Min(now, 1e6))); if (l.P(at3) is not { } p || !l.Seen(p, 20 * g.K)) { var q = l.Local(at3); var d = new Vector2((float)q.X, (float)-q.Y); if (d.Length() < 1e-3f) d = Vector2.Right; if (q.Z < 0 && Math.Abs(d.Y) < Math.Abs(d.X) * 3) d.Y *= .3f; d = d.Normalized(); var e = l.Mid + new Vector2(d.X * l.Half.X, d.Y * l.Half.Y) * .82f; g.Arrow(e, d, Source, 20); if (labels) g.Tag(e + new Vector2(0, 44 * g.K), live ? "Over here" : "It was this way", 16, Source, d.X > .5f ? 1 : d.X < -.5f ? 0 : .5f); } else if (labels && !live) { double m = (at3 - t.Eye).Length; bool who = main.Person && main.Sound == ""; var low = l.P(at3 - Vec3.Up * (who ? .9 : .16)) ?? p; g.Tag(new(p.X, Math.Min(low.Y + 30 * g.K, l.Mid.Y + l.Half.Y - 170 * g.K)), $"{(main.Person && main.Sound == "" ? "They were here" : main.Name)}, {m:0} m", 16, Source); } }
    }
    static Vec3 Nearest(Vec3 d, Vec3 lo, Vec3 hi) { var b = lo; double e = 1e9; for (int i = 0; i <= 12; i++) { var p = Vec3.Lerp(lo, hi, i / 12.0); double q = Ang.Between(d, p); if (q < e) { e = q; b = p; } } return b; }
    static void Between(Pen g, in Lens l, Vec3 a, Vec3 b, Color c) { double w = Ang.Between(a, b); if (w < 1 || w > 178) return; Vector2? last = null; int n = Math.Max(4, (int)(w / 4)); for (int i = 0; i <= n; i++) { double k = i / (double)n, s = Math.Sin(w * Ang.D2R); var d = a * (Math.Sin((1 - k) * w * Ang.D2R) / s) + b * (Math.Sin(k * w * Ang.D2R) / s); var p = l.Dir(d); if (p is { } q && last is { } o && i % 2 == 0 && (q - o).Length() < l.Half.X * 2) g.Line(o, q, new(c, .8f), 1.6f); last = p; } }
    static void Path(Pen g, in Lens l, Emit e, double now, Color c)
    {
        if (e.Path.P.Length < 2) return; double a = Math.Max(e.From, e.Path.T[0]), b = Math.Min(now, e.Path.End); Vector2? last = null; int n = Math.Clamp((int)((b - a) * 14), 1, 600); for (int i = 0; i <= n; i++) { double q = a + (b - a) * i / n; var p = l.P(Body(e, e.Path.At(q)) - Vec3.Up * (e.Person && e.Sound == "" ? .86 : 0)); bool hush = false; foreach (var (x, y) in e.Quiet) if (q >= x && q < y) hush = true; if (p is { } z && last is { } o && (z - o).Length() < l.Half.X * 1.5f && !(hush && i % 4 > 1)) g.Line(o, z, new(c, (hush ? .5f : 1) * (.35f + .6f * i / n)), 3); last = p; }
    }
    /// <summary>Two lines over time: where the source was to the side, and where the player looked.</summary>
    public static void Strip(Pen g, Rect2 r, Trial t, Func<double, double> view, double at = double.NaN)
    {
        var ask = t.Asks[0]; var m = t.Emits[ask.Emit]; double end = ask.To > 0 ? ask.To : ask.Window; g.Box(r, new(Look.Ink, .82f)); float X(double q) => r.Position.X + (float)(q / end) * r.Size.X; foreach (var (a, b) in m.Quiet) if (b > 0 && a < end) g.Box(new(X(Math.Max(0, a)), r.Position.Y, X(Math.Min(end, b)) - X(Math.Max(0, a)), r.Size.Y), new(1, 1, 1, .07f)); double Src(double q) => Ang.Wrap(Ang.YawOf(m.Path.At(q) + Vec3.Up * .9 - t.Eye) - t.Yaw); float Y(double az) => r.Position.Y + r.Size.Y * (float)(.5 + Ang.Wrap(az) / 400); g.Line(new(r.Position.X, Y(0)), new(r.End.X, Y(0)), new(Look.Line, .8f), 1);
        foreach (var (f, c, w) in new[] { (new Func<double, double>(Src), Source, 3f), (q => Ang.Wrap(view(q) - t.Yaw), Mine, 2f) }) { Vector2? last = null; double top = double.IsNaN(at) ? end : Math.Min(at, end); for (double q = 0; q <= top; q += .06) { double az = f(q); if (double.IsNaN(az)) { last = null; continue; } var p = new Vector2(X(q), Y(az)); if (last is { } o && Math.Abs(o.Y - p.Y) < r.Size.Y * .5f) g.Line(o, p, c, w); last = p; } }
        g.Text(new(r.Position.X + 10 * g.K, r.Position.Y + 20 * g.K), "Left", 14, Look.Muted, 0, false); g.Text(new(r.Position.X + 10 * g.K, r.End.Y - 8 * g.K), "Right", 14, Look.Muted, 0, false); g.Text(new(r.End.X - 10 * g.K, r.Position.Y + 20 * g.K), "Steps", 14, Source, 1); g.Text(new(r.End.X - 60 * g.K, r.Position.Y + 20 * g.K), "You", 14, Mine, 1);
    }
}
