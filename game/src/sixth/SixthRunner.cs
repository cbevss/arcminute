using System.Diagnostics;
using System.Globalization;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Sixth;
using Godot;
using AE = Arcminute.Core.Audio.Engine;

namespace Arcminute.Game;

public sealed class SixthRequest
{
    public required SixthSpec Spec; public required AimSettings Aim; public required SoundConfig Sound; public string Place = "", Title = "", Note = "", LeaveText = "Leave drill", InputKind = "mouse"; public double Best = double.NaN; public required Action<SixthResult> Done; public required Action Leave; public bool AutoStart; /// <summary>Played against friends: one attempt only.</summary>
    public bool Match; /// <summary>Where on a Siege map it takes place, and what happens when the player picks another place.</summary>
    public Core.Maps.Area? At; public Action<Core.Maps.Area?>? Moved;
}
public sealed class SixthResult { public required SixthSim Sim; public required SixthRecord Record; public required SixthReplay Replay; public required FrameLog Frames; public required SixthRequest Request; public double WorstLate; public int Underruns; }

/// <summary>Draws the targets of a run. Live play and replays use the same pictures.</summary>
public sealed class SixthScene
{
    readonly RoomView v; public SixthScene(RoomView view) { v = view; } static Color Of(string own, Color usual) => own != "" && Color.HtmlIsValid(own) ? new(own) : usual; public static readonly Color Rest = new("D8D5CD");
    public static Color Tone(SixthSetup s, SixthEnd e) => e switch { SixthEnd.Hit => Of(s.Good, ScoreHud.Good), SixthEnd.Wrong => Of(s.Bad, ScoreHud.Bad), _ => Of(s.Idle, Rest) };
    public void Draw(SixthSpec s, IReadOnlyList<Vec3> targets, Func<int, SixthEnd> shows) { var set = s.Set; for (int i = 0; i < targets.Count; i++) v.Ball(targets[i], set.Size, Tone(set, shows(i))); if (s.Free) v.Ring(s.Centre + Vec3.Up * .03, s.Reach + .25, new(Look.Text, .3f)); }
    public void Camera(Vec3 eye, double yaw, double pitch, double vfov, double zoom, double roll) { v.Look3(eye, yaw, pitch, vfov, zoom); if (roll != 0) v.Cam.RotateObjectLocal(Vector3.Forward, (float)(-roll * Ang.D2R)); }
    /// <summary>A sound to play at its target. The same channel and level for every kind, so only the sound itself differs.</summary>
    public static PlayCmd Cue(SixthSetup s, string sound, int take, Vec3 at, int target, double frame, int tag) => new() { Tag = tag, Emitter = 1 + target, Data = SixthCue.Data(sound, take, s.CueLen), Gain = (float)Db.Gain(SixthCue.Level), Rate = 1, At = at, Frame = (long)Math.Round(frame), Bus = AE.Bus("train") };
    public static string Bed(SixthSetup s, EnvInst e) => s.Bed != "" ? s.Bed : e.Ambience;
}

