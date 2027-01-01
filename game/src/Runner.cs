using System.Diagnostics;
using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

public sealed class RunRequest
{
    public required RunSpec Spec; public required AimSettings Aim; public string Title = "", Note = "", Go = "Click to start"; public bool Blind, Retry; /// <summary>Played against friends: one attempt, and the others go on while this player pauses.</summary>
    public bool Match; /// <summary>The gun and sight belong to what was agreed, so they cannot be changed.</summary>
    public bool FixedKit; /// <summary>Where on a Siege map it takes place, and what happens when the player picks another place. Nothing when the place is fixed.</summary>
    public Core.Maps.Area? Place; public Action<Core.Maps.Area?>? Moved; public Replay? Ghost; public required Action<RunResult> Done; public required Action Leave; public string LeaveText = "Leave drill"; public string InputKind = "mouse"; public bool AutoStart;
}
public sealed class RunResult { public required Scenario S; public required List<OppResult> Results; public required RunSummary Summary; public required Replay Replay; public required double Seconds; public required FrameLog Frames; public required RunRequest Request; public long InputSeen, InputLost; public int Late; }

/// <summary>Frame durations for one run, kept in a fixed buffer so logging costs nothing while playing.</summary>
public sealed class FrameLog
{
    readonly float[] d = new float[1 << 18]; int n; public long Alloc0 = GC.GetAllocatedBytesForCurrentThread(), AllocBytes; public int Gc0 = GC.CollectionCount(0), Gcs; public int Count => n;
    public void Add(double s) { if (n < d.Length) d[n++] = (float)s; } public void Reset() { n = 0; Alloc0 = GC.GetAllocatedBytesForCurrentThread(); Gc0 = GC.CollectionCount(0); } public void End() { AllocBytes = GC.GetAllocatedBytesForCurrentThread() - Alloc0; Gcs = GC.CollectionCount(0) - Gc0; }
    public double Pct(double p) { if (n == 0) return double.NaN; var a = d.AsSpan(0, n).ToArray(); Array.Sort(a); return a[Math.Clamp((int)Math.Ceiling(p * n) - 1, 0, n - 1)]; } public double Mean { get { double s = 0; for (int i = 0; i < n; i++) s += d[i]; return n > 0 ? s / n : double.NaN; } } public double Total { get { double s = 0; for (int i = 0; i < n; i++) s += d[i]; return s; } } public int Over(double t) { int c = 0; for (int i = 0; i < n; i++) if (d[i] > t) c++; return c; }
}

/// <summary>
/// Plays one run. The loop each frame: take the time, collect every input stamped before it, step the simulation to it, draw it.
/// After the frame has been handed to the display a mark is recorded, which is how shots know what the player was looking at.
/// </summary>
public partial class Runner : Control
{
    public string Drill => (q.Spec.Source ?? q.Spec).Drill;
    enum St { Ready, Lead, Load, Run, Pause, Over } St st = St.Ready; readonly RunRequest q; Scenario s = null!; Sim sim = null!; Replay.Recorder rec = null!; Replay rep = null!; readonly RangeBox box; readonly Hud hud = new(); readonly ScoreHud score; readonly RawMouse? raw; readonly bool useRaw; readonly bool swap = RawMouse.Swapped; readonly FrameLog log = new();
    long t0; double pausedAt, advanced, lastSnap, overAt; long lastQpc; readonly List<InEvent> pend = new(256); Control? sheet; readonly bool[] toggled = new bool[16]; readonly InputSettings inp = App.Store.Settings.Input; long seen0, lost0; float lx, ly, mx, my; Callable post; bool hooked; Playback? ghost;
    static readonly double F = Stopwatch.Frequency;
    public Runner(RunRequest r) { q = r; SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; box = new(); box.View.Soon = true; box.SetAnchorsPreset(LayoutPreset.FullRect); hud.SetAnchorsPreset(LayoutPreset.FullRect); hud.Box = box; AddChild(box); AddChild(hud); score = new(() => box.Image); AddChild(score); hud.Plain = q.Blind || !App.Store.Settings.Hud.On || !App.Store.Settings.Hud.Feedback; raw = App.Raw; useRaw = inp.Backend == "raw" && raw != null && q.InputKind == "mouse"; if (q.Ghost != null && !q.Blind) try { ghost = new Playback(q.Ghost); } catch (InvalidDataException) { } }
    /// <summary>A retry can switch to the mirrored building, so every building of the run has to be ready before it starts.</summary>
    List<Core.Audio.EnvInst> places = new(); bool Waiting => box.View.Waiting | places.Any(e => RoomMesh.Soon(e) == null);
    double Now(long qpc) => (qpc - t0) / F; /// <summary>How far the run is, and the average so far out of 100.</summary>
    public (int Done, int Of, double Live) Far { get { var l = sim.Results; double sum = 0; for (int i = 0; i < l.Count; i++) if (l[i].Invalid == null) sum += l[i].Score * 100; return (l.Count, s.Opps.Length, l.Count == 0 ? 0 : Math.Round(sum / l.Count, 1)); } }

