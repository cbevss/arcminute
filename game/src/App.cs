using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

public partial class App : Node
{
    public static App I = null!; public static Store Store = null!; public static Arcminute.Core.Audio.AudioStore Audio = null!; public static RawMouse? Raw; public static List<PackDoc> UserPacks = new(); public static PlayerProfile? Profile => Store.Active;
    public static string DataDir { get; private set; } = ""; Control root = null!, host = null!; Label toast = null!; PanelContainer toastBox = null!; double toastEnd; Control? screen; Control? nav; readonly List<(string Id, Button B)> tabs = new(); public static bool PadLast;
    public static readonly (string Id, string Name, Func<Control> Make)[] Places =
    {
        ("home", "Home", () => new HomeScreen()), ("drills", "Drills", () => new DrillsScreen()), ("audio", "Audio Training", () => new AudioScreen()), ("test", "Sensitivity test", () => new TestScreen()), ("progress", "Progress", () => new ProgressScreen()), ("convert", "Convert", () => new ConvertScreen()), ("editor", "Editor", () => new EditorScreen()), ("compete", "Compete", () => new CompeteScreen()), ("settings", "Settings", () => new SettingsScreen()),
    };

    public override void _Ready()
    {
        I = this; var args = OS.GetCmdlineUserArgs(); string exe = Path.GetDirectoryName(OS.GetExecutablePath()) ?? "."; int di = Array.IndexOf(args, "--data"); DataDir = di >= 0 && di + 1 < args.Length ? Path.GetFullPath(args[di + 1]) : !OS.HasFeature("editor") && File.Exists(Path.Combine(exe, "portable.txt")) ? Path.Combine(exe, "data") : ProjectSettings.GlobalizePath("user://"); GetTree().AutoAcceptQuit = false; Input.IgnoreJoypadOnUnfocusedApplication = true;
#if DEBUG
        if (args.Contains("--shots")) { Speaker.Silent = true; var w = GetWindow(); w.Unfocusable = true; w.Borderless = true; }
#endif
       
        PadMenus(); Store = new Store(DataDir); UserPacks = Store.UserPacks(); Audio = new(Store); Binds.Load(Store.Settings); Sfx.Init(this, Store.Settings.Audio); Look.ApplyPlace(Theme_()); if (OperatingSystem.IsWindows()) Raw = new RawMouse((nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle)); ApplyVideo();
        root = new Control { Theme = Look.Build() }; root.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(root); var bg = new ColorRect { Color = Look.Surface, MouseFilter = Control.MouseFilterEnum.Ignore }; bg.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(bg); host = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; host.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(host);
        nav = Nav(); root.AddChild(nav); toast = Ui.Text("", Ui.T.Body, null, true, 520); toastBox = Ui.Panel(toast, Look.Raised, 18, Look.Line); toastBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 48); toastBox.GrowVertical = Control.GrowDirection.Begin; toastBox.GrowHorizontal = Control.GrowDirection.Both; toastBox.Visible = false; toastBox.MouseFilter = Control.MouseFilterEnum.Ignore; root.AddChild(toastBox);
        if (Store.Settings.SetupDone && Profile is { Ready: true }) Open("home"); else Go(new SetupScreen(null, true), false); if (Store.Warnings.Count > 0) Toast(string.Join("\n", Store.Warnings.Take(3)));
        int run = Array.IndexOf(args, "--perf"); if (run >= 0) PerfCheck.FromCommandLine(args);
#if DEBUG
        Shots.Start(args);
#endif
    }
    public static string Theme_() => Store.Settings.Access.HighContrast ? "contrast" : Store.Settings.Access.LowDistraction ? "night" : Store.Settings.Theme;
    Control Nav()
    {
        var word = Ui.Text(Brand.Name, Ui.T.Strong); var bar = new PanelContainer(); var sb = Look.Panel(new(Look.Ink, 0.92f), 0, null, 0); bar.AddThemeStyleboxOverride("panel", sb); bar.SetAnchorsPreset(Control.LayoutPreset.TopWide); var row = Ui.Row(30, new Mark { CustomMinimumSize = new(34, 34), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, word, Ui.Gap(18)); foreach (var p in Places) { var b = new Button { Text = p.Name, ThemeTypeVariation = "Tab", ToggleMode = true }; var id = p.Id; b.Pressed += () => { Sfx.Click(); Open(id); }; tabs.Add((id, b)); row.AddChild(b); } var quit = Ui.Button("Quit", Quit, "Quiet"); row.Add(Ui.Spring(), quit); quit.Ready += () => { var end = tabs[^1].B; end.FocusNeighborRight = end.GetPathTo(quit); quit.FocusNeighborLeft = quit.GetPathTo(end); }; bar.AddChild(Ui.Pad(row, 40, 8, 28, 8)); void Fit() { float w = GetViewport().GetVisibleRect().Size.X; word.Visible = w >= 1300; row.AddThemeConstantOverride("separation", w >= 1300 ? 30 : 18); } GetViewport().SizeChanged += Fit; Fit(); return bar;
    }
    public const int NavH = 64;
    public static void Open(string id) { var p = Places.First(x => x.Id == id); Go(p.Make(), true); foreach (var (t, b) in I.tabs) b.SetPressedNoSignal(t == id); }
    /// <summary>Swap the visible screen. Screens without the navigation bar own the whole window.</summary>
    public static void Go(Control c, bool chrome = true) { var a = I; if (a.screen != null) { a.host.RemoveChild(a.screen); a.screen.QueueFree(); } a.screen = c; c.SetAnchorsPreset(Control.LayoutPreset.FullRect); if (chrome && c is not HomeScreen) c.OffsetTop = NavH; a.nav!.Visible = chrome; a.host.AddChild(c); if (!chrome) foreach (var (_, b) in a.tabs) b.SetPressedNoSignal(false); }
    public static Control? Current => I.screen;
    public static void Toast(string s) { I.toast.Text = s; I.toastBox.Visible = true; I.toastEnd = Time.GetTicksMsec() / 1000.0 + 3 + s.Length * 0.04; }
    public override void _Process(double d) { Speaker.Tick(); if (toastBox.Visible && Time.GetTicksMsec() / 1000.0 > toastEnd) toastBox.Visible = false; }
    public override void _Notification(int w) { if (w == NotificationWMCloseRequest) Quit(); } public static void Quit() { Raw?.Dispose(); Speaker.Close(); I.GetTree().Quit(); }
    public override void _UnhandledInput(InputEvent e)
    {
        PadLast = e is InputEventJoypadButton or InputEventJoypadMotion; if (screen is Runner or AudioRunner) return; var vp = GetViewport(); if (vp.GuiGetFocusOwner() == null && (e.IsActionPressed("ui_down") || e.IsActionPressed("ui_up") || e.IsActionPressed("ui_left") || e.IsActionPressed("ui_right") || e.IsActionPressed("ui_focus_next"))) { foreach (var n in (screen ?? root).FindChildren("*", "BaseButton", true, false)) if (n is BaseButton { Disabled: false } b && b.IsVisibleInTree()) { b.GrabFocus(); vp.SetInputAsHandled(); return; } }
        if (e is InputEventJoypadButton { Pressed: true } j && nav!.Visible && j.ButtonIndex is JoyButton.LeftShoulder or JoyButton.RightShoulder) { int i = tabs.FindIndex(t => t.B.ButtonPressed), n = tabs.Count; Open(tabs[(Math.Max(0, i) + (((InputEventJoypadButton)e).ButtonIndex == JoyButton.LeftShoulder ? n - 1 : 1)) % n].Id); }
        if (e.IsActionPressed("ui_cancel")) { vp.SetInputAsHandled(); Back(); return; }
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.F11 }) { var v = Store.Settings.Video; v.Mode = v.Mode == "windowed" ? "borderless" : "windowed"; Store.SaveSettings(); ApplyVideo(); }
    }
    /// <summary>A and B work in menus as people expect, whatever the engine's own defaults are.</summary>
    static void PadMenus() { foreach (var (act, b) in new[] { ("ui_accept", JoyButton.A), ("ui_cancel", JoyButton.B) }) if (!InputMap.ActionGetEvents(act).Any(e => e is InputEventJoypadButton j && j.ButtonIndex == b)) InputMap.ActionAddEvent(act, new InputEventJoypadButton { ButtonIndex = b, Device = -1 }); }
    static readonly string[] Leave = { "Keep", "Not now", "Cancel", "Back", "Done", "Close", "Leave" };
    /// <summary>Escape or B: press whatever leaves this screen, or go Home from a main page.</summary>
    static void Back()
    {
        var all = I.screen?.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.IsVisibleInTree() && !b.Disabled).ToList(); if (all == null) return;
        foreach (var w in Leave) if (all.FirstOrDefault(b => b.Text == w) is { } hit) { hit.EmitSignal(BaseButton.SignalName.Pressed); return; }
        if (all.FirstOrDefault(b => b.Text.StartsWith("Leave ")) is { } go) { go.EmitSignal(BaseButton.SignalName.Pressed); return; }
        if (I.nav!.Visible && I.screen is not HomeScreen) Open("home");
    }
    public static void ApplyVideo()
    {
        var v = Store.Settings.Video; var w = I.GetWindow(); if (v.Monitor >= 0 && v.Monitor < DisplayServer.GetScreenCount() && w.CurrentScreen != v.Monitor) { w.Mode = Window.ModeEnum.Windowed; w.CurrentScreen = v.Monitor; } var m = v.Mode switch { "exclusive" => Window.ModeEnum.ExclusiveFullscreen, "borderless" => Window.ModeEnum.Fullscreen, _ => Window.ModeEnum.Windowed }; if (OS.GetCmdlineUserArgs().Contains("--windowed")) m = Window.ModeEnum.Windowed; if (w.Mode != m) w.Mode = m; if (m == Window.ModeEnum.Windowed && v.Width > 300) { w.Size = new(v.Width, v.Height); w.MoveToCenter(); }
#if DEBUG
        if (OS.GetCmdlineUserArgs().Contains("--shots")) { w.Size = new(1920, 1080); w.Position = new(-6000, 0); }
#endif

        DisplayServer.WindowSetVsyncMode(v.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled); Engine.MaxFps = v.FpsCap; w.ContentScaleFactor = (float)Math.Clamp(v.UiScale, 0.6, 2);
    }

    // ---- Content and running drills ----
    public static IEnumerable<(PackDoc Pack, DrillDef Drill)> Drills() => Catalogue.Packs.Concat(UserPacks).SelectMany(p => p.Drills.Select(d => (p, d)));
    public static (PackDoc Pack, DrillDef Drill)? Find(string id) { foreach (var x in Drills()) if (x.Drill.Id == id) return x; return null; }
    public static RunSpec Spec(DrillDef d, Level l = Level.Standard, string variant = "full", ulong? seed = null, LevelDef? tune = null) => new() { Drill = d.Id, DrillV = d.V, Level = l, Variant = variant, Seed = seed ?? NewSeed(), Custom = Catalogue.Find(d.Id) is { } f && ReferenceEquals(f.Drill, d) ? null : d, Tune = tune };
    public static ulong NewSeed() => (ulong)Random.Shared.NextInt64(1, long.MaxValue);
    public static AimSettings Aim(PlayerProfile p) { var a = p.Aim(); var i = Store.Settings.Input; a.StickYaw = i.StickYaw; a.StickPitch = i.StickPitch; a.StickDead = i.StickDead; a.StickOuter = i.StickOuter; a.StickCurve = i.StickCurve; return a; }
    public static string InputKind => PadMode && Store.Settings.Input.PadEnabled ? "pad" : "mouse"; public static bool PadMode;
    public static RunRecord Record(RunResult r, string? session = null)
    {
        var sp = r.Request.Spec; var src = sp.Source ?? sp; var d = r.S.Def; var p = Profile!; bool pad = r.Request.InputKind == "pad"; var rec = new RunRecord { When = DateTime.UtcNow.ToString("o"), Drill = d.Id, DrillV = d.V, DrillName = d.Name, Pack = Find(d.Id)?.Pack.Id ?? "", Skill = d.Skill, Level = sp.Level, Variant = r.S.Variant, Seed = sp.Seed, Profile = p.Name, Game = p.GameId, Input = r.Request.InputKind, Sight = d.Weapons[0].Zoom > 1 ? p.SightId : "", Gain = pad ? 0 : r.Request.Aim.GainH, Cm360 = pad ? double.NaN : Sens.Cm360(r.Request.Aim.GainH, p.Dpi), Seconds = r.Seconds, Summary = r.Summary, Session = session, Tuned = sp.Tune != null }; _ = src; return rec;
    }
    /// <summary>Play a drill, save it, then show the results. Practice repeats of one shot are not added to the history.</summary>
    public static void Play(RunSpec spec, Action back, string title = "", string note = "", Replay? ghost = null, Action<RunResult, RunRecord>? after = null, Action<RunRecord>? tag = null, bool auto = false)
    {
        if (Profile is not { Ready: true } p) { Go(new SetupScreen(null, false), false); return; } bool retry = spec.Source != null; var q = new RunRequest { Spec = spec, Aim = Aim(p), Title = title, Note = note, Leave = back, Ghost = ghost, Retry = retry, InputKind = InputKind, AutoStart = auto, Done = null! };
        q.Done = r => { var rec = Record(r); tag?.Invoke(rec); if (!retry) Store.AddRun(rec, r.Results, Store.Settings.SaveReplays ? r.Replay : null); if (after != null) after(r, rec); else Go(new ResultsScreen(r, rec, back), false); }; Go(new Runner(q), false);
    }
}

/// <summary>The mark: an arc with four degree ticks and one needle on zero.</summary>
public partial class Mark : Control { public override void _Draw() { float s = Math.Min(Size.X, Size.Y); var c = new Vector2(s / 2, s * 0.84f); DrawArc(c, s * 0.62f, -MathF.PI * 0.86f, -MathF.PI * 0.14f, 40, Look.Text, s * 0.075f, true); foreach (var a in new[] { -62, -31, 31, 62 }) { var d = Vector2.Up.Rotated(a * MathF.PI / 180); DrawLine(c + d * s * 0.44f, c + d * s * 0.56f, Look.Text, s * 0.045f, true); } DrawLine(c + Vector2.Up * s * 0.72f, c, Look.Accent, s * 0.085f, true); } }