/// <summary>Crosshair, countdown and the marks on targets that were just answered. It never shows which target sounded before the answer.</summary>
public partial class SixthHud : Control
{
    public SixthSim? Sim; public RoomBox Box = null!; public double Now; readonly CrosshairSettings cross = App.Store.Settings.Crosshair; readonly bool still = App.Store.Settings.Access.ReducedMotion; string say = ""; double sayAt = -9; public bool Plain; public SixthHud() { MouseFilter = MouseFilterEnum.Ignore; }
    public void Say(string s) { say = s; sayAt = Now; }
    public override void _Draw()
    {
        if (Sim is not { } s) return; var g = new Pen(this); float k = g.K; var img = Box.Image; double zoom = 1 + (s.Zoom - 1) * s.Ads; var l = new Lens(s.Eye, s.Yaw, s.Pitch, s.A.HFov, s.A.VFov, zoom, img, k); Marks(g, l, s.Targets, s.Roll, i => s.Shown[i].What, i => Now - s.Shown[i].At, s.Set, still);
        if (s.Zoom > 1.2 && s.Ads > .5) Hud.Scope(this, l.Mid, l.Half, k, (float)((s.Ads - .5) * 2), s.A.VFov, zoom); else Hud.Crosshair(this, l.Mid, cross);
        if (s.Phase == SixthPhase.Countdown) { double left = s.Begin - Now; g.Text(new(l.Mid.X, l.Mid.Y - 120 * k), $"{Math.Max(1, Math.Ceiling(left)):0}", 84, Look.Text); g.Tag(new(l.Mid.X, l.Mid.Y + 130 * k), s.Calls.Count == 0 ? "Listen, turn to the target that made the sound, and shoot it" : "The clock goes on when the countdown ends", 20, Look.Text); }
        if (Plain && Now - sayAt < 1.2) g.Text(new(l.Mid.X, l.Mid.Y + 90 * k), say, 21, Look.Text);
    }
    /// <summary>A short ring that opens from a target after a hit, and a tick or a cross on it when shapes are asked for.</summary>
    public static void Marks(Pen g, in Lens l, IReadOnlyList<Vec3> targets, double roll, Func<int, SixthEnd> what, Func<int, double> since, SixthSetup set, bool still)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            var w = what(i); double age = since(i); if (w == SixthEnd.None || age < 0 || age > set.Feedback || l.P(targets[i]) is not { } p) continue; if (roll != 0) p = l.Mid + (p - l.Mid).Rotated((float)(roll * Ang.D2R)); float r = (float)(set.Size / Math.Max(.1, l.Local(targets[i]).Z) / l.TanV * l.Half.Y) / g.K;
            if (w == SixthEnd.Hit && !still && age < .28) { float t = (float)(age / .28); g.Ring(p, r * (1 + .3f * t), new(SixthScene.Tone(set, w), .8f * (1 - t)), 2.5f); } if (ScoreHud.Shapes) ScoreHud.Sign(g, p, Math.Clamp(r * .38f, 7, 40) * g.K, Look.Text, w == SixthEnd.Hit ? 0 : 1);
        }
    }
}

/// <summary>
/// Plays a run of Sixth Sense. Each frame: collect input stamped before now, step the simulation, hand over sounds that are due soon, draw.
/// The next sound is known to the program about a second early, so the output can have it ready; nothing on the screen or in the sound gives it away.
/// </summary>
public partial class SixthRunner : Control
{
    enum St { Ready, Load, Run, Pause, Over } St st = St.Ready; readonly SixthRequest q; SixthSim sim = null!; AudioReplay.Recorder rec = null!; SixthReplay rep = null!; readonly RoomBox box = new(); readonly SixthScene scene; readonly SixthHud hud = new(); readonly ScoreHud score; readonly RawMouse? raw; readonly bool useRaw, swap = RawMouse.Swapped; readonly FrameLog log = new(); readonly InputSettings inp = App.Store.Settings.Input;
    long t0, lastQpc; double pausedAt, advanced, overAt, lastSnap, loadAt, downFor, worst; readonly List<InEvent> pend = new(256); Control? sheet; float lx, ly, mx, my; readonly bool[] toggled = new bool[16]; readonly float[] trig = new float[8]; int under0, open0, slip0, slipVoids, underAll, nextOther, heard; bool told; System.Threading.Tasks.Task? fetch; static readonly double F = Stopwatch.Frequency; const double Horizon = .25;
    // The sound that was handed to the output last: its number, when it was due and when its next repeat is.
    int cueI = -1; double cueT, cueNext; int cueOn = -1;
    public string Env => q.Spec.Env; public SixthSim Sim => sim; public string State => st.ToString(); /// <summary>How far the run is in seconds, and what it is worth in a match so far.</summary>
    public (int Done, int Of, double Live) Far => ((int)(q.Spec.Seconds - sim.Left), (int)Math.Ceiling(q.Spec.Seconds), Core.Friends.ScoreCheck.Points(sim));
    public SixthRunner(SixthRequest r) { q = r; SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; box.View.Soon = true; box.SetAnchorsPreset(LayoutPreset.FullRect); hud.SetAnchorsPreset(LayoutPreset.FullRect); hud.Box = box; scene = new(box.View); AddChild(box); AddChild(hud); score = new(() => box.Image); AddChild(score); hud.Plain = !App.Store.Settings.Hud.On || !App.Store.Settings.Hud.Feedback; raw = App.Raw; useRaw = inp.Backend == "raw" && raw != null && q.InputKind == "mouse"; }
    double Now(long qpc) => (qpc - t0) / F;
#if DEBUG
    static bool Piloted => Shots.Pilot; SixthPilot? pilot;
#else
    const bool Piloted = false;
#endif
    public override void _Ready() { var p = App.Profile; if (p != null) { box.Aspect = p.Aspect; box.Stretch = p.Stretch; } Speaker.Open(q.Sound); Build(); if (q.AutoStart) Begin(); else Ready_(); }
    void Build()
    {
        sim = new(q.Spec, q.Aim); rec = new(); rep = new() { Spec = q.Spec.Copy(), Aim = q.Aim, Sound = q.Sound.Copy(), When = DateTime.UtcNow.ToString("o"), Events = rec.Events }; hud.Sim = sim; advanced = pausedAt = lastSnap = worst = 0; underAll = nextOther = slipVoids = 0; heard = -1; cueI = cueOn = -1; pend.Clear(); Array.Clear(toggled); lx = ly = mx = my = 0; hud.Now = 0; score.Watch(new SixthLive(sim) { Best = q.Best }); box.View.Load(sim.Env); Speaker.Room(sim.Env); Show();
#if DEBUG
        pilot = null;
#endif
        var set = sim.Set; var ids = (q.Spec.Cue == "custom" ? new[] { q.Spec.Sound } : SixthCue.Kinds.First(k => k.Id == q.Spec.Cue).Sounds).ToArray(); var others = sim.Others.Select(o => (o.Sound, o.Take)).Distinct().ToArray();
        // All recordings a run can use are made before it starts, away from the frame loop.
        fetch = System.Threading.Tasks.Task.Run(() => { foreach (var id in ids) for (int k = 0; k < Math.Max(1, Sounds.Find(id)!.Takes); k++) SixthCue.Data(id, k, set.CueLen); foreach (var (id, k) in others) Sounds.Get(id, k); foreach (var id in new[] { "ui.shot", "ui.good", "ui.bad" }) Sounds.Get(id, 0); }); GC.Collect();
    }