    public override void _Ready() { var p = App.Profile; if (p != null) { box.Aspect = p.Aspect; box.Stretch = p.Stretch; } Build(); if (q.AutoStart) LeadIn(); else Ready_(); }
    void Build() {
#if DEBUG
        pilot = null;
#endif
        s = q.Spec.Build(); places = s.Opps.Select(o => o.Env).OfType<Core.Audio.EnvInst>().Distinct().ToList(); foreach (var e in places) RoomMesh.Start(e); sim = new Sim(s, q.Aim); rec = new(); rep = new() { Spec = q.Spec, Aim = q.Aim, When = DateTime.UtcNow.ToString("o"), Events = rec.Events }; hud.Sim = sim; hud.HitAt = hud.WrongAt = hud.BlockAt = hud.EarlyAt = -9; box.View.Load(s); score.Watch(q.Blind ? null : new AimLive(sim) { Best = App.Best(q.Spec, s, q.InputKind) }); advanced = 0; lastSnap = 0; pausedAt = 0; pend.Clear(); Array.Clear(toggled); lx = ly = mx = my = 0; hud.Now = 0; box.View.Draw(sim, 0); hud.QueueRedraw(); }
    void Sheet(Control? c) { sheet?.QueueFree(); sheet = c; if (c != null) { c.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(c); } }

