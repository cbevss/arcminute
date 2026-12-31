using System.Diagnostics;
using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>One saved setup: which game, which mouse, and the numbers the player already uses.</summary>
public partial class SetupScreen : Control
{
    readonly PlayerProfile p; readonly bool isNew, first; VBoxContainer form = null!; readonly Preview view = new(); readonly AngleScale scale = new(); Label turn = null!, warn = null!; VBoxContainer state = null!; Button save = null!; bool measured;
    public SetupScreen(PlayerProfile? edit, bool first)
    {
        this.first = first; isNew = edit == null; p = edit != null ? Json_(edit) : new PlayerProfile { Name = "", GameId = "r6siege", Dpi = 800 }; if (isNew) { Defaults(); var s = DisplayServer.ScreenGetSize(); p.Aspect = Aspect.Common.MinBy(a => Math.Abs(a.Value - s.X / (double)s.Y)).Value; } measured = p.MeasuredGain != null || p.Game == null;
    }
    static PlayerProfile Json_(PlayerProfile a) => System.Text.Json.JsonSerializer.Deserialize<PlayerProfile>(System.Text.Json.JsonSerializer.Serialize(a, Json.Data), Json.Data)!;
    void Defaults() { p.Options.Clear(); p.SightValues.Clear(); p.SightAll = null; p.SightId = ""; p.Checks.Clear(); p.Scale = 1; p.Skills.Clear(); if (p.Game is { } g) { p.Value = p.ValueV = null; p.Fov = g.Fov.Default; p.FovKind = g.Fov.Kind; p.MeasuredGain = p.MeasuredGainV = null; } else { p.Value = p.ValueV = null; p.Fov = 103; p.FovKind = "Horizontal"; } measured = p.Game == null || p.Game.Hip.Model == "unknown"; }
    public override void _Ready()
    {
        form = Ui.Col(16); var list = Ui.Scroll(Ui.Pad(form, 96, 48, 48, 32)); list.SizeFlagsVertical = SizeFlags.ExpandFill; list.SizeFlagsHorizontal = SizeFlags.ExpandFill; warn = Ui.Text("", Ui.T.Body, Look.Accent, true, 760); save = Ui.Button(first ? "Save and continue" : "Save setup", Save, "Primary"); var end = Ui.Panel(Ui.Pad(Ui.Row(18, save, first ? Ui.Button("Skip for now", () => { App.Me(); App.Open("home"); }, "Outline", "Everything opens without a setup. You play with a full turn in 40 cm until you enter your own.") : Ui.Button("Cancel", () => App.Go(new SetupsScreen()), "Outline"), warn.Grow()), 80, 0, 0, 0), Look.Ink, 16); var left = Ui.Col(0, list, end); left.CustomMinimumSize = new(Ui.W(980), 0); left.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; var stage = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill }; view.SetAnchorsPreset(LayoutPreset.FullRect); stage.AddChild(view); stage.AddChild(scale); turn = Ui.Text("", Ui.T.Lead); state = Ui.Col(4); var foot = Ui.Col(6, turn, state); stage.AddChild(foot);
        // The picture takes the height its shape needs, then the scale and the notes follow it.
        stage.Resized += Place; Place(); void Place() { var z = stage.Size; float h = Math.Min((float)(z.X / (p.Stretch ? 16 / 9.0 : p.Aspect)), z.Y - 330); view.SetAnchorsPreset(LayoutPreset.TopLeft); view.Position = Vector2.Zero; view.Size = new(z.X, h); scale.Position = new(0, h + 26); scale.Size = new(z.X, 96); foot.Position = new(8, h + 140); foot.Size = new(z.X - 56, 180); } place = Place;
       
