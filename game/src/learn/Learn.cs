using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>The learning content and what the player keeps from it. Loaded on another thread at start so no screen waits for it.</summary>
public static class Learn
{
    static System.Threading.Tasks.Task<(SiegeLibrary Lib, Shelf Shelf)>? load; static System.Threading.Tasks.Task<SearchIndex>? index;
    public static void Start(Store st) { load = System.Threading.Tasks.Task.Run(() => { var folder = Path.Combine(st.Root, "learn", "updates"); var lib = new SiegeLibrary(folder); var shelf = new Shelf(st, lib); own = shelf.Own.ToList(); return (lib, shelf); }); Reindex(); }
    public static SiegeLibrary Lib => load!.Result.Lib; public static Shelf Shelf => load!.Result.Shelf; public static SearchIndex Index => index!.Result; public static bool IndexReady => index is { IsCompletedSuccessfully: true };
    /// <summary>Loads the guides again after an update was added or removed.</summary>
    public static void Reload() => Start(App.Store);
    static List<OwnStrategy> own = new(); static List<PackDoc> user = new(); static List<string> maps = new();
    public static void Reindex() { user = App.UserPacks.ToList(); maps = EnvLibrary.Maps.Select(e => e.Id).ToList(); if (load is { IsCompletedSuccessfully: true }) own = Shelf.Own.ToList(); index = System.Threading.Tasks.Task.Run(Build); }
    static SearchIndex Build()
    {
        var x = new SearchIndex(); var lib = Lib; x.AddSiege(lib, own); foreach (var p in App.Places) x.Add(new("page/" + p.Id, "Page", p.Name, p.About, p.Words)); foreach (var (id, name, words) in Links.Sections) x.Add(new(id, "Page", name, "", words));
        foreach (var p in Catalogue.Packs.Concat(user)) foreach (var d in p.Drills) x.Add(new("drill/" + d.Id, "Aim exercise", d.Name, $"{p.Name}, {Skills.Label(d.Skill).ToLowerInvariant()}", $"aim training {d.Skill} {(d.Skill is "precision" or "flick" ? "crosshair placement" : "")} {d.Trains} {(d.Weapons.Any(w => w.Zoom > 1.2) ? "scope" : "")}"));
        foreach (var p in Catalogue.MapPacks) foreach (var d in p.Drills) x.Add(new("drill/" + d.Id, "Map aim exercise", d.Name, $"{AudioFlow.EnvName(d.Env ?? "")}, {MapHub.GameName(p.Game ?? "")}", $"aim map training {d.Skill} crosshair placement {d.Trains} {d.Room}")); foreach (var d in MapSounds.All) x.Add(new("audio/" + d.Id, d.Both ? "Combined exercise" : "Map audio exercise", d.Name, $"{AudioFlow.EnvName(d.Map)}, {MapHub.GameName(d.Game)}", $"audio map training {(d.Both ? "aim combined" : "")} {AudioDrills.SkillName(d.Skill)} {d.Skill} footstep {d.Line}"));
        foreach (var d in AudioDrills.All) x.Add(new("audio/" + d.Id, "Audio exercise", d.Name, AudioDrills.SkillName(d.Skill), $"audio training footstep {d.Skill} {(d.Skill == "vertical" ? "floor above below" : "")} {d.Line}")); foreach (var id in SiegeDrills.Aim.Concat(AudioDrills.All.Select(d => d.Id)).Where(d => !SiegeDrills.Owned(d))) { var k = SiegeDrills.KeyOf(id)!; x.Add(new("siege/" + id, "Siege map exercise", SiegeDrills.NameOf(k), "On any Siege map", $"rainbow six siege r6 {(k.StartsWith("aim:") ? "aim" : "audio footstep")} map training {SiegeDrills.NameOf(k)}")); } foreach (var g in AudioGames.All) foreach (var p in g.Presets) x.Add(new("preset/" + p.Full, "Game audio exercise", p.Name, Games.Find(p.Game)?.Name ?? p.Game, $"audio training footstep {p.Game} {p.About} {AudioDrills.Find(p.Drill)?.Name}")); foreach (var r in Routines.Titles) x.Add(new("routine/" + r.Id, "Routine", r.Name, "Audio training", r.About));
        foreach (var e in EnvLibrary.All.Where(e => maps.Contains(e.Id))) x.Add(new("env/" + e.Id, "Training map", e.Name, MapHub.GameName(MapHub.GameOf(e.Id)), $"map environment free roam overhead {string.Join(" ", e.Rooms.Select(r => r.Name))}")); foreach (var g in Practice.Doc.Games) { x.Add(new("game/" + g.Id, "Practice in the game", g.Name + " practice", $"{g.Plans.Count} plans", "in-game companion private match map")); foreach (var p in g.Plans) x.Add(new("rehearse/" + p.Id, "Practice in the game", p.Name, g.Name + (p.Map == "any" ? "" : ", " + g.Maps.Find(m => m.Id == p.Map)?.Name), $"{p.Trains} {p.Setup}")); }
        foreach (var t in Situations.Topics) x.Add(new("sense/topic/" + t.Id, "Game sense", t.Name, "Situations that change every time", "siege game sense decision")); x.Ready(); return x;
    }
    /// <summary>What a link points at, in words.</summary>
    public static Hit? Name(string link) => !IndexReady ? null : link.Contains('@') ? Name(link[..link.IndexOf('@')]) : Index.All.FirstOrDefault(h => h.Link == link) ?? (link.LastIndexOf('/') is > 0 and var i ? Index.All.FirstOrDefault(h => h.Link == link[..i]) : null);
    public static bool WebSafe(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https"; public static void Web(string url) { if (WebSafe(url)) OS.ShellOpen(url); else App.Toast("This link is not a normal web address."); }
    public static string Host(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? u.Host.Replace("www.", "") : url;
    static bool told; public static void Log(LearnRecord r) { try { Shelf.Add(r); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!told) App.Toast("Your answers cannot be saved right now: " + e.Message.Split('\n')[0]); told = true; } }
    /// <summary>The exercise that trains a role, and its name.</summary>
    public static (string Link, string Name)? Drill(RoleKind r) => Exercise.Of(r.Drill, "r6siege");
    public static (string Link, string Name)? ForOp(string op) { if (Lib.Op(op) is not { } o) return null; foreach (var x in new TeamBuilder(Lib).Roles(op, o.Attack)) if (RoleKind.Get(x, o.Attack) is { } r && Drill(r) is { } d) return d; return null; }
}

/// <summary>Every guide, exercise and page has an address. Search, favourites, recommendations and buttons all open things through here.</summary>
public static class Links
{
    public static readonly (string Link, string Name, string Words)[] Sections = { ("siege/sixth", "Sixth Sense on Siege maps", "audio aim reaction score six targets circle sound drill exercise r6"), ("audiosec/calibrate", "Headphone calibration", "audio volume left right setup"), ("audiosec/bench", "Audio benchmarks", "rating rank"), ("audiosec/coach", "Personalised audio training", "coach weakness"), ("audiosec/stats", "Audio statistics", "progress"), ("audiosec/settings", "Audio settings", "surround stereo volume"), ("comms", "Communication practice", "siege callout team talk"), ("fiveround", "Five-stack information round", "siege team communication"), ("team/advice", "Operator advice", "siege recommended operator pick solo queue"), ("team/build", "Five-stack builder", "siege team composition operator recommended five stack"), ("callouts", "Callout training", "siege room names flashcards map knowledge"), ("maphub/roam", "Free Roam", "map explore walk"), ("maphub/import", "Imported maps", "glb gltf obj scale import") };
    static readonly List<string> trail = new(); public static string Here => trail.Count > 0 ? trail[^1] : ""; public static bool CanBack => trail.Count > 0;
    /// <summary>A button that puts the address of a page on the clipboard. The search box opens it again.</summary>
    public static Button Copy(string link) => Copy(() => link); public static Button Copy(Func<string> link) => Ui.Button("Copy link", () => { DisplayServer.ClipboardSet("arcminute:" + link()); App.Toast("Copied. Paste it into the search box to open it, or into a note."); }, "Quiet", "Includes the chosen difficulty");
    static readonly HashSet<string> keep = new() { "sixth", "map", "site", "plan", "op", "round", "env", "siege", "drill", "audio", "preset", "quiz", "sense", "callouts", "practice", "rehearse", "game" };
    /// <summary>Opens a link. The page we came from is remembered for Back.</summary>
    public static bool Open(string link, bool again = false)
    {
        try { var made = Make(link); if (made is not { } m) { App.Toast("That page is no longer available."); return false; } if (!again && Here != link) { trail.Add(link); if (trail.Count > 60) trail.RemoveAt(0); } if (keep.Contains(link.Split('/')[0])) Learn.Shelf.Visit(link.Split('@')[0]); if (m.Page != null) App.Go(m.Page, m.Chrome); App.Mark(m.Place); return true; }
        catch (Exception e) when (e is InvalidDataException or IOException) { App.Toast(e.Message); return false; }
    }
    public static void Back() { if (trail.Count > 0) trail.RemoveAt(trail.Count - 1); if (trail.Count > 0) Open(trail[^1], true); else App.Open("home"); }
    /// <summary>Goes back to the page a run was started from, without adding to the trail.</summary>
    public static void Return() { if (trail.Count > 0) Open(trail[^1], true); else App.Open("home"); }
    public static void Reset(string place) { trail.Clear(); trail.Add("page/" + place); }
    /// <summary>A same-page change, such as another chapter, replaces the current address.</summary>
    public static void Swap(string link) { if (trail.Count > 0) trail[^1] = link; else trail.Add(link); }
    sealed record Made(Control? Page, string Place, bool Chrome = true);
    static Made? Make(string link)
    {
        string hard = ""; if (link.IndexOf('@') is > 0 and var cut) { hard = link[(cut + 1)..].ToLowerInvariant(); link = link[..cut]; } var p = link.Split('/'); if (hard != "" && hard.Contains('@') is var two && p[0] is "drill" or "audio" or "siege" && link.StartsWith(p[0] + "/map.") && link.Contains(SiegeDrills.Mark)) { var w = (link + "@" + hard).Split('@'); link = string.Join('@', w.Take(2)); hard = two ? w[2] : ""; p = link.Split('/'); } string a = p.Length > 1 ? p[1] : "", rest = link.Contains('/') ? link[(link.IndexOf('/') + 1)..] : ""; var lib = Learn.Lib; switch (p[0])
        {
            case "page": { var x = App.Places.FirstOrDefault(q => q.Id == a); return x.Make == null ? null : new(x.Make(), a); }
            case "map": return lib.Fact(a) == null && lib.Map(a) == null ? null : new(new MapGuidePage(a), "siege");
            case "site": return lib.Site(a) == null ? null : new(new SiteGuidePage(a, p.Length < 3 || p[2] != "defend", p.Length > 3 ? p[3] : ""), "siege");
            case "plan": return PlanPage.Find(a) == null ? null : new(new PlanPage(a, p.Length > 2 ? p[2] : ""), "plans");
            case "duty": { if (PlanPage.Find(a) is not { } d || p.Length < 3 || !int.TryParse(p[2], out var seat) || seat < 1 || seat > d.S.Team.Count) return null; QuestionRun Ask() => new($"{d.S.Name}, {lib.OpName(d.S.Team[seat - 1].Op)}'s part", Quiz.Duties(lib, d.Map, d.Site, d.S, seat - 1, App.NewSeed()), $"plan/{a}/player{seat}") { Again = Ask }; return new(Ask(), "plans", false); }
            case "compare": return p.Length < 3 ? null : new(new ComparePage(p[1..]), "plans");
            case "op": if (lib.Op(a) == null) return null; if (p.Length > 2 && p[2] == "quiz") { return new(new QuestionRun(lib.Op(a)!.Name + " questions", Quiz.Order(Quiz.Operators(lib, a, App.NewSeed()), Learn.Shelf.Log, 6, App.NewSeed())) { Board = Arcminute.Core.Friends.BoardKey.Quiz($"op/{a}/quiz") }, "ops", false); } return new(new OperatorPage(a), "ops");
            case "round": return lib.Round(a) == null ? null : new(new RoundPage(a), "pro");
            case "quiz": if (lib.Site(a) is not { } qs) return null; return new(new QuestionRun($"{qs.Map.Name}, {qs.Site.Name}", Quiz.Order(Quiz.Site(qs.Map, qs.Site).ToList(), Learn.Shelf.Log, 20, App.NewSeed()), $"site/{a}/{(p.Length > 2 && p[2] == "defend" ? "defend" : "attack")}/check") { Board = Arcminute.Core.Friends.BoardKey.Quiz("quiz/" + a) }, "siege", false);
            case "sense": if (a == "topic") { var t = p.Length > 2 ? p[2] : ""; var l = SenseScreen.Topic(t, 8); return l.Count == 0 ? null : new(new QuestionRun(Situations.Topics.FirstOrDefault(q => q.Id == t).Name ?? "Mixed decisions", l) { Board = Arcminute.Core.Friends.BoardKey.Quiz("sense/topic/" + (t == "" ? "mixed" : t)) }, "sense", false); } if (lib.Site(a) is not { } ss) return null; return new(new QuestionRun($"{ss.Map.Name}, {ss.Site.Name} decisions", Quiz.Order(Quiz.Sense(ss.Map, ss.Site).ToList(), Learn.Shelf.Log, 20, App.NewSeed()), $"site/{a}/{(p.Length > 2 && p[2] == "defend" ? "defend" : "attack")}/decide") { Board = Arcminute.Core.Friends.BoardKey.Quiz("sense/" + a) }, "sense", false);
            case "callouts": return new(new CalloutPage(a == "" ? null : a, p.Length > 2 ? p[2] : null), "sense");
            case "practice": return lib.Map(a) == null ? null : new(new PracticePage(a, p.Length > 2 ? p[2] : null), "team");
            case "rehearse": case "solo": case "duo": case "five": case "walk": { var g = PracticePage.Plan(p[0] == "rehearse" ? rest : link); return g is not { } x ? null : new(new RehearsePage(x.Plan, x.Game), "team"); }
            case "game": return Practice.Game(a) == null ? null : new(new GamePracticePage(a), "maps");
            case "board": return BoardScreen.At(rest) is not { } bs ? null : new(bs, "boards"); case "comms": return new(new TeamScreen("comms"), "team"); case "fiveround": return new(new TeamScreen("five"), "team"); case "team": return new(new TeamScreen(a == "" ? "build" : a, rest.Contains('/') ? rest[(rest.IndexOf('/') + 1)..] : ""), "team");
            case "sixth": return new(new SixthPage(false), "sixth"); case "siege" when a == "sixth": return new(new SixthPage(true), "siege");
            case "siege": case "drill" when SiegeDrills.Owned(rest) || SiegeDrills.KeyOfBuilt(rest) != null: case "audio" when SiegeDrills.KeyOfBuilt(rest) != null: case "preset" when SiegeDrills.Owned(rest): return SiegePage.Open(rest, hard) is not { } sp ? null : new(sp, "siege");
            case "drill": if (rest.StartsWith("map.")) { return Catalogue.Find(rest) is not { } f ? null : new(new MapHub("env", f.Drill.Env ?? "", rest, hard), "maps"); } if (App.Find(rest) == null) return null; return new(DrillsScreen.At(rest, hard), "drills");
            case "audio": if (rest.StartsWith("map.")) { return AudioDrills.Find(rest) is not { } m ? null : new(new MapHub("env", m.Map, rest, hard), "maps"); } if (AudioDrills.Find(rest) == null) return null; return new(AudioScreen.At("drills", rest, hard), "audio");
            case "preset": return AudioGames.Preset(rest) == null ? null : new(AudioScreen.At("games", rest), "audio"); case "routine": return new(AudioScreen.At("featured", ""), "audio"); case "audiosec": return new(AudioScreen.At(a, ""), "audio");
            case "env": return EnvLibrary.Find(a) is not { Map: not null } ? null : new(new MapHub("env", a), "maps"); case "maphub": return new(new MapHub(a), "maps"); case "roam": return EnvLibrary.Find(a) is not { Map: not null } ? null : new(new RoamScreen(a, () => Open("env/" + a)), "maps", false);
        }
        return null;
    }
}

/// <summary>The frame every guide shares: Back, title, favourite, note and collections on top, then either one column or a list of chapters beside it.</summary>
public abstract partial class LearnPage : Control
{
    protected VBoxContainer Body = null!; protected ScrollContainer Scroll = null!; protected VBoxContainer? Side_; protected static SiegeLibrary Lib => Learn.Lib; protected static Shelf Shelf => Learn.Shelf; protected static bool Narrow => Ui.W(1000) < 900; protected static float Read => Math.Min(820, Ui.Wide(820));
    protected static Label Head(string s) => Ui.Text(s, Ui.T.Head); protected static Label Note(string s, float w = 820) => Ui.Text(s, Ui.T.Body, Look.Muted, true, w); protected static Label Para(string s, float w = 820) => Ui.Text(s, Ui.T.Body, null, true, w); protected static Control Pair(int gap, Control a, Control b) => Narrow ? Ui.Col(24, a, b) : Ui.Row(gap, a, b);
    protected static Control Bullets(IEnumerable<string> l, float w = 800) { var c = Ui.Col(6); foreach (var s in l) c.AddChild(Ui.Row(12, new ColorRect { Color = Look.Muted, CustomMinimumSize = new(5, 5), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore }.Drop(9), Ui.Text(s, Ui.T.Body, null, true, w - 20).Grow())); return c; }
    /// <summary>A term and what it says, for facts and short instructions.</summary>
    protected static Control Fact(string a, string b, float w = 150) => Ui.Row(16, Ui.Text(a, Ui.T.Body, Look.Muted, true, w).Top(), Ui.Text(b, Ui.T.Body, null, true).Grow()); protected static Control IfThen(IEnumerable<IfDo> l) { var c = Ui.Col(12); foreach (var x in l) c.AddChild(Ui.Col(2, Ui.Text(x.If, Ui.T.Strong, null, true, 800), Ui.Text(x.Do, Ui.T.Body, null, true, 800))); return c; }
    /// <summary>One line in a list that opens something.</summary>
    public static Button RowLink(string title, string sub, Action open, string right = "", bool on = false)
    {
        var b = new Button { ThemeTypeVariation = "RowButton", CustomMinimumSize = new(0, sub == "" ? 46 : 68), SizeFlagsHorizontal = SizeFlags.ExpandFill, ToggleMode = on, ButtonPressed = on, TooltipText = "" }; b.Pressed += () => { Sfx.Click(); open(); }; var t = Ui.Col(0, Ui.Text(title, Ui.T.Strong).Trim(), sub == "" ? null : Ui.Text(sub, Ui.T.Small, Look.Muted).Trim()); t.SizeFlagsVertical = SizeFlags.ShrinkCenter; var r = Ui.Row(16, t.Grow(), right == "" ? null : Ui.Text(right, Ui.T.Body, Look.Muted)); t.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        foreach (var n in r.FindChildren("*", "Control", true, false)) ((Control)n).MouseFilter = MouseFilterEnum.Ignore; r.MouseFilter = MouseFilterEnum.Ignore; r.SetAnchorsPreset(LayoutPreset.FullRect); r.OffsetLeft = 14; r.OffsetRight = -14; b.AddChild(r); return b;
    }
    protected static Button LinkRow(Hit h) => RowLink(h.Title, h.Sub == "" ? h.Kind : $"{h.Kind}. {h.Sub}", () => Links.Open(h.Link)); protected static HFlowContainer Tabs(IEnumerable<(string Id, string Name)> l, string on, Action<string> f) { var c = Ui.Flow(18); foreach (var (id, name) in l) { var n = id; var b = Ui.Button(name, () => f(n), "Tab"); b.ToggleMode = true; b.ButtonPressed = id == on; c.AddChild(b); } c.Ready += () => { var k = c.GetChildren().OfType<Button>().ToList(); for (int i = 1; i < k.Count; i++) { k[i].FocusNeighborLeft = k[i].GetPathTo(k[i - 1]); k[i - 1].FocusNeighborRight = k[i - 1].GetPathTo(k[i]); } }; return c; }
    protected static Control Op(string id, string line, string? right = null) => RowLink(Lib.OpName(id), line, () => Links.Open("op/" + id), right ?? ""); protected static Control Evidence(string kind) { var k = EvidenceKind.Get(kind); var l = Ui.Text(k.Name, Ui.T.Small, kind is "tournament" or "explained" or "adaptation" ? Look.Text : Look.Muted); l.TooltipText = k.Means; l.MouseFilter = MouseFilterEnum.Stop; return l; }
    protected static Control Sources(IEnumerable<SourceRef> l) { var c = Ui.Col(8); foreach (var s in l) { var u = s.Url; c.AddChild(Ui.Row(14, Ui.Button(Learn.Host(u), () => Learn.Web(u), "Quiet", u).Min(210), Ui.Text($"{s.Claim} Read {s.Accessed}.", Ui.T.Body, Look.Muted, true).Grow())); } return c; }

