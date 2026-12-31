using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>A building that can be turned round and clicked. A click gives the exact point on its surface.</summary>
public partial class EnvOrbit : RoomBox
{
    EnvInst e; public double Yaw = 30, Pitch = -45, Dist = 30; public Vec3 Focus; public Action<Vec3>? Clicked; public readonly List<Vec3> Dots = new(); public bool See = true; bool drag, moved; int button; Vector2 from; readonly Over over; const double Fv = 45;
    public EnvOrbit(EnvInst e) { this.e = e; MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.All; MouseDefaultCursorShape = CursorShape.Move; over = new(this); over.SetAnchorsPreset(LayoutPreset.FullRect); Whole(); }
    public override void _Ready() { View.Load(e); AddChild(over); }
    public void Show(EnvInst x) { e = x; View.Load(x); over.QueueRedraw(); } public void Whole() { var r = e.D.Rooms; double x0 = r.Min(q => q.Box[0]), x1 = r.Max(q => q.Box[3]), z0 = r.Min(q => q.Box[2]), z1 = r.Max(q => q.Box[5]); Focus = new((x0 + x1) / 2, r.Min(q => q.Box[1]) + 1, (z0 + z1) / 2); Dist = Math.Max(4, Math.Max(x1 - x0, z1 - z0) * 1.2 + 4); }
    Vec3 Cam => Focus - Ang.Dir(Yaw, Pitch) * Dist; double Fh => 2 * Math.Atan(Math.Tan(Fv / 2 * Ang.D2R) * Image.Size.X / Math.Max(1, Image.Size.Y)) * Ang.R2D; Lens L(float k) => new(Cam, Yaw, Pitch, Fh, Fv, 1, Image, k);
    public override void _Process(double d) { base._Process(d); View.Open(See, 1000); View.Look3(Cam, Yaw, Pitch, Fv); over.QueueRedraw(); }
    Vec3? Hit(Vector2 m) { var l = L(1); var b = Arcminute.Core.Basis.Euler(l.Yaw, l.Pitch); var d = (b.F + b.R * ((m.X - l.Mid.X) / l.Half.X * l.TanH) + b.U * (-(m.Y - l.Mid.Y) / l.Half.Y * l.TanV)).Normalised; double t = e.Cast(l.Eye, d, 900); return t < 899 ? l.Eye + d * t : null; }
    public override void _GuiInput(InputEvent ev)
    {
        if (ev is InputEventMouseButton b) { if (b.Pressed && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { Dist = Math.Clamp(Dist * (b.ButtonIndex == MouseButton.WheelUp ? .88 : 1.14), 1, 900); AcceptEvent(); return; } if (b.Pressed) { GrabFocus(); drag = true; moved = false; from = b.Position; button = (int)b.ButtonIndex; } else { if (drag && !moved && button == 1 && Hit(b.Position) is { } p) Clicked?.Invoke(p); drag = false; } AcceptEvent(); }
        else if (ev is InputEventMouseMotion m && drag) { if (!moved && m.Position.DistanceTo(from) < 4) return; moved = true; if (button == 1) { Yaw = Ang.Wrap(Yaw + m.Relative.X * .3); Pitch = Math.Clamp(Pitch - m.Relative.Y * .3, -89, 30); } else { double s = Dist / 900; Focus += Ang.Dir(Yaw + 90, 0) * (-m.Relative.X * s) + Ang.Dir(Yaw, 0) * (m.Relative.Y * s); } AcceptEvent(); }
        else if (ev is InputEventKey { Pressed: true } k) { switch (k.Keycode) { case Key.Left: Yaw = Ang.Wrap(Yaw - 6); break; case Key.Right: Yaw = Ang.Wrap(Yaw + 6); break; case Key.Up: Pitch = Math.Clamp(Pitch + 5, -89, 30); break; case Key.Down: Pitch = Math.Clamp(Pitch - 5, -89, 30); break; case Key.Equal or Key.KpAdd: Dist = Math.Max(1, Dist * .85); break; case Key.Minus or Key.KpSubtract: Dist = Math.Min(900, Dist * 1.18); break; default: return; } AcceptEvent(); }
    }
    partial class Over : Control { readonly EnvOrbit w; public Over(EnvOrbit o) { w = o; MouseFilter = MouseFilterEnum.Ignore; } public override void _Draw() { var g = new Pen(this); var l = w.L(g.K); Vector2? a = null; foreach (var p in w.Dots) { var q = l.P(p); if (q is { } b) { if (a is { } z) g.Line(z, b, Look.Text, 2.5f); g.Dot(b, 5, Look.Accent); } a = q; } } }
}

/// <summary>Brings in a model, chooses its unit and which way is up, and later sets its scale from dimensions the player knows.</summary>
public partial class ImportScreen : Control
{
    Model? raw; readonly string file = ""; string name = ""; readonly string id = ""; bool turned; int unit; double custom = 1; OwnMap? map; VBoxContainer side = null!; EnvOrbit? view; EnvMap? plan; Control host = null!; Label state = null!;
    ImportScreen(Model m, string f) { raw = m; file = f; name = Path.GetFileNameWithoutExtension(f); if (name.Length > 50) name = name[..50]; unit = Path.GetExtension(f).ToLowerInvariant() == ".obj" ? -1 : 0; } public ImportScreen(string id) { this.id = id; }
    /// <summary>Reads a file away from the interface and then opens the import page.</summary>
    public static void Read(string f) { var from = App.Current; App.Toast("Reading the model."); App.Later(() => ModelFile.Load(f), t => { if (App.Current != from) { App.Toast("The model was not opened because you went to another page. Choose the file again under Import."); return; } if (t.IsCompletedSuccessfully) App.Go(new ImportScreen(t.Result, f)); else App.Toast(t.Exception?.InnerException is InvalidDataException or IOException or UnauthorizedAccessException ? t.Exception.InnerException.Message : "This model could not be read."); }); }
    static void Leave(string to) { if (to == "") Links.Open("maphub/import"); else Links.Open("env/" + to); }
    public override void _Ready()
    {
        side = Ui.Col(14); state = Ui.Text("", Ui.T.Body, Look.Muted, true, 420); host = new Control { ClipContents = true }.Grow(true); if (id != "") try { map = MapFiles.Get(id); name = map.Env.Name; } catch (Exception e) when (e is InvalidDataException or IOException) { App.Toast(e.Message); Leave(""); return; }
        var top = Ui.Row(16, Ui.Text(id == "" ? "Import a model" : "Set the scale", Ui.T.Title).Grow(), Ui.Button("Cancel", () => Leave(id), "Outline")); var right = Ui.Scroll(Ui.Pad(side, 0, 0, 20, 30)); right.CustomMinimumSize = new(Ui.W(500), 0); right.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; var p = Ui.Pad(Ui.Col(16, top, Ui.Row(26, host, right).Grow(true)).Grow(true), 60, 30, 40, 26); p.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(p); if (raw != null) New_(); else Measure_();
    }
    double Per => unit < 0 ? 1 : ModelFile_Unit.Id == "custom" ? custom : ModelFile_Unit.Metres; (string Id, string Name, double Metres) ModelFile_Unit => ScaleRule.Units[Math.Max(0, unit)];

