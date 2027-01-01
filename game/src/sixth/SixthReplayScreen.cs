using System.Diagnostics;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Sixth;
using Godot;

namespace Arcminute.Game;

/// <summary>Plays the sounds of a recorded run against the clock. Slower playback spreads them out and keeps their pitch.</summary>
public sealed class SixthFeed
{
    readonly SixthPlayback p; readonly List<(double T, string Sound, int Take, int Target, Hear? Other)> l = new(); double from, speed = 1; long q0; int next; public bool On { get; private set; } static readonly double F = Stopwatch.Frequency;
    public SixthFeed(SixthPlayback pb)
    {
        p = pb; var s = pb.Sim; foreach (var c in pb.Calls) { l.Add((c.Heard, c.Sound, c.Take, c.Target, null)); if (!pb.R.Spec.Repeat) continue; double end = c.ShotT ?? c.Heard + s.Set.Window, step = SixthCue.Every(s.Set, c.Sound, c.Take); for (double t = c.Heard + step; t < end; t += step) l.Add((t, c.Sound, c.Take, c.Target, null)); }
        // Other noises follow the clock of the run, which stood still during a pause.
        if (s.Others.Count > 0) foreach (var h in s.Others) { double left = pb.R.Spec.Seconds - h.T; int i = pb.Samples.Length == 0 ? -1 : First(pb.Samples, left); if (i >= 0) l.Add(((i + 1) * SixthSim.Dt, h.Sound, h.Take, -1, h)); } l.Sort((a, b) => a.T.CompareTo(b.T));
    }
    static int First(SixthPlayback.Sample[] s, double left) { int a = 0, b = s.Length; while (a < b) { int m = (a + b) / 2; if (s[m].Left > left) a = m + 1; else b = m; } return a < s.Length ? a : -1; }
    public void Start(double at, double rate) { Stop(); from = at; speed = rate; q0 = Stopwatch.GetTimestamp() + (long)(.07 * F); next = l.FindIndex(x => x.T >= at - 1e-6); if (next < 0) next = l.Count; On = true; } public void Stop() { if (On) Speaker.E?.StopAll(); On = false; }
    public double Now => On ? from + Math.Max(0, (Stopwatch.GetTimestamp() - q0) / F * speed) : from;
    public void Tick() { if (!On) return; double now = from + (Stopwatch.GetTimestamp() - q0) / F * speed; while (next < l.Count && l[next].T < now + .2 * speed) { var x = l[next++]; long due = q0 + (long)((x.T - from) / speed * F); double f = Speaker.FrameAt(due) ?? 0; if (x.Other is { } h) Speaker.E?.Play(Speaker.Cmd(h, (long)f, -1)); else Speaker.E?.Play(SixthScene.Cue(p.Sim.Set, x.Sound, x.Take, p.Sim.Targets[x.Target], x.Target, f, -1)); } }
}