    /// <summary>Builds the frame. With chapters, Fill is called again whenever another one is chosen.</summary>
    protected void Frame(string title, string sub, string link, (string Id, string Name)[]? chapters = null, string on = "", Action<string>? pick = null, params Control?[] acts)
    {
        Body = Ui.Col(16); Scroll = Ui.Scroll(Ui.Pad(Body, 0, 6, 30, 60)); bool star = link != "" && Shelf.Starred(link); Button? fav = null; if (link != "") fav = Ui.Button(star ? "Remove from favourites" : "Add to favourites", () => { bool now = Shelf.Star(link); fav!.Text = now ? "Remove from favourites" : "Add to favourites"; }, "Quiet");
        var top = Ui.Col(4, Ui.Row(18, Links.CanBack ? Ui.Button("Back", Links.Back, "Quiet") : null, Ui.Text(title, Ui.T.Title).Trim()), Ui.Flow(14).Add(sub == "" ? null : Ui.Text(sub, Ui.T.Body, Look.Muted)).Add(acts.Cast<Node?>().ToArray()).Add(fav, link == "" ? null : Ui.Button("Notes and collections", () => App.Overlay(new NoteBox(link, title)), "Quiet"))); Control main = Scroll;
        if (chapters != null) { Side_ = Ui.Col(2); foreach (var (id, name) in chapters) { var n = id; var b = Ui.Button(name, () => { foreach (var q in Side_.GetChildren()) if (q is Button z) z.SetPressedNoSignal(z.GetMeta("id").AsString() == n); Body.Clear(); pick!(n); Scroll.ScrollVertical = 0; }, "RowButton"); b.SetMeta("id", id); b.ToggleMode = true; b.ButtonPressed = id == on; b.Alignment = HorizontalAlignment.Left; b.SizeFlagsHorizontal = SizeFlags.ExpandFill; Side_.AddChild(b); } var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, SizeFlagsVertical = SizeFlags.ExpandFill }.Add(Side_); Side_.CustomMinimumSize = new(Ui.W(214), 0); s.CustomMinimumSize = new(Ui.W(230), 0); main = Ui.Row(Narrow ? 24 : 48, s, Scroll).Grow(true); }
        var m = Ui.Pad(Ui.Col(18, top, main).Grow(true), 60, 26, 24, 0); m.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(m); if (chapters != null) pick!(on);
    }
    /// <summary>A note already written about this page is shown on it.</summary>
    protected void MyNote(string link) { if (Shelf.State.Notes.TryGetValue(link, out var n)) Body.Add(Ui.Col(2, Ui.Text("Your note", Ui.T.Strong), Ui.Text(n, Ui.T.Body, null, true, 820))); }
}
public static class UiMore
{
    /// <summary>Moves a small mark down so it lines up with the first line of text beside it.</summary>
    public static Control Drop(this Control c, int by) { var m = new MarginContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_top", by); m.AddChild(c); return m; }
    public static T Top<T>(this T c) where T : Control { c.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; return c; } public static T Mid<T>(this T c) where T : Control { c.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return c; }
}

/// <summary>A small window over the page. Escape or a click outside closes it.</summary>
public abstract partial class Overlay : Control
{
    protected VBoxContainer Box = null!; protected virtual float Width => 640; protected virtual bool AtTop => false; public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); var dim = new ColorRect { Color = new(0, 0, 0, .6f) }; dim.SetAnchorsPreset(LayoutPreset.FullRect); dim.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) Close(); }; AddChild(dim); Box = Ui.Col(14); var p = Ui.Panel(Box, Look.Surface, 28, Look.Line); p.CustomMinimumSize = new(Ui.Wide(Width), 0); var c = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }; c.SetAnchorsPreset(AtTop ? LayoutPreset.TopWide : LayoutPreset.FullRect); if (AtTop) c.OffsetTop = 90; c.AddChild(p); AddChild(c); Fill();
    }
    protected abstract void Fill(); public void Close() { if (IsInsideTree()) { GetParent().RemoveChild(this); QueueFree(); } } public override void _Input(InputEvent e) { if (e.IsActionPressed("ui_cancel")) { GetViewport().SetInputAsHandled(); Close(); } }
}
/// <summary>Asks before closing Arcminute while something is not saved.</summary>
public partial class QuitBox : Overlay
{
    readonly string what; readonly Action stay; public QuitBox(string what, Action stay) { this.what = what; this.stay = stay; }
    protected override void Fill() { var b = Ui.Button("Stay", Close, "Primary"); Box.Add(Ui.Text("Close without saving?", Ui.T.Head), Ui.Text($"Not saved yet: {what}. Closing Arcminute drops these changes.", Ui.T.Body, null, true, 580), Ui.Row(12, b, Ui.Button("Close Arcminute", App.Quit, "Outline"))); b.CallDeferred(Control.MethodName.GrabFocus); }
    public override void _ExitTree() => stay();
}
public partial class NoteBox : Overlay
{
    readonly string link, title; public NoteBox(string l, string t) { link = l; title = t; }
    protected override void Fill()
    {
        var s = Learn.Shelf; Box.Clear(); var e = new TextEdit { Text = s.State.Notes.GetValueOrDefault(link, ""), PlaceholderText = "Write anything you want to remember", CustomMinimumSize = new(0, 170), WrapMode = TextEdit.LineWrappingMode.Boundary }; Box.Add(Ui.Text(title, Ui.T.Head).Trim(), Ui.Text("Your note", Ui.T.Strong), e, Ui.Text("Collections", Ui.T.Strong)); var f = Ui.Flow(18); foreach (var (n, l) in s.State.Collections) { var name = n; f.AddChild(Ui.Toggle(n, l.Contains(link), _ => s.Collect(name, link))); } if (s.State.Collections.Count == 0) f.AddChild(Ui.Text("You have no collections yet. Name one to start it with this page.", Ui.T.Body, Look.Muted, true, 520)); var add = new LineEdit { PlaceholderText = "New collection", MaxLength = 60, CustomMinimumSize = new(Ui.W(280), 0) }; void Add() { if (add.Text.Trim() == "") return; s.Note(link, e.Text); s.Collect(add.Text, link); Fill(); } add.TextSubmitted += _ => Add();
        Box.Add(f, Ui.Row(10, add, Ui.Button("Create", Add)), Ui.Row(10, Ui.Button("Save", () => { s.Note(link, e.Text); Close(); App.Toast("Saved."); }, "Primary"), Ui.Button("Copy link", () => { DisplayServer.ClipboardSet(link); App.Toast("Copied. Paste it into search to open this page."); }, "Quiet"), Ui.Button("Close", Close, "Quiet"))); e.CallDeferred(Control.MethodName.GrabFocus);
    }
}