    void Ready_()
    {
        st = St.Ready; score.Visible = false; Input.MouseMode = Input.MouseModeEnum.Visible; var d = s.Def; var c = Ui.Col(18, Ui.Text(q.Title != "" ? q.Title : d.Name, Ui.T.Title)); if (q.Note != "") c.Add(Ui.Text(q.Note, Ui.T.Lead, Look.Muted, true, 760)); c.Add(Ui.Text(d.Cue, Ui.T.Lead, null, true, 760)); var keys = Keys(d); if (keys != "") c.Add(Ui.Text(keys, Ui.T.Body, Look.Muted, true, 760)); if (d.Approx != null) c.Add(Ui.Text("Simplified: " + d.Approx, Ui.T.Small, Look.Muted, true, 760)); if (d.Task.Gate != null) c.Add(Ui.Text("Aim inside the white circle to begin each round.", Ui.T.Body, Look.Muted));
        if (!q.Blind) { if (q.Match || q.Retry || q.FixedKit) { if (Guns.Say(q.Spec.Kit) is { Length: > 0 } held) c.Add(Ui.Text(held, Ui.T.Body)); } else c.Add(Loadout.Row(d, Picked(), k => { Loadout.Keep(d.Base ?? d, k); q.Spec = q.Spec.With(Loadout.For(d, k)); Build(); Ready_(); })); }
        if (q.Place is { } at) c.Add(q.Moved != null && !q.Match && !q.Blind ? InSiege.Row(at.Key, at, q.Moved) : Ui.Text(InSiege.Say(at), Ui.T.Body)); c.Add(Ui.Gap(0, 8), Ui.Row(14, Ui.Button(q.Go, Begin, "Primary"), Ui.Button(q.LeaveText, Exit, "Outline"))); Sheet(q.Place != null ? InSiege.Veil(c, q.Place) : Veil(c)); Focus(c);
    }
    /// <summary>What this run holds, which can differ from the last choice when an earlier run is repeated.</summary>
    GunPick Picked() => Loadout.Held(q.Spec.Kit, Loadout.Pick(s.Def.Base ?? s.Def));
    /// <summary>A short look at what comes next, then the run starts by itself. Escape opens the full start screen.</summary>
    double leadAt; void LeadIn() { st = St.Lead; Quiet(); var c = Ui.Col(8, Ui.Text(q.Title != "" ? q.Title : s.Def.Name, Ui.T.Title), Ui.Text(s.Def.Cue, Ui.T.Lead)); Sheet(Veil(c, 0.45f)); leadAt = Time.GetTicksUsec() / 1e6 + Experiment.LeadIn; }
    static void Quiet() { if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Captured; }
#if DEBUG
    static bool Piloted => Shots.Pilot;
#else
    const bool Piloted = false;
#endif
    static void Focus(Node c) { foreach (var n in c.FindChildren("*", "Button", true, false)) if (n is Button b && n is not OptionButton && !b.Disabled) { b.CallDeferred(Control.MethodName.GrabFocus); return; } }
    static string Keys(DrillDef d) { var l = new List<string>(); string B(string a) => Binds.First(a); if (d.Rig.K == "walk") l.Add($"Move with {B("left")} and {B("right")}" + (d.Rig.Bounds[3] - d.Rig.Bounds[2] > 0.8 ? $", {B("forward")} and {B("back")}" : "")); if (d.Rig.Lean) l.Add($"lean with {B("leanleft")} and {B("leanright")}"); if (d.Rig.Crouch) l.Add($"crouch with {B("crouch")}"); if (d.Rig.Jump) l.Add($"jump with {B("jump")}"); if (d.Weapons.Any(w => w.Ads)) l.Add($"aim down sights with {B("ads")}{(d.Task.NeedAds ? ", only hits while aiming count" : "")}"); if (d.Weapons.Any(w => w.Zero != null)) l.Add($"set the range with {B("zeroup")} and {B("zerodown")}"); if (l.Count == 0) return ""; var t = string.Join(", ", l) + "."; return char.ToUpper(t[0]) + t[1..]; }
    static Control Veil(Control c, float a = 0.86f) { var bg = new ColorRect { Color = new(Look.Ink, a) }; bg.SetAnchorsPreset(LayoutPreset.FullRect); var m = Ui.Pad(c, 140, 0, 60, 0); c.SizeFlagsVertical = SizeFlags.ShrinkCenter; m.SetAnchorsPreset(LayoutPreset.FullRect); return new Control().Add(bg, m); }

