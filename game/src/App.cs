using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

public partial class App : Node
{
    public static App I = null!; public static Store Store = null!; public static Arcminute.Core.Audio.AudioStore Audio = null!; public static Arcminute.Core.Sixth.SixthStore Sixth = null!; public static RawMouse? Raw; public static List<PackDoc> UserPacks = new(); public static PlayerProfile? Profile => Store.Active;
    public static string DataDir { get; private set; } = ""; Control root = null!, host = null!; Label toast = null!; PanelContainer toastBox = null!; double toastEnd; Control? screen; Control? nav; readonly List<(string Id, Button B)> tabs = new(); public static bool PadLast;
    /// <summary>Every section of the app. Group puts related ones behind one tab, and the second row then shows the group.</summary>
    public static readonly (string Id, string Name, string Group, string About, string Words, Func<Control> Make)[] Places =
    {
        ("home", "Home", "Home", "Your setup and what to do next", "start", () => new HomeScreen()),
        ("drills", "Aim Training", "Train", "Every aim drill, by game and skill", "aim drill flick tracking crosshair", () => new DrillsScreen()), ("audio", "Audio Training", "Train", "Find players by sound", "footstep headphones", () => new AudioScreen()), ("sixth", "Sixth Sense", "Train", "Hear it, turn to it, shoot it", "audio aim reaction score six targets circle sound drill exercise", () => new SixthPage(false)), ("maps", "Map Training", "Train", "Aim, listen and explore inside buildings", "environment free roam combined", () => new MapHub("home")), ("custom", "Custom Training", "Train", "A routine built around you", "personalised improve routine weakness", () => new ImproveScreen()), ("compete", "Benchmarks", "Train", "Fixed tests, daily drill and challenges", "rating daily challenge compete", () => new CompeteScreen()),
        ("friends", "Play with Friends", "Friends", "Open a room or join one with a code", "multiplayer versus race team coop online lan party", () => new FriendsScreen()), ("boards", "Leaderboards", "Friends", "One for every drill and level", "leaderboard ranking high score best friends", () => new BoardScreen()),
        ("siege", "Siege Academy", "Siege", "Every map and bomb site", "rainbow six map guide", () => new AcademyScreen()), ("plans", "Strategy Library", "Siege", "Every strategy, searchable", "siege playbook", () => new StrategyScreen()), ("ops", "Operator Academy", "Siege", "Every operator explained", "siege attack defend", () => new OperatorsScreen()), ("team", "Team Training", "Siege", "Build a five-stack and learn to talk", "siege communication role sheet practice", () => new TeamScreen("build")), ("pro", "Professional Match Analysis", "Siege", "Rounds from official matches", "siege esports invitational", () => new ProScreen()), ("sense", "Game Sense", "Siege", "Decisions, callouts and knowledge checks", "siege quiz clutch", () => new SenseScreen()),
        ("test", "Sensitivity Finder", "Sensitivity", "A blind test between settings", "sensitivity test", () => new TestScreen()), ("convert", "Convert", "Sensitivity", "Move a sensitivity between games", "sensitivity converter dpi", () => new ConvertScreen()),
        ("progress", "Statistics", "Results", "How your results develop", "progress stats", () => new ProgressScreen()), ("replays", "Replays", "Results", "Watch your runs again", "replay", () => new ReplaysScreen()),
        ("editor", "Aim drills", "Editors", "Build your own aim drill", "editor create", () => new EditorScreen()), ("scenes", "Audio drills", "Editors", "Build your own listening drill", "editor create scene", () => AudioScreen.At("custom", "")), ("strategies", "Strategies", "Editors", "Write and share strategies", "editor create siege", () => new StrategyScreen(true)), ("buildings", "Maps", "Editors", "Build or import a training map", "editor environment create import", () => new MapHub("editor")),
        ("settings", "Settings", "Settings", "Controls, picture and sound", "options video audio input update version", () => new SettingsScreen()),
    };
    static readonly Dictionary<string, string> lastIn = new(); Control? sub; HBoxContainer subRow = null!; readonly List<(string Id, Button B)> subs = new(); static string at = "home";