/// <summary>A recorded run in the player's own view, from the middle while looking around, or from above.</summary>
public partial class SixthPane : Control
{
    readonly SixthPlayback p; readonly RoomBox box = new(); readonly SixthScene scene; readonly Over over; public int Mode; public bool Known = true; public double T; double fy, fp, oy = 20, op = -62, od = 13; bool drag; public Action? Turned; readonly Call[] calls;
    public SixthPane(SixthPlayback pb) { p = pb; calls = pb.Calls.ToArray(); scene = new(box.View); over = new(this); box.SetAnchorsPreset(LayoutPreset.FullRect); over.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(box); AddChild(over); var a = pb.R.Aim; box.Aspect = Math.Tan(a.HFov / 2 * Ang.D2R) / Math.Tan(a.VFov / 2 * Ang.D2R); MouseFilter = MouseFilterEnum.Stop; MouseDefaultCursorShape = CursorShape.Move; box.View.Load(pb.Sim.Env); }
    Vec3 Eye(in SixthPlayback.Sample s) => new(s.X, s.Y, s.Z); public Pose Ears { get { var s = p.At(T); return new() { Eye = Eye(s), Yaw = Mode == 1 ? fy : s.Yaw, Pitch = Mode == 1 ? fp : s.Pitch }; } }
    /// <summary>The sound that is waiting for an answer, or was answered last.</summary>
    public Call? Cur { get { Call? c = null; foreach (var x in calls) if (x.Heard <= T + 1e-6) c = x; else break; return c; } }
    SixthEnd Shown(int i) { double keep = p.Sim.Set.Feedback; for (int k = calls.Length - 1; k >= 0; k--) { var c = calls[k]; if (c.ShotT is not { } t || t > T || t < T - keep - 1e-6) { if (c.Heard < T - keep - 20) break; continue; } if (c.Shot == i && c.End is SixthEnd.Hit or SixthEnd.Wrong && c.Shot == i) return c.End; } return SixthEnd.None; } double Since(int i) { for (int k = calls.Length - 1; k >= 0; k--) if (calls[k] is { ShotT: { } t } c && t <= T && c.Shot == i) return T - t; return -1; }
    public override void _GuiInput(InputEvent e) { if (e is InputEventMouseButton b) { if (b.ButtonIndex == MouseButton.Left) drag = b.Pressed; else if (b.Pressed && Mode == 2 && b.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { od = Math.Clamp(od * (((InputEventMouseButton)e).ButtonIndex == MouseButton.WheelUp ? .9 : 1.1), 4, 60); AcceptEvent(); } } else if (e is InputEventMouseMotion m && drag) { Turn(-m.Relative.X * .15, m.Relative.Y * .12); AcceptEvent(); } }
    public void Turn(double x, double y) { if (Mode == 0) { Match(); Mode = 1; Turned?.Invoke(); } if (Mode == 1) { fy = Ang.Wrap(fy + x); fp = Math.Clamp(fp + y, -85, 85); } else { oy = Ang.Wrap(oy - x * 2); op = Math.Clamp(op - y * 2, -89, -12); } } public void Match() { var s = p.At(T); fy = s.Yaw; fp = s.Pitch; }
    (Vec3 Eye, double Yaw, double Pitch, double VFov, double Zoom, double Roll) Camera() { var s = p.At(T); if (Mode == 2) { var c = p.R.Spec.Centre + Vec3.Up; return (c - Ang.Dir(oy, op) * od, oy, op, 50, 1, 0); } return Mode == 1 ? (Eye(s), fy, fp, p.R.Aim.VFov, 1, 0) : (Eye(s), s.Yaw, s.Pitch, p.R.Aim.VFov, 1 + (p.Sim.Zoom - 1) * s.Ads, s.Roll); }
    public void Show(double t) { T = t; var v = box.View; v.Open(Mode == 2, Mode == 2 ? p.R.Spec.Centre.Y + 2.2 : 1000); v.Clear(); scene.Draw(p.R.Spec, p.Sim.Targets, Shown); var s = p.At(t); if (Mode == 2) v.Person(new(s.X, s.Y - 1.65, s.Z), Role.Beacon); var (e, y, q, f, z, r) = Camera(); scene.Camera(e, y, q, f, z, r); over.QueueRedraw(); }
    partial class Over : Control
    {
        readonly SixthPane w; public Over(SixthPane p) { w = p; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            var g = new Pen(this); float k = g.K; var (e, y, q, vf, z, roll) = w.Camera(); var img = w.box.Image; double hf = w.Mode < 2 ? w.p.R.Aim.HFov : 2 * Math.Atan(Math.Tan(vf / 2 * Ang.D2R) * img.Size.X / Math.Max(1, img.Size.Y)) * Ang.R2D; var l = new Lens(e, y, q, hf, vf, z, img, k); var sim = w.p.Sim; var s = w.p.At(w.T); SixthHud.Marks(g, l, sim.Targets, roll, w.Shown, w.Since, sim.Set, true);
            var c = w.Cur; bool open = c != null && (c.ShotT is not { } end || end > w.T) && w.T < c.Heard + sim.Set.Window; if (w.Known && c != null && open && l.P(sim.Targets[c.Target]) is { } at) { g.Ring(at, 26, Reveal.Source, 3); g.Tag(at + new Vector2(0, 52 * k), "This one sounded", 15, Reveal.Source); }
            if (c is { Hit.Length: 3, ShotT: { } shot } && w.T >= shot && w.T < shot + 1.2 && l.P(Vec3.Of(c.Hit)) is { } hit) { g.Dot(hit, 4, Look.Text); g.Ring(hit, 8, Look.Text, 2); } var eye = new Vec3(s.X, s.Y, s.Z); var dir = Ang.Dir(s.Yaw, s.Pitch); if (w.Mode == 0) { if (sim.Zoom > 1.2 && s.Ads > .5) Hud.Scope(this, l.Mid, l.Half, k, (s.Ads - .5f) * 2, vf, z); else Hud.Crosshair(this, l.Mid, App.Store.Settings.Crosshair); } else if (w.Mode == 1) { if (l.Dir(dir) is { } own && l.Seen(own, 0)) { g.Ring(own, 5, Look.Text, 1.6f); g.Tag(own + new Vector2(0, 26 * k), "Your view then", 14, Look.Text); } } else if (l.P(eye) is { } a && l.P(eye + dir * 2.5) is { } b) g.Arrow(a, b, Look.Text, 2.5f);
            float x0 = l.Mid.X - l.Half.X + 22 * k, y0 = l.Mid.Y - l.Half.Y + 40 * k; var last = w.calls.LastOrDefault(x => (x.ShotT ?? x.Heard + sim.Set.Window) <= w.T); g.Text(new(l.Mid.X, y0 + 14 * k), ScoreHud.Number(s.Score, 0), 44, Look.Text); g.Text(new(x0, y0), $"Streak {last?.Streak ?? 0}", 18, Look.Text, 0); g.Text(new(x0, y0 + 26 * k), "x" + (sim.Set.Streak ? sim.Rules.Times(last?.Streak ?? 0) : 1).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), 18, Look.Text, 0); g.Text(new(l.Mid.X + l.Half.X - 22 * k, y0), ScoreHud.Clock(s.Left), 26, Look.Text, 1);
            if (last is { ShotT: { } lt } && w.T - lt < 1.1) { string what = last.End switch { SixthEnd.Hit => $"+{last.Points}", SixthEnd.Wrong => "Incorrect", SixthEnd.Miss => "Miss", _ => "" }; g.Text(new(l.Mid.X, y0 + 46 * k), what, 22, last.End == SixthEnd.Hit ? ScoreHud.Good : ScoreHud.Bad); } if (s.Phase == (byte)SixthPhase.Countdown) g.Tag(new(l.Mid.X, l.Mid.Y - 90 * k), "Countdown", 20, Look.Text);
            var all = w.Size * k; float bw = l.Mid.X - l.Half.X, bh = l.Mid.Y - l.Half.Y; if (bw > 1) { g.Box(new(0, 0, bw, all.Y), Colors.Black); g.Box(new(all.X - bw, 0, bw, all.Y), Colors.Black); } if (bh > 1) { g.Box(new(0, 0, all.X, bh), Colors.Black); g.Box(new(0, all.Y - bh, all.X, bh), Colors.Black); }
        }
    }
}

