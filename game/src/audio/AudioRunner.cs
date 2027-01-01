using System.Diagnostics;
using System.Globalization;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;
using ASim = Arcminute.Core.Audio.AudioSim;
using AAsk = Arcminute.Core.Audio.Ask;

namespace Arcminute.Game;

public sealed class AudioRequest
{
    public required AudioSpec Spec; public required AimSettings Aim; public required SoundConfig Sound; public string Title = "", Note = "", Go = "Start", LeaveText = "Leave drill", InputKind = "mouse"; public required Action<AudioResult> Done; public required Action Leave; public bool AutoStart; /// <summary>Three guided rounds: one with everything shown, one with a direction ring, one alone.</summary>
    public bool Tutorial; /// <summary>Played against friends: one attempt only.</summary>
    public bool Match; /// <summary>Where on a Siege map it takes place, and what happens when the player picks another place. Nothing when the place is fixed.</summary>
    public Core.Maps.Area? Place; public Action<Core.Maps.Area?>? Moved;
}
public sealed class AudioResult { public required ASim Sim; public required AudioRecord Record; public required AudioReplay Replay; public required FrameLog Frames; public required AudioRequest Request; public double WorstLate; public int Underruns; }

/// <summary>Text, answers and marks over an audio round. Nothing here depends on where a sound is until the round is over, unless help was switched on.</summary>
public partial class AudioHud : Control
{
    public ASim? Sim; public RoomBox Box = null!; public double Now, ShotAt = -9; public CrosshairSettings Cross = App.Store.Settings.Crosshair; public int Cursor = -1; public Vector2 Dial; public double Metres = double.NaN, MaxMetres = 100; public string Typed = ""; public bool Assist, Tutorial, Overlay; public string OverlayText = ""; public string[] Steps = Array.Empty<string>(); public double HintAt = -9; public string Hint = "";
    public AudioHud() { MouseFilter = MouseFilterEnum.Ignore; }
    public Lens View() { var s = Sim!; return new(s.Cur.Eye, s.Yaw, s.Pitch, s.A.HFov, s.A.VFov, 1 + (s.Cur.Zoom - 1) * s.Ads, Box.Image, Math.Max(.5f, GetViewport().GetFinalTransform().Scale.X)); }
    public static int Sector(Vector2 d) => d.Length() < 24 ? -1 : (int)Math.Floor((Mathf.RadToDeg(MathF.Atan2(d.X, -d.Y)) + 360 + 22.5) % 360 / 45) % 8;
    public override void _Draw()
    {
        var g = new Pen(this); float k = g.K; var img = Box.Image; var mid = ((img.Position + img.Size / 2) * k).Round(); var half = img.Size * k / 2; if (Sim is not { } s) return; var t = s.Cur; var ask = s.Ask; double tr = Now - s.T0; bool on = s.Phase == AudioPhase.Listen, over = s.Phase is AudioPhase.Reveal; float top = mid.Y - half.Y;
        // A short dark dip hides the jump to the next place.
        float dip = s.Phase == AudioPhase.Gap ? (float)Num.Clamp01((Now - s.PhaseAt) / .3) : s.Phase == AudioPhase.Lead && t.Asks[0].K != AskKind.React ? (float)Num.Clamp01(1 - (Now - s.StartAt) / .3) : 0; if (t.Asks[0].K == AskKind.React) dip = 0;
        if (over) { Reveal.Draw(g, View(), t, s.Givens, double.NaN, 0, true, s.T0); if (t.Asks[0].K == AskKind.Track) { var trail = s.Trail; Reveal.Strip(g, new(mid.X - 420 * k, mid.Y + half.Y - 210 * k, 840 * k, 150 * k), t, q => { int i = Math.Clamp((int)(q / .02) - 1, 0, trail.Count - 1); return trail.Count == 0 ? double.NaN : trail[i].Yaw; }); } }
        bool dial = t.Asks.Any(a => a.Dial); if (dial) DrawDial(g, mid, s, ask, over); else Hud.Crosshair(this, mid, Cross);
        if (Assist && on || Tutorial && s.Index == 1 && on) Help(g, mid, s, tr);
        float y = top + 132 * k;
        if (Tutorial && s.Index < Steps.Length && !over) { y += g.Para(new(mid.X, y), new[] { "Watch first: the walls are see-through and the person is shown. ", "Now with help: the ring points at each sound. ", "Now on your own. " }[Math.Min(2, s.Index)] + Steps[s.Index], 21, Look.Text, Math.Min(half.X * 1.7f, 900 * k), false, true); y += 26 * k; }
        if (s.Phase == AudioPhase.Lead) { g.Tag(new(mid.X, y), t.Brief != "" ? t.Brief : t.Asks[0].K == AskKind.React ? t.Asks[0].Text : "Listen", 26, Look.Text); }
        else if (ask != null) { bool wait = !s.AskOpen && ask.K != AskKind.React && ask.K != AskKind.Track; g.Tag(new(mid.X, y), wait ? t.Brief != "" ? t.Brief : "Listen" : ask.Text, 26, Look.Text); double open = Math.Max(ask.Open, s.AskAt > 0 && s.Givens.Count > 0 ? s.Givens[^1].T - s.T0 : 0), left = open + ask.Window - tr; if (!wait && ask.K is AskKind.Aim or AskKind.Pick or AskKind.Metres && left < 3) { float w = 130 * k * (float)Math.Max(0, left / 3); g.Box(new(mid.X - w, y + 14 * k, w * 2, 5 * k), Look.Text); } }
        if (ask is { K: AskKind.Pick, Dial: false } && s.AskOpen) Options(g, mid, ask); if (ask is { K: AskKind.Metres } && s.AskOpen) Slide(g, mid, half);
        if (over && s.Rounds.Count > 0) { var r = s.Rounds[^1]; var what = AudioWords.Round(r); bool react = t.Asks[0].K == AskKind.React; float b = t.Asks[0].K == AskKind.Track ? mid.Y + half.Y - 250 * k : react ? mid.Y + 90 * k : mid.Y + half.Y - 120 * k; if (!react) { float w = Math.Min(half.X * 1.7f, Math.Max(g.Wide(what, 24), 620 * k)) + 60 * k; g.Box(new(mid.X - w / 2, b - 38 * k, w, 84 * k), new(Look.Ink, .86f)); } g.Para(new(mid.X, b), what, react ? 30 : 24, Look.Text, half.X * 1.6f, true); if (!react && r.Valid) { var o = r.Obs[0]; var more = new List<string> { $"{r.Score:0} points" }; if (o.Rt is { } q) more.Add($"answered after {q:0.0} s"); if (o.K is "direction" or "source" or "floor") more.Add("it was " + char.ToLower(AudioWords.Where(o.Az, o.El, o.M)[0]) + AudioWords.Where(o.Az, o.El, o.M)[1..] + " when it began"); if (t.Asks[0].K != AskKind.Track) g.Text(new(mid.X, b + 34 * k), string.Join(", ", more), 18, Look.Muted, .5f, false); if (Now - s.PhaseAt > .5) g.Text(new(mid.X, mid.Y + half.Y - 30 * k), $"Next round in {Math.Max(1, Math.Ceiling(s.RevealLen - (Now - s.PhaseAt))):0} s, or shoot to go on", 16, Look.Text, .5f, false); } }
        else if (s.Phase == AudioPhase.Gap && s.Rounds.Count > 0 && !s.Rounds[^1].Valid) g.Tag(new(mid.X, mid.Y + 80 * k), s.Rounds[^1].Why + ". This round does not count.", 22, Look.Text);
        if (Now - HintAt < 1.6 && Hint != "") g.Tag(new(mid.X, mid.Y + 74 * k), Hint, 18, Look.Text); if (s.S.Assisted && !Tutorial) g.Tag(new(mid.X - half.X + 24 * k, top + 190 * k), "Direction ring on. Not scored against runs without it.", 15, Look.Text, 0, false);
        if (dip > 0) g.Box(new(mid - half, half * 2), new(0, 0, 0, dip)); if (Overlay) { var rows = OverlayText.Split('\n'); float wide = rows.Max(q => g.Wide(q, 15, false)); g.Box(new(mid.X - half.X + 14 * k, mid.Y + half.Y - (24 + 21 * rows.Length) * k, wide + 20 * k, (21 * rows.Length + 14) * k), new(0, 0, 0, .72f)); for (int i = 0; i < rows.Length; i++) g.Text(new(mid.X - half.X + 24 * k, mid.Y + half.Y - (24 + 21 * (rows.Length - 1 - i)) * k), rows[i], 15, Look.Text, 0, false); }
    }
    void Options(Pen g, Vector2 mid, AAsk a) { float k = g.K, h = 42 * k, w = 0; foreach (var o in a.Options) w = Math.Max(w, g.Wide(o, 21)); w += 76 * k; var at = new Vector2(mid.X - w / 2, mid.Y + 70 * k); for (int i = 0; i < a.Options.Length; i++) { var r = new Rect2(at + new Vector2(0, i * (h + 4 * k)), new(w, h)); g.Box(r, i == Cursor ? new(Look.Text, .95f) : new(Look.Ink, .8f)); var c = i == Cursor ? Look.Ink : Look.Text; var f = Pen.Face(true); int z = (int)(21 * k); DrawString(f, r.Position + new Vector2(18 * k, h * .68f), (i + 1).ToString(), HorizontalAlignment.Left, -1, z, i == Cursor ? new(Look.Ink, .7f) : Look.Muted); DrawString(f, r.Position + new Vector2(50 * k, h * .68f), a.Options[i], HorizontalAlignment.Left, -1, z, c); } }
    void Slide(Pen g, Vector2 mid, Vector2 half) { float k = g.K, w = Math.Min(half.X * .8f, 420 * k), y = mid.Y + 130 * k; double lo = Math.Log(1), hi = Math.Log(MaxMetres); float X(double m) => mid.X - w + 2 * w * (float)((Math.Log(Math.Max(1, m)) - lo) / (hi - lo)); g.Box(new(mid.X - w - 24 * k, y - 66 * k, 2 * w + 48 * k, 118 * k), new(Look.Ink, .8f)); g.Line(new(mid.X - w, y), new(mid.X + w, y), Look.Muted, 2); foreach (var m in new[] { 1, 2, 5, 10, 20, 50, 100 }) if (m <= MaxMetres) { g.Line(new(X(m), y - 6 * k), new(X(m), y + 6 * k), Look.Muted, 2); g.Text(new(X(m), y + 30 * k), m + " m", 15, Look.Muted, .5f, false); } bool any = double.IsFinite(Metres); if (any) g.Line(new(X(Metres), y - 14 * k), new(X(Metres), y + 14 * k), Look.Accent, 5); g.Text(new(mid.X, y - 32 * k), Typed != "" ? Typed + " m" : any ? $"{Metres.ToString(Metres < 10 ? "0.0" : "0", CultureInfo.InvariantCulture)} m" : "Move the mouse up or down, or type a number", any || Typed != "" ? 26 : 19, Look.Text); }
    void DrawDial(Pen g, Vector2 mid, ASim s, AAsk? ask, bool over)
    {
        float k = g.K, r = 150; int cur = Sector(Dial); var given = s.Givens.FirstOrDefault(x => x.A.Dial); g.Ring(mid, r, new(Look.Text, .5f), 2); var show = s.Phase == AudioPhase.Listen && ask is { Dial: true } ? cur : given is { Out: false } ? given.Pick : -1; for (int i = 0; i < 8; i++) { float a = (i * 45 - 90) * MathF.PI / 180; var d = Vector2.FromAngle(a); g.Line(mid + Vector2.FromAngle(a + MathF.PI / 8) * (r - 14) * k, mid + Vector2.FromAngle(a + MathF.PI / 8) * r * k, new(Look.Text, .5f), 2); bool right = over && given != null && i == given.A.Right; if (i == show) g.Arc(mid, r - 20, a - .33f, a + .33f, Look.Text, 12); if (right) g.Arc(mid, r + 14, a - .33f, a + .33f, Reveal.Source, 8); if (i == show || right) g.Text(mid + d * (r + (d.Y > .5f ? 48 : 34)) * k + new Vector2(0, 6 * k), Gen.Dial[i], 19, right ? Reveal.Source : Look.Text, d.X > .3f ? 0 : d.X < -.3f ? 1 : .5f); }
        // A head from above, so front is never in doubt.
        g.Ring(mid, 16, Look.Text, 2.5f); g.Line(mid + new Vector2(-6, -16) * k, mid + new Vector2(0, -25) * k, Look.Text, 2.5f); g.Line(mid + new Vector2(6, -16) * k, mid + new Vector2(0, -25) * k, Look.Text, 2.5f);
    }
    void Help(Pen g, Vector2 mid, ASim s, double tr) { float k = g.K; var said = ""; foreach (var h in s.Cur.Hears) { double age = tr - h.T; if (age < 0 || age > (h.Loop ? h.Stop > 0 ? h.Stop - h.T : 1e9 : .4)) continue; var at = (h.Path?.At(tr) ?? h.At) - s.Cur.Eye; double az = Ang.Wrap(Ang.YawOf(at) - s.Yaw), el = Ang.PitchOf(at); float a = (float)(az * Ang.D2R) - MathF.PI / 2, f = h.Loop ? .9f : 1 - (float)(age / .4) * .7f; g.Arc(mid, 130, a - .2f, a + .2f, new(Look.Text, f), 7); if (Math.Abs(el) > 12) g.Arrow(mid + Vector2.FromAngle(a) * 160 * k, el > 0 ? Vector2.Up : Vector2.Down, new(Look.Text, f), 11); if (h.Emit == 0) said = $"{(Sounds.Group(h.Sound) == "step" ? "Footsteps" : Sounds.Find(h.Sound)?.Name)}, {Gen.Sector(az)}{(el > 12 ? ", above" : el < -12 ? ", below" : "")}"; } if (said != "") g.Tag(mid + new Vector2(0, 200 * k), said, 18, Look.Text); }
}

