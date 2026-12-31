using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>Something shown on the overhead map. Every kind has its own shape, so colour is never the only difference.</summary>
public sealed record EnvMark(Vec3 P, string Name, string Kind, double Yaw = 0);

/// <summary>
/// The overhead map of a training building. It is cut from the same blocks and triangles that stop shots, sight and steps, so it always shows what is there.
/// </summary>
public partial class EnvMap : Control
{
    public EnvInst E { get; private set; } = null!; public List<(string Name, double Y, List<RoomDef> Rooms)> Levels { get; private set; } = new(); int level; float zoom = 20; double turn, cut = 1.2; Vector2 cen; bool fitted; int drag; bool moved; Vector2 from; string hover = "";
    public readonly List<EnvMark> Marks = new(); public readonly List<(List<Vec3> P, string Name, Color C)> Lines = new(); public readonly List<(Vec3 P, bool Good)> Heat = new(); public readonly List<Vec3> Ruler = new(); public bool Names = true, Openings = true, Routes, Measuring, Walk; public HashSet<string> Hot = new(); public string Sel = ""; public Action<Vec3, string>? Clicked; public Action? Changed;
    readonly List<(Vector2[] P, Color C)> shapes = new(); readonly List<(Vector2 A, Vector2 B)> slices = new(); List<Vector2>? walk;
    static readonly Color floorCol = new("303437"), wallCol = new("B9B5AB"), lowCol = new("5E6366"), openCol = new("8FD3E8");
    public EnvMap() { ClipContents = true; FocusMode = FocusModeEnum.All; CustomMinimumSize = new(300, 260); MouseDefaultCursorShape = CursorShape.Drag; }
    public int Level { get => level; set { level = Math.Clamp(value, 0, Math.Max(0, Levels.Count - 1)); Cut_(); Changed?.Invoke(); } } public double Floor => Levels.Count == 0 ? 0 : Levels[level].Y;
    /// <summary>Height above the floor at which an imported model is cut.</summary>
    public double Cut { get => cut; set { cut = value; Cut_(); } } public double Turn { get => turn; set { turn = Ang.Wrap(value); QueueRedraw(); } }
    public void Show(EnvInst e, bool keep = false)
    {
        bool same = keep && E != null && E.D.Id == e.D.Id; E = e; Levels = EnvQuiz.Levels(e.D); if (!same) { level = Math.Max(0, Levels.FindIndex(l => Math.Abs(l.Y) == Levels.Min(q => Math.Abs(q.Y)))); fitted = false; turn = 0; Ruler.Clear(); } Cut_();
    }
    /// <summary>Goes to the level a point lies on.</summary>
    public void Follow(Vec3 p) { int best = 0; for (int i = 0; i < Levels.Count; i++) if (Levels[i].Y <= p.Y + .6) best = i; if (best != level) Level = best; }
    void Cut_()
    {
        shapes.Clear(); slices.Clear(); walk = null; if (E == null || Levels.Count == 0) return; double y = Floor; var into = new List<int>(); E.Around(new(-1e4, y + .06, -1e4), new(1e4, y + 1.95, 1e4), into); foreach (var i in into.OrderBy(i => E.Solids[i].Hi.Y))
        {
            ref readonly var s = ref E.Solids[i]; if (s.Hi.Y < y + .12 || s.Lo.Y > y + 1.9) continue; bool tall = s.Hi.Y > y + 1.45 && s.Lo.Y < y + 1.2; Vector2 C(in Solid q, double x, double z) { var o = q.Out(new(x, 0, z)); return new((float)o.X, (float)o.Z); } shapes.Add((new[] { C(s, s.Lo.X, s.Lo.Z), C(s, s.Hi.X, s.Lo.Z), C(s, s.Hi.X, s.Hi.Z), C(s, s.Lo.X, s.Hi.Z) }, s.Door >= 0 && !s.Prop && s.Hi.X - s.Lo.X < 8 && Leaf(i) ? openCol : tall ? s.Prop ? new("8C8A83") : wallCol : lowCol));
        }
        if (E.Tri is { } t) { double h = y + cut; Span<Vector2> q = stackalloc Vector2[3]; for (int k = 0; k < t.Count; k++) { var (a, b, c) = t.Tri(k); int n = 0; void Edge(Vec3 u, Vec3 v, Span<Vector2> o) { if ((u.Y > h) == (v.Y > h)) return; double f = (h - u.Y) / (v.Y - u.Y); o[n++] = new((float)(u.X + (v.X - u.X) * f), (float)(u.Z + (v.Z - u.Z) * f)); } Edge(a, b, q); Edge(b, c, q); Edge(c, a, q); if (n == 2) slices.Add((q[0], q[1])); if (slices.Count > 60000) break; } } QueueRedraw();
    }
    bool Leaf(int i) { var s = E.Solids[i]; return Array.Exists(E.Portals, p => p.I == s.Door && p.Open < .98 && (s.Mid - p.C).Length < Math.Max(p.HalfU.Length, p.HalfV.Length) + .4); }