    public override void _Ready()
    {
        I = this; var args = OS.GetCmdlineUserArgs(); string exe = Path.GetDirectoryName(OS.GetExecutablePath()) ?? "."; int di = Array.IndexOf(args, "--data"); DataDir = di >= 0 && di + 1 < args.Length ? Path.GetFullPath(args[di + 1]) : !OS.HasFeature("editor") && File.Exists(Path.Combine(exe, "portable.txt")) ? Path.Combine(exe, "data") : ProjectSettings.GlobalizePath("user://"); GetTree().AutoAcceptQuit = false; Input.IgnoreJoypadOnUnfocusedApplication = true;
#if DEBUG
        if (args.Contains("--shots")) { Speaker.Silent = true; var w = GetWindow(); w.Unfocusable = true; w.Borderless = true; }
#endif
       
        PadMenus(); Store = new Store(DataDir); MapFiles.Load(); UserPacks = Store.UserPacks(); Audio = new(Store); Sixth = new(Store); Learn.Start(Store); Binds.Load(Store.Settings); Sfx.Init(this, Store.Settings.Audio); Look.ApplyPlace(Theme_()); if (OperatingSystem.IsWindows()) Raw = new RawMouse((nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle)); ApplyVideo();
        root = new Control { Theme = Look.Build() }; root.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(root); var bg = new ColorRect { Color = Look.Surface, MouseFilter = Control.MouseFilterEnum.Ignore }; bg.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(bg); host = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; host.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(host);
        nav = Nav(); root.AddChild(nav); toast = Ui.Text("", Ui.T.Body, null, true, 520); toastBox = Ui.Panel(toast, Look.Raised, 18, Look.Line); toastBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 48); toastBox.GrowVertical = Control.GrowDirection.Begin; toastBox.GrowHorizontal = Control.GrowDirection.Both; toastBox.Visible = false; toastBox.MouseFilter = Control.MouseFilterEnum.Ignore; root.AddChild(toastBox);
        if (Store.Settings.SetupDone && Profile is { Ready: true }) Open("home"); else Go(new SetupScreen(null, true), false); if (Store.Warnings.Count > 0) Toast(string.Join("\n", Store.Warnings.Take(3)));
        // Working out how long routines take and preparing the first sounds would otherwise make the first audio page wait.
        var levels = Core.Audio.AudioDrills.All.ToDictionary(d => d.Id, d => AudioFlow.LevelFor(d.Id)); string ears = Audio.Settings.Current.Ears; System.Threading.Tasks.Task.Run(() => { Core.Audio.Hrtf.Get(ears); foreach (var r in Core.Audio.Routines.Ready) Core.Audio.Routines.Seconds(r, id => levels.GetValueOrDefault(id, "beginner")); });
        // The Siege maps too, one after another, so the first page of each opens at once.
        if (Array.IndexOf(args, "--perf") < 0 && Profile?.GameId == Core.Maps.SiegeDrills.Game) new System.Threading.Thread(() => { try { foreach (var e in Core.Maps.SiegeDrills.Maps.Where(e => Core.Maps.SiegeDrills.Doc(e.Id) != null).ToList()) { if (closing) return; Core.Audio.EnvInst.Get(e.Id); Core.Maps.SiegeDrills.Finished(e.Id); } } catch (InvalidDataException) { } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Siege maps" }.Start();
        Updater.Start(args); int run = Array.IndexOf(args, "--perf"); if (run >= 0) PerfCheck.FromCommandLine(args);
#if DEBUG
        Shots.Start(args);
#endif
    }
    public static string Theme_() => Store.Settings.Access.HighContrast ? "contrast" : Store.Settings.Access.LowDistraction ? "night" : Store.Settings.Theme;
    Control Nav()
    {
        var word = Ui.Text(Brand.Name, Ui.T.Strong); var bar = new PanelContainer(); var sb = Look.Panel(new(Look.Ink, 0.92f), 0, null, 0); bar.AddThemeStyleboxOverride("panel", sb); bar.SetAnchorsPreset(Control.LayoutPreset.TopWide); var row = Ui.Row(30, new Mark { CustomMinimumSize = new(34, 34), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, word, Ui.Gap(18));
        foreach (var g in Places.Select(p => p.Group).Distinct()) { var b = new Button { Text = g, ThemeTypeVariation = "Tab", ToggleMode = true }; var id = g; b.Pressed += () => { Sfx.Click(); Open(lastIn.GetValueOrDefault(id) ?? Places.First(p => p.Group == id).Id); }; tabs.Add((id, b)); row.AddChild(b); }
        var find = Ui.Button("Search", Search, "", "Ctrl+K from any page"); var quit = Ui.Button("Quit", Quit, "Quiet"); var fresh = Ui.Button("Update available", Updater.Show, "", "A new version of Arcminute is available"); fresh.AddThemeColorOverride("font_color", Look.Accent); fresh.Visible = false; row.Add(Ui.Spring(), fresh, find, quit); void Row_() { fresh.Visible = Updater.Found != null; var end = tabs[^1].B; Button a = fresh.Visible ? fresh : end; end.FocusNeighborRight = end.GetPathTo(fresh.Visible ? fresh : find); fresh.FocusNeighborLeft = fresh.GetPathTo(end); fresh.FocusNeighborRight = fresh.GetPathTo(find); find.FocusNeighborLeft = find.GetPathTo(a); } Updater.Changed += Row_; quit.Ready += () => { Row_(); find.FocusNeighborRight = find.GetPathTo(quit); quit.FocusNeighborLeft = quit.GetPathTo(find); };
        subRow = Ui.Row(28); sub = Ui.Pad(subRow, 104, 0, 28, 4); bar.AddChild(Ui.Col(0, Ui.Pad(row, 40, 8, 28, 8), sub)); void Fit() { float w = GetViewport().GetVisibleRect().Size.X; word.Visible = w >= 1300; row.AddThemeConstantOverride("separation", w >= 1300 ? 30 : 16); subRow.AddThemeConstantOverride("separation", w >= 1300 ? 28 : 14); } GetViewport().SizeChanged += Fit; Fit(); return bar;
    }
    /// <summary>Height of the bar at the top, which grows by one row when a group has several pages.</summary>
    public static int NavH => 64 + (I.sub is { Visible: true } ? SubH : 0); const int SubH = 48;
    /// <summary>A run is being played, so the keyboard and the mouse belong to it.</summary>
    public static bool Playing => I.screen is Runner or AudioRunner or SixthRunner; public static void Search() { if (Playing) return; foreach (var c in I.root.GetChildren()) if (c is Overlay) return; Overlay(new SearchBox()); }
    public static void Overlay(Overlay o) => I.root.AddChild(o); public static bool HasOverlay => I.root.GetChildren().Any(c => c is Overlay); public static void Pin(Control c) { I.root.AddChild(c); I.root.MoveChild(c, I.toastBox.GetIndex()); }
    public static void Open(string id) { var p = Places.First(x => x.Id == id); Links.Reset(id); Mark(id); Go(p.Make(), true); }
    /// <summary>Shows which section the player is in.</summary>
    public static void Mark(string id)
    {
        var a = I; var g = Places.First(x => x.Id == id).Group; at = id; lastIn[g] = id; foreach (var (t, b) in a.tabs) b.SetPressedNoSignal(t == g); var l = Places.Where(p => p.Group == g).ToList(); if (a.subs.Count == 0 || !l.Select(p => p.Id).SequenceEqual(a.subs.Select(q => q.Id))) { a.subRow.Clear(); a.subs.Clear(); foreach (var p in l) { var n = p.Id; var b = new Button { Text = p.Name, ThemeTypeVariation = "Tab", ToggleMode = true, TooltipText = p.About }; b.Pressed += () => { Sfx.Click(); Open(n); }; a.subRow.AddChild(b); a.subs.Add((n, b)); } } foreach (var (t, b) in a.subs) b.SetPressedNoSignal(t == id); a.sub!.Visible = l.Count > 1; if (a.screen is { } s && a.nav!.Visible && s is not HomeScreen) s.OffsetTop = NavH;
    }
    /// <summary>Swap the visible screen. Screens without the navigation bar own the whole window.</summary>
    public static void Go(Control c, bool chrome = true) { var a = I; if (a.screen != null) { a.host.RemoveChild(a.screen); a.screen.QueueFree(); } a.screen = c; c.SetAnchorsPreset(Control.LayoutPreset.FullRect); if (chrome && c is not HomeScreen) c.OffsetTop = NavH; a.nav!.Visible = chrome; a.host.AddChild(c); PlanBar.Show(chrome); }
    /// <summary>The setup to play with. Nothing waits for a sensitivity: without one, a common turn distance is used until the player enters theirs.</summary>
    public static PlayerProfile Me() { if (Profile is { Ready: true } p) return p; var s = DisplayServer.ScreenGetSize(); var q = Store.Profiles.Find(x => x.Starter) ?? PlayerProfile.Start(Aspect.Common.MinBy(a => Math.Abs(a.Value - s.X / (double)s.Y)).Value); if (!Store.Profiles.Contains(q)) Store.Profiles.Add(q); Store.Settings.ActiveProfile = q.Id; Store.Settings.SetupDone = true; Store.SaveProfiles(); Store.SaveSettings(); return q; }
    static readonly List<(System.Threading.Tasks.Task Work, Action Done)> waits = new();
    /// <summary>Runs the second part on the main thread once work on another thread is over. The work itself never touches the engine, so leaving the page or the program in the meantime is safe.</summary>
    public static void Later<T>(Func<T> work, Action<System.Threading.Tasks.Task<T>> done) { var t = System.Threading.Tasks.Task.Run(work); waits.Add((t, () => done(t))); }
    static void Finish() { for (int i = waits.Count - 1; i >= 0; i--) if (waits[i].Work.IsCompleted) { var w = waits[i]; waits.RemoveAt(i); w.Done(); } }
    public static Control? Current => I.screen;
    public static void Toast(string s) { I.toast.Text = s; I.toastBox.Visible = true; I.toastEnd = Time.GetTicksMsec() / 1000.0 + 3 + s.Length * 0.04; }
    public override void _Process(double d) { Speaker.Tick(); Finish(); Together.Tick(); Updater.Tick(); if (toastBox.Visible && Time.GetTicksMsec() / 1000.0 > toastEnd) toastBox.Visible = false; }
    public override void _Notification(int w) { if (w == NotificationWMCloseRequest) Quit(); } static bool sure; /// <summary>Asks once when work would be lost, then closes.</summary>
    public static void Quit() => Quit(false); public static void Quit(bool now) { var l = StrategyEditor.Drafts.Values.Select(d => d.Plan.Name == "" ? "Unnamed strategy" : d.Plan.Name).ToList(); if (I.screen is StrategyEditor { Unfinished: { } u }) l.Insert(0, u); if (MapEditor.Unsaved is { } m) l.Insert(0, m); if (l.Count > 0 && !sure && !now) { sure = true; if (Playing || I.screen is RoamScreen) Open(MapEditor.Unsaved != null ? "buildings" : "strategies"); Overlay(new QuitBox(string.Join(", ", l), () => { sure = false; Updater.Stay(); })); return; } Raw?.Dispose(); Speaker.Close(); Together.Quit(); Updater.Finish(); closing = true; Settle(); I.GetTree().Quit(); }
    static volatile bool closing;
    /// <summary>Cleans up memory now and holds it back for the last moment. Cleaning up while the engine is being taken apart can crash the program on its way out.</summary>
    static void Settle() { System.Threading.Tasks.Task.Run(() => { GC.Collect(); GC.WaitForPendingFinalizers(); }).Wait(400); try { GC.TryStartNoGCRegion(64 << 20); } catch (Exception e) when (e is InvalidOperationException or ArgumentOutOfRangeException) { } }
    public override void _UnhandledInput(InputEvent e)
    {
        PadLast = e is InputEventJoypadButton or InputEventJoypadMotion; if (Playing) return; var vp = GetViewport(); if (vp.GuiGetFocusOwner() == null && (e.IsActionPressed("ui_down") || e.IsActionPressed("ui_up") || e.IsActionPressed("ui_left") || e.IsActionPressed("ui_right") || e.IsActionPressed("ui_focus_next"))) { foreach (var n in (screen ?? root).FindChildren("*", "BaseButton", true, false)) if (n is BaseButton { Disabled: false } b && b.IsVisibleInTree()) { b.GrabFocus(); vp.SetInputAsHandled(); return; } }
        if (e is InputEventJoypadButton { Pressed: true } j && nav!.Visible && j.ButtonIndex is JoyButton.LeftShoulder or JoyButton.RightShoulder) { int i = Array.FindIndex(Places, t => t.Id == at), n = Places.Length; Open(Places[(Math.Max(0, i) + (((InputEventJoypadButton)e).ButtonIndex == JoyButton.LeftShoulder ? n - 1 : 1)) % n].Id); }
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.K, CtrlPressed: true } or InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Slash } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y } && nav!.Visible) { vp.SetInputAsHandled(); Search(); return; }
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
    public static (PackDoc Pack, DrillDef Drill)? Find(string id) { if (id.StartsWith("map.")) return Catalogue.Find(id); foreach (var x in Drills()) if (x.Drill.Id == id) return x; return null; }
    public static RunSpec Spec(DrillDef d, Level l = Level.Standard, string variant = "full", ulong? seed = null, LevelDef? tune = null) { d = d.Base ?? d; return new() { Drill = d.Id, DrillV = d.V, Level = l, Variant = variant, Seed = seed ?? NewSeed(), Custom = Catalogue.Find(d.Id) is { } f && ReferenceEquals(f.Drill, d) ? null : d, Tune = tune, Kit = Loadout.For(d) }; }
    public static ulong NewSeed() => (ulong)Random.Shared.NextInt64(1, long.MaxValue);
    public static AimSettings Aim(PlayerProfile p) { var a = p.Aim(); var i = Store.Settings.Input; a.StickYaw = i.StickYaw; a.StickPitch = i.StickPitch; a.StickDead = i.StickDead; a.StickOuter = i.StickOuter; a.StickCurve = i.StickCurve; return a; }
    public static string InputKind => PadMode && Store.Settings.Input.PadEnabled ? "pad" : "mouse"; public static bool PadMode;
    public static RunRecord Record(RunResult r, string? session = null)
    {
        var sp = r.Request.Spec; var src = sp.Source ?? sp; var d = r.S.Def; var p = Profile!; bool pad = r.Request.InputKind == "pad"; var rec = new RunRecord { When = DateTime.UtcNow.ToString("o"), Drill = d.Id, DrillV = d.V, DrillName = d.Name, Pack = Find(d.Id)?.Pack.Id ?? "", Skill = d.Skill, Level = sp.Level, Variant = r.S.Variant, Seed = sp.Seed, Profile = p.Name, Game = p.GameId, Input = r.Request.InputKind, Sight = sp.Kit?.Sight ?? "", Kit = sp.Kit, Gain = pad ? 0 : r.Request.Aim.GainH, Cm360 = pad ? double.NaN : Sens.Cm360(r.Request.Aim.GainH, p.Dpi), Seconds = r.Seconds, Summary = r.Summary, Session = session, Tuned = sp.Tune != null }; _ = src; return rec;
    }
    /// <summary>The best earlier result that can be compared with a run, or NaN.</summary>
    public static double Best(RunSpec sp, Scenario s, string input) { if (sp.Source != null) return double.NaN; var d = s.Def; var key = new RunRecord { Drill = d.Id, DrillV = d.V, Level = sp.Level, Variant = s.Variant, Input = input, Sight = sp.Kit?.Sight ?? "", Kit = sp.Kit, Tuned = sp.Tune != null }.LikeKey; double b = double.NaN; foreach (var h in Store.History) if (h.LikeKey == key && !(h.Summary.Score <= b)) b = h.Summary.Score; return b; }
    static RunSpec SiegeDrillsInto(RunSpec s, Core.Maps.Area a) { var q = Core.Maps.SiegeDrills.Into(s, a); q.Kit = Loadout.For(q.Def); return q; }
    /// <summary>Play a drill, save it, then show the results. Practice repeats of one shot are not added to the history.</summary>
    public static void Play(RunSpec spec, Action back, string title = "", string note = "", Replay? ghost = null, Action<RunResult, RunRecord>? after = null, Action<RunRecord>? tag = null, bool auto = false, bool fixedKit = false, bool siege = false, bool fixedPlace = false, Core.Maps.MapWant? want = null)
    {
        // Siege exercises always take place on a Siege map, whichever page they are started from.
        var from = (spec.Source ?? spec).Drill; if (spec.Custom == null && Core.Maps.SiegeDrills.KeyOf(from) is { } key && (siege || Core.Maps.SiegeDrills.Owned(from)))
        {
            void On(Core.Maps.Area a) { var s = Core.Maps.SiegeDrills.Into(spec.Source ?? spec, a); s.Level = spec.Level; s.Variant = spec.Variant; if (!fixedKit || s.Kit != null && Guns.Problem(s.Kit, s.Def) != null) s.Kit = Loadout.For(s.Def); Play(s, back, title, note, null, after, tag, auto, fixedKit, false, fixedPlace); }
            if (fixedPlace) On(Core.Maps.SiegeDrills.Fixed(key)); else InSiege.Find(key, On, back, want: want); return;
        }
        var p = Me(); bool retry = spec.Source != null; var q = new RunRequest { Spec = spec, Aim = Aim(p), Title = title, Note = note, Leave = back, Ghost = ghost, Retry = retry, InputKind = InputKind, AutoStart = auto, FixedKit = fixedKit, Done = null! }; if (InSiege.Of(spec.Drill) is { } here) { q.Place = here; InSiege.Went(here); if (!retry && !fixedPlace && ghost == null) q.Moved = a => { if (a != null) Play(SiegeDrillsInto(spec, a), back, title, note, null, after, tag, false, fixedKit); else InSiege.Find(here.Key, x => Play(SiegeDrillsInto(spec, x), back, title, note, null, after, tag, false, fixedKit), back); }; }
        q.Done = r => { var rec = Record(r); tag?.Invoke(rec); if (!retry) Store.AddRun(rec, r.Results, Store.Settings.SaveReplays ? r.Replay : null); if (after != null) after(r, rec); else Go(new ResultsScreen(r, rec, back), false); }; Go(new Runner(q), false);
    }
}

/// <summary>The mark: an arc with four degree ticks and one needle on zero.</summary>
public partial class Mark : Control { public override void _Draw() { float s = Math.Min(Size.X, Size.Y); var c = new Vector2(s / 2, s * 0.84f); DrawArc(c, s * 0.62f, -MathF.PI * 0.86f, -MathF.PI * 0.14f, 40, Look.Text, s * 0.075f, true); foreach (var a in new[] { -62, -31, 31, 62 }) { var d = Vector2.Up.Rotated(a * MathF.PI / 180); DrawLine(c + d * s * 0.44f, c + d * s * 0.56f, Look.Text, s * 0.045f, true); } DrawLine(c + Vector2.Up * s * 0.72f, c, Look.Accent, s * 0.085f, true); } }