/// <summary>
/// Plays an audio run. Each frame: collect input stamped before now, step the simulation, hand over the sounds that are due soon, draw.
/// Sounds go out ahead of time with the moment they should be heard, and the output reports when each one really began.
/// </summary>
public partial class AudioRunner : Control
{
    public string Drill => (q.Spec.Source ?? q.Spec).Drill;
    enum St { Ready, Load, Run, Pause, Over } St st = St.Ready; readonly AudioRequest q; ASim sim = null!; AudioReplay.Recorder rec = null!; AudioReplay rep = null!; readonly RoomBox box; readonly AudioHud hud = new(); readonly ScoreHud score; readonly RawMouse? raw; readonly bool useRaw; readonly bool swap = RawMouse.Swapped; readonly FrameLog log = new(); readonly InputSettings inp = App.Store.Settings.Input;
    bool fresh = true; int slip0, slipVoids; long t0; double pausedAt, advanced, overAt, lastSnap; long lastQpc; readonly List<InEvent> pend = new(256); Control? sheet; float lx, ly; Vector2 dial; double metres = double.NaN; int askSeen = -1, roundSeen = -1, next, quiet = -1, under0, open0; double worst, downFor; int underAll; System.Threading.Tasks.Task? fetch; bool adsOn; readonly float[] trig = new float[8]; static readonly double F = Stopwatch.Frequency; const double Horizon = .25;
    public ASim Sim => sim; System.Threading.Tasks.Task<ASim>? first; /// <summary>How far the run is, and the average so far out of 100.</summary>
    public (int Done, int Of, double Live) Far => sim == null ? (0, 1, 0) : (sim.Done, sim.Want, sim.Score); public string State => st.ToString();
    public AudioRunner(AudioRequest r) { q = r; SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; box = new(); box.View.Soon = true; box.SetAnchorsPreset(LayoutPreset.FullRect); hud.SetAnchorsPreset(LayoutPreset.FullRect); hud.Box = box; AddChild(box); AddChild(hud); score = new(() => box.Image); AddChild(score); raw = App.Raw; useRaw = inp.Backend == "raw" && raw != null && q.InputKind == "mouse"; }
    double Now(long qpc) => (qpc - t0) / F;
#if DEBUG
    static bool Piloted => Shots.Pilot; AudioBot? pilot;
#else
    const bool Piloted = false;
#endif
    public override void _Ready() { var p = App.Profile; if (p != null) { box.Aspect = p.Aspect; box.Stretch = p.Stretch; } var ts = App.Audio.Settings; hud.Assist = q.Spec.Assisted; hud.Tutorial = q.Tutorial; hud.Overlay = ts.Overlay; hud.Steps = q.Spec.Def?.Steps ?? Array.Empty<string>(); Speaker.Open(q.Sound); if (!Unready()) { Set_(); return; } hud.Visible = score.Visible = false; var c = Ui.Col(14, Ui.Text("Preparing the map", Ui.T.Title), Ui.Text("This is only needed the first time a map is used after starting Arcminute.", Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(Veil(c, 1)); Focus(c); first = System.Threading.Tasks.Task.Run(() => new ASim(q.Spec, q.Aim)); }
    /// <summary>Whether the map of this run still needs its walking network, which would hold up the screen.</summary>
    bool Unready() => AudioDrills.Find(Drill)?.Map is { Length: > 0 } m && EnvLibrary.Find(m) != null && !EnvInst.Get(m, q.Spec.Room).Walked;
    void Set_() { Build(); if (q.AutoStart) Begin(); else Ready_(); }
    void Build()
    {
        sim = first is { IsCompletedSuccessfully: true } f ? f.Result : new ASim(q.Spec, q.Aim); first = null; if (q.Tutorial) sim.Reveal = true; rec = new(); rep = new() { Spec = q.Spec, Aim = q.Aim, Sound = q.Sound.Copy(), When = DateTime.UtcNow.ToString("o"), Events = rec.Events }; hud.Sim = sim; advanced = pausedAt = lastSnap = 0; pend.Clear(); roundSeen = askSeen = quiet = -1; worst = 0; underAll = 0; adsOn = false; hud.Now = 0; hud.Cursor = -1; score.Watch(new AudioLive(sim) { Best = q.Tutorial || q.Spec.Source != null ? double.NaN : AudioFlow.Best(sim, q) });
#if DEBUG
        pilot = null;
#endif
        Fetch(sim.Cur); Show(0); hud.QueueRedraw(); GC.Collect(); // Now, because a collection can hold up the sound for longer than the output has queued.
    }
    /// <summary>Makes the sounds of a round before they are needed, away from the frame loop.</summary>
    void Fetch(Trial t) { var l = t.Hears.Select(h => (h.Sound, h.Take)).Distinct().ToArray(); fetch = System.Threading.Tasks.Task.Run(() => { foreach (var (s, k) in l) Sounds.Get(s, k); foreach (var s in new[] { "ui.shot", "ui.good", "ui.bad", "ui.confirm" }) Sounds.Get(s, 0); }); }

    // ---- Sheets ----
    void Sheet(Control? c) { sheet?.QueueFree(); sheet = c; if (c != null) { c.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(c); } }
    public static Control Veil(Control c, float a = .86f) { var bg = new ColorRect { Color = new(Look.Ink, a) }; bg.SetAnchorsPreset(LayoutPreset.FullRect); var m = Ui.Pad(c, 140, 0, 60, 0); c.SizeFlagsVertical = SizeFlags.ShrinkCenter; m.SetAnchorsPreset(LayoutPreset.FullRect); return new Control().Add(bg, m); }
    static void Focus(Node c) { foreach (var n in c.FindChildren("*", "Button", true, false)) if (n is Button b && n is not OptionButton && !b.Disabled) { b.CallDeferred(Control.MethodName.GrabFocus); return; } }
    void Ready_()
    {
        st = St.Ready; hud.Visible = score.Visible = false; told = Speaker.Doubled; Input.MouseMode = Input.MouseModeEnum.Visible; var s = q.Spec; var d = s.Source?.Def ?? s.Def; var c = Ui.Col(16, Ui.Text(q.Title != "" ? q.Title : s.Title, Ui.T.Title)); if (q.Note != "") c.Add(Ui.Text(q.Note, Ui.T.Lead, Look.Muted, true, 780)); if (d != null) { c.Add(Ui.Text(d.Line, Ui.T.Lead, null, true, 780)); if (!q.Tutorial) c.Add(Ui.Text(Keys(sim.Cur), Ui.T.Body, Look.Muted, true, 780)); } else if (s.Scene is { } sc) c.Add(Ui.Text(sc.About, Ui.T.Lead, null, true, 780), Ui.Text(Keys(sim.Cur), Ui.T.Body, Look.Muted, true, 780));
        foreach (var w in Warnings(q.Sound, d)) c.Add(Ui.Text(w, Ui.T.Body, Look.Text, true, 780));
        if (s.Kit is { Sight.Length: > 0 }) c.Add(Ui.Text($"Only hits while you aim down sights with {Binds.First("ads").ToLowerInvariant()} count.", Ui.T.Body, Look.Muted, true, 780));
        if (s.Shoots && !s.Bench && !q.Tutorial) { if (q.Match || s.Source != null) { if (Guns.Say(s.Kit) is { Length: > 0 } held) c.Add(Ui.Text(held, Ui.T.Body)); } else c.Add(Loadout.Row(null, Loadout.Held(s.Kit, Loadout.Pick(s)), k => { Loadout.Keep(s, k); q.Spec = s.Copy(); q.Spec.Kit = Loadout.For(s, k); Build(); Ready_(); })); }
        if (q.Place is { } at) c.Add(q.Moved != null && !q.Match ? InSiege.Row(at.Key, at, q.Moved) : Ui.Text(InSiege.Say(at), Ui.T.Body)); c.Add(Ui.Gap(0, 8), Ui.Row(14, Ui.Button(q.Go, Begin, "Primary"), Ui.Button(q.LeaveText, Exit, "Outline"))); Sheet(q.Place != null ? InSiege.Veil(c, q.Place) : Veil(c, .8f)); Focus(c);
    }
    /// <summary>What the chosen output cannot do for this drill, said before it starts.</summary>
    public static IEnumerable<string> Warnings(SoundConfig c, AudioDrill? d) { var (_, rear, high, _) = SoundConfig.Can(c.Mode); if (d != null && d.Vertical && !high) yield return $"Your output mode, {ModeName(c.Mode).ToLowerInvariant()}, carries no height. Above and below will be guesses here."; if (d != null && d.Rear && !rear) yield return "Your output mode carries only left and right. Front and behind sound the same until you turn."; if (Speaker.Doubled && c.Mode == OutMode.Hrtf) yield return Speaker.DoubledText; }
    public static string ModeName(OutMode m) => m switch { OutMode.Hrtf => "Headphones, 3D", OutMode.Stereo => "Plain stereo", OutMode.Surround => "Surround speakers", _ => "External" };
    static string Keys(Trial t) { string B(string a) => Binds.First(a).ToLowerInvariant(); var k = t.Asks.Select(a => a.Dial ? 9 : (int)a.K).ToHashSet(); var l = new List<string>(); if (k.Contains((int)AskKind.Aim)) l.Add($"aim and press {B("fire")} to answer"); if (k.Contains(9)) l.Add($"move the mouse towards a side and press {B("fire")}"); if (k.Contains((int)AskKind.Pick)) l.Add($"choose with the number keys, or with {B("zeroup")} and {B("zerodown")} and then {B("fire")}"); if (k.Contains((int)AskKind.Metres)) l.Add($"move the mouse up or down or type the distance, then press {B("fire")}"); if (k.Contains((int)AskKind.Track)) l.Add("keep the crosshair on what you hear"); if (k.Contains((int)AskKind.React)) l.Add($"press {B("fire")}" + (t.Info.GetValueOrDefault("kinds", "1") != "1" ? $" or {B("ads")}" : "")); if (k.Contains((int)AskKind.Shoot)) l.Add($"shoot with {B("fire")}" + (t.Zoom > 1 ? $", aim down sights with {B("ads")}" : "")); if (l.Count == 0) return ""; var s = string.Join(", ", l) + "."; return char.ToUpper(s[0]) + s[1..]; }
    void Failed(string why, string title = "No sound output") { Leave_(); st = St.Pause; var c = Ui.Col(14, Ui.Text(title, Ui.T.Title), Ui.Text(why, Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), Ui.Button("Try again", () => { Speaker.Reopen(); Begin(); }, "Primary"), Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(Veil(c)); Focus(c); }

    double loadAt; bool told;
    void Begin() { if (st == St.Over || sim.Finished) Build(); st = St.Load; loadAt = Time.GetTicksMsec() / 1000.0; Sheet(null); if (!Speaker.Ready || fetch is { IsCompleted: false } || Waiting) Sheet(Veil(Ui.Col(8, Ui.Text(Waiting ? "Preparing the map" : "Starting the sound output", Ui.T.Head)), .5f)); }
    void Start() { Sheet(null); hud.Visible = score.Visible = true; Input.UseAccumulatedInput = false; if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Captured; if (useRaw && !Piloted && !raw!.Start()) App.Toast(raw.Error + " Using the engine's mouse input instead."); long now = Stopwatch.GetTimestamp(); t0 = now - (long)(pausedAt * F); lastQpc = now; st = St.Run; under0 = Speaker.Underruns; slip0 = Speaker.Slips; open0 = Speaker.Reopened; downFor = 0; if (pausedAt == 0) { log.Reset(); fresh = !q.Spec.Bench || App.Audio.Claim(q.Spec); } }
    void Leave_() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; Speaker.E?.StopAll(); Speaker.Bed("none", 0); }
    void Send(InEvent e) => sim.Push(rec.Add(e, Math.Max(sim.T, advanced)));
    void Pause(string why) { if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp()); Send(new(t, InKind.Interrupt, why == "" ? 1 : 0, 0)); pausedAt = Math.Max(advanced, t); st = St.Pause; Leave_(); Callable.From(() => { if (IsInsideTree() && st == St.Pause) Menu(why); }).CallDeferred(); }
    void Menu(string why) { var c = Ui.Col(14, Ui.Text("Paused", Ui.T.Title), Ui.Text((why != "" ? why + " " : "") + "The round you were in will not count." + (q.Spec.Bench ? " Restarting or leaving uses up this layout, so it cannot change your rating afterwards." : ""), Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), q.Match ? Ui.Text("The others go on without you. Two interrupted rounds are replaced, every further one counts as zero.", Ui.T.Lead, Look.Muted, true, 760) : null, Ui.Button("Resume", Begin, "Primary"), q.Match ? null : Ui.Button("Restart", Restart, "Outline"), Ui.Button(q.LeaveText, Exit, "Outline")); Sheet(Veil(c)); Focus(c); }
    void Restart() { if (q.Match) return; Leave_(); Build(); Begin(); } void Exit() { Leave_(); q.Leave(); } public override void _ExitTree() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; Speaker.Rest(); }
    /// <summary>Stops waiting for the map or the sound output and shows the page the player came from.</summary>
    void Back() { if (st != St.Load) return; st = pausedAt > 0 ? St.Pause : St.Ready; Callable.From(() => { if (!IsInsideTree()) return; if (st == St.Pause) Menu(""); else if (st == St.Ready) Ready_(); }).CallDeferred(); }
    public override void _Notification(int w) { if (w is not ((int)NotificationApplicationFocusOut or (int)NotificationWMWindowFocusOut) || sim == null) return; if (st == St.Load) Back(); else Pause("The window lost focus."); }
    /// <summary>A scene can turn a building round between rounds, so both ways are made ready before the run.</summary>
    bool Waiting => box.View.Waiting | (sim.Cur.Env.D.Map != null && RoomMesh.Soon(sim.Cur.Env.Other) == null);