    // ---- Sheets ----
    void Sheet(Control? c) { sheet?.QueueFree(); sheet = c; if (c != null) { c.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(c); } }
    static void Focus(Node c) { foreach (var n in c.FindChildren("*", "Button", true, false)) if (n is Button b && n is not OptionButton && !b.Disabled) { b.CallDeferred(Control.MethodName.GrabFocus); return; } }
    void Ready_()
    {
        st = St.Ready; hud.Visible = score.Visible = false; told = Speaker.Doubled; Input.MouseMode = Input.MouseModeEnum.Visible; var s = q.Spec; var c = Ui.Col(16, Ui.Text(q.Title != "" ? q.Title : SixthSpec.Title, Ui.T.Title)); if (q.Note != "") c.Add(Ui.Text(q.Note, Ui.T.Lead, Look.Muted, true, 780)); c.Add(Ui.Text("One target makes a sound. Turn to it and shoot it. You get one shot for each sound.", Ui.T.Lead, null, true, 780), Ui.Text(SixthFlow.Say(s) + ".", Ui.T.Body, null, true, 780), Ui.Text(Keys(), Ui.T.Body, Look.Muted, true, 780));
        foreach (var w in Warnings()) c.Add(Ui.Text(w, Ui.T.Body, null, true, 780)); if (q.Match) { if (Guns.Say(s.Kit) is { Length: > 0 } held) c.Add(Ui.Text(held, Ui.T.Body)); } else c.Add(Loadout.Row(null, Loadout.Sixth(), k => { Loadout.KeepSixth(k); q.Spec = s.Copy(); q.Spec.Kit = Loadout.ForSixth(); q.Best = App.Sixth.Best(q.Spec.Like + "|" + q.InputKind)?.Score ?? double.NaN; Build(); Ready_(); }, own: "Single shots", bare: "Hipfire"));
        if (q.At is { } at) c.Add(q.Moved != null && !q.Match ? InSiege.Row("sixth", at, q.Moved, s.Own == null ? s.Level : "intermediate", s.Own) : Ui.Text(InSiege.Say(at), Ui.T.Body)); else if (q.Place != "") c.Add(Ui.Text(q.Place, Ui.T.Body)); c.Add(Ui.Gap(0, 8), Ui.Row(14, Ui.Button("Start", Begin, "Primary"), Ui.Button(q.LeaveText, Exit, "Outline"))); Sheet(q.At != null ? InSiege.Veil(c, q.At) : AudioRunner.Veil(c, .8f)); Focus(c);
    }
    IEnumerable<string> Warnings() { var (_, rear, _, _) = SoundConfig.Can(q.Sound.Mode); if (!rear) yield return "Your output mode carries only left and right. Front and behind sound the same until you turn."; if (Speaker.Doubled && q.Sound.Mode == OutMode.Hrtf) yield return Speaker.DoubledText; }
    string Keys() { static string B(string a) => Binds.First(a).ToLowerInvariant(); var l = new List<string> { $"Shoot with {B("fire")}" }; if (q.Spec.Kit is { Sight.Length: > 0 }) l.Add($"aim down sights with {B("ads")}"); if (q.Spec.Free) { l.Add($"move with {B("forward")}, {B("left")}, {B("back")} and {B("right")}"); if (q.Spec.Set.Lean) l.Add($"lean with {B("leanleft")} and {B("leanright")}"); if (q.Spec.Set.Crouch) l.Add($"crouch with {B("crouch")}"); } return string.Join(", ", l) + "."; }
    void Failed(string why, string title = "No sound output") { Leave_(); st = St.Pause; var c = Ui.Col(14, Ui.Text(title, Ui.T.Title), Ui.Text(why, Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), Ui.Button("Try again", () => { Speaker.Reopen(); Begin(); }, "Primary"), Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(AudioRunner.Veil(c)); Focus(c); }
    void Begin() { if (st == St.Over || sim.Finished) Build(); st = St.Load; loadAt = Time.GetTicksMsec() / 1000.0; Sheet(null); if (!Speaker.Ready || fetch is { IsCompleted: false } || box.View.Waiting) Sheet(AudioRunner.Veil(Ui.Col(8, Ui.Text(box.View.Waiting ? "Preparing the map" : "Starting the sound output", Ui.T.Head)), .5f)); }
    void Start() { Sheet(null); hud.Visible = score.Visible = true; Input.UseAccumulatedInput = false; if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Captured; if (useRaw && !Piloted && !raw!.Start()) App.Toast(raw.Error + " Using the engine's mouse input instead."); var set = sim.Set; Speaker.Room(sim.Env); Speaker.Bed(SixthScene.Bed(set, sim.Env), sim.Env.Noise + set.Noise); long now = Stopwatch.GetTimestamp(); t0 = now - (long)(pausedAt * F); lastQpc = now; st = St.Run; under0 = Speaker.Underruns; slip0 = Speaker.Slips; open0 = Speaker.Reopened; downFor = 0; if (pausedAt == 0) log.Reset(); }
    void Leave_() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; Speaker.E?.StopAll(); Speaker.Bed("none", 0); cueI = cueOn = -1; }
    void Send(InEvent e) => sim.Push(rec.Add(e, Math.Max(sim.T, advanced)));
    void Pause(string why) { if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp()); Send(new(t, InKind.Interrupt, why == "" ? 1 : 0, 0)); Array.Clear(toggled); pausedAt = Math.Max(advanced, t); st = St.Pause; Leave_(); Callable.From(() => { if (IsInsideTree() && st == St.Pause) Menu(why); }).CallDeferred(); }
    void Menu(string why) { var c = Ui.Col(14, Ui.Text("Paused", Ui.T.Title), Ui.Text((why != "" ? why + " " : "") + "The clock has stopped. A three-second countdown comes before it goes on. A paused run is saved, but it cannot be a personal best.", Ui.T.Lead, Look.Muted, true, 760), q.Match ? Ui.Text("The others go on without you, and a paused run scores nothing in a match.", Ui.T.Lead, Look.Muted, true, 760) : null, Ui.Gap(0, 8), Ui.Button("Resume", Begin, "Primary"), q.Match ? null : Ui.Button("Restart", Restart, "Outline"), Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(AudioRunner.Veil(c)); Focus(c); }
    void Restart() { if (q.Match) return; Leave_(); Build(); Begin(); } void Exit() { Leave_(); q.Leave(); } public override void _ExitTree() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; Speaker.Rest(); }
    void Back() { if (st != St.Load) return; st = pausedAt > 0 ? St.Pause : St.Ready; Callable.From(() => { if (!IsInsideTree()) return; if (st == St.Pause) Menu(""); else if (st == St.Ready) Ready_(); }).CallDeferred(); }
    public override void _Notification(int w) { if (w is not ((int)NotificationApplicationFocusOut or (int)NotificationWMWindowFocusOut)) return; if (st == St.Load) Back(); else Pause("The window lost focus."); }

    // ---- Input ----
    static Btn? Of(string a) => a switch { "sprint" => Btn.Sprint, "walk" => Btn.Walk, "jump" or "reload" or "zeroup" or "zerodown" => null, _ => Binds.Game(a) };
    void Key(string name, bool down, double t)
    {
        foreach (var a in Binds.Of(name))
        {
            if (Of(a) is { } b)
            {
                bool tg = b == Btn.Ads && inp.AdsToggle || b is Btn.LeanLeft or Btn.LeanRight && inp.LeanToggle || b == Btn.Crouch && inp.CrouchToggle; if (!tg) { pend.Add(down ? InEvent.Down(t, b) : InEvent.Up(t, b)); continue; } if (!down) continue; bool on = toggled[(int)b] = !toggled[(int)b];
                if (on && b is Btn.LeanLeft or Btn.LeanRight) { var o = b == Btn.LeanLeft ? Btn.LeanRight : Btn.LeanLeft; if (toggled[(int)o]) { toggled[(int)o] = false; pend.Add(InEvent.Up(t, o)); } } pend.Add(on ? InEvent.Down(t, b) : InEvent.Up(t, b));
            }
            else if (down && a == "pause") Callable.From(() => Pause("")).CallDeferred(); else if (down && a == "restart") Callable.From(() => { if (st == St.Run) Restart(); }).CallDeferred();
        }
    }
    public override void _Input(InputEvent e)
    {
        if (st is St.Pause or St.Load && e is InputEventKey { Pressed: true, Echo: false } k0 && Binds.Of("key:" + k0.PhysicalKeycode).Contains("pause")) { GetViewport().SetInputAsHandled(); if (st == St.Pause) Begin(); else Back(); return; } if (st == St.Load) { GetViewport().SetInputAsHandled(); return; } if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp()); bool own = !useRaw || !raw!.Active;
        switch (e)
        {
            case InputEventMouseMotion m: if (own && q.InputKind == "mouse") pend.Add(InEvent.Move(t, Math.Round(m.ScreenRelative.X), Math.Round(m.ScreenRelative.Y))); break; case InputEventMouseButton b: if (own) Key("mouse:" + (int)b.ButtonIndex, b.Pressed, t); break;
            case InputEventJoypadMotion j when inp.PadEnabled: { int a = (int)j.Axis; if (a >= 4) { bool was = trig[a] > .4f, on = j.AxisValue > .4f; trig[a] = j.AxisValue; if (was != on) Key("axis:" + a, on, t); } else { if (a == 2) lx = j.AxisValue; else if (a == 3) ly = j.AxisValue; else if (a == 0) mx = j.AxisValue; else my = j.AxisValue; if (q.InputKind == "pad" && a >= 2) pend.Add(new(t, InKind.StickLook, lx, -ly)); if (a < 2) pend.Add(new(t, InKind.StickMove, Math.Abs(mx) > .15f ? mx : 0, Math.Abs(my) > .15f ? -my : 0)); } break; }
            default: if (Binds.NameOf(e, out bool dn) is { } n) Key(n, dn, t); break;
        }
        GetViewport().SetInputAsHandled();
    }
    static readonly (int Down, int Up, string Name)[] rawBtn = { (1, 2, "mouse:1"), (4, 8, "mouse:2"), (0x10, 0x20, "mouse:3") };
    void Drain(long now)
    {
        if (!useRaw || raw == null) return; raw.Ensure(); while (raw.TryRead(now, out var r)) { double t = Now(r.Qpc); if (r.Dx != 0 || r.Dy != 0) pend.Add(InEvent.Move(t, r.Dx, r.Dy)); int b = r.Buttons; if (b == 0) continue; for (int i = 0; i < 3; i++) { var n = swap && i < 2 ? rawBtn[1 - i].Name : rawBtn[i].Name; if ((b & rawBtn[i].Down) != 0) Key(n, true, t); if ((b & rawBtn[i].Up) != 0) Key(n, false, t); } if ((b & 0x40) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", true, t); if ((b & 0x80) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", false, t); if ((b & 0x400) != 0) { var n = r.Wheel > 0 ? "mouse:4" : "mouse:5"; Key(n, true, t); Key(n, false, t); } }
    }

    // ---- Each frame ----
    public override void _Process(double delta)
    {
        if (Speaker.E == null) return; if (st == St.Ready && sheet != null && !told && Speaker.Doubled) Ready_();
        if (st == St.Load) { double w = Time.GetTicksMsec() / 1000.0 - loadAt; if (Speaker.Ready && fetch is not { IsCompleted: false }) { if (!box.View.Waiting) Start(); else if (w > 60) Failed("The map was not ready after a minute. Try again, or choose another place.", "The map is not ready"); } else if (Speaker.Error != null && w > 1.5) Failed(Speaker.Error); else if (w > 6) Failed("The sound output did not start within six seconds."); return; }
        if (st == St.Over) { if (Time.GetTicksUsec() / 1e6 - overAt > .6) { st = St.Ready; Finish(); } return; } if (st != St.Run) return;
        long now = Stopwatch.GetTimestamp(); double ft = (now - lastQpc) / F; lastQpc = now; log.Add(ft); Drain(now); double t = Now(now); if (ft > .12 && advanced > .5) Send(new(advanced, InKind.Stall, 0, (float)ft));
        if (Speaker.Underruns != under0 || Speaker.Reopened != open0) { underAll += Math.Max(1, Speaker.Underruns - under0); under0 = Speaker.Underruns; slip0 = Speaker.Slips; if (Speaker.Reopened != open0) { open0 = Speaker.Reopened; Speaker.E!.StopAll(); if (sim.Phase != SixthPhase.Open) cueI = cueOn = -1; } Send(new(Math.Max(advanced, 0), InKind.Stall, 1, 0)); }
        // Nobody can answer a sound that fell silent with the output, so it does not count against the player.
        if (!Speaker.Running && sim.Phase == SixthPhase.Open) Send(new(Math.Max(advanced, 0), InKind.Stall, 3, 0));
        if (Speaker.Slips != slip0) { slip0 = Speaker.Slips; if (slipVoids++ < 3) Send(new(Math.Max(advanced, 0), InKind.Stall, 2, 0)); }
        downFor = Speaker.Running ? 0 : downFor + ft; if (downFor > 1.2) { double tp = Now(now); Send(new(tp, InKind.Interrupt, 0, 0)); pausedAt = Math.Max(advanced, tp); Failed(Speaker.Error ?? "The sound output stopped."); return; }
#if DEBUG
        if (Piloted) { pilot ??= new(); pilot.Act(sim, t, pend.Add); }
#endif
        while (Speaker.E!.TryBegun(out var b)) if (b.Tag >= 0 && b.Tag != heard) { heard = b.Tag; double late = Math.Max(0, (b.Actual - b.Asked) / 48000.0); worst = Math.Max(worst, late); pend.Add(new(t, InKind.Heard, b.Tag, (float)late)); }
        for (int i = 1; i < pend.Count; i++) { var e = pend[i]; int j = i - 1; while (j >= 0 && pend[j].T > e.T) { pend[j + 1] = pend[j]; j--; } pend[j + 1] = e; } for (int i = 0; i < pend.Count; i++) Send(pend[i]); pend.Clear(); if (t < advanced) t = advanced; sim.Advance(t); advanced = t; if (t - lastSnap >= 1) { rep.Snaps.Add(SixthSim.Snap(sim, t)); lastSnap = t; }
        Voice(t); Effects(); hud.Now = t; Show(); score.Step(t);
        if (sim.Finished) { log.End(); rep.Length = t; rep.Score = sim.Score; if (lastSnap < t) rep.Snaps.Add(SixthSim.Snap(sim, t)); st = St.Over; overAt = Time.GetTicksUsec() / 1e6; raw?.Stop(); Speaker.E!.StopAll(); if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Hidden; }
    }
    void Show() { var v = box.View; v.Clear(); scene.Draw(q.Spec, sim.Targets, shows ??= i => sim.Shows(i, hud.Now)); scene.Camera(sim.Eye, sim.Yaw, sim.Pitch, q.Aim.VFov, 1 + (sim.Zoom - 1) * sim.Ads, sim.Roll); if (st == St.Run) Speaker.E?.Listen(new() { Eye = sim.Eye, Yaw = sim.Yaw, Pitch = sim.Pitch }); hud.QueueRedraw(); } Func<int, SixthEnd>? shows;
    double? Frame(double t) => Speaker.FrameAt(t0 + (long)((t - q.Sound.ExtraMs / 1000) * F));
    /// <summary>Hands over every sound due within the next quarter second, stamped with the moment it should reach the ears, and stops a repeating one when it is answered.</summary>
    void Voice(double t)
    {
        double ahead = Horizon + q.Sound.ExtraMs / 1000; var c = sim.Cur; if (cueOn >= 0 && (c == null || c.I != cueI || c.End != SixthEnd.None)) { Speaker.E!.Stop(1 + cueOn); cueOn = -1; } if (sim.Phase is SixthPhase.Countdown or SixthPhase.Done || c == null) return;
        if ((c.I != cueI || c.T != cueT) && c.T - t < ahead && Frame(c.T) is { } f) { Speaker.E!.Play(SixthScene.Cue(sim.Set, c.Sound, c.Take, sim.Targets[c.Target], c.Target, f, c.I)); cueI = c.I; cueT = c.T; cueNext = q.Spec.Repeat ? c.T + Again(c) : double.PositiveInfinity; if (q.Spec.Repeat) cueOn = c.Target; }
        if (c.I == cueI && cueNext - t < ahead && Frame(cueNext) is { } f2) { Speaker.E!.Play(SixthScene.Cue(sim.Set, c.Sound, c.Take, sim.Targets[c.Target], c.Target, f2, -1)); cueNext += Again(c); }
        while (nextOther < sim.Others.Count && At(sim.Others[nextOther].T) - t < ahead) { var h = sim.Others[nextOther]; if (At(h.T) > t - .1 && Frame(At(h.T)) is { } g) Speaker.E!.Play(Speaker.Cmd(h, (long)Math.Round(g), -1)); nextOther++; }
    }
    /// <summary>Time from one repeat of a sound to the next.</summary>
    double Again(Call c) => SixthCue.Every(sim.Set, c.Sound, c.Take); /// <summary>Other noises follow the run's own clock, which stands still while the run is paused.</summary>
    double At(double clock) => sim.Over - q.Spec.Seconds + clock;
    void Effects() { var l = sim.Fx; for (int i = 0; i < l.Count; i++) switch (l[i].K) { case FxKind.Shot: Speaker.Say("ui.shot"); break; case FxKind.Hit: Speaker.Say("ui.good", .8f); break; case FxKind.WrongHit: Speaker.Say("ui.bad", .8f); hud.Say($"Incorrect • +{sim.Set.Wrong.ToString("0.00", CultureInfo.InvariantCulture)}s delay"); break; case FxKind.MissWorld: Speaker.Say("ui.bad", .8f); hud.Say($"Miss • +{sim.Set.Miss.ToString("0.00", CultureInfo.InvariantCulture)}s delay"); break; case FxKind.Timeout: Speaker.Say("ui.bad", .6f); hud.Say("Too slow • 0 points"); break; } l.Clear(); }
    void Finish() { Leave_(); var r = SixthRecord.From(sim, q.Place, q.Sound, Speaker.Info?.Device ?? "", App.Profile?.Name ?? "", q.InputKind); q.Done(new() { Sim = sim, Record = r, Replay = rep, Frames = log, Request = q, WorstLate = worst, Underruns = underAll }); }
}