/// <summary>Search over every guide and exercise. Ctrl+K opens it from any page.</summary>
public partial class SearchBox : Overlay
{
    static string last = ""; readonly string start; LineEdit box = null!; VBoxContainer list = null!; string? kind; HFlowContainer kinds = null!; ScrollContainer sc = null!; protected override float Width => 900; protected override bool AtTop => true; public SearchBox(string q = "") => start = q;
    public static readonly string[] Examples = { "Clubhouse CCTV defence", "Oregon basement attack", "Bank five stack", "Siege hard breach", "Vertical audio training", "CS2 footstep training", "Valorant crosshair placement", "Border professional strategies" };
    protected override void Fill()
    {
        box = new LineEdit { PlaceholderText = "Search maps, sites, strategies, operators and exercises", Text = start != "" ? start : last, ClearButtonEnabled = true }; box.AddThemeFontSizeOverride("font_size", 24); list = Ui.Col(0); sc = Ui.Scroll(list); sc.CustomMinimumSize = new(0, Math.Min(620, App.I.GetViewport().GetVisibleRect().Size.Y - 330)); kinds = Ui.Flow(14); Box.Add(Ui.Row(12, box.Grow(), Ui.Button("Close", Close, "Quiet")), kinds, sc); box.TextChanged += _ => { kind = null; Results(); }; box.TextSubmitted += _ => { var b = list.GetChildren().OfType<Button>().FirstOrDefault(); b?.EmitSignal(BaseButton.SignalName.Pressed); }; Results(); box.CallDeferred(Control.MethodName.GrabFocus); box.CallDeferred(LineEdit.MethodName.SelectAll);
    }
    void Go(string link) { last = box.Text; Close(); Links.Open(link); }
    void Results()
    {
        list.Clear(); kinds.Clear(); sc.ScrollVertical = 0; var q = box.Text.Trim(); if (q.StartsWith("arcminute:")) q = q[10..]; if (!Learn.IndexReady) { list.Add(Ui.Text("Getting the library ready", Ui.T.Body, Look.Muted)); return; }
        if (q == "") { var s = Learn.Shelf.State; void Group(string head, IEnumerable<string> l) { var hits = l.Select(Learn.Name).Where(h => h != null).Take(6).ToList(); if (hits.Count == 0) return; list.Add(Ui.Text(head, Ui.T.Body, Look.Muted)); foreach (var h in hits) list.AddChild(Row(h!)); list.AddChild(Ui.Gap(0, 12)); } Group("Recently viewed", s.Recent); Group("Favourites", s.Stars); list.Add(Ui.Text("Try", Ui.T.Body, Look.Muted)); foreach (var e in Examples) { var t = e; list.AddChild(LearnPage.RowLink(e, "", () => { box.Text = t; Results(); box.GrabFocus(); })); } return; }
        if (q.Contains('/') && !q.Contains(' ') && Learn.Name(q) is { } direct) { list.AddChild(Row(direct)); return; } var all = Learn.Index.Find(q, 60); if (all.Count == 0) { list.Add(Ui.Text($"Nothing matches \"{q}\". Try a map, an operator or a skill.", Ui.T.Lead, Look.Muted, true, 700)); return; } var ks = all.GroupBy(h => h.Kind).Select(g => g.Key).Take(8).ToList(); if (ks.Count > 1) foreach (var k in ks.Prepend(null)) { var n = k; var b = Ui.Button(k ?? "Everything", () => { kind = n; Results(); }, "Tab"); b.ToggleMode = true; b.ButtonPressed = kind == k; kinds.AddChild(b); } foreach (var h in (kind == null ? all : Learn.Index.Find(q, 60, kind)).Take(40)) list.AddChild(Row(h));
    }
    Button Row(Hit h) { var l = h.Link; return LearnPage.RowLink(h.Title, h.Sub, () => Go(l), h.Kind); }
    public override void _Input(InputEvent e) { base._Input(e); if (!IsInsideTree()) return; if (e is InputEventKey { Pressed: true, Keycode: Key.Down } && box.HasFocus() && list.GetChildren().OfType<Button>().FirstOrDefault() is { } b) { b.GrabFocus(); GetViewport().SetInputAsHandled(); } }
}