    // ---- Input ----
    AAsk? Asking => sim.Phase == AudioPhase.Listen ? sim.Ask : null; bool Divert => Asking is { } a && (a.K == AskKind.Metres || a.Dial || a.K == AskKind.Pick && sim.Cur.Lock);
    void Motion(double dx, double dy, double t) { if (!Divert) { pend.Add(InEvent.Move(t, dx, dy)); return; } var a = Asking!; if (a.Dial) { dial += new Vector2((float)dx, (float)dy); if (dial.Length() > 90) dial = dial.Normalized() * 90; hud.Dial = dial; } else if (a.K == AskKind.Metres) Range(Math.Exp(-dy / 260)); else { dial.Y += (float)dy; if (Math.Abs(dial.Y) > 60) { Move(dial.Y > 0 ? 1 : -1); dial.Y = 0; } } }
    void Range(double k) { if (!sim.AskOpen) return; if (double.IsNaN(metres)) metres = 10; metres = Math.Clamp(metres * k, 1, hud.MaxMetres); hud.Metres = metres; hud.Typed = ""; }
    void Move(int d) { if (Asking is { K: AskKind.Pick, Dial: false } a && sim.AskOpen) hud.Cursor = hud.Cursor < 0 ? d > 0 ? 0 : a.Options.Length - 1 : (hud.Cursor + d + a.Options.Length) % a.Options.Length; }
    void Say(string s) { hud.Hint = s; hud.HintAt = advanced; }
    bool Confirm(double t)
    {
        if (Asking is not { } a || a.K is not (AskKind.Pick or AskKind.Metres)) return false; if (!sim.AskOpen) return true; if (a.Dial) { int s = AudioHud.Sector(dial); if (s >= 0) pend.Add(new(t, InKind.Pick, s, 0)); else Say("Move the mouse towards a side first"); } else if (a.K == AskKind.Pick) { if (hud.Cursor >= 0) pend.Add(new(t, InKind.Pick, hud.Cursor, 0)); else Say("Choose with the number keys or the wheel"); } else { double m = hud.Typed != "" && double.TryParse(hud.Typed, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : metres; if (m > 0) pend.Add(new(t, InKind.Value, (float)m, 0)); else Say("Set a distance first"); } return true;
    }
    static int Digit(string n) => n.StartsWith("key:Key") && n.Length == 8 && char.IsAsciiDigit(n[7]) ? n[7] - '0' : n.StartsWith("key:Kp") && n.Length == 7 && char.IsAsciiDigit(n[6]) ? n[6] - '0' : -1; static readonly int[] pad8 = { -1, 5, 4, 3, 6, -1, 2, 7, 0, 1 };
    void Key(string name, bool down, double t)
    {
        if (down && Asking is { } a && a.K is AskKind.Pick or AskKind.Metres && sim.AskOpen) { a = Asking!; int d = Digit(name); if (d >= 0 && a.Dial) { if (name.StartsWith("key:Kp") && pad8[d] >= 0) pend.Add(new(t, InKind.Pick, pad8[d], 0)); return; } if (d >= 1 && a.K == AskKind.Pick && d <= a.Options.Length) { pend.Add(new(t, InKind.Pick, d - 1, 0)); return; } if (a.K == AskKind.Metres) { if (d >= 0 && hud.Typed.Length < 5) { hud.Typed += d; return; } if (name is "key:Period" or "key:Comma" or "key:KpPeriod" && !hud.Typed.Contains('.')) { hud.Typed += hud.Typed == "" ? "0." : "."; return; } if (name == "key:Backspace") { if (hud.Typed != "") hud.Typed = hud.Typed[..^1]; return; } } if (name is "key:Enter" or "key:KpEnter" or "pad:0") { Confirm(t); return; } if (name is "key:Up" or "pad:11") { Nudge(-1); return; } if (name is "key:Down" or "pad:12") { Nudge(1); return; } }
        foreach (var x in Binds.Of(name))
        {
            if (x is "zeroup" or "zerodown") { if (down) Nudge(x == "zeroup" ? -1 : 1); } else if (x == "fire") { if (down && Confirm(t)) continue; pend.Add(down ? InEvent.Down(t, Btn.Fire) : InEvent.Up(t, Btn.Fire)); } else if (x == "ads") { if (inp.AdsToggle && sim.Cur.Zoom > 1) { if (!down) continue; adsOn = !adsOn; pend.Add(adsOn ? InEvent.Down(t, Btn.Ads) : InEvent.Up(t, Btn.Ads)); } else pend.Add(down ? InEvent.Down(t, Btn.Ads) : InEvent.Up(t, Btn.Ads)); } else if (down && x == "pause") Callable.From(() => Pause("")).CallDeferred(); else if (down && x == "restart") Callable.From(() => { if (st == St.Run) Restart(); }).CallDeferred();
        }
    }
    void Nudge(int d) { if (Asking is { K: AskKind.Metres }) Range(d < 0 ? 1.08 : 1 / 1.08); else Move(d); }
    public override void _Input(InputEvent e)
    {
        if (sim == null) { if (e is InputEventKey { Pressed: true, Echo: false } k1 && Binds.Of("key:" + k1.PhysicalKeycode).Contains("pause")) { GetViewport().SetInputAsHandled(); Callable.From(Exit).CallDeferred(); } return; } if (st == St.Pause && e is InputEventKey { Pressed: true, Echo: false } k0 && Binds.Of("key:" + k0.PhysicalKeycode).Contains("pause")) { GetViewport().SetInputAsHandled(); Begin(); return; } if (st == St.Load) { if (e is InputEventKey { Pressed: true, Echo: false } k2 && Binds.Of("key:" + k2.PhysicalKeycode).Contains("pause")) Back(); GetViewport().SetInputAsHandled(); return; } if (st != St.Run) return; double t = Now(Stopwatch.GetTimestamp());
        switch (e)
        {
            case InputEventMouseMotion m: if ((!useRaw || !raw!.Active) && q.InputKind == "mouse") Motion(Math.Round(m.ScreenRelative.X), Math.Round(m.ScreenRelative.Y), t); break; case InputEventMouseButton b: if (!useRaw || !raw!.Active) Key("mouse:" + (int)b.ButtonIndex, b.Pressed, t); break;
            case InputEventJoypadMotion j when inp.PadEnabled: { int a = (int)j.Axis; if (a >= 4) { bool was = trig[a] > .4f, on = j.AxisValue > .4f; trig[a] = j.AxisValue; if (was != on) Key("axis:" + a, on, t); } else if (a >= 2) { if (a == 2) lx = j.AxisValue; else ly = j.AxisValue; if (q.InputKind == "pad") { if (Asking is { Dial: true }) { var v = new Vector2(lx, ly); if (v.Length() > .5f) hud.Dial = dial = v * 90; } else if (!Divert) pend.Add(new(t, InKind.StickLook, lx, -ly)); } } break; }
            default: if (Binds.NameOf(e, out bool dn) is { } n) Key(n, dn, t); break;
        }
        GetViewport().SetInputAsHandled();
    }
    static readonly (int Down, int Up, string Name)[] rawBtn = { (1, 2, "mouse:1"), (4, 8, "mouse:2"), (0x10, 0x20, "mouse:3") };
    void Drain(long now)
    {
        if (!useRaw || raw == null) return; raw.Ensure(); while (raw.TryRead(now, out var r)) { double t = Now(r.Qpc); if (r.Dx != 0 || r.Dy != 0) Motion(r.Dx, r.Dy, t); int b = r.Buttons; if (b == 0) continue; for (int i = 0; i < 3; i++) { var n = swap && i < 2 ? rawBtn[1 - i].Name : rawBtn[i].Name; if ((b & rawBtn[i].Down) != 0) Key(n, true, t); if ((b & rawBtn[i].Up) != 0) Key(n, false, t); } if ((b & 0x40) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", true, t); if ((b & 0x80) != 0) Key(r.Data == 1 ? "mouse:8" : "mouse:9", false, t); if ((b & 0x400) != 0) { var n = r.Wheel > 0 ? "mouse:4" : "mouse:5"; Key(n, true, t); Key(n, false, t); } }
    }

    // ---- Each frame ----
    public override void _Process(double delta)
    {
        if (sim == null) { if (first is { IsCompleted: true }) Set_(); return; } if (Speaker.E == null) return; if (st == St.Ready && sheet != null && !told && Speaker.Doubled) Ready_(); if (st == St.Load) { double w = Time.GetTicksMsec() / 1000.0 - loadAt; if (Speaker.Ready && fetch is not { IsCompleted: false }) { if (!Waiting) Start(); else if (w > 60) Failed("The map was not ready after a minute. Try again, or choose another exercise.", "The map is not ready"); } else if (Speaker.Error != null && w > 1.5) Failed(Speaker.Error); else if (w > 6) Failed("The sound output did not start within six seconds."); return; }
        if (st == St.Over) { if (Time.GetTicksUsec() / 1e6 - overAt > .4) { st = St.Ready; Finish(); } return; } if (st != St.Run) { if (sheet == null) hud.QueueRedraw(); return; }
        long now = Stopwatch.GetTimestamp(); double ft = (now - lastQpc) / F; lastQpc = now; log.Add(ft); Drain(now); double t = Now(now); if (ft > .12 && advanced > .5) Send(new(advanced, InKind.Stall, 0, (float)ft)); if (q.InputKind == "pad" && Asking is { K: AskKind.Metres } && Math.Abs(ly) > .2f) Range(Math.Exp(-ly * ft * 1.6));
#if DEBUG
        if (Speaker.Underruns != under0) GD.Print($"dropout at {t:0.000} s in round {sim.Index} {sim.Phase} {t - sim.T0:0.000}, frame took {ft * 1000:0.0} ms, collections {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}, last pause {GC.GetGCMemoryInfo(GCKind.Any).PauseDurations[0].TotalMilliseconds:0.0} ms, total pause {GC.GetTotalPauseDuration().TotalMilliseconds:0.0} ms");
#endif
        if (Speaker.Underruns != under0 || Speaker.Reopened != open0) { underAll += Math.Max(1, Speaker.Underruns - under0); under0 = Speaker.Underruns; slip0 = Speaker.Slips; open0 = Speaker.Reopened; Send(new(Math.Max(advanced, 0), InKind.Stall, 1, 0)); }
        // Reaction times rest on the output's clock, so a jump makes the round worthless. Three at most, or a device with a poor clock could never finish.
        if (Speaker.Slips != slip0) { slip0 = Speaker.Slips; if (slipVoids++ < 3) Send(new(Math.Max(advanced, 0), InKind.Stall, 2, 0)); }
        downFor = Speaker.Running ? 0 : downFor + ft; if (downFor > 1.2) { double tp = Now(now); Send(new(tp, InKind.Interrupt, 0, 0)); pausedAt = Math.Max(advanced, tp); Failed(Speaker.Error ?? "The sound output stopped."); return; }
#if DEBUG
        if (Piloted) { pilot ??= new AudioBot(q.Spec.Seed, 7 * Shots.Noise, .3, .1 * Shots.Noise); pilot.Act(sim, t, pend.Add); }
#endif
        while (Speaker.E!.TryBegun(out var b)) if (b.Tag >= 0 && b.Tag >> 12 == (sim.Index & 0x3ffff)) { double late = Math.Max(0, (b.Actual - b.Asked) / 48000.0); worst = Math.Max(worst, late); pend.Add(new(t, InKind.Heard, b.Tag & 0xfff, (float)late)); }
        for (int i = 1; i < pend.Count; i++) { var e = pend[i]; int j = i - 1; while (j >= 0 && pend[j].T > e.T) { pend[j + 1] = pend[j]; j--; } pend[j + 1] = e; } for (int i = 0; i < pend.Count; i++) Send(pend[i]); pend.Clear(); if (t < advanced) t = advanced; sim.Advance(t); advanced = t; if (t - lastSnap >= 1) { rep.Snaps.Add(ASim.Snap(sim, t)); lastSnap = t; }
        Show(t); Voice(t); Effects(); score.Step(t); hud.Now = t; if (hud.Overlay && Godot.Engine.GetProcessFrames() % 30 == 0) hud.OverlayText = Measure(); hud.QueueRedraw();
        if (sim.Finished) { log.End(); rep.Length = t; rep.Score = sim.Score; if (lastSnap < t) rep.Snaps.Add(ASim.Snap(sim, t)); st = St.Over; overAt = Time.GetTicksUsec() / 1e6; raw?.Stop(); if (!Piloted) Input.MouseMode = Input.MouseModeEnum.Hidden; }
    }
    void Show(double t)
    {
        var c = sim.Cur; bool shown = sim.Phase == AudioPhase.Reveal || q.Tutorial && sim.Index == 0; var v = box.View; if (sim.Index != roundSeen) { roundSeen = sim.Index; next = 0; if (roundSeen > 0) Fetch(c); var env = c.Env; v.Load(env, c.Pop is { Entrance: >= 0 } ? env.RoomAt(c.Eye) : -1); Speaker.Room(env); Speaker.Bed(env.Ambience, env.Noise + c.Noise); hud.MaxMetres = Math.Max(20, double.TryParse(c.Info.GetValueOrDefault("max", "100"), NumberStyles.Float, CultureInfo.InvariantCulture, out var m) ? m : 100); askSeen = -1; }
        if (askSeen != sim.AskAt) { askSeen = sim.AskAt; hud.Cursor = -1; hud.Dial = dial = Vector2.Zero; metres = hud.Metres = double.NaN; hud.Typed = ""; }
        v.Open(shown); v.Clear(); double tr = t - sim.T0; if (shown) Reveal.People(v, c, sim.Phase == AudioPhase.Reveal ? double.NaN : Math.Max(0, tr)); else if (sim.PopLive) v.Put(c.Pop!.Pos(tr), c.Pop.R, c.Pop.Half, Role.Hostile); v.Look3(c.Eye, sim.Yaw, sim.Pitch, q.Aim.VFov, 1 + (c.Zoom - 1) * sim.Ads); Speaker.E?.Listen(new() { Eye = c.Eye, Yaw = sim.Yaw, Pitch = sim.Pitch });
    }
    /// <summary>Hands over every sound due within the next quarter second, stamped with the frame at which it should reach the ears.</summary>
    void Voice(double t)
    {
        var c = sim.Cur; if (sim.Phase > AudioPhase.Listen || sim.Cut) { if (quiet != sim.Index) { quiet = sim.Index; Speaker.E!.StopAll(); } return; } double extra = q.Sound.ExtraMs / 1000; while (next < c.Hears.Count && sim.T0 + c.Hears[next].T - extra - t < Horizon) { var h = c.Hears[next]; if (Speaker.FrameAt(t0 + (long)((sim.T0 + h.T - extra) * F)) is not { } f) break; Speaker.E!.Play(Speaker.Cmd(h, (long)Math.Round(f), (sim.Index & 0x3ffff) << 12 | next)); next++; } foreach (var h in c.Hears) if (h.Loop && h.Stop > 0 && t - sim.T0 > h.Stop && t - sim.T0 < h.Stop + .1) Speaker.E!.Stop(h.Emit);
    }
    void Effects()
    {
        var l = sim.Fx; for (int i = 0; i < l.Count; i++) { var f = l[i]; switch (f.K) { case FxKind.Shot: if (sim.Cur.Asks[0].K is AskKind.Aim or AskKind.Shoot or AskKind.React) Speaker.Say("ui.shot"); break; case FxKind.Hit: Speaker.Say("ui.confirm"); break; case FxKind.Blocked: Say("Wait for the end of the sounds"); break; case FxKind.Done: if (sim.Reveal && f.Target >= 0) Speaker.Say(f.Target == 1 ? "ui.good" : "ui.bad", .8f); break; } } l.Clear();
    }
    // ---- The optional performance overlay. Everything in it is measured, or says that it is not known. ----
    Process? self; double cpu0; long cpuAt; bool gpuOn;
    string Measure()
    {
        var vp = box.Vp.GetViewportRid(); if (!gpuOn) { RenderingServer.ViewportSetMeasureRenderTime(vp, true); gpuOn = true; } self ??= Process.GetCurrentProcess(); self.Refresh(); double cpu = self.TotalProcessorTime.TotalSeconds; long now = Stopwatch.GetTimestamp(); double share = cpuAt == 0 ? double.NaN : (cpu - cpu0) / ((now - cpuAt) / F) / System.Environment.ProcessorCount * 100; cpu0 = cpu; cpuAt = now; double gpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp), fps = Godot.Engine.GetFramesPerSecond(); var e = Speaker.E; var i = Speaker.Info;
        return $"{fps:0} frames a second, typical {log.Pct(.5) * 1000:0.0} ms, slowest in 100 {log.Pct(.99) * 1000:0.0} ms\nProcessor {(double.IsFinite(share) ? $"{share:0}%" : "not known yet")}, graphics {(gpu > 0 ? $"{gpu:0.0} ms a frame" : "not reported")}, memory {self.WorkingSet64 / 1048576.0:0} MB\nSound mixer {(e?.Load ?? 0) * 100:0.0}%, {e?.Active ?? 0} sounds playing, {e?.Dropped ?? 0} dropped, {underAll} dropouts, latest start {worst * 1000:0.0} ms late\nSound buffer {(i != null ? $"{i.BufferMs:0.0} ms" : "closed")}, {Speaker.AheadMs:0} ms queued, driver {(i?.DriverMs is { } m ? $"{m:0.0} ms" : "reports nothing")}, headphones unknown";
    }
    void Finish() { Leave_(); var r = AudioRecord.From(sim, rep.Length, q.Sound, Speaker.Info?.Device ?? "", App.Profile?.Name ?? "", App.Profile?.GameId ?? "", q.InputKind); r.Fresh = fresh; rep.Out = Speaker.Info is { } o ? $"{o.Device}, {o.DeviceRate} Hz, {o.Channels} channels" : ""; q.Done(new() { Sim = sim, Record = r, Replay = rep, Frames = log, Request = q, WorstLate = worst, Underruns = underAll }); }
}