    // ---- Where things are on the screen ----
    public Vector2 S(double x, double z) { var d = new Vector2((float)x, (float)z) - cen; double a = turn * Ang.D2R; float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return Size / 2 + new Vector2(d.X * c - d.Y * s, -(d.X * s + d.Y * c)) * zoom; } public Vector2 S(Vec3 p) => S(p.X, p.Z); Vector2 S(Vector2 p) => S(p.X, p.Y);
    public Vec3 W(Vector2 m) { var d = (m - Size / 2) / zoom; d.Y = -d.Y; double a = turn * Ang.D2R; float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new(cen.X + d.X * c + d.Y * s, Floor, cen.Y - d.X * s + d.Y * c); }
    public void Fit() { if (Size.X < 20 || Levels.Count == 0) return; var r = E.D.Rooms; double x0 = r.Min(q => q.Box[0]), x1 = r.Max(q => q.Box[3]), z0 = r.Min(q => q.Box[2]), z1 = r.Max(q => q.Box[5]); cen = new((float)(x0 + x1) / 2, (float)(z0 + z1) / 2); bool side = Math.Abs(Math.Sin(turn * Ang.D2R)) > .7; double w = side ? z1 - z0 : x1 - x0, h = side ? x1 - x0 : z1 - z0; zoom = (float)Math.Min((Size.X - 40) / Math.Max(1, w), (Size.Y - 40) / Math.Max(1, h)); fitted = true; QueueRedraw(); }
    public void Zoom(float k, Vector2? at = null) { var m = at ?? Size / 2; var w = W(m); zoom = Mathf.Clamp(zoom * k, 1.2f, 160); var n = W(m); cen += new Vector2((float)(w.X - n.X), (float)(w.Z - n.Z)); QueueRedraw(); }
    public RoomDef? RoomOf(Vec3 p) => Levels.Count == 0 ? null : Levels[level].Rooms.Where(r => p.X >= r.Box[0] && p.X <= r.Box[3] && p.Z >= r.Box[2] && p.Z <= r.Box[5]).MinBy(r => (r.Box[3] - r.Box[0]) * (r.Box[5] - r.Box[2]));
    public override void _Notification(int w) { if (w == NotificationResized) { fitted = false; QueueRedraw(); } }
    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true } b when b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown: Zoom(b.ButtonIndex == MouseButton.WheelUp ? 1.15f : 1 / 1.15f, b.Position); AcceptEvent(); break;
            case InputEventMouseButton b when b.ButtonIndex is MouseButton.Left or MouseButton.Right: if (b.Pressed) { GrabFocus(); drag = b.ButtonIndex == MouseButton.Left ? 1 : 2; moved = false; from = b.Position; } else { if (drag == 1 && !moved) Click(b.Position); drag = 0; } AcceptEvent(); break;
            case InputEventMouseMotion m: if (drag == 0) { var r = RoomOf(W(m.Position)); if ((r?.Id ?? "") != hover) { hover = r?.Id ?? ""; TooltipText = r?.Name ?? ""; QueueRedraw(); } break; } if (!moved && m.Position.DistanceTo(from) < 5) break; moved = true; if (drag == 1) { double a = turn * Ang.D2R; var d = new Vector2(m.Relative.X, -m.Relative.Y) / zoom; cen -= new Vector2((float)(d.X * Math.Cos(a) + d.Y * Math.Sin(a)), (float)(-d.X * Math.Sin(a) + d.Y * Math.Cos(a))); } else turn = Ang.Wrap(turn - m.Relative.X * .4); QueueRedraw(); break;
            case InputEventKey { Pressed: true } k: { float s = 60 / zoom; Vector2? d = k.Keycode switch { Key.Left => new(-s, 0), Key.Right => new(s, 0), Key.Up => new(0, s), Key.Down => new(0, -s), _ => null }; if (d is { } q) cen += q; else if (k.Keycode is Key.Equal or Key.KpAdd) Zoom(1.2f); else if (k.Keycode is Key.Minus or Key.KpSubtract) Zoom(1 / 1.2f); else if (k.Keycode == Key.Pageup) Level++; else if (k.Keycode == Key.Pagedown) Level--; else break; QueueRedraw(); AcceptEvent(); break; }
        }
    }
    void Click(Vector2 at) { var p = W(at); if (Measuring) { var near = Snap(p); if (Ruler.Count >= 2) Ruler.Clear(); Ruler.Add(near); QueueRedraw(); Changed?.Invoke(); return; } Clicked?.Invoke(p, RoomOf(p)?.Id ?? ""); }
    /// <summary>A measuring point jumps to a corner that is within a few pixels.</summary>
    Vec3 Snap(Vec3 p) { var m = S(p); float best = 10; var o = p; foreach (var (q, _) in shapes) foreach (var c in q) { float d = S(c).DistanceTo(m); if (d < best) { best = d; o = new(c.X, p.Y, c.Y); } } return o; }
    (Vec3, Vec3) wayOf; string wayText = "";
    /// <summary>How long the walk between the two places is. It is found once for each pair.</summary>
    string Walked() { if (E.D.Id is not { } id || EnvLibrary.Find(id) == null) return ""; if (wayOf != (Ruler[0], Ruler[1])) { wayOf = (Ruler[0], Ruler[1]); var p = Nav.Of(id).Path(Ruler[0], Ruler[1]); wayText = p == null ? "" : $", {Nav.Length(p):0.0} m to walk, {Nav.Length(p) / Walker.Gait("run").Speed:0.0} s at a run"; } return wayText; }
    public string Measured => Ruler.Count < 2 ? "Click two places." : $"{(new Vec3(Ruler[1].X - Ruler[0].X, 0, Ruler[1].Z - Ruler[0].Z)).Length:0.00} m apart" + (Math.Abs(Ruler[1].Y - Ruler[0].Y) > .05 ? $", {Math.Abs(Ruler[1].Y - Ruler[0].Y):0.00} m in height" : "") + Walked();

    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero, Size), Look.Ink); if (E == null || Levels.Count == 0) return; if (!fitted) Fit(); var f = Look.Font(480); var bold = Look.Font(620); var lv = Levels[level]; Vector2[] Box(double x0, double z0, double x1, double z1) => new[] { S(x0, z0), S(x1, z0), S(x1, z1), S(x0, z1) };
        void Poly(Vector2[] p, Color c) { if (p[0].DistanceSquaredTo(p[2]) > .3f && Math.Abs((p[1] - p[0]).Cross(p[3] - p[0])) > .05f) DrawColoredPolygon(p, c); }
        foreach (var r in lv.Rooms.OrderByDescending(r => (r.Box[3] - r.Box[0]) * (r.Box[5] - r.Box[2]))) { var c = r.Open.Contains("top") ? new Color("24282A") : floorCol; if (r.Id == Sel) c = new("6B2B22"); else if (Hot.Contains(r.Id)) c = new("454A4D"); if (r.Id == hover) c = c.Lightened(.07f); Poly(Box(r.Box[0], r.Box[2], r.Box[3], r.Box[5]), c); }
        if (Walk) { walk ??= Nav.Of(E.D.Id).P.Where(p => Math.Abs(p.Y - Floor) < .5).Select(p => new Vector2((float)p.X, (float)p.Z)).ToList(); float s = Math.Max(1.5f, zoom * .16f); foreach (var p in walk) DrawRect(new(S(p) - new Vector2(s, s) / 2, new(s, s)), new(openCol, .3f)); }
        foreach (var (p, c) in shapes) Poly(p.Select(S).ToArray(), c); foreach (var (a, b) in slices) DrawLine(S(a), S(b), wallCol, 1.6f);
        // Stairs show their steps and an arrow towards the way up.
        foreach (var s in E.StairRuns) { if (s.Lo.Y > Floor + 1.4 || s.Hi.Y < Floor + .4) continue; bool z = s.D.Yaw is 0 or 180; double run = z ? s.Hi.Z - s.Lo.Z : s.Hi.X - s.Lo.X; int n = Math.Max(3, (int)(run / .3)); for (int i = 0; i <= n; i++) { double k = i / (double)n; var a = z ? S(s.Lo.X, s.Lo.Z + run * k) : S(s.Lo.X + run * k, s.Lo.Z); var b = z ? S(s.Hi.X, s.Lo.Z + run * k) : S(s.Lo.X + run * k, s.Hi.Z); DrawLine(a, b, new(Look.Muted, .8f), 1); } var mid = new Vec3((s.Lo.X + s.Hi.X) / 2, 0, (s.Lo.Z + s.Hi.Z) / 2); var d = Ang.Dir(s.D.Yaw, 0) * (run * .38); Arrow(S(mid - d), S(mid + d), Look.Text); if (zoom > 13) Label(S(mid) + new Vector2(0, -6), "Up", bold, 13, Look.Text); }
        if (Openings) foreach (var p in E.Portals) { if (p.Kind is "stairs" or "opening") continue; bool hatch = p.Kind == "hatch"; if (hatch ? Math.Abs(p.C.Y - Floor) > 1 && Math.Abs(p.C.Y - Floor - 2.9) > .9 : p.C.Y < Floor || p.C.Y > Floor + 2.4) continue; if (hatch) { var q = new[] { S(p.C - p.HalfU - p.HalfV), S(p.C + p.HalfU - p.HalfV), S(p.C + p.HalfU + p.HalfV), S(p.C - p.HalfU + p.HalfV) }; for (int i = 0; i < 4; i++) DrawDashedLine(q[i], q[(i + 1) % 4], openCol, 2, 5); } else { Vector2 a = S(p.C - p.HalfU), b = S(p.C + p.HalfU), n = (b - a).Normalized().Orthogonal() * 3; if (p.Kind == "window") { DrawLine(a + n, b + n, openCol, 1.6f); DrawLine(a - n, b - n, openCol, 1.6f); } else { DrawLine(a, b, openCol, 2.4f); DrawLine(a + n * 1.6f, a - n * 1.6f, openCol, 2); DrawLine(b + n * 1.6f, b - n * 1.6f, openCol, 2); } } }
        void Way(List<Vec3> p, Color c) { for (int i = 1; i < p.Count; i++) { bool here = Math.Abs(p[i].Y - Floor) < 1.6 || Math.Abs(p[i - 1].Y - Floor) < 1.6; if (here) DrawLine(S(p[i - 1]), S(p[i]), c, 2.5f, true); else DrawDashedLine(S(p[i - 1]), S(p[i]), new(c, .4f), 1.5f, 6); } if (p.Count > 1) Arrow(S(p[^2]), S(p[^1]), c); } if (Routes) foreach (var r in E.D.Routes ?? new()) { Way(r.Points.Select(Vec3.Of).ToList(), new("D9B36C")); if (r.Points.Count > 0) Label(S(Vec3.Of(r.Points[0])) + new Vector2(0, 20), r.Name, f, 13, new("D9B36C")); } foreach (var (p, _, c) in Lines) Way(p, c);
        foreach (var (p, good) in Heat) { if (Math.Abs(p.Y - Floor - 1.2) > 1.9) continue; var q = S(p); if (good) DrawCircle(q, 4, new(openCol, .75f)); else { DrawLine(q - new Vector2(4, 4), q + new Vector2(4, 4), Look.Accent, 2.2f); DrawLine(q - new Vector2(4, -4), q + new Vector2(4, -4), Look.Accent, 2.2f); } }
        if (Names) { var used = new List<Rect2>(); foreach (var r in lv.Rooms.OrderByDescending(r => r.Id == Sel || r.Id == hover).ThenByDescending(r => (r.Box[3] - r.Box[0]) * (r.Box[5] - r.Box[2]))) { int size = 14; var c = S((r.Box[0] + r.Box[3]) / 2, (r.Box[2] + r.Box[5]) / 2); var a = S(r.Box[0], r.Box[2]); var b = S(r.Box[3], r.Box[5]); float w = Math.Abs(a.X - b.X), h = Math.Abs(a.Y - b.Y), tw = bold.GetStringSize(r.Name, HorizontalAlignment.Left, -1, size).X; bool force = r.Id == Sel || r.Id == hover; if (!force && (tw > w + 6 || h < 16)) { size = 12; tw = bold.GetStringSize(r.Name, HorizontalAlignment.Left, -1, size).X; if (tw > w + 6 || h < 14) continue; } var box = new Rect2(c - new Vector2(tw / 2 + 4, size * .8f), new(tw + 8, size * 1.5f)); if (!force && used.Any(u => u.Intersects(box))) continue; used.Add(box); Label(c, r.Name, bold, size, Look.Text); } }
        foreach (var m in Marks) Mark(m, f); if (Ruler.Count > 0) { var a = S(Ruler[0]); DrawCircle(a, 4, Look.Text); if (Ruler.Count > 1) { var b = S(Ruler[1]); DrawLine(a, b, Look.Text, 2, true); DrawCircle(b, 4, Look.Text); Label((a + b) / 2 + new Vector2(0, -12), Measured, bold, 16, Look.Text); } }
        Scale_(f); if (HasFocus()) DrawRect(new(Vector2.Zero, Size), Look.Text, false, 2);
    }
    void Mark(EnvMark m, Font f)
    {
        bool here = m.P.Y > Floor - .8 && m.P.Y < Floor + 2.3; float al = here ? 1 : .35f; var p = S(m.P); var c = new Color(m.Kind is "me" or "target" ? Look.Accent : m.Kind == "sound" ? openCol : m.Kind == "person" ? new("D9B36C") : Look.Text, al); switch (m.Kind)
        {
            case "me": { var d = S(m.P + Ang.Dir(m.Yaw, 0)) - p; d = d.LengthSquared() > 0 ? d.Normalized() : Vector2.Up; var n = d.Orthogonal(); DrawColoredPolygon(new[] { p + d * 13, p - d * 8 + n * 8, p - d * 4, p - d * 8 - n * 8 }, c); break; }
            case "target": DrawPolyline(new[] { p + new Vector2(0, -8), p + new Vector2(8, 0), p + new Vector2(0, 8), p + new Vector2(-8, 0), p + new Vector2(0, -8) }, c, 2.4f, true); break; case "sound": for (int i = 1; i < 4; i++) DrawArc(p, 3 + i * 3.4f, -.8f, .8f, 10, c, 2, true); DrawCircle(p, 3, c); break; case "person": DrawCircle(p, 6, c); DrawArc(p, 9, 0, MathF.Tau, 24, c, 1.6f, true); break;
            default: DrawArc(p, 7, 0, MathF.Tau, 24, c, 2.2f, true); { var d = S(m.P + Ang.Dir(m.Yaw, 0)) - p; if (d.LengthSquared() > .01f) DrawLine(p, p + d.Normalized() * 15, c, 2.2f, true); } break;
        }
        if (m.Name != "" && here && (zoom > 9 || m.Kind == "me")) Label(p + new Vector2(0, 20), m.Name, f, 13, c);
    }
    void Label(Vector2 at, string s, Font f, int size, Color c) { float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X; var p = at + new Vector2(-w / 2, size * .36f); DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, size, 5, new(0, 0, 0, .65f)); DrawString(f, p, s, HorizontalAlignment.Left, -1, size, c); }
    void Arrow(Vector2 a, Vector2 b, Color c) { DrawLine(a, b, c, 2, true); var d = (b - a).Normalized(); var n = d.Orthogonal(); DrawLine(b, b - d * 7 + n * 5, c, 2, true); DrawLine(b, b - d * 7 - n * 5, c, 2, true); }
    /// <summary>A bar of a round length, so distances can be read without measuring.</summary>
    void Scale_(Font f) { double m = new[] { 1.0, 2, 5, 10, 20, 50, 100, 200 }.FirstOrDefault(v => v * zoom > 70, 200); float w = (float)m * zoom; var a = new Vector2(16, Size.Y - 18); DrawLine(a, a + new Vector2(w, 0), Look.Text, 2); DrawLine(a + new Vector2(0, -5), a + new Vector2(0, 5), Look.Text, 2); DrawLine(a + new Vector2(w, -5), a + new Vector2(w, 5), Look.Text, 2); DrawString(f, a + new Vector2(w + 10, 5), $"{m:0} m", HorizontalAlignment.Left, -1, 14, Look.Text); }

    /// <summary>The map with its floors, zoom, turning, layers and ruler.</summary>
    public Control WithTools(bool layers = true)
    {
        var floors = Ui.Flow(14); var say = Ui.Text("", Ui.T.Body, Look.Muted); void Draw() { floors.Clear(); if (Levels.Count > 1) for (int i = Levels.Count - 1; i >= 0; i--) { int k = i; var b = Ui.Button(Levels[i].Name, () => Level = k, "Tab"); b.ToggleMode = true; b.ButtonPressed = i == level; floors.AddChild(b); } say.Text = Measuring ? Measured : ""; say.Visible = Measuring; } Changed += Draw; Draw();
        var bar = Ui.Flow(8, Ui.Button("Zoom in", () => Zoom(1.3f)), Ui.Button("Zoom out", () => Zoom(1 / 1.3f)), Ui.Button("Turn", () => { Turn = Math.Round(turn / 90) * 90 + 90; Fit(); }, "", "Dragging with the right button turns it freely"), Ui.Button("Whole map", () => { turn = 0; Fit(); }), Ui.Toggle("Measure", Measuring, v => { Measuring = v; Ruler.Clear(); Draw(); QueueRedraw(); }), say);
        if (layers) { bar.Add(Ui.Toggle("Room names", Names, v => { Names = v; QueueRedraw(); }), Ui.Toggle("Doors and windows", Openings, v => { Openings = v; QueueRedraw(); })); if (E.D.Routes is { Count: > 0 }) bar.Add(Ui.Toggle("Routes", Routes, v => { Routes = v; QueueRedraw(); })); if (E.Tri != null) bar.Add(Ui.Text("Cut at", Ui.T.Body, Look.Muted), Ui.Slider(cut, -3, 40, .1, v => Cut = v, v => $"{v:0.0} m", 170)); } SizeFlagsVertical = SizeFlags.ExpandFill; SizeFlagsHorizontal = SizeFlags.ExpandFill; return Ui.Col(8, floors, this, bar).Grow(true);
    }
}