        var row = Ui.Row(0, left, stage); row.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(row); Fill(); view.Show(Catalogue.Find("r6siege.two_heights")!.Value.Drill); Update();
    }
    void Fill()
    {
        form.Clear(); var g = p.Game; form.Add(Ui.Text(first ? "Set up your game" : isNew ? "New setup" : "Edit setup", Ui.T.Title)); if (first) form.Add(Ui.Text("Enter the settings you play with now. Everything stays on this PC.", Ui.T.Lead, Look.Muted, true, 780)); form.Add(Ui.Gap(0, 6));
        var ids = Games.All.Select(x => x.Id).Append("custom").ToList(); form.Add(Ui.Field("Game", Ui.Choice(Games.All.Select(x => x.Name).Append("Another game (measured turn)").ToList(), ids.IndexOf(p.GameId), i => { p.GameId = ids[i]; Defaults(); Fill(); Update(); }, 420)));
        form.Add(Ui.Field("Mouse DPI", Ui.Number(p.Dpi, 50, 64000, v => { p.Dpi = v; if (measured) Measure(); Update(); }), "From your mouse software"));
        if (g != null && g.Hip.Model != "unknown") form.Add(Ui.Field("I know my in-game value", Ui.Toggle("", !measured, on => { measured = !on; if (on) { p.MeasuredGain = p.MeasuredGainV = null; } else Measure(); Fill(); Update(); })));
        if (!measured && g != null)
        {
            var h = g.Hip; form.Add(Ui.Field(h.Setting, Ui.Number(p.Value, h.Min, h.Max, v => { p.Value = v; Update(); }), $"{Fmt.Num(h.Min)} to {Fmt.Num(h.Max)}, steps of {Fmt.Num(h.Step)}. The game starts at {Fmt.Num(h.Default)}")); if (h.VerticalSetting != null) form.Add(Ui.Field(h.VerticalSetting, Ui.Number(p.ValueV, h.Min, h.Max, v => { p.ValueV = v; Update(); }, "", 150, true, () => { p.ValueV = null; Update(); }), "Leave empty to match horizontal")); foreach (var o in g.Options) form.Add(Ui.Field(o.Name, Ui.Number(p.Options.TryGetValue(o.Id, out var ov) ? ov : o.Default, 1e-6, 1e4, v => { p.Options[o.Id] = v; Update(); }), o.Note));
            form.Add(Ui.Field("Check it with a ruler", Ui.Button(p.Checks.Count == 0 ? "Add a measured turn" : $"Measured turns ({p.Checks.Count})", () => Keep(new RulerScreen(p, back: Back)), ""), "Turns this formula into one confirmed on your PC"));
        }
        else { form.Add(Ui.Field("Measured turn", Ui.Number(trialDeg, 10, 3600, v => { trialDeg = v; Measure(); Update(); }, "degrees", 110), "How far the view turned in your game")); form.Add(Ui.Field("Mouse travel to the right", Ui.Number(cmR, 0.5, 500, v => { cmR = v; Measure(); Update(); }, "cm", 110), "Slide between two marks on your desk")); form.Add(Ui.Field("Mouse travel to the left", Ui.Number(cmL, 0.5, 500, v => { cmL = v; Measure(); Update(); }, "cm", 110, true, () => { cmL = null; Measure(); Update(); }), "Repeat the other way to catch errors")); form.Add(Ui.Field("No sensitivity yet?", Ui.Button("Find a comfortable turn", () => Keep(new ComfortScreen(p, Back)), ""), "A one-minute exercise picks a starting point")); }
        if (g != null) Sights(g); form.Add(Ui.Rule()); string kind = g?.Fov.Setting ?? "Field of view"; form.Add(Ui.Field(kind, Ui.Number(p.Fov, Math.Max(20, g?.Fov.Min ?? 20), Math.Min(170, g?.Fov.Max ?? 170), v => { p.Fov = v; Update(); }, "degrees", 110), g?.Fov.Fixed == true ? "Fixed by the game" : null)); if (g == null) { var kinds = new[] { ("Horizontal", "Horizontal, at my aspect ratio"), ("Vertical", "Vertical"), ("Hor43", "Horizontal, measured at 4:3"), ("Hor169", "Horizontal, measured at 16:9") }; form.Add(Ui.Field("What that number means", Ui.Choice(kinds.Select(k => k.Item2).ToList(), Array.FindIndex(kinds, k => k.Item1 == p.FovKind), i => { p.FovKind = kinds[i].Item1; Update(); }, 340))); }
        var asp = Aspect.Common; form.Add(Ui.Field("Aspect ratio in game", Ui.Choice(asp.Select(a => a.Name).ToList(), Array.FindIndex(asp, a => Math.Abs(a.Value - p.Aspect) < 0.01), i => { p.Aspect = asp[i].Value; Fill(); Update(); }, 160))); var scr = DisplayServer.ScreenGetSize(); if (Math.Abs(p.Aspect - scr.X / (double)scr.Y) > 0.03) form.Add(Ui.Field("Fill the screen", Ui.Toggle("Stretch the picture", p.Stretch, on => { p.Stretch = on; Update(); }), "Off keeps black bars"));
        form.Add(Ui.Rule(), Ui.Field("Usable mouse pad width", Ui.Number(p.PadCm, 5, 200, v => { p.PadCm = v; Update(); }, "cm", 110), "Tests never suggest a half turn wider than this")); form.Add(Ui.Field("Invert", Ui.Row(24, Ui.Toggle("Left and right", p.InvertX, v => p.InvertX = v), Ui.Toggle("Up and down", p.InvertY, v => p.InvertY = v)))); form.Add(Ui.Field("Name", Text(p.Name, v => p.Name = v, p.Game?.Name ?? "My setup"), "Optional, to tell setups apart")); form.Add(Ui.Field("Mouse", Text(p.Mouse, v => p.Mouse = v, "Optional")));
    }
    /// <summary>The aim sensitivity of every sight, as the game's own menu has it. Which sight to train with is chosen before each drill.</summary>
    void Sights(GameProfile g)
    {
        var known = g.Sights.Where(s => s.Model != "unknown").ToList(); if (g.Sights.Count == 0) return; form.Add(Ui.Rule(), Ui.Text("Aiming down sights", Ui.T.Head)); if (known.Count == 0) { form.Add(Ui.Text("How this game scales aiming is not documented, so drills match the turn to the size of the picture.", Ui.T.Small, Look.Muted, true, 760)); return; }
        if (g.AimMode is { } m) { form.Add(Ui.Field(m.Setting, Ui.Choice(new[] { "Global", "Custom" }, p.SightAll == null ? 1 : 0, i => { p.SightAll = i == 0 ? p.SightAll ?? known[0].Default : null; Fill(); Update(); }, 200), "Custom has a value for each magnification")); if (p.SightAll is double all) { form.Add(Ui.Field(m.Global, Ui.Number(all, known[0].Min, known[0].Max, v => { p.SightAll = v; Update(); }), $"{Fmt.Num(known[0].Min)} to {Fmt.Num(known[0].Max)}, used for every sight")); return; } }
        // Several sights can share one setting in the game. Then it is asked for once.
        foreach (var s in known.GroupBy(s => s.Setting)) { var l = s.ToList(); var q = l[0]; form.Add(Ui.Field(q.Setting != "" ? q.Setting : q.Name, Ui.Number(p.SightValue(q), q.Min, q.Max, v => { foreach (var x in l) p.SightValues[x.Id] = v; Update(); }), $"{Fmt.Num(q.Min)} to {Fmt.Num(q.Max)}{(l.Count > 1 ? ", for " + string.Join("; ", l.Select(x => x.Name)) : "")}")); }
        foreach (var s in known.Where(s => g.AimMode != null && s.Note != "").GroupBy(s => s.Note)) form.Add(Ui.Text($"{string.Join(", ", s.Select(x => Guns.SightName(x.Id)))}: {s.Key}", Ui.T.Small, Look.Muted, true, 760));
    }
    static LineEdit Text(string v, Action<string> f, string hint) { var e = new LineEdit { Text = v, PlaceholderText = hint, CustomMinimumSize = new(Ui.W(340), 0), MaxLength = 40 }; e.TextChanged += s => f(s.Trim()); return e; }
    double trialDeg = 360; double? cmR, cmL;
    void Measure() { if (cmR is not double r && cmL is not double) { if (p.MeasuredGain == null) { p.Value = null; } return; } var l = new List<(double, double, bool)>(); if (cmR is double a) l.Add((trialDeg, a, true)); if (cmL is double b) l.Add((trialDeg, b, false)); try { p.MeasuredGain = p.MeasuredGainV = Sens.Measured(l, p.Dpi).Gain; } catch (ArgumentOutOfRangeException) { p.MeasuredGain = null; } }
    void Keep(Control next) { App.Go(next, false); } void Back() { App.Go(new SetupScreen(p, first) { KeepNew = isNew || KeepNew }, false); } public bool KeepNew;
    Action? place;
    void Update()
    {
        place?.Invoke();
        bool ok = p.Ready; if (ok) try { ok = p.GainH is >= Sens.MinGain and <= Sens.MaxGain && p.Cm360 is > 0.5 and < 5000; } catch (ArgumentOutOfRangeException) { ok = false; } save.Disabled = !ok; double cm = ok ? p.Cm360 : 0; warn.Text = !ok ? measured ? "Enter how far your mouse travels for that turn." : p.Value == null ? "Enter your in-game sensitivity." : "This value cannot be used. Check the number." : cm < 8 ? $"A full turn in {cm:0.0} cm is very fast. Check your DPI and value." : cm > 150 ? $"A full turn takes {cm:0} cm. Check your DPI and value." : ""; if (measured && cmR is double r && cmL is double l && Math.Abs(r - l) / ((r + l) / 2) > 0.03) warn.Text = $"The two directions differ by {Math.Abs(r - l) / ((r + l) / 2):P0}. Measure again before you trust this.";
        // Asking for a missing value is a hint. A value that looks wrong is a warning.
        warn.AddThemeColorOverride("font_color", !ok && (measured ? cmR == null && cmL == null : p.Value == null) ? Look.Muted : Look.Accent);
        turn.Text = ok ? $"{cm:0.0} cm for a full turn, {cm / 4:0.0} cm for a quarter turn" : "No turn distance yet"; view.VFov = p.VFov; view.Aspect = p.Aspect; view.Stretch = p.Stretch; if (ok) scale.Set(p.HFov, cm); scale.Visible = ok; state.Clear(); if (p.Game is { } g) foreach (var c in new[] { Coverage.Hip(g, p) }) state.Add(Ui.Text($"{c.Capability}: {Fmt.State(c.State).ToLower()}. {c.Reasons.FirstOrDefault()}", Ui.T.Small, Look.Muted, true).Grow()); else state.Add(Ui.Text("Calibrated from your own measurement. Results are given as turn distance.", Ui.T.Small, Look.Muted));
    }
    public override void _Process(double d) { scale.PicW = view.Image.Size.X; scale.MidX = view.Image.Position.X + view.Image.Size.X / 2; }
    void Save()
    {
        var st = App.Store; p.Starter = false; if (p.Name == "") p.Name = p.Game?.Name ?? "My setup"; int i = st.Profiles.FindIndex(x => x.Id == p.Id); if (i >= 0) { var old = st.Profiles[i]; if (old.Ready && Math.Abs(old.GainH / p.GainH - 1) > 0.002) p.Saved.Add(new() { When = DateTime.UtcNow.ToString("o"), Gain = old.GainH, Value = old.Value, Note = "Before an edit" }); st.Profiles[i] = p; } else { st.Profiles.RemoveAll(x => x.Starter); st.Profiles.Add(p); } st.Settings.ActiveProfile = p.Id; st.Settings.SetupDone = true; st.SaveProfiles(); st.SaveSettings(); App.Open("home");
    }
}

