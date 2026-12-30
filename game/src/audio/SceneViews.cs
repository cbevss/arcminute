using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

/// <summary>The drill in 3D. Everything placed can be dragged on the floor plane, or up and down with Alt held.</summary>
public partial class SceneView : Control
{
    readonly RoomBox box = new(); readonly Marks marks; public SceneDoc Doc; public Action? Changed, Picked; public bool Listener; public double Now = -1; public Trial? Playing; public double LookYaw, LookPitch; double yaw = 20, pitch = -58, dist = 22; Vec3 focus; int drag; bool lift, moved; Vector2 from; Vec3 grab; EnvInst env = null!; string? hot; List<(SceneItem I, List<double[]> P)> was = new(); double[] was1 = new double[3]; List<(PropDef P, double[] At)> wasW = new();
    static readonly Color wallCol = new("D9B36C"); public EnvInst Env => env;
    public SceneView(SceneDoc d) { Doc = d; marks = new(this); box.SetAnchorsPreset(LayoutPreset.FullRect); marks.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(box); AddChild(marks); ClipContents = true; FocusMode = FocusModeEnum.All; Reload(); Centre(); }
    public void Reload() { try { env = EnvInst.Get(Doc.S.Env, Doc.S.Room); } catch (InvalidDataException) { return; } box.View.Load(env); marks.QueueRedraw(); }
    public void Centre() { focus = Vec3.Of(Doc.S.Stand) + Vec3.Up; var all = Doc.S.Items.SelectMany(i => i.Points).Select(p => (Vec3.Of(p) - focus).Length).DefaultIfEmpty(6).Max(); dist = Math.Clamp(all * 1.7 + 8, 10, 90); }
    public void Floor(double y) => focus = new(focus.X, y + 1, focus.Z); public double FocusY => focus.Y; Vec3 Cam => focus - Ang.Dir(yaw, pitch) * dist; Vec3 Ear => Vec3.Of(Doc.S.Stand) + Vec3.Up * 1.65;
    Lens L(float k) { var img = box.Image; double vf = Listener ? 62 : 45, hf = 2 * Math.Atan(Math.Tan(vf / 2 * Ang.D2R) * img.Size.X / Math.Max(1, img.Size.Y)) * Ang.R2D; return Listener ? new(Ear, Doc.S.Yaw + LookYaw, LookPitch, hf, vf, 1, img, k) : new(Cam, yaw, pitch, hf, vf, 1, img, k); }
    /// <summary>Where the mouse ray meets a horizontal plane, or nothing when it points away from it.</summary>
    Vec3? Plane(Vector2 m, double y) { var l = L(1); var b = Arcminute.Core.Basis.Euler(l.Yaw, l.Pitch); var d = b.F + b.R * ((m.X - l.Mid.X) / l.Half.X * l.TanH) + b.U * (-(m.Y - l.Mid.Y) / l.Half.Y * l.TanV); if (Math.Abs(d.Y) < 1e-4) return null; double t = (y - l.Eye.Y) / d.Y; return t is > 0 and < 400 ? l.Eye + d * t : null; }
    public override void _Process(double d) { var v = box.View; v.Open(!Listener, Doc.Cut); v.Clear(); foreach (var i in Doc.S.Items) foreach (var p in i.Points.Take(i.Kind == "person" || !i.Anywhere ? 1 : 99)) if (Playing == null) { if (i.Kind == "person") v.Person(Vec3.Of(p), Doc.Sel.Contains(i.Id) ? Role.Marked : i.Answer ? Role.Hostile : Role.Unknown); else if (i.Kind == "target") v.Put(Vec3.Of(p) + Vec3.Up * .81 * i.Size, .26 * i.Size, .55 * i.Size, Role.Hostile); else v.Put(Vec3.Of(p), .16, 0, i.Answer ? Role.Hostile : Role.Unknown); } if (Playing != null) Reveal.People(v, Playing, Math.Max(0, Now)); if (!Listener) v.Person(Vec3.Of(Doc.S.Stand), Role.Beacon); var l = L(1); v.Look3(l.Eye, l.Yaw, l.Pitch, Listener ? 62 : 45); marks.QueueRedraw(); }
    IEnumerable<(string Id, int K, Vec3 P)> Handles() { foreach (var i in Doc.S.Items) for (int k = 0; k < i.Points.Count; k++) yield return (i.Id, k, Vec3.Of(i.Points[k])); }
    public void Orbit(double dy, double dp) { if (Listener) { LookYaw = Ang.Wrap(LookYaw + dy); LookPitch = Math.Clamp(LookPitch + dp, -80, 80); } else { yaw = Ang.Wrap(yaw + dy); pitch = Math.Clamp(pitch + dp, -89, -8); } } public void Zoom(double k) => dist = Math.Clamp(dist * k, 3, 140);
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } w && w.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { Zoom(((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? .88 : 1.14); AcceptEvent(); return; }
        if (e is InputEventMouseButton b) { AcceptEvent(); if (b.Pressed) { GrabFocus(); from = b.Position; moved = false; if (b.ButtonIndex == MouseButton.Right) drag = b.ShiftPressed ? 3 : 2; else if (b.ButtonIndex == MouseButton.Middle) drag = 3; else if (b.ButtonIndex == MouseButton.Left && !Listener && Playing == null) Down(b); else if (b.ButtonIndex == MouseButton.Left) drag = 2; } else { if (drag >= 10 && moved) { if (Doc.Walls.Count > 0) Reload(); Doc.Commit(); Changed?.Invoke(); } drag = 0; } return; }
        if (e is InputEventMouseMotion m) { if (drag == 2) Orbit(m.Relative.X * .3, m.Relative.Y * (Listener ? -.3 : -.3)); else if (drag == 3) { var r = Ang.Dir(yaw + 90, 0); var f = Ang.Dir(yaw, 0); double s = dist / 900; focus += r * (-m.Relative.X * s) + f * (m.Relative.Y * s); } else if (drag >= 10) Move(m); return; }
        if (e is InputEventKey { Pressed: true } k) { if (k.Keycode == Key.F) { Centre(); AcceptEvent(); return; } var d = k.Keycode switch { Key.Left => Ang.Dir(yaw - 90, 0), Key.Right => Ang.Dir(yaw + 90, 0), Key.Up => Ang.Dir(yaw, 0), Key.Down => Ang.Dir(yaw + 180, 0), Key.Pageup => Vec3.Up, Key.Pagedown => Vec3.Up * -1, _ => default }; if (d.Length < .5 || Doc.Chosen == 0 && !Doc.You) return; if (Math.Abs(d.X) > Math.Abs(d.Z)) d = new(Math.Sign(d.X), d.Y, 0); else d = new(0, d.Y, Math.Sign(d.Z)); double g = Doc.Grid > 0 ? Doc.Grid : .1; Start(); Shift(d * g, false); Doc.Commit("nudge"); if (Doc.Walls.Count > 0) Reload(); Changed?.Invoke(); AcceptEvent(); }
    }
    void Start() { was = Doc.Picked.Select(i => (i, i.Points.Select(p => (double[])p.Clone()).ToList())).ToList(); wasW = Doc.PickedWalls.Select(p => (p, (double[])p.At.Clone())).ToList(); if (Doc.You) was1 = (double[])Doc.S.Stand.Clone(); }
    void Down(InputEventMouseButton b)
    {
        var l = L(1); float Near(Vec3 p) => l.P(p) is { } q ? q.DistanceTo(b.Position) : 1e9f; var arrow = Ear + Ang.Dir(Doc.S.Yaw, 0) * 2.2; if (Near(arrow) < 13) { Doc.Pick(null); Doc.You = true; drag = 13; Start(); Picked?.Invoke(); return; }
        var h = Handles().Select(x => (x, D: Math.Min(Near(x.P), Near(x.P + Vec3.Up * .9)))).Where(x => x.D < 18).OrderBy(x => x.D).ToList(); if (h.Count > 0) { var (id, pt, p) = h[0].x; bool had = Doc.Sel.Contains(id); if (b.ShiftPressed || b.CtrlPressed) Doc.Pick(id, true, pt); else if (!had || Doc.Chosen == 1) Doc.Pick(id, false, pt); else Doc.Point = pt; lift = b.AltPressed; grab = p; drag = 10; Start(); Picked?.Invoke(); return; }
        if (Math.Min(Near(Ear), Near(Vec3.Of(Doc.S.Stand))) < 20) { Doc.Pick(null); Doc.You = true; grab = Vec3.Of(Doc.S.Stand); drag = 11; Start(); Picked?.Invoke(); return; }
        var ex = Doc.S.Room.Extra; if (ex != null) { int best = -1; float bd = 22; for (int i = 0; i < ex.Count; i++) { float d = Near(Mid(ex[i])); if (d < bd) { bd = d; best = i; } } if (best >= 0) { if (b.ShiftPressed || b.CtrlPressed) Doc.PickWall(best, true); else if (!Doc.Walls.Contains(best) || Doc.Chosen == 1) Doc.PickWall(best); else Doc.Lead(best); lift = b.AltPressed; grab = Vec3.Of(ex[best].At); drag = 12; Start(); Picked?.Invoke(); return; } } Doc.Pick(null); Picked?.Invoke(); drag = 2;
    }
    public static Vec3 Mid(PropDef p) => Vec3.Of(p.At) + Vec3.Up * p.S[1] * .5;
    void Move(InputEventMouseMotion m)
    {
        if (!moved && m.Position.DistanceTo(from) < 4) return; moved = true; if (drag == 13) { if (Plane(m.Position, Ear.Y) is { } q) { double a = Ang.YawOf(q - Ear); Doc.S.Yaw = m.CtrlPressed ? Math.Round(a, 1) : Math.Round(a / 5) * 5; } marks.QueueRedraw(); Changed?.Invoke(); return; }
        if (lift || m.AltPressed) { double up = (from.Y - m.Position.Y) * dist / 700; Shift(Vec3.Up * up, true); } else if (Plane(m.Position, grab.Y) is { } p && Plane(from, grab.Y) is { } f) Shift(p - f, true); Changed?.Invoke();
    }
    /// <summary>Moves what is selected from where it was. The dragged place lands on the grid and the rest keep their distance to it.</summary>
    void Shift(Vec3 d, bool snap)
    {
        double S(double v, double o) => snap ? Doc.Snap(o + v) - o : v; if (Doc.You) { for (int i = 0; i < 3; i++) Doc.S.Stand[i] = Lim(was1[i] + S(i == 0 ? d.X : i == 1 ? d.Y : d.Z, was1[i])); return; }
        if (was.Count + wasW.Count == 0) return; bool one = was.Count == 1 && wasW.Count == 0 && Doc.Point >= 0 && Doc.Point < was[0].P.Count; var g = drag is 10 or 12 && !one ? grab : was.Count > 0 ? Vec3.Of(was[0].P[Math.Clamp(Doc.Point, 0, was[0].P.Count - 1)]) : Vec3.Of(wasW[0].At); d = new(S(d.X, g.X), S(d.Y, g.Y), S(d.Z, g.Z)); foreach (var (i, p) in was) for (int k = 0; k < p.Count; k++) if (!one || k == Doc.Point) i.Points[k] = new[] { Lim(p[k][0] + d.X), Lim(p[k][1] + d.Y), Lim(p[k][2] + d.Z) }; foreach (var (p, a) in wasW) { p.At[0] = Lim(a[0] + d.X); p.At[1] = Lim(a[1] + d.Y); p.At[2] = Lim(a[2] + d.Z); }
    }
    static double Lim(double v) => Math.Clamp(Math.Round(v, 3), -200, 200);
    partial class Marks : Control
    {
        readonly SceneView w; public Marks(SceneView v) { w = v; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            if (w.box.Image.Size.X < 2) return; var g = new Pen(this); float k = g.K; var l = w.L(k); var doc = w.Doc; if (w.Playing is { } t) { if (!w.Listener) foreach (var e in t.Emits) ReplayPane.Route(g, l, e, Math.Max(0, w.Now), e.Main ? Reveal.Source : Reveal.Other); return; }
            void Seg(Vec3 a, Vec3 b, Color c, float wd) { if (l.P(a) is { } p && l.P(b) is { } q) g.Line(p, q, c, wd); }
            foreach (var i in doc.S.Items) { bool on = doc.Sel.Contains(i.Id); var c = i.Answer || i.Kind == "target" ? Reveal.Source : Reveal.Other; if (on) c = Look.Text; if (!i.Anywhere) for (int n = 1; n < i.Points.Count; n++) Seg(Vec3.Of(i.Points[n - 1]) + Vec3.Up * .05, Vec3.Of(i.Points[n]) + Vec3.Up * .05, c, on ? 3 : 2); for (int n = 0; n < i.Points.Count; n++) { var p = Vec3.Of(i.Points[n]); if (l.P(p) is not { } q) continue; g.Ring(q, on && n == doc.Point ? 11 : 7, c, on ? 3 : 2); if (i.Kind is "sound" or "bed" && on) { double fl = w.env.Rooms.Length > 0 ? w.env.Rooms[w.env.RoomAt(p)].Lo.Y : 0; Seg(p, new(p.X, fl, p.Z), new(c, .5f), 1.5f); } if (n == 0) g.Tag(q + new Vector2(0, 30 * k), i.Name == "" ? "Unnamed" : i.Name, 14, c); else if (on) g.Tag(q + new Vector2(0, 28 * k), (n + 1).ToString(), 13, c); } }
            var ex = doc.S.Room.Extra; if (ex != null) for (int i = 0; i < ex.Count; i++) { var m = Mid(ex[i]); var h = new Vec3(ex[i].S[0] / 2, ex[i].S[1] / 2, ex[i].S[2] / 2); var col = doc.Walls.Contains(i) ? Look.Text : new Color(wallCol, .8f); foreach (var a in new[] { -1, 1 }) foreach (var b in new[] { -1, 1 }) { Seg(m + new Vec3(-h.X, a * h.Y, b * h.Z), m + new Vec3(h.X, a * h.Y, b * h.Z), col, i == doc.Wall ? 3.6f : doc.Walls.Contains(i) ? 2.4f : 1.3f); Seg(m + new Vec3(a * h.X, -h.Y, b * h.Z), m + new Vec3(a * h.X, h.Y, b * h.Z), col, i == doc.Wall ? 3.6f : doc.Walls.Contains(i) ? 2.4f : 1.3f); Seg(m + new Vec3(a * h.X, b * h.Y, -h.Z), m + new Vec3(a * h.X, b * h.Y, h.Z), col, i == doc.Wall ? 3.6f : doc.Walls.Contains(i) ? 2.4f : 1.3f); } if (l.P(m) is { } q) g.Dot(q, 5, col); }
            if (!w.Listener) { var e = w.Ear; if (l.P(e) is { } a && l.P(e + Ang.Dir(doc.S.Yaw, 0) * 2.2) is { } b) { var c = doc.You ? Look.Text : new Color("8FD3E8"); g.Line(a, b, c, 2.5f); g.Dot(b, 6, c); g.Tag(a + new Vector2(0, 40 * k), "You", 14, c); } } if (w.HasFocus()) g.Frame(new(Vector2.Zero, w.Size * k), Look.Text, 2);
        }
    }
}

