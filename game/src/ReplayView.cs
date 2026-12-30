using Arcminute.Core;
using Godot;
using CB = Arcminute.Core.Basis;

namespace Arcminute.Game;

/// <summary>Marks drawn over a replay: where the crosshair has been, where shots went, and where targets are behind cover.</summary>
public partial class ReplayMarks : Control
{
    public Playback P = null!; public Playback? Ghost; public RangeBox Box = null!; public double T; public bool Trail = true, Shots = true, Outline; float k = 1; Vector2 mid, half; Playback.Sample v; double zoom = 1;
    public ReplayMarks() { MouseFilter = MouseFilterEnum.Ignore; }
    Vector2? Pro(double yaw, double pitch) => Dir(Ang.Dir(yaw, pitch)); Vector2? Dir(Vec3 d) { var l = CB.Euler(v.Yaw, v.Pitch).ToLocal(d); if (l.Z < 0.05) return null; var a = P.R.Aim; return new((float)(mid.X + l.X / l.Z / (Math.Tan(a.HFov / 2 * Ang.D2R) / zoom) * half.X), (float)(mid.Y - l.Y / l.Z / (Math.Tan(a.VFov / 2 * Ang.D2R) / zoom) * half.Y)); }
    public override void _Draw()
    {
        k = Math.Max(0.5f, GetViewport().GetFinalTransform().Scale.X); DrawSetTransform(Vector2.Zero, 0, Vector2.One / k); var img = Box.Image; mid = ((img.Position + img.Size / 2) * k).Round(); half = img.Size * k / 2; v = P.At(T); if (v.Opp < 0 || v.Opp >= P.S.Opps.Length) return; var w = P.S.Def.Weapons[Math.Min(v.Weapon, P.S.Def.Weapons.Count - 1)]; zoom = 1 + (w.Zoom - 1) * v.Ads;
        if (Outline && v.Phase == (byte)Phase.Live) { var o = P.S.Opps[v.Opp]; for (int i = 0; i < o.Targets.Length; i++) { var q = P.TargetAt(v.Opp, i, T, v.T0); if (!q.Alive) continue; var d = q.Pos - v.Eye; if (Dir(d) is not { } c) continue; float r = (float)(Math.Atan(Math.Max(o.Targets[i].A, o.Targets[i].B + (o.Targets[i].Shape == Shape.Pill ? o.Targets[i].A : 0)) / d.Length) * Ang.R2D / (P.R.Aim.VFov / 2) * half.Y * zoom) + 6 * k; DrawArc(c, r, 0, MathF.Tau, 40, Look.Text, 2 * k, true); } }
        if (Trail) { Vector2? last = null; const int n = 90; for (int i = 0; i <= n; i++) { double t = T - 0.72 * (1 - i / (double)n); if (t < 0) continue; var s = P.At(t); if (s.Opp != v.Opp) { last = null; continue; } var q = Pro(s.Yaw, s.Pitch); if (q is { } b && last is { } a && a.DistanceTo(b) < half.X) { var al = 0.15f + 0.85f * i / n; DrawLine(a, b, new(0, 0, 0, 0.4f * al), 5 * k); DrawLine(a, b, new(Look.Text, al), 2.4f * k, true); } last = q; } }
        if (Shots) foreach (var s in P.Shots) { if (s.Opp != v.Opp || s.T > T + 1e-6) continue; if (Pro(s.Yaw, s.Pitch) is not { } q) continue; float r = 7 * k; if (s.Valid) { DrawArc(q, r, 0, MathF.Tau, 24, new(0, 0, 0, 0.7f), 5 * k, true); DrawArc(q, r, 0, MathF.Tau, 24, Look.Text, 2.4f * k, true); } else { foreach (var e in new[] { new Vector2(1, 1), new Vector2(1, -1) }) { DrawLine(q - e * r, q + e * r, new(0, 0, 0, 0.7f), 5.5f * k); DrawLine(q - e * r, q + e * r, Look.Accent, 2.8f * k, true); } } }
        if (Ghost != null && Ghost.StartTimes.Count > v.Opp && v.Phase >= (byte)Phase.Live && double.IsFinite(Ghost.StartTimes[v.Opp])) { var g = Ghost.At(Ghost.StartTimes[v.Opp] + T - v.T0); if (g.Opp == v.Opp && Pro(g.Yaw, g.Pitch) is { } q) { DrawArc(q, 9 * k, 0, MathF.Tau, 28, new(0, 0, 0, 0.6f), 5 * k, true); DrawArc(q, 9 * k, 0, MathF.Tau, 28, new("9FD0FF"), 2.4f * k, true); } }
        Hud.Crosshair(this, mid, App.Store.Settings.Crosshair);
    }
}