public partial class SetupsScreen : Control
{
    public override void _Ready()
    {
        var c = Ui.Col(10, Ui.Row(24, Ui.Text("Setups", Ui.T.Title), Ui.Spring(), Ui.Button("New setup", () => App.Go(new SetupScreen(null, false), false), "Primary")), Ui.Text("One per game, mouse and DPI. Tests stay tied to the setup they were made with.", Ui.T.Lead, Look.Muted), Ui.Gap(0, 12)); var st = App.Store;
        foreach (var p in st.Profiles.ToList())
        {
            bool on = p == App.Profile; var g = p.Game; string val = p.MeasuredGain != null || p.Value == null ? "Measured turn" : $"{g!.Hip.Setting} {Fmt.Num(p.Value.Value)}" + (p.ValueV is double v ? $", vertical {Fmt.Num(v)}" : ""); var text = Ui.Col(3, Ui.Text(p.Name + (on ? " (active)" : ""), Ui.T.Head), Ui.Text($"{g?.Name ?? "Another game"}. {val}, {p.Dpi:0} DPI, {(p.Ready ? $"{p.Cm360:0.0} cm for a full turn" : "not ready")}{(p.Mouse != "" ? ", " + p.Mouse : "")}", Ui.T.Body, Look.Muted)); var row = Ui.Row(12, text.Grow()); if (!on) row.Add(Ui.Button("Use this", () => { st.Settings.ActiveProfile = p.Id; st.SaveSettings(); App.Open("home"); })); row.Add(Ui.Button("Edit", () => App.Go(new SetupScreen(p, false), false)), Ui.Button("Check the turn", () => { st.Settings.ActiveProfile = p.Id; st.SaveSettings(); App.Go(new TurnCheckScreen(p, () => App.Go(new SetupsScreen())), false); }), Ui.Button("Duplicate", () => { var d = System.Text.Json.JsonSerializer.Deserialize<PlayerProfile>(System.Text.Json.JsonSerializer.Serialize(p, Json.Data), Json.Data)!; d.Id = Guid.NewGuid().ToString("N")[..10]; d.Name = p.Name + " copy"; st.Profiles.Add(d); st.SaveProfiles(); App.Go(new SetupsScreen()); })); if (st.Profiles.Count > 1) row.Add(Ask.Button("Delete", $"Delete the setup {p.Name}? Its past results stay in your history.", "Delete setup", () => { st.Profiles.Remove(p); if (on) st.Settings.ActiveProfile = st.Profiles[0].Id; st.SaveProfiles(); st.SaveSettings(); App.Go(new SetupsScreen()); })); c.Add(Ui.Pad(row, 0, 12), Ui.Rule());
            if (p.Saved.Count > 0) { var h = Ui.Col(4); foreach (var s in p.Saved.AsEnumerable().Reverse().Take(6)) { var sv = s; h.Add(Ui.Row(14, Ui.Text($"{Fmt.When(s.When)}: {(s.Value is double q ? Fmt.Num(q) + ", " : "")}{Sens.Cm360(s.Gain, p.Dpi):0.0} cm. {s.Note}", Ui.T.Body, Look.Muted), s.Sight == "" ? Ui.Button("Restore", () => { p.Saved.Add(new() { When = DateTime.UtcNow.ToString("o"), Gain = p.GainH, Value = p.Value, Note = "Before restoring" }); if (sv.Value is double q2 && p.Game != null) { double k = p.ValueV is double pv && p.Value is double hv && hv > 0 ? pv / hv : 1; p.Value = q2; if (p.ValueV != null) p.ValueV = Adapter.Quantise(q2 * k, p.Game.Hip.Min, p.Game.Hip.Max, p.Game.Hip.Step); p.MeasuredGain = p.MeasuredGainV = null; } else p.MeasuredGain = p.MeasuredGainV = sv.Gain; st.SaveProfiles(); App.Go(new SetupsScreen()); }, "Quiet") : null)); } c.Add(Fold.Make("Earlier values", h)); }
        }
        var sc = Ui.Scroll(Ui.Pad(c, 96, 48)); sc.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(sc);
    }
}