    // ---- A new model ----
    void New_()
    {
        side.Clear(); state = Ui.Text("", Ui.T.Body, Look.Muted, true, 420); var m = turned ? ModelFile.Upright(raw!) : raw!; var go = Ui.Button("Import", Go, "Primary"); go.Disabled = true; var size = Ui.Text("", Ui.T.Strong, null, true, 440); var man = Ui.Text("", Ui.T.Body, Look.Muted, true, 440); void Size_() { if (unit < 0) { size.Text = "Choose the unit the model was made in."; man.Text = $"The file says {m.Size.X:0.##} wide, {m.Size.Y:0.##} high and {m.Size.Z:0.##} deep, without naming a unit."; go.Disabled = true; Preview(null); return; } var s = m.Size * Per; size.Text = $"{s.X:0.00} m wide, {s.Y:0.00} m high, {s.Z:0.00} m deep"; man.Text = s.Y < 1.8 ? "Lower than a standing person. Check the unit and which way is up." : s.X > 500 || s.Z > 500 ? "Very large for a map. Check the unit." : $"A standing person is 1.8 m tall, about {1.8 / Math.Max(.01, s.Y):0%} of the height of this model."; int mine = ++turn; go.Disabled = true; var (nm, un, per_, src) = (Name_(), ScaleRule.Units[unit].Id, Per, Path.GetFileName(file)); App.Later(() => OwnMap.From(m, nm, un, per_, src), t => { if (mine != turn || !IsInsideTree()) { if (t.IsCompletedSuccessfully) EnvLibrary.Forget(t.Result.Item1.Env.Id); return; } Drop(); if (!t.IsCompletedSuccessfully) { man.Text = t.Exception?.InnerException is InvalidDataException x ? x.Message : "This model could not be prepared."; Preview(null); return; } var (o, mesh) = t.Result; map = o; EnvLibrary.AddMesh(o.Env.Id, mesh); Preview(new EnvInst(o.Env, null, false, false)); go.Disabled = false; }); }
        var line = new LineEdit { Text = name, MaxLength = 60, CustomMinimumSize = new(Ui.W(320), 0) }; line.TextChanged += t => name = t; var per = Ui.Number(custom, .000001, 10000, v => { custom = v; Size_(); }, "m", 130); per.Visible = unit == 5; var names = ScaleRule.Units.Select(u => u.Name).ToList(); if (unit < 0) names.Insert(0, "Choose a unit"); int off = unit < 0 ? 1 : 0;
        side.Add(Ui.Text(Path.GetFileName(file), Ui.T.Head, null, true, 440), Ui.Text($"{m.Count:n0} triangles, {(m.Materials.Count == 1 ? "1 material" : $"{m.Materials.Count} materials")}", Ui.T.Body, Look.Muted), Ui.Field("Name", line, null, 120), Ui.Field("Unit", Ui.Choice(names, unit + off, i => { if (i - off < 0) return; unit = i - off; New_(); }, 220), "What one step in the file means", 120), Ui.Field("One unit is", per, null, 120), Ui.Toggle("The model lies on its side", turned, v => { turned = v; New_(); }), Ui.Rule(), size, man);
        foreach (var n in m.Notes.Take(4)) side.Add(Ui.Text(n, Ui.T.Body, Look.Muted, true, 440)); side.Add(Ui.Rule(), Ui.Text("The scale stays marked as unverified until you check it against dimensions you know. You can do that right after importing. Only import models you made or are allowed to use.", Ui.T.Body, Look.Muted, true, 440), go, state); side.GetChild<Control>(4).Visible = unit == 5; Size_();
    }
    string Name_() => name.Trim() == "" ? "Imported map" : name.Trim();
    void Preview(EnvInst? e) { host.Clear(); view = null; if (e == null) return; view = new(e); view.SetAnchorsPreset(LayoutPreset.FullRect); host.AddChild(view); }
    int turn; bool stored;
    /// <summary>Lets go of the copy made for the preview. Every change of unit makes a new one.</summary>
    void Drop() { if (id == "" && map != null && !stored) { EnvLibrary.Forget(map.Env.Id); map = null; } } public override void _ExitTree() { turn++; Drop(); }
    void Go() { map!.Env.Name = Name_(); try { MapFiles.Save(map); stored = true; App.Toast("Imported. Check its scale next."); App.Go(new ImportScreen(map.Env.Id)); } catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { state.Text = e.Message; } }