/// <summary>Scrub bar with one segment per round and a tick per shot.</summary>
public partial class Timeline : Control
{
    readonly Playback p; public double T; public Action<double>? Seek; bool drag; public Timeline(Playback p) { this.p = p; CustomMinimumSize = new(0, 54); FocusMode = FocusModeEnum.All; }
    float X(double t) => (float)(t / p.Length * Size.X);
    public override void _Draw() { var f = Look.Font(480); DrawRect(new(0, 14, Size.X, 26), Look.Raised); foreach (var r in p.Results) { float a = X(r.Start), b = X(r.End); DrawRect(new(a, 14, Math.Max(2, b - a), 26), r.Invalid != null ? Look.Line : new Color(Look.Text, 0.14f + 0.5f * (float)r.Score)); } foreach (var s in p.Shots) DrawLine(new(X(s.T), s.Valid ? 20 : 8), new(X(s.T), s.Valid ? 34 : 46), s.Valid ? Look.Ink : Look.Accent, 2); DrawLine(new(X(T), 0), new(X(T), Size.Y), Look.Text, 3); if (HasFocus()) DrawRect(new(Vector2.Zero, Size), Look.Text, false, 2); _ = f; }
    public override void _GuiInput(InputEvent e) { int step = e.IsActionPressed("ui_right", true) ? 1 : e.IsActionPressed("ui_left", true) ? -1 : 0; if (step != 0) { Seek?.Invoke(Math.Clamp(T + step * 0.1, 0, p.Length)); AcceptEvent(); return; } if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { drag = b.Pressed; if (drag) To(b.Position.X); } else if (e is InputEventMouseMotion m && drag) To(m.Position.X); } void To(float x) => Seek?.Invoke(Math.Clamp(x / Size.X, 0, 1) * p.Length);
}