/// <summary>A section that opens in place.</summary>
public static class Fold { public static Control Make(string title, Control body, bool open = false) { body.Visible = open; var b = new Button { ThemeTypeVariation = "Quiet", Text = (open ? "Hide " : "Show ") + Lower(title), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin }; b.Pressed += () => { Sfx.Click(); body.Visible = !body.Visible; b.Text = (body.Visible ? "Hide " : "Show ") + Lower(title); }; return Ui.Col(6, b, body); } static string Lower(string s) => char.ToLower(s[0]) + s[1..]; }
/// <summary>A confirmation shown in place of the button that asked for it.</summary>
public static class Ask { public static Control Button(string label, string question, string yes, Action act, Func<bool>? needed = null) { var box = Ui.Row(10); void Idle() { box.Clear(); box.Add(Ui.Button(label, () => { if (needed != null && !needed()) { act(); return; } box.Clear(); var no = Ui.Button("Keep", Idle, "Quiet"); box.Add(Ui.Text(question, Ui.T.Body, null, true, 380), Ui.Button(yes, act), no); no.GrabFocus(); })); } Idle(); return box; } }

/// <summary>Ruler checks made inside the player's own game, used to calibrate the published formula.</summary>
public partial class RulerScreen : Control
{
    readonly PlayerProfile p; readonly Action back; double deg = 360, cm, val; bool right = true; VBoxContainer list = null!; public RulerScreen(PlayerProfile p, Action back) { this.p = p; this.back = back; val = p.Value ?? 1; }
    public override void _Ready()
    {
        var g = p.Game!; list = Ui.Col(8); var c = Ui.Col(16, Ui.Text("Measure a turn in your game", Ui.T.Title), Ui.Text("Put two marks on your desk. In the game, line the crosshair up with something small, slide the mouse from one mark to the other, and note how far the view turned. If a full turn does not fit on your pad, use a half or quarter turn. Do it once to each side.", Ui.T.Lead, Look.Muted, true, 900), Ui.Gap(0, 6), Ui.Field(g.Hip.Setting, Ui.Number(val, g.Hip.Min, g.Hip.Max, v => val = v), "The value set in the game while you measured"), Ui.Field("The view turned", Ui.Number(deg, 10, 3600, v => deg = v, "degrees", 110)), Ui.Field("The mouse moved", Ui.Number(null, 0.5, 500, v => cm = v, "cm", 110)), Ui.Field("Direction", Ui.Choice(new[] { "To the right", "To the left" }, 0, i => right = i == 0, 180)), Ui.Button("Add this measurement", () => { if (cm <= 0) { App.Toast("Enter how far the mouse moved."); return; } p.Checks.Add(new() { Value = val, Degrees = deg, Cm = cm, Dpi = p.Dpi, Right = right }); Fill(); }, ""), Ui.Gap(0, 6), list, Ui.Button("Back to setup", back, "Primary")); var s = Ui.Scroll(Ui.Pad(c, 96, 64)); s.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(s); Fill();
    }
    void Fill()
    {
        list.Clear(); var g = p.Game!; foreach (var k in p.Checks.ToList()) { double real = Sens.GainMeasured(k.Degrees, k.Cm, k.Dpi), model = p.Scale * Adapter.Forward(g.Hip, k.Value, p.Options, g.Options, p.Fov); list.Add(Ui.Row(18, Ui.Text($"{Fmt.Num(k.Value)}, {k.Degrees:0}° {(k.Right ? "right" : "left")} in {k.Cm:0.0} cm. The formula gives {Sens.Cm360(model, k.Dpi) * k.Degrees / 360:0.0} cm, a difference of {Math.Abs(real / model - 1):P1}."), Ui.Button("Remove", () => { p.Checks.Remove(k); Fill(); }, "Quiet"))); } if (p.CheckState() is not { } s) return;
        bool both = p.Checks.Any(x => x.Right) && p.Checks.Any(x => !x.Right); list.Add(Ui.Text(s.Ok ? "Your measurements agree with the formula. This setup is now calibrated." : !both ? "Add a turn in the other direction to finish the check." : "Your measurements disagree with the formula by more than 3%. Check your DPI and measure again, or use your own measurement.", Ui.T.Lead, null, true, 900)); if (!s.Ok && both) list.Add(Ui.Button("Use my measurement", () => { p.Scale = s.Correction; Fill(); })); if (p.Scale != 1) list.Add(Ui.Row(14, Ui.Text($"The formula is corrected by {(p.Scale - 1) * 100:+0.0;-0.0}% to match your ruler.", Ui.T.Body, Look.Muted), Ui.Button("Remove the correction", () => { p.Scale = 1; Fill(); }, "Quiet")));
    }
}