    void Begin()
    {
        if (st == St.Over || sim.Finished) Build(); if (Waiting) { st = St.Load; Quiet(); Sheet(Veil(Ui.Col(8, Ui.Text("Preparing the map", Ui.T.Head)), .5f)); return; } Sheet(null); score.Visible = true; Capture(); long now = Stopwatch.GetTimestamp(); t0 = now - (long)(pausedAt * F); lastQpc = now; st = St.Run; if (pausedAt == 0) { log.Reset(); seen0 = raw?.Received ?? 0; lost0 = raw?.Dropped ?? 0; } GC.Collect(0);
    }
    void Capture() { Input.UseAccumulatedInput = false; Quiet(); if (useRaw && !Piloted && !raw!.Start()) App.Toast(raw.Error + " Using the engine's mouse input instead."); if (!hooked) { post = Callable.From(OnDrawn); RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, post); hooked = true; } }
    void Release() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; if (hooked) { RenderingServer.Singleton.Disconnect(RenderingServer.SignalName.FramePostDraw, post); hooked = false; } }
    void OnDrawn() { if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp()); Send(InEvent.Frame(t, advanced)); }
    /// <summary>Record an event and give the same rounded event to the simulation. Nothing may land before a time already simulated.</summary>
    void Send(InEvent e) { if (e.T < advanced + 1e-7) e = e with { T = advanced + 1e-7 }; sim.Push(rec.Add(e)); }

    void Pause(bool lost)
    {
        if (st != St.Run) return; Send(new(Now(Stopwatch.GetTimestamp()), InKind.Interrupt, lost ? 0 : 1, 0)); pausedAt = Math.Max(advanced, Now(Stopwatch.GetTimestamp())); st = St.Pause; Release(); if (lost) Later(() => { if (st == St.Pause) Menu(true); }); else Menu(false);
    }
    /// <summary>The engine locks the child list while it tells the tree that focus was lost, so anything that adds controls waits until that is over.</summary>
    void Later(Action a) => Callable.From(() => { if (IsInsideTree()) a(); }).CallDeferred();
    void Menu(bool lost)
    {
        var c = Ui.Col(14, Ui.Text("Paused", Ui.T.Title), Ui.Text(lost ? "The window lost focus. The round you were in will not count." : "The round you were in will not count.", Ui.T.Lead, Look.Muted), q.Match ? Ui.Text("The others go on without you.", Ui.T.Lead, Look.Muted) : null, Ui.Gap(0, 8), Ui.Button("Resume", Begin, "Primary"), q.Match ? null : Ui.Button("Restart", Restart, "Outline")); if (!q.Blind) c.Add(Ui.Button("Crosshair", () => { var x = new CrosshairEditor(); Sheet(Veil(Ui.Col(16, Ui.Text("Crosshair", Ui.T.Title), x, Ui.Button("Back", () => { st = St.Run; hud.Cross = App.Store.Settings.Crosshair; Pause2(); }, "Primary")))); }, "Outline")); c.Add(Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(Veil(c)); Focus(c); void Pause2() { st = St.Pause; Sheet(Veil(Ui.Col(14, Ui.Text("Paused", Ui.T.Title), Ui.Button("Resume", Begin, "Primary"), q.Match ? null : Ui.Button("Restart", Restart, "Outline"), Ui.Button(q.LeaveText, Exit, "Outline")))); }
    }
    void Restart() { if (q.Match) { App.Toast("Everybody has one attempt in a match."); return; } if (q.Blind) { App.Toast("Blind blocks keep their place in the order. Leave the test to stop."); if (st == St.Pause) return; return; } Release(); Build(); Begin(); }
    void Exit() { Release(); q.Leave(); }
    public override void _ExitTree() => Release();
    public override void _Notification(int w) { if (w != NotificationApplicationFocusOut && w != NotificationWMWindowFocusOut) return; if (st is St.Lead or St.Load) { st = St.Ready; Input.MouseMode = Input.MouseModeEnum.Visible; Later(Ready_); } else Pause(true); }

    void Key(string name, bool down, double t)
    {
        foreach (var a in Binds.Of(name))
        {
            if (Binds.Game(a) is { } b) { bool tg = b == Btn.Ads && inp.AdsToggle || b is Btn.LeanLeft or Btn.LeanRight && inp.LeanToggle || b == Btn.Crouch && inp.CrouchToggle; if (tg) { if (!down) continue; toggled[(int)b] = !toggled[(int)b]; if (toggled[(int)b] && b is Btn.LeanLeft or Btn.LeanRight) { var o = b == Btn.LeanLeft ? Btn.LeanRight : Btn.LeanLeft; if (toggled[(int)o]) { toggled[(int)o] = false; pend.Add(InEvent.Up(t, o)); } } pend.Add(toggled[(int)b] ? InEvent.Down(t, b) : InEvent.Up(t, b)); } else pend.Add(down ? InEvent.Down(t, b) : InEvent.Up(t, b)); }
            else if (down && a == "pause") CallDeferred(MethodName.PauseUser); else if (down && a == "restart") CallDeferred(MethodName.RestartUser);
        }
    }
    void PauseUser() => Pause(false); void RestartUser() { if (st == St.Run) Restart(); }
    readonly float[] trig = new float[8];
    public override void _Input(InputEvent e)
    {
        if (st is St.Lead or St.Load) { if (e is InputEventKey { Pressed: true, Echo: false } k1 && Binds.Of("key:" + k1.PhysicalKeycode).Contains("pause")) Ready_(); GetViewport().SetInputAsHandled(); return; }
        if (st == St.Pause && e is InputEventKey { Pressed: true, Echo: false } k0 && Binds.Of("key:" + k0.PhysicalKeycode).Contains("pause")) { GetViewport().SetInputAsHandled(); Begin(); return; } if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp());
        switch (e)
        {
            case InputEventMouseMotion m: if (!useRaw || !raw!.Active) { if (q.InputKind == "mouse") pend.Add(InEvent.Move(t, Math.Round(m.ScreenRelative.X), Math.Round(m.ScreenRelative.Y))); } break;
            case InputEventMouseButton b: if (!useRaw || !raw!.Active) Key("mouse:" + (int)b.ButtonIndex, b.Pressed, t); break;
            case InputEventJoypadMotion j when inp.PadEnabled: { int a = (int)j.Axis; if (a >= 4) { bool was = trig[a] > 0.4f, on = j.AxisValue > 0.4f; trig[a] = j.AxisValue; if (was != on) Key("axis:" + a, on, t); } else { if (a == 2) lx = j.AxisValue; else if (a == 3) ly = j.AxisValue; else if (a == 0) mx = j.AxisValue; else my = j.AxisValue; if (q.InputKind == "pad" && a >= 2) pend.Add(new(t, InKind.StickLook, lx, -ly)); if (a < 2) pend.Add(new(t, InKind.StickMove, Math.Abs(mx) > 0.15f ? mx : 0, Math.Abs(my) > 0.15f ? -my : 0)); } break; }
            default: if (Binds.NameOf(e, out bool dn) is { } n) Key(n, dn, t); break;
        }
        GetViewport().SetInputAsHandled();
    }
    static readonly (int Down, int Up, string Name)[] rawBtn = { (1, 2, "mouse:1"), (4, 8, "mouse:2"), (0x10, 0x20, "mouse:3") };
    void Drain(long now)
    {
        if (!useRaw || raw == null) return; raw.Ensure(); while (raw.TryRead(now, out var r))
        {
            double t = Now(r.Qpc); if (r.Dx != 0 || r.Dy != 0) pend.Add(InEvent.Move(t, r.Dx, r.Dy)); int b = r.Buttons; if (b == 0) continue; for (int i = 0; i < 3; i++) { var n = swap && i < 2 ? rawBtn[1 - i].Name : rawBtn[i].Name; if ((b & rawBtn[i].Down) != 0) Key(n, true, t); if ((b & rawBtn[i].Up) != 0) Key(n, false, t); }
            if ((b & 0x40) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", true, t); if ((b & 0x80) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", false, t); if ((b & 0x400) != 0) { var n = r.Wheel > 0 ? "mouse:4" : "mouse:5"; Key(n, true, t); Key(n, false, t); }
        }
    }
    static readonly Comparison<InEvent> byTime = (a, b) => a.T.CompareTo(b.T);
    public override void _Process(double delta)
    {
        if (st == St.Load) { if (!Waiting) Begin(); return; } if (st != St.Run) _ = box.View.Waiting;
        if (st == St.Lead) { if (Time.GetTicksUsec() / 1e6 >= leadAt) Begin(); hud.QueueRedraw(); return; }
        if (st == St.Over) { if (Time.GetTicksUsec() / 1e6 - overAt > 0.35) { st = St.Ready; Finish(); } return; } if (st != St.Run) { hud.QueueRedraw(); return; }
        long now = Stopwatch.GetTimestamp(); double ft = (now - lastQpc) / F; lastQpc = now; log.Add(ft); Drain(now); double t = Now(now); if (ft > 0.12 && advanced > 0.5) Send(new(advanced, InKind.Stall, (float)ft, 0));
#if DEBUG
        if (Shots.Pilot) { pilot ??= new Bot(sim, q.Spec.Seed) { MoveNoise = 0.075 * Shots.Noise, Sink = pend.Add }; pilot.Step(t); }
#endif
        // Both sources are already in time order. The merge sort is only needed when they overlap inside a frame.
        if (pend.Count > 1) Insertion(); for (int i = 0; i < pend.Count; i++) Send(pend[i]); pend.Clear(); if (t < advanced) t = advanced; sim.Advance(t); advanced = t; if (t - lastSnap >= Replay.SnapEvery) { rep.Snaps.Add(Replay.Snap(sim, t)); lastSnap = t; }
        Effects(t); box.View.Draw(sim, t); if (ghost != null) Ghost(t); hud.Now = t; hud.QueueRedraw(); score.Step(t); if (sim.Finished) { log.End(); rep.Length = t; if (lastSnap < t) rep.Snaps.Add(Replay.Snap(sim, t)); st = St.Over; overAt = Time.GetTicksUsec() / 1e6; Release(); if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Hidden; Sfx.Effect("finish"); }
    }