    // ---- Scale ----
    readonly List<Vec3> pts = new(); bool above;
    void Measure_()
    {
        side.Clear(); state = Ui.Text("", Ui.T.Body, Look.Muted, true, 420); var o = map!; var e = EnvInst.Get(o.Env.Id); var got = Ui.Text("", Ui.T.Strong, null, true, 440); double known = 0; int u = 0; string what = ""; Button set = null!, add = null!; var s = o.Env.Map!.Scale; host.Clear(); view = null; plan = null; if (above) { plan = new EnvMap { Measuring = true }; plan.SetAnchorsPreset(LayoutPreset.FullRect); plan.Show(e); plan.Ruler.AddRange(pts); plan.Changed += () => { if (plan.Ruler.Count == 0 && pts.Count == 0) return; pts.Clear(); pts.AddRange(plan.Ruler); Say(); }; var c = plan.WithTools(); c.SetAnchorsPreset(LayoutPreset.FullRect); host.AddChild(c); } else { view = new(e) { See = false }; view.SetAnchorsPreset(LayoutPreset.FullRect); view.Dots.AddRange(pts); view.Clicked = p => { if (pts.Count >= 2) pts.Clear(); pts.Add(p); view.Dots.Clear(); view.Dots.AddRange(pts); Say(); }; host.AddChild(view); }
         void Say() { double l = pts.Count == 2 ? (pts[0] - pts[1]).Length : 0; got.Text = pts.Count == 2 ? $"{l:0.000} m between the two points now" : pts.Count == 1 ? "Click the second point." : "Click two points you know the distance between, such as the two sides of a doorway."; set.Disabled = add.Disabled = l < .02 || known <= 0; } var line = new LineEdit { PlaceholderText = "Doorway width", MaxLength = 60, CustomMinimumSize = new(Ui.W(300), 0) }; line.TextChanged += t => what = t; var units = ScaleRule.Units.Where(x => x.Id != "custom").ToArray();
        MeasureDef Def() => new() { What = what.Trim() == "" ? $"Measurement {s.Checks.Count + 1}" : what.Trim(), A = new[] { pts[0].X, pts[0].Y, pts[0].Z }, B = new[] { pts[1].X, pts[1].Y, pts[1].Z }, Known = known * units[u].Metres };
        set = Ui.Button("Set the scale from this", () => { var c = Def(); double f = c.Known / ScaleRule.Measured(c); if (Keep(n => { n.Env.Map!.Scale.Checks.Add(c); n.Rescale(f); })) { RoamKit.Rescale(o.Env.Id, f); int bad = MapFiles.Rescaled(o.Env.Id, f); if (bad > 0) App.Toast($"{(bad == 1 ? "One of your exercises" : $"{bad} of your exercises")} on this map could not follow the new scale. Make them again."); } }, "Primary"); add = Ui.Button("Only compare", () => { var c = Def(); Keep(n => n.Env.Map!.Scale.Checks.Add(c)); }, "Outline", "Keeps the size of the map and records how far it is from this dimension");
        // Changes a fresh copy, so a map that cannot be saved is still the old one here.
        bool Keep(Action<OwnMap> change) { try { var n = MapFiles.Get(o.Env.Id); change(n); MapFiles.Save(n); pts.Clear(); map = MapFiles.Get(o.Env.Id); Measure_(); return true; } catch (Exception x) when (x is InvalidDataException or IOException or UnauthorizedAccessException) { state.Text = x.Message; return false; } }
        side.Add(Ui.Text(o.Env.Name, Ui.T.Head, null, true, 440), Ui.Text(ScaleRule.Name(ScaleRule.Status(s)), Ui.T.Strong), Ui.Text(ScaleRule.Says(s), Ui.T.Body, Look.Muted, true, 440), Ui.Rule(), Ui.Row(8, Tab_("In 3D", !above, () => { above = false; Measure_(); }), Tab_("From above", above, () => { above = true; Measure_(); })), got, Ui.Field("What it is", line, null, 130), Ui.Field("Real length", Ui.Row(8, Ui.Number(null, .0001, 100000, v => { known = v; Say(); }, "", 120), Ui.Choice(units.Select(x => x.Name).ToList(), 0, i => { u = i; Say(); }, 170)), null, 130), Ui.Flow(10, set, add), state);
        if (s.Checks.Count > 0) { side.Add(Ui.Rule(), Ui.Text("Known dimensions", Ui.T.Head)); foreach (var (c, at) in s.Checks.Select((c, i) => (c, i))) { int q = at; side.Add(Ui.Row(12, Ui.Col(0, Ui.Text(c.What, Ui.T.Strong).Trim(), Ui.Text($"{ScaleRule.Measured(c):0.000} m here, {c.Known:0.000} m known, {ScaleRule.Off(c):+0.0%;-0.0%;0.0%}", Ui.T.Body, Look.Muted)).Grow(), Ui.Button("Remove", () => Keep(n => n.Env.Map!.Scale.Checks.RemoveAt(q)), "Quiet"))); } }
        side.Add(Ui.Rule(), Ui.Text("Three known dimensions in more than one direction, all within 1%, make the scale verified. Measuring in 3D also checks heights.", Ui.T.Body, Look.Muted, true, 440), Ui.Flow(10, Ui.Button("Open the map", () => Leave(o.Env.Id), "Outline"), Ui.Button("Edit the map", () => App.Go(new MapEditor(o.Env.Id)), "Outline"))); Say();
    }
    static Button Tab_(string s, bool on, Action f) { var b = Ui.Button(s, f, "Tab"); b.ToggleMode = true; b.ButtonPressed = on; return b; }
}