/// <summary>Base for exercises that read the mouse and turn a camera without running a drill.</summary>
public abstract partial class LookScreen : Control
{
    protected readonly RangeBox Box = new(); protected readonly PlayerProfile P; protected double Yaw, Pitch; protected long Counts, CountsY; protected bool Live; protected double Gain; protected readonly Scenario S; readonly long f = Stopwatch.Frequency; public LookScreen(PlayerProfile p, string drill = "shared.flick_field") { P = p; S = Scenario.Build(Catalogue.Find(drill)!.Value.Drill, Level.Standard, 5); Gain = p.Ready ? p.GainH : 0.03; }
    protected void Setup() { Box.SetAnchorsPreset(LayoutPreset.FullRect); Box.Aspect = P.Aspect; Box.Stretch = P.Stretch; AddChild(Box); Box.View.Load(S); Render(); }
    protected void Capture() { Live = true; Input.UseAccumulatedInput = false; Input.MouseMode = Input.MouseModeEnum.Captured; if (App.Store.Settings.Input.Backend == "raw") App.Raw?.Start(); } protected void Release() { Live = false; App.Raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; }
    protected abstract void Click(); protected virtual void Step(double d) { } protected virtual void Lost() { }
    void Turn(int dx, int dy) { Counts += dx; CountsY += dy; Yaw += (P.InvertX ? -dx : dx) * Gain; Pitch = Math.Clamp(Pitch + (P.InvertY ? dy : -dy) * Gain, -89, 89); }
    public override void _Input(InputEvent e) { if (!Live) return; if (e is InputEventMouseMotion m && App.Raw is not { Active: true }) Turn((int)Math.Round(m.ScreenRelative.X), (int)Math.Round(m.ScreenRelative.Y)); else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventKey { Pressed: true, Echo: false, Keycode: Key.Space or Key.Enter }) { if (e is not InputEventMouseButton || App.Raw is not { Active: true }) Click(); } else if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Release(); Lost(); } GetViewport().SetInputAsHandled(); }
    public override void _Process(double d) { if (Live && App.Raw is { Active: true } raw) { raw.Ensure(); while (raw.TryRead(Stopwatch.GetTimestamp(), out var r)) { Turn(r.Dx, r.Dy); if ((r.Buttons & (RawMouse.Swapped ? 4 : 1)) != 0) Click(); } } Step(d); Render(); } protected virtual void Render() => Box.View.Draw(S, 0, -1, S.StartPos + Vec3.Up * S.Rig.Eye, Yaw, Pitch, P.VFov);
    public override void _Notification(int w) { if (Live && (w == NotificationApplicationFocusOut || w == NotificationWMWindowFocusOut)) { Release(); Callable.From(() => { if (IsInsideTree()) Lost(); }).CallDeferred(); } } public override void _ExitTree() { if (Live) Release(); _ = f; }
}