/// <summary>What sounds when. Blocks can be dragged to move them and pulled at the right end to change how long they last.</summary>
public partial class SceneTimeline : Control
{
    public SceneDoc Doc; public Action? Changed, Picked; public Action<double>? From; public double Now = -1; const float L = 170, Row = 34, Top = 28; string? id; bool size; float x0; double a0; readonly Dictionary<string, double> was = new(); bool moved;
    public SceneTimeline(SceneDoc d) { Doc = d; FocusMode = FocusModeEnum.All; Fit(); } public void Fit() { CustomMinimumSize = new(0, Top + Math.Max(3, Doc.S.Items.Count) * Row + 6); QueueRedraw(); }
    double Span => Math.Max(4, Math.Ceiling(Doc.S.Length + 1)); float X(double t) => L + (Size.X - L - 14) * (float)(t / Span); double T(float x) => (x - L) / (Size.X - L - 14) * Span; static bool Long(SceneItem i) => i.Kind is "bed" or "target" || Sounds.Find(i.Sound) is { Loop: true } && i.Kind == "sound";
    static double End(SceneItem i) => Long(i) ? i.At + i.Len : AudioScene.End(i);
    public override void _Draw()
    {
        var f = Look.Font(450); DrawRect(new(L, 0, Size.X - L, Size.Y), Look.Ink); double st = Span > 24 ? 5 : Span > 12 ? 2 : 1; for (double t = 0; t <= Span; t += st) { DrawLine(new(X(t), Top - 6), new(X(t), Size.Y), new(Look.Line, .6f), 1); DrawString(f, new(X(t) + 4, 17), $"{t:0} s", HorizontalAlignment.Left, -1, 14, Look.Muted); }
        for (int r = 0; r < Doc.S.Items.Count; r++) { var i = Doc.S.Items[r]; float y = Top + r * Row; bool on = Doc.Sel.Contains(i.Id); if (on) DrawRect(new(0, y, Size.X, Row - 2), new(Look.Raised, .8f)); DrawString(f, new(8, y + 22), i.Name == "" ? "Unnamed" : i.Name, HorizontalAlignment.Left, L - 34, 15, on ? Look.Text : Look.Muted); if (i.Group != "") DrawLine(new(L - 13, y + 3), new(L - 13, y + 29), Look.Text, 3); var c = i.Answer || i.Kind == "target" ? Reveal.Source : Reveal.Other; float a = X(i.At), b = X(End(i)); DrawRect(new(a, y + 6, Math.Max(6, b - a), Row - 14), new(c, on ? .55f : .3f)); if (on) DrawRect(new(a, y + 6, Math.Max(6, b - a), Row - 14), Look.Text, false, 1.5f); if (i.Kind == "sound" && !Long(i)) for (int k = 0; k < i.Repeat; k++) DrawRect(new(X(i.At + k * i.Every) - 1, y + 6, 3, Row - 14), c); if (i.Jitter > 0) DrawDashedLine(new(b, y + Row / 2 - 1), new(X(End(i) + i.Jitter), y + Row / 2 - 1), c, 2, 5); if (i.Chance < 1) DrawString(f, new(a + 6, y + 21), $"{i.Chance * 100:0}%", HorizontalAlignment.Left, -1, 13, Look.Text); }
        if (Now >= 0) DrawRect(new(X(Now) - 1, 0, 3, Size.Y), Look.Accent); if (HasFocus()) DrawRect(new(Vector2.Zero, Size), Look.Text, false, 2);
    }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { AcceptEvent(); if (!b.Pressed) { if (id != null && moved) { Doc.Commit(); Changed?.Invoke(); } id = null; return; } GrabFocus(); if (b.Position.Y < Top) { From?.Invoke(Math.Clamp(T(b.Position.X), 0, Span)); return; } int r = (int)((b.Position.Y - Top) / Row); if (r < 0 || r >= Doc.S.Items.Count) { Doc.Pick(null); Picked?.Invoke(); return; } var i = Doc.S.Items[r]; bool add = b.ShiftPressed || b.CtrlPressed; if (add || !Doc.Sel.Contains(i.Id)) Doc.Pick(i.Id, add); else { Doc.Wall = -1; Doc.You = false; } Picked?.Invoke(); if (b.Position.X < L || b.Position.X < X(i.At) - 6 || b.Position.X > X(End(i)) + 8) return; id = i.Id; size = Math.Abs(b.Position.X - X(End(i))) < 8 && (Long(i) || i.Kind == "sound" && i.Repeat > 1); x0 = b.Position.X; a0 = End(i); moved = false; was.Clear(); foreach (var p in Doc.Picked) was[p.Id] = p.At; }
        else if (e is InputEventMouseMotion m)
        {
            if (id == null) { int r = (int)((m.Position.Y - Top) / Row); var h = r >= 0 && r < Doc.S.Items.Count ? Doc.S.Items[r] : null; MouseDefaultCursorShape = h != null && Math.Abs(m.Position.X - X(End(h))) < 8 && (Long(h) || h.Kind == "sound" && h.Repeat > 1) ? CursorShape.Hsize : h != null && m.Position.X > X(h.At) && m.Position.X < X(End(h)) ? CursorShape.Move : CursorShape.Arrow; return; }
            if (!moved && Math.Abs(m.Position.X - x0) < 4) return; moved = true; double dt = T(m.Position.X) - T(x0); var it = Doc.S.Items.Find(i => i.Id == id); if (it == null) return; if (size) { double end = Math.Max(it.At + .1, SceneDoc.SnapT(a0 + dt)); if (Long(it)) it.Len = Math.Clamp(Math.Round(end - it.At, 3), .1, 60); else it.Every = Math.Clamp(Math.Round((end - .4 - it.At) / (it.Repeat - 1), 3), .05, 30); } else { double lead = SceneDoc.SnapT(was[it.Id] + dt) - was[it.Id]; lead = Math.Max(lead, -was.Values.Min()); foreach (var p in Doc.Picked) if (was.TryGetValue(p.Id, out var o)) p.At = Math.Clamp(Math.Round(o + lead, 3), 0, 60); } QueueRedraw(); Changed?.Invoke();
        }
        else if (e is InputEventKey { Pressed: true } k && Doc.S.Items.Count > 0) { int at = Doc.S.Items.FindIndex(i => Doc.Sel.Contains(i.Id)); if (k.Keycode is Key.Up or Key.Down) { int n = Math.Clamp(at + (k.Keycode == Key.Up ? -1 : 1), 0, Doc.S.Items.Count - 1); if (n == at) return; Doc.Pick(Doc.S.Items[n].Id); Picked?.Invoke(); AcceptEvent(); } else if (k.Keycode is Key.Left or Key.Right && at >= 0) { double d = (k.Keycode == Key.Left ? -1 : 1) * (k.ShiftPressed ? .5 : .05); if (d < 0) d = Math.Max(d, -Doc.Picked.Min(i => i.At)); foreach (var i in Doc.Picked) i.At = Math.Clamp(Math.Round(i.At + d, 3), 0, 60); Doc.Commit("time"); Changed?.Invoke(); AcceptEvent(); } }
    }
    public override void _Notification(int w) { if (w == NotificationFocusEnter || w == NotificationFocusExit) QueueRedraw(); }
}