/// <summary>The whole run as a line: when each sound began, how it was answered, and the time lost to penalties.</summary>
public partial class SixthBar : Control
{
    readonly SixthPlayback p; public double T; public Action<double>? Seek; bool drag; public SixthBar(SixthPlayback p) { this.p = p; CustomMinimumSize = new(0, 54); FocusMode = FocusModeEnum.All; TooltipText = "Every sound of the run. A full mark is right, a short one is not, and a shaded part is time lost to a penalty. Click or drag to move."; }
    public override void _Draw() { float w = Size.X; float X(double t) => (float)(t / p.Length) * w; DrawRect(new(0, 8, w, 40), Look.Raised); foreach (var c in p.Calls) { if (!c.Counts) continue; double end = c.ShotT ?? c.Heard + p.Sim.Set.Window; bool ok = c.End == SixthEnd.Hit; if (c.Penalty > 0) DrawRect(new(X(end), 8, X(c.Penalty), 40), new(ScoreHud.Bad, .25f)); DrawRect(new(X(c.Heard), 8, Math.Max(2, X(end - c.Heard)), 40), new(Look.Text, .14f)); DrawRect(new(X(end) - 1.5f, ok ? 8 : 28, 3, ok ? 40 : 20), ok ? ScoreHud.Good : ScoreHud.Bad); } DrawRect(new(X(T) - 1, 2, 3, 50), Look.Accent); if (HasFocus()) DrawRect(new(Vector2.Zero, Size), Look.Text, false, 2); }
    public override void _GuiInput(InputEvent e) { int s = e.IsActionPressed("ui_right", true) ? 1 : e.IsActionPressed("ui_left", true) ? -1 : 0; if (s != 0) { Seek?.Invoke(Math.Clamp(T + s * .25, 0, p.Length)); AcceptEvent(); return; } void To(float x) => Seek?.Invoke(Math.Clamp(x / Size.X, 0, 1) * p.Length); if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { drag = b.Pressed; if (drag) To(b.Position.X); } else if (e is InputEventMouseMotion m && drag) To(m.Position.X); }
}