/// <summary>Checks the trainer itself: the same desk distance must give the angle the setup promises.</summary>
public partial class TurnCheckScreen : LookScreen
{
    readonly Action back; double cm = 20; readonly List<(bool Right, double Counts)> done = new(); Label msg = null!; PanelContainer panel = null!; VBoxContainer body = null!; bool moving; public TurnCheckScreen(PlayerProfile p, Action back) : base(p) => this.back = back;
    public override void _Ready() { Setup(); body = Ui.Col(14); panel = Ui.Panel(body, new(Look.Ink, 0.93f), 44); panel.SetAnchorsAndOffsetsPreset(LayoutPreset.LeftWide); panel.CustomMinimumSize = new(Ui.W(820), 0); AddChild(panel); msg = Ui.Text("", Ui.T.Head); msg.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 60); msg.GrowHorizontal = GrowDirection.Both; msg.HorizontalAlignment = HorizontalAlignment.Center; msg.AddThemeConstantOverride("outline_size", 8); msg.AddThemeColorOverride("font_outline_color", Look.Ink); AddChild(msg); Fill(); }
    void Fill()
    {
        body.Clear(); panel.Visible = true; msg.Text = ""; body.Add(Ui.Text("Check the turn", Ui.T.Title), Ui.Text("Put two marks on your desk and measure the gap. Click at the first mark, slide to the second without lifting, and click again.", Ui.T.Lead, Look.Muted, true, 700), Ui.Field("Gap between the marks", Ui.Number(cm, 3, 200, v => cm = v, "cm", 110), null, 240)); double want = 360 * cm / P.Cm360;
        foreach (var (r, n) in done) body.Add(Ui.Text($"To the {(r ? "right" : "left")}: the view turned {n * Gain:0.0}°. Your setup promises {want:0.0}°.")); if (done.Count >= 2) { double R = done.Where(d => d.Right).Select(d => d.Counts).DefaultIfEmpty(double.NaN).Average(), L = done.Where(d => !d.Right).Select(d => d.Counts).DefaultIfEmpty(double.NaN).Average(), m = done.Average(d => d.Counts), dpi = m / (cm / 2.54), off = dpi / P.Dpi - 1; bool both = double.IsFinite(R) && double.IsFinite(L), split = both && Math.Abs(R - L) / m > 0.03; body.Add(Ui.Text(!both ? "Repeat it in the other direction." : split ? $"The two directions differ by {Math.Abs(R - L) / m:P1}. Use a lighter touch and keep the mouse straight, then repeat." : Math.Abs(off) <= 0.03 ? $"It matches within {Math.Abs(off):P1}. This setup turns the right distance." : $"The mouse sent {dpi:0} counts per inch by your ruler, but this setup says {P.Dpi:0}.", Ui.T.Lead, null, true, 700)); if (both && !split && Math.Abs(off) > 0.03) body.Add(Ui.Button($"Use {Math.Round(dpi):0} DPI in this setup", () => { P.Dpi = Math.Round(dpi); if (App.Store.Profiles.Contains(P)) App.Store.SaveProfiles(); done.Clear(); App.Toast("DPI updated. Repeat the check to confirm it."); Fill(); })); }
        body.Add(Ui.Gap(0, 6), Ui.Row(12, Ui.Button(done.Count == 0 ? "Start" : "Measure again", () => { panel.Visible = false; Yaw = Pitch = 0; moving = false; msg.Text = "Mouse on the first mark. Click."; Capture(); }, "Primary"), done.Count > 0 ? Ui.Button("Clear", () => { done.Clear(); Fill(); }, "Outline") : null, Ui.Button("Done", back, "Outline")));
    }
    protected override void Click() { if (!moving) { moving = true; Counts = 0; Yaw = Pitch = 0; msg.Text = "Slide to the second mark. Click."; return; } if (Math.Abs(Counts) < 20) return; done.Add((Counts > 0, Math.Abs(Counts))); Release(); Fill(); } protected override void Lost() => Fill();
}