public partial class ReplayScreen : Control
{
    readonly Replay rep; readonly RunRecord? rec; readonly Action back; readonly int start; Playback p = null!; double t, speed = 0.25; bool playing = true; double stopAt = double.PositiveInfinity; readonly RangeBox box = new(); readonly ReplayMarks marks = new(); Timeline bar = null!; Label info = null!, clock = null!; Button play = null!, retry = null!; RangeBox? box2; ReplayMarks? marks2; Playback? other; readonly HBoxContainer views = Ui.Row(4); string? otherText;
    public ReplayScreen(Replay r, RunRecord? rec, int opp, Action back) { rep = r; this.rec = rec; this.back = back; start = opp; }
    public override void _Ready()
    {
        try { p = new Playback(rep); } catch (Exception e) when (e is InvalidDataException or ArgumentException or FormatException) { var c0 = Ui.Col(16, Ui.Text("This replay cannot be played", Ui.T.Title), Ui.Text(e.Message, Ui.T.Lead, Look.Muted, true, 800), Ui.Button("Back", back, "Primary")); AddChild(Ui.Pad(c0, 96, 80)); SetProcess(false); return; }
        views.SetAnchorsPreset(LayoutPreset.FullRect); views.OffsetBottom = -196; AddChild(views); View(box, marks, p); info = Ui.Text("", Ui.T.Lead); clock = Ui.Text("", Ui.T.Body, Look.Muted); bar = new Timeline(p) { Seek = x => { t = x; playing = false; Sync(); } }; bar.SizeFlagsHorizontal = SizeFlags.ExpandFill; play = Ui.Button("Pause", () => { playing = !playing; if (playing && t >= p.Length - 0.01) t = 0; stopAt = double.PositiveInfinity; Sync(); }, "").Min(96); retry = Ui.Button("Practise this miss", () => ResultsScreen.PractiseStatic(p, Opp, () => App.Go(new ReplayScreen(rep, rec, Opp, back), false)), "Primary");
        var speeds = new[] { 0.1, 0.25, 0.5, 1.0 }; var row = Ui.Flow(10, play, Ui.Button("Back one frame", () => StepBy(-1)), Ui.Button("Forward one frame", () => StepBy(1)), Ui.Choice(new[] { "Tenth speed", "Quarter speed", "Half speed", "Full speed" }, 1, i => speed = speeds[i], 170), Ui.Button("Previous round", () => Jump(-1)), Ui.Button("Next round", () => Jump(1)), Ui.Toggle("Trail", true, v => marks.Trail = v), Ui.Toggle("Shots", true, v => marks.Shots = v), Ui.Toggle("Outlines", false, v => marks.Outline = v)); var best = Best(out bool same); if (best != null) row.Add(same ? Ui.Toggle("Best run marker", false, v => { if (v) marks.Ghost ??= Try(best); else marks.Ghost = null; }) : null, Ui.Toggle("Side by side", false, v => Side(v ? best : null)));
        var leave = Ui.Button("Back", back, "Outline"); var foot = Ui.Panel(Ui.Col(8, Ui.Row(20, info.Trim(), clock, retry, leave), bar, row), Look.Ink, 16); foot.SetAnchorsPreset(LayoutPreset.BottomWide); foot.OffsetTop = -196; foot.GrowVertical = GrowDirection.Begin; foot.Resized += () => views.OffsetBottom = -foot.Size.Y; AddChild(foot); Link(); if (!p.Matches) App.Toast((p.Problem ?? "") + " It may not show exactly what happened."); if (start >= 0) Go(start, true); else t = 0; Sync();
    }
    /// <summary>The bar is one long control, so a D-pad needs to be told what sits above, below and beside it.</summary>
    void Link()
    {
        void To(Control a, Godot.Side s, Control b) => a.SetFocusNeighbor(s, a.GetPathTo(b)); var line = play.GetParent().GetChildren().OfType<Control>().Where(c => c.FocusMode != FocusModeEnum.None).ToList(); var up = retry.GetParent().GetChildren().OfType<BaseButton>().ToList();
        foreach (var c in line) To(c, Godot.Side.Top, bar); foreach (var c in up) To(c, Godot.Side.Bottom, bar); To(bar, Godot.Side.Top, retry); To(bar, Godot.Side.Bottom, play); for (int i = 1; i < line.Count; i++) { To(line[i - 1], Godot.Side.Right, line[i]); To(line[i], Godot.Side.Left, line[i - 1]); } for (int i = 1; i < up.Count; i++) { To(up[i - 1], Godot.Side.Right, up[i]); To(up[i], Godot.Side.Left, up[i - 1]); }
    }
    void View(RangeBox b, ReplayMarks m, Playback q) { b.SizeFlagsHorizontal = SizeFlags.ExpandFill; b.SizeFlagsVertical = SizeFlags.ExpandFill; b.Aspect = q.R.Aim.HFov > 0 ? Math.Tan(q.R.Aim.HFov / 2 * Ang.D2R) / Math.Tan(q.R.Aim.VFov / 2 * Ang.D2R) : 0; views.AddChild(b); b.View.Load(q.S); m.P = q; m.Box = b; m.SetAnchorsPreset(LayoutPreset.FullRect); b.AddChild(m); }
    int Opp => Math.Max(0, (int)p.At(t).Opp); Playback? Try(Replay r) { try { return new Playback(r); } catch (InvalidDataException e) { App.Toast(e.Message); return null; } }
    Replay? Best(out bool same) { same = false; if (rec == null) return null; var h = App.Store.History.Where(x => x.LikeKey == rec.LikeKey && x.HasReplay && x.Id != rec.Id).ToList(); var s = h.Where(x => x.Seed == rec.Seed).MaxBy(x => x.Summary.Score); same = s != null; var b = s ?? h.MaxBy(x => x.Summary.Score); if (b == null) return null; otherText = $"Your best other run, {b.Summary.Score:0}"; try { return App.Store.LoadReplay(b.Id); } catch (InvalidDataException) { return null; } }
    void Side(Replay? r) { if (box2 != null) { box2.QueueFree(); box2 = null; marks2 = null; other = null; } if (r == null || Try(r) is not { } q) return; other = q; box2 = new(); marks2 = new() { Outline = marks.Outline }; View(box2, marks2, q); var l = Ui.Text(otherText ?? "", Ui.T.Strong); l.Position = new(20, 16); box2.AddChild(l); }
    void Go(int opp, bool lead) { if (opp < 0 || opp >= p.Results.Count) return; var r = p.Results[opp]; t = Math.Max(0, r.Start - (lead ? 0.5 : 0.2)); stopAt = r.End + 0.25; playing = true; Sync(); } void Jump(int d) => Go(Math.Clamp(Opp + d, 0, p.Results.Count - 1), true); void StepBy(int n) { playing = false; t = Math.Clamp(t + n / 120.0, 0, p.Length); Sync(); }
    void Sync() { play.Text = playing ? "Pause" : "Play"; }
    public override void _Process(double d)
    {
        if (playing) { t += d * speed; if (t >= stopAt || t >= p.Length) { t = Math.Min(t, p.Length); playing = false; stopAt = double.PositiveInfinity; Sync(); } } box.View.Draw(p, t); marks.T = t; marks.QueueRedraw(); if (other != null && box2 != null) { double t2 = t; int o = Opp; if (o < other.StartTimes.Count && o < p.StartTimes.Count && double.IsFinite(p.StartTimes[o]) && double.IsFinite(other.StartTimes[o])) t2 = other.StartTimes[o] + t - p.StartTimes[o]; t2 = Math.Clamp(t2, 0, other.Length); box2.View.Draw(other, t2); marks2!.T = t2; marks2.QueueRedraw(); }
        bar.T = t; bar.QueueRedraw(); int i = Opp; clock.Text = $"{t:0.00} of {p.Length:0.0} s"; if (i < p.Results.Count) { var r = p.Results[i]; info.Text = info.TooltipText = $"Round {i + 1} of {p.Results.Count}. " + Coach.Explain(r, p.S.Def).Text; retry.Text = r.Success ? "Practise this round" : "Practise this miss"; }
    }
    public override void _UnhandledInput(InputEvent e) { if (e is not InputEventKey { Pressed: true } k) return; var vp = GetViewport(); if (k.Keycode == Key.Escape) { vp.SetInputAsHandled(); back(); return; } if (k.Keycode == Key.Space) { playing = !playing; Sync(); } else if (k.Keycode == Key.Comma) StepBy(-1); else if (k.Keycode == Key.Period) StepBy(1); else return; vp.SetInputAsHandled(); }
}