/// <summary>Watch and hear a run of Sixth Sense again, with the target that sounded marked.</summary>
public partial class SixthReplayScreen : Control
{
    readonly SixthReplay rep; readonly SixthRecord? rec; readonly int start; readonly Action back; SixthPlayback p = null!; SixthPane pane = null!; SixthBar bar = null!; SixthFeed feed = null!; Button play = null!, again = null!; Label info = null!, clock = null!; OptionButton mode = null!; double t, speed = 1, stopAt = double.PositiveInfinity; bool playing = true, wait = true; System.Threading.Tasks.Task? fetch;
    public SixthReplayScreen(SixthReplay r, SixthRecord? rec, int call, Action back) { rep = r; this.rec = rec; start = call; this.back = back; }
    public override void _Ready()
    {
        try { p = new(rep); } catch (Exception e) when (e is InvalidDataException or ArgumentException or FormatException) { AddChild(Ui.Pad(Ui.Col(16, Ui.Text("This replay cannot be played", Ui.T.Title), Ui.Text(e.Message, Ui.T.Lead, Look.Muted, true, 800), Ui.Button("Back", back, "Primary")), 96, 80)); SetProcess(false); return; }
        var now = AudioFlow.Set.Current; var cfg = rep.Sound.Copy(); cfg.Device = now.Device; cfg.Buffer = now.Buffer; cfg.Master = now.Master; Speaker.Open(cfg); feed = new(p); fetch = System.Threading.Tasks.Task.Run(() => { foreach (var (id, k) in p.Calls.Select(c => (c.Sound, c.Take)).Distinct()) SixthCue.Data(id, k, p.Sim.Set.CueLen); foreach (var (id, k) in p.Sim.Others.Select(h => (h.Sound, h.Take)).Distinct()) Sounds.Get(id, k); });
        pane = new(p) { Turned = () => mode.Selected = 1 }; pane.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(pane); info = Ui.Text("", Ui.T.Lead); clock = Ui.Text("", Ui.T.Body, Look.Muted); bar = new(p) { Seek = x => { t = x; stopAt = double.PositiveInfinity; if (playing) Play(); } }; bar.SizeFlagsHorizontal = SizeFlags.ExpandFill; play = Ui.Button("Pause", Flip).Min(96); var speeds = new[] { .1, .25, .5, 1.0 }; mode = Ui.Choice(new[] { "Your view", "Look around", "From above" }, 0, i => { pane.Match(); pane.Mode = i; }, 170);
        again = Ui.Button("Practise this sound", () => { if (pane.Cur is not { } c) return; feed.Stop(); var s = SixthPlayback.Again(rep.Spec, c, App.NewSeed()); SixthFlow.Play(s, back, Core.Maps.SiegeDrills.IsSiege(s.Env), "Practise this sound", "The same kind of sound, mostly from the same target.", at: SixthFlow.At(s)); }, "Primary");
        var row = Ui.Flow(10, play, Ui.Button("Previous sound", () => Jump(-1)), Ui.Button("Next sound", () => Jump(1)), Ui.Button("Next mistake", Mistake), Ui.Button("Frame back", () => Step(-1)), Ui.Button("Frame on", () => Step(1)), Ui.Choice(new[] { "Tenth speed", "Quarter speed", "Half speed", "Full speed" }, 3, i => { speed = speeds[i]; if (playing) Play(); }, 165), mode, Ui.Toggle("Show which one sounded", true, v => pane.Known = v)); var foot = Ui.Panel(Ui.Col(8, Ui.Row(20, info.Trim(), clock, again, Ui.Button("Back", back, "Outline")), bar, row), Look.Ink, 16); foot.SetAnchorsPreset(LayoutPreset.BottomWide); foot.OffsetTop = -200; foot.GrowVertical = GrowDirection.Begin; foot.Resized += () => pane.OffsetBottom = -foot.Size.Y; pane.OffsetBottom = -200; AddChild(foot);
        if (!p.Matches) App.Toast((p.Problem ?? "") + " It may not show exactly what happened."); if (start >= 0) Go(p.Calls.FirstOrDefault(c => c.I == start)); play.CallDeferred(Control.MethodName.GrabFocus);
    }
    public double Time => t; public bool Playing => playing;
    void Go(Call? c) { if (c == null) return; t = Math.Max(0, c.Heard - .7); stopAt = Math.Min(p.Length, (c.ShotT ?? c.Heard + p.Sim.Set.Window) + 1.1); playing = true; Play(); } int Index { get { int i = -1; foreach (var c in p.Calls) { if (c.Heard > t + .72) break; i++; } return i; } }
    void Jump(int d) { if (p.Calls.Count > 0) Go(p.Calls[Math.Clamp(Index + d, 0, p.Calls.Count - 1)]); } void Mistake() { var l = p.Calls.Where(c => c.End is SixthEnd.Wrong or SixthEnd.Miss or SixthEnd.Late).ToList(); if (l.Count == 0) { App.Toast("There is no mistake in this run."); return; } Go(l.FirstOrDefault(c => c.Heard > t + .72) ?? l[0]); }
    void Flip() { playing = !playing; if (playing && t >= p.Length - .02) t = 0; if (playing && t >= stopAt - .01) stopAt = double.PositiveInfinity; if (playing) Play(); else feed.Stop(); } void Step(int d) { playing = false; feed.Stop(); stopAt = double.PositiveInfinity; t = Math.Clamp(t + d / 60.0, 0, p.Length); }
    void Play() { if (!Speaker.Ready || fetch is { IsCompleted: false }) { wait = true; feed.Stop(); return; } wait = false; Speaker.Room(p.Sim.Env); Speaker.Bed(SixthScene.Bed(p.Sim.Set, p.Sim.Env), p.Sim.Env.Noise + p.Sim.Set.Noise); feed.Start(t, speed); } public override void _ExitTree() { feed?.Stop(); Speaker.Rest(); }
    public override void _Process(double d)
    {
        if (playing) { if (wait) Play(); else { t = feed.Now; feed.Tick(); double end = Math.Min(stopAt, p.Length); if (t >= end) { t = end; playing = false; feed.Stop(); } } } pane.Show(t); Speaker.E?.Listen(pane.Ears); bar.T = t; bar.QueueRedraw(); string b = playing ? "Pause" : "Play"; if (play.Text != b) play.Text = b; var c = pane.Cur; again.Disabled = c is not { Counts: true }; clock.Text = $"{ScoreHud.Clock(p.At(t).Left)} left"; string say = "Before the first sound"; if (c != null) { int n = p.Sim.Set.Count; bool done = (c.ShotT ?? c.Heard + p.Sim.Set.Window) <= t; say = $"Sound {c.I + 1}, {SixthStats.Side(c.Target, n).ToLowerInvariant()}" + (!done ? "" : c.End switch { SixthEnd.Hit => $": right after {SixthFlow.Secs(c.Total ?? 0)}, {c.Points} points", SixthEnd.Wrong => $": you shot {SixthStats.Side(c.Shot, n).ToLowerInvariant()}", SixthEnd.Miss => ": you missed every target", SixthEnd.Late => ": too slow", _ => "" }); } if (info.Text != say) info.Text = info.TooltipText = say;
        float x = Input.GetJoyAxis(0, JoyAxis.RightX), y = Input.GetJoyAxis(0, JoyAxis.RightY); if (Math.Abs(x) > .2f || Math.Abs(y) > .2f) pane.Turn(x * d * 110, -y * d * 70);
    }
    public override void _UnhandledInput(InputEvent e) { if (e is not InputEventKey { Pressed: true } k) return; var vp = GetViewport(); if (k.Keycode == Key.Escape) { vp.SetInputAsHandled(); back(); return; } if (k.Keycode == Key.Space) Flip(); else if (k.Keycode == Key.Comma) Jump(-1); else if (k.Keycode == Key.Period) Jump(1); else return; vp.SetInputAsHandled(); }
}