/// <summary>For players without a setting: six natural half turns choose a comfortable starting gain.</summary>
public partial class ComfortScreen : LookScreen
{
    readonly Action back; readonly List<double> turns = new(); Label msg = null!; public ComfortScreen(PlayerProfile p, Action back) : base(p) { this.back = back; Gain = 180 * 2.54 / (p.Dpi * 20); }
    public override void _Ready() { Setup(); msg = Ui.Text("", Ui.T.Head, null, true, 900); msg.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 90); msg.GrowHorizontal = GrowDirection.Both; msg.HorizontalAlignment = HorizontalAlignment.Center; msg.AddThemeConstantOverride("outline_size", 10); msg.AddThemeColorOverride("font_outline_color", Look.Ink); AddChild(msg); Counts = 0; Say(); Capture(); }
    void Say() => msg.Text = $"Turn {(turns.Count % 2 == 0 ? "right" : "left")} as far as your hand moves comfortably in one swipe, then click. {turns.Count + 1} of 6. The view is only a rough guide.";
    protected override void Click() { double n = Math.Abs(Counts); if (n < P.Dpi / 2.54 * 2) { App.Toast("That was under 2 cm. Make a full, relaxed swipe."); Counts = 0; return; } turns.Add(n); Counts = 0; Yaw = 0; if (turns.Count < 6) { Say(); return; } Release(); double gain = 180 / Num.Median(turns); if (P.Game is { } g && g.Hip.Model != "unknown" && P.Native(gain) is { } nv) { P.Value = nv.Value; if (g.Hip.VerticalSetting != null) P.ValueV = nv.Value; P.MeasuredGain = P.MeasuredGainV = null; App.Toast($"Starting point: {g.Hip.Setting} {Fmt.Num(nv.Value)}. One relaxed swipe is a half turn."); } else { P.MeasuredGain = P.MeasuredGainV = gain; App.Toast("Starting point saved. One relaxed swipe is a half turn."); } back(); }
    protected override void Lost() => back();
}