#if DEBUG
    Bot? pilot;
#endif
    void Insertion() { for (int i = 1; i < pend.Count; i++) { var e = pend[i]; int j = i - 1; while (j >= 0 && pend[j].T > e.T) { pend[j + 1] = pend[j]; j--; } pend[j + 1] = e; } }
    void Ghost(double t) { if (sim.Opp < 0) return; hud.GhostYaw = double.NaN; if (sim.Phase != Phase.Live || ghost!.StartTimes.Count <= sim.Opp) return; double g0 = ghost.StartTimes[sim.Opp]; if (double.IsNaN(g0)) return; var g = ghost.At(g0 + t - sim.T0); if (g.Opp == sim.Opp) { hud.GhostYaw = g.Yaw; hud.GhostPitch = g.Pitch; } }
    void Effects(double t)
    {
        var l = sim.Fx; for (int i = 0; i < l.Count; i++)
        {
            var f = l[i]; switch (f.K)
            {
                case FxKind.Shot: Sfx.Effect("shot"); if (sim.Phase == Phase.Delay) { hud.EarlyAt = t; } break; case FxKind.DryFire: Sfx.Effect("dry"); break; case FxKind.Hit: Sfx.Hit(); hud.HitAt = t; box.View.Flash(f.Target); box.View.Mark(f.At, t); break; case FxKind.CoreHit: Sfx.Mark("core"); hud.HitAt = t; box.View.Flash(f.Target); break; case FxKind.Done: Sfx.Mark("done"); break; case FxKind.WrongHit: Sfx.Mark("wrong"); hud.WrongAt = t; break;
                case FxKind.Blocked: Sfx.Effect("wall"); hud.BlockAt = t; box.View.Mark(f.At, t); break; case FxKind.MissWorld: Sfx.Effect("wall"); box.View.Mark(f.At, t); break; case FxKind.Bump: Sfx.Effect("bump"); break; case FxKind.GateOpen: Sfx.Effect("gate"); break; case FxKind.Reload: Sfx.Effect("reload"); break; case FxKind.Swap: Sfx.Effect("swap"); break; case FxKind.Splash: Sfx.Effect("splash"); box.View.Mark(f.At, t, 0.12f); break;
                case FxKind.Cue: if (sim.O?.Cue is { } c) { if (c.K == "sound" && sim.Targets.Length > c.To) Sfx.Bearing(Ang.YawOf(sim.TargetPos(c.To, t) - sim.Foot) - sim.Yaw); else Sfx.Effect("gate"); } break;
            }
        }
        l.Clear();
    }
    void Finish() { Input.MouseMode = Input.MouseModeEnum.Visible; var sum = Scoring.Summarise(sim.Results, s.Def); rep.Score = sum.Score; q.Done(new() { S = s, Results = sim.Results, Summary = sum, Replay = rep, Seconds = rep.Length, Frames = log, Request = q, InputSeen = (raw?.Received ?? 0) - seen0, InputLost = (raw?.Dropped ?? 0) - lost0, Late = sim.LateEvents }); }
}
