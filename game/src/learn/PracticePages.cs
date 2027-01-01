using Arcminute.Core;
using Arcminute.Core.Learn;
using Godot;

namespace Arcminute.Game;

/// <summary>Practice in the player's own private match for one Siege map.</summary>
public partial class PracticePage : LearnPage
{
    readonly string id; string? site; static bool atk = true; public PracticePage(string i, string? s) { id = i; site = s; }
    /// <summary>A plan by its address, and the game it belongs to.</summary>
    public static (GamePlan Plan, string Game)? Plan(string link)
    {
        var p = link.Split('/'); if (p.Length < 2) return Practice.Find(link) is { } a ? (a.Plan, a.Game.Id) : null; switch (p[0])
        {
            case "solo" when PlanPage.Find(p[1]) is { } x: { int n = p.Length > 2 && int.TryParse(p[2], out var k) ? k - 1 : 0; return n >= 0 && n < x.S.Team.Count ? (Practice.Solo(x.Map, x.Site, x.S, n, Lib), "r6siege") : null; }
            case "duo" when PlanPage.Find(p[1]) is { } x: return (Practice.Duo(x.Map, x.Site, x.S, Lib), "r6siege"); case "five" when PlanPage.Find(p[1]) is { } x: return (Practice.Five(x.Map, x.Site, x.S, Lib), "r6siege"); case "walk" when Lib.Site(p[1]) is { } s: return (Practice.Walk(s.Map, s.Site), "r6siege"); default: return Practice.Find(link) is { } a ? (a.Plan, a.Game.Id) : null;
        }
    }
    /// <summary>Everything one site offers for practice in the game: link, name and what it trains.</summary>
    public static List<(string Link, string Name, string Text)> For(SiegeMap m, SiegeSite s, bool attack) { var l = new List<(string, string, string)> { ($"walk/{s.Id}", "Walk the site and listen", "Alone, about 15 minutes. Room names, ways in and their sounds") }; foreach (var p in s.Side(attack)) { l.Add(($"five/{p.Id}", $"{p.Name}, five players", "Everyone does their own job against the clock")); l.Add(($"duo/{p.Id}", $"{p.Name}, two players", "One plays the plan, the other tries to beat it")); foreach (var (t, i) in p.Team.Select((t, i) => (t, i))) l.Add(($"solo/{p.Id}/{i + 1}", $"{p.Name}, {Lib.OpName(t.Op)} alone", t.Job)); } return l; }
    public override void _Ready() { var m = Lib.Map(id)!; Frame($"Practise {m.Name}", "In your own custom game. Arcminute only gives the instructions", "practice/" + id, null, "", null, Ui.Button("Map guide", () => Links.Open("map/" + id), "Quiet")); if (site == null || m.Sites.All(s => s.Id != site)) site = m.Sites.FirstOrDefault()?.Id; Fill(m); }
    void Fill(SiegeMap m) { Body.Clear(); if (site == null) { Body.Add(Para("This map has no bomb sites. Load it in a custom game and walk each floor, naming every room before the location text shows it."), Ui.Button("Learn the room names", () => Links.Open("callouts/" + id), "Primary")); return; } var s = m.Sites.First(x => x.Id == site); Body.Add(Ui.Flow(12, Ui.Choice(m.Sites.Select(x => x.Name).ToList(), m.Sites.IndexOf(s), i => { site = m.Sites[i].Id; Fill(m); }, 340), Tabs(new[] { ("a", "Attack"), ("d", "Defence") }, atk ? "a" : "d", x => { atk = x == "a"; Fill(m); }))); foreach (var (l, n, d) in For(m, s, atk)) { var k = l; var last = Shelf.Log.LastOrDefault(r => r.Kind == "practice" && r.Item == l); Body.Add(RowLink(n, d, () => Links.Open(k), last == null ? "" : "Done " + Fmt.When(last.When))); } }
}

/// <summary>Practice plans for one game, grouped by how many people they need.</summary>
public partial class GamePracticePage : LearnPage
{
    readonly string id; static int people; static string map = ""; public GamePracticePage(string i) { id = i; } public override void _Ready() { var g = Practice.Game(id)!; if (g.Maps.All(m => m.Id != map)) map = ""; Frame($"{g.Name} practice", "Plans for a private match, with steps, a clock and a place for your result", "game/" + id); Fill(g); }
    void Fill(GamePractice g)
    {
        Body.Clear(); var sizes = g.Plans.Select(p => p.People).Distinct().OrderBy(x => x).ToList(); if (!sizes.Contains(people)) people = 0; Body.Add(Para(g.Tools), Ui.Flow(12, Ui.Choice(g.Maps.Select(m => m.Name).Prepend("Every map").ToList(), g.Maps.FindIndex(m => m.Id == map) + 1, i => { map = i == 0 ? "" : g.Maps[i - 1].Id; Fill(g); }, 240), Ui.Choice(sizes.Select(n => n == 1 ? "Alone" : $"{n} players").Prepend("Any number of players").ToList(), sizes.IndexOf(people) + 1, i => { people = i == 0 ? 0 : sizes[i - 1]; Fill(g); }, 240))); if (map != "" && g.Maps.Find(m => m.Id == map) is { } mp) Body.Add(Fact("Status", mp.Status + (mp.Note == "" ? "" : ". " + mp.Note)));
        var l = g.Plans.Where(p => (people == 0 || p.People == people) && (map == "" || p.Map == map || p.Map == "any")).ToList(); if (l.Count == 0) Body.Add(Note("No plan matches. Choose every map or any number of players.")); foreach (var p in l) { var q = p; var last = Shelf.Log.LastOrDefault(r => r.Kind == "practice" && r.Item == p.Id); Body.Add(RowLink(p.Name, $"{(p.Map == "any" ? "Any map" : g.Maps.Find(m => m.Id == p.Map)?.Name)}, {(p.People == 1 ? "alone" : $"{p.People} players")}, {p.Minutes:0} minutes. {p.Trains}", () => Links.Open("rehearse/" + q.Id), last == null ? "" : "Done " + Fmt.When(last.When))); }
        var mine = Core.Audio.EnvLibrary.Maps.Where(e => e.Map!.Games.Contains(id) || MapHub.Alias(e.Map.Games, id)).ToList(); if (mine.Count > 0) { Body.Add(Head("Train for it here")); foreach (var e in mine) { var k = e.Id; Body.Add(RowLink(e.Name, e.About, () => Links.Open("env/" + k))); } } if (g.Unsure != "") Body.Add(Head("What we could not confirm"), Para(g.Unsure)); Body.Add(Fold.Make($"Sources, {g.Sources.Count}", Sources(g.Sources)));
    }
}

/// <summary>One plan while it is being done: setup, steps to tick, a clock and a typed result.</summary>
public partial class RehearsePage : LearnPage
{
    readonly GamePlan p; readonly string game; double left, whole; bool on; Label clock = null!; Button go = null!; ProgressBar bar = null!; public RehearsePage(GamePlan pl, string g) { p = pl; game = g; }
    string Name_ => Games.Find(game)?.Name ?? game; string Link => p.Id.Contains('/') ? p.Id : "rehearse/" + p.Id;
    public override void _Ready()
    {
        var parts = p.Parts(); Frame(p.Name, $"{Name_}. {(p.People == 1 ? "Alone" : $"{p.People} players")}, about {p.Minutes:0} minutes", Link, null, "", null, Ui.Button("Save for a phone", () => Files.Save(AudioScreen.FileName(p.Name) + ".html", "*.html", f => File.WriteAllText(f, Practice.Sheet(p, Name_))), "Quiet"), parts.Count > 1 ? Ui.Button("One page per player", () => { var dir = Path.Combine(Shelf.SheetFolder, AudioScreen.FileName(p.Name)); Directory.CreateDirectory(dir); foreach (var (q, i) in parts.Select((q, i) => (q, i))) File.WriteAllText(Path.Combine(dir, $"{i + 1} {AudioScreen.FileName(q.Name)}.html"), Practice.Sheet(p, Name_, q)); App.Toast($"{parts.Count} pages saved. Send each player theirs."); if (!Speaker.Silent) OS.ShellOpen(dir); }, "Quiet") : null);
        clock = Ui.Text("0:00", Ui.T.Huge); bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new(0, 6), MaxValue = 1 }; go = Ui.Button("Start", () => { if (left <= 0) left = whole; on = !on; Tick(); }, "Primary"); Set(p.Steps[0]); Body.Add(Para(p.Trains), Head("Set it up"), Para(p.Setup), Ui.Row(24, clock, Ui.Col(8, Ui.Row(10, go, Ui.Button("Reset", () => { on = false; left = whole; Tick(); }, "Quiet")), bar).Grow().Mid())); if (parts.Count > 1) { var g = Ui.Grid(Narrow ? 1 : Math.Min(3, parts.Count), 30, 16); foreach (var q in parts) g.AddChild(Ui.Col(6, Ui.Text(q.Name, Ui.T.Strong), Bullets(q.Does, 380)).Grow()); Body.Add(Fold.Make("who does what", g, p.People < 5)); }
        Body.Add(Head("Steps")); string key = "do/" + p.Id; foreach (var (s, i) in p.Steps.Select((s, i) => (s, i))) { var q = s; string id = i.ToString(); var t = Ui.Toggle("", Shelf.State.Ticks.GetValueOrDefault(key)?.Contains(id) == true, v => { if (!Shelf.State.Ticks.TryGetValue(key, out var l)) Shelf.State.Ticks[key] = l = new(); if (v) l.Add(id); else l.Remove(id); Shelf.Save(); }); t.TooltipText = "Mark as done"; Body.Add(Ui.Row(14, t.Top(), Ui.Col(2, Ui.Text(s.Do, Ui.T.Body, null, true), s.Check == "" ? null : Ui.Text("Done when: " + s.Check, Ui.T.Body, Look.Muted, true)).Grow(), Ui.Button(s.Clock > 0 ? $"Clock {s.Clock / 60}:{s.Clock % 60:00}" : $"{s.Minutes:0.#} min", () => { Set(q); on = true; Tick(); }, "", "Start the clock for this step").Top())); }
        Body.Add(Ui.Button("Clear the ticks", () => { Shelf.State.Ticks.Remove(key); Shelf.Save(); foreach (var c in Body.FindChildren("*", "CheckButton", true, false)) ((CheckButton)c).SetPressedNoSignal(false); }, "Quiet")); if (p.Measure is { } ms) Result(ms); if (!string.IsNullOrEmpty(p.Link) && Exercise.Of(p.Link, game) is { } same) Body.Add(Head("The same skill here"), Ui.Button(same.Name, () => Links.Open(same.Link)));
    }
    void Result(MeasureOf ms)
    {
        double val = double.NaN; var note = new LineEdit { PlaceholderText = "A note, if you want", MaxLength = 200, CustomMinimumSize = new(Ui.W(360), 0) }; var old = Shelf.Log.Where(r => r.Kind == "practice" && r.Item == p.Id).ToList(); var hist = Ui.Col(4); void Hist() { hist.Clear(); foreach (var r in old.AsEnumerable().Reverse().Take(8)) hist.AddChild(Ui.Text($"{Fmt.When(r.When)}: {r.Text}", Ui.T.Body, Look.Muted, true, 800)); } Hist();
        Body.Add(Head("Your result"), Note("You type this in yourself. It is kept apart from everything Arcminute measures and never changes a rating."), Ui.Row(12, Ui.Text($"{ms.What} ({ms.Unit})", Ui.T.Body, null, true, 360).Mid(), Ui.Number(null, 0, 100000, v => val = v, "", 130, true, () => val = double.NaN), note, Ui.Button("Save result", () => { if (!double.IsFinite(val)) { App.Toast("Type a number first."); return; } var r = new LearnRecord { Kind = "practice", Game = game, Map = p.Map == "any" ? "" : p.Map, Item = p.Id, Typed = true, Text = $"{Fmt.Num(val)} {ms.Unit}{(note.Text.Trim() == "" ? "" : ". " + note.Text.Trim())}" }; About(r); Learn.Log(r); old.Add(r); Hist(); App.Toast("Saved."); })), hist);
    }
    /// <summary>Which strategy, site and player a result belongs to, read from the plan's address.</summary>
    void About(LearnRecord r)
    {
        var q = p.Id.Split('/'); if (q.Length < 2) return; if (q[0] == "walk" && Lib.Site(q[1]) is { } w) { r.Map = w.Map.Id; r.Site = w.Site.Id; return; } if (PlanPage.Find(q[1]) is not { } x) return; r.Map = x.Map.Id; r.Site = x.Site.Id; r.Side = x.S.Side; r.Strategy = x.S.Id; if (q[0] == "solo" && q.Length > 2 && int.TryParse(q[2], out var n) && n >= 1 && n <= x.S.Team.Count) { r.Op = x.S.Team[n - 1].Op; r.Role = x.S.Team[n - 1].Role; }
    }
    void Set(DoStep s) { whole = left = s.Clock > 0 ? s.Clock : Math.Max(10, s.Minutes * 60); on = false; Tick(); } void Tick() { int s = (int)Math.Ceiling(Math.Max(0, left)); clock.Text = $"{s / 60}:{s % 60:00}"; bar.Value = whole <= 0 ? 0 : 1 - left / whole; go.Text = on ? "Pause" : left <= 0 ? "Start again" : "Start"; }
    public override void _Process(double d) { if (!on) return; left -= d; if (left <= 0) { left = 0; on = false; Sfx.Click(); App.Toast("Time is up."); } Tick(); }
}

/// <summary>Personal training: what the player's own results say, and a routine that fills the time they have.</summary>
public partial class ImproveScreen : LearnPage
{
    static bool mineLen; static readonly Improve.Ask ask = new(); static List<Todo> plan = new(); static readonly HashSet<string> gone = new(); VBoxContainer list = null!;
    public override void _Ready() { Frame("Custom Training", "Choose what to improve and how long you have", ""); if (ask.Map == null) { ask.Map = Lib.Map(Shelf.State.LastMap) is { Sites.Count: > 0 } m ? m.Id : "clubhouse"; ask.Site = Lib.Map(ask.Map)!.Sites[0].Id; ask.Op = "ace"; ask.Skip = Shelf.State.Skip.ToHashSet(); ask.Seed = App.NewSeed(); if (App.Profile is { } p && Catalogue.Packs.Any(x => x.Id == p.GameId)) ask.Game = p.GameId; } Fill(); }
    void Make() => plan = Improve.Plan(ask, App.Store.History, App.Audio.History, Shelf.Log, Lib).Where(t => !gone.Contains(t.Link)).ToList();
    void Fill()
    {
        Body.Clear(); var goals = Improve.Goals; var maps = Lib.Maps.Where(m => m.Sites.Count > 0).ToList(); var ops = Lib.Loadouts.Operators.OrderBy(o => o.Name).ToList(); var games = Games.All.Where(g => Catalogue.Packs.Any(p => p.Id == g.Id)).ToList(); var cur = Lib.Map(ask.Map!)!; void Again() { gone.Clear(); Fill(); }
        Body.Add(Ui.Flow(12, Ui.Choice(goals.Select(g => g.Name).ToList(), Array.FindIndex(goals, g => g.Id == ask.Goal), i => { ask.Goal = goals[i].Id; Again(); }, 380), Ui.Choice(Improve.Lengths.Select(n => $"{n} minutes").Append("My own length").ToList(), mineLen ? Improve.Lengths.Length : Array.IndexOf(Improve.Lengths, (int)ask.Minutes), i => { mineLen = i == Improve.Lengths.Length; if (!mineLen) ask.Minutes = Improve.Lengths[i]; Again(); }, 170), mineLen ? Ui.Number(ask.Minutes, 2, 180, v => { ask.Minutes = v; gone.Clear(); Make(); List(); }, "minutes", 90) : null, ask.Goal is "map" or "site" ? Ui.Choice(maps.Select(m => m.Name).ToList(), maps.IndexOf(cur), i => { ask.Map = maps[i].Id; ask.Site = maps[i].Sites[0].Id; Again(); }, 220) : null, ask.Goal == "site" ? Ui.Choice(cur.Sites.Select(s => s.Name).ToList(), cur.Sites.FindIndex(s => s.Id == ask.Site), i => { ask.Site = cur.Sites[i].Id; Again(); }, 300) : null, ask.Goal == "op" ? Ui.Choice(ops.Select(o => o.Name).ToList(), ops.FindIndex(o => o.Id == ask.Op), i => { ask.Op = ops[i].Id; Again(); }, 190) : null, ask.Goal is "aim" or "audio" or "all" or "map" or "site" or "attack" or "defend" ? Ui.Choice(games.Select(g => g.Name).ToList(), games.FindIndex(g => g.Id == ask.Game), i => { ask.Game = games[i].Id; Again(); }, 280) : null));
        Make(); list = Ui.Col(4); Body.Add(list); List(); var skip = Ui.Grid(Narrow ? 2 : 3, 30, 2); foreach (var (id, name) in Improve.Parts) { var k = id; skip.AddChild(Ui.Toggle(name, !ask.Skip.Contains(id), v => { if (v) ask.Skip.Remove(k); else ask.Skip.Add(k); Shelf.State.Skip = ask.Skip.ToList(); Shelf.Save(); Make(); List(); })); } Body.Add(Fold.Make("what may be in a routine", skip));
        var w = Improve.Find(App.Store.History, App.Audio.History, Shelf.Log, Lib, ask.Game); Body.Add(Ui.Gap(0, 6), Ui.Rule(), Head("What your results say")); if (w.Count == 0) Body.Add(Note("Not enough results yet to say anything honest. After a few runs or questions of each kind, your weak spots show here with the numbers behind them.")); foreach (var x in w.Take(8)) { var q = x; Body.Add(Ui.Row(18, Ui.Col(0, Ui.Text(x.Title, Ui.T.Strong), Ui.Text(x.Text, Ui.T.Body, Look.Muted, true)).Grow(), Ui.Button("Practise this", () => Links.Open(q.Link), "", q.LinkTitle))); }
        Body.Add(Ui.Gap(0, 6), Ui.Rule(), Head("Ready-made and saved routines"), Ui.Flow(12, Ui.Button("Aim playlists", () => App.Open("drills")), Ui.Button("Audio routines", () => App.Go(AudioScreen.At("featured", ""))), Ui.Button("Audio coach", () => App.Go(AudioScreen.At("coach", "")))));
    }
    void List()
    {
        list.Clear(); if (plan.Count == 0) { list.Add(Note("Nothing fits. Give it more time or switch some parts back on.")); return; } double sum = plan.Sum(t => t.Minutes); list.Add(Ui.Row(16, Head($"{plan.Count} step{(plan.Count == 1 ? "" : "s")}, about {sum:0} minutes"), Ui.Spring(), Ui.Button("Another mix", () => { ask.Seed = App.NewSeed(); gone.Clear(); Make(); List(); }, "Quiet"), Ui.Button("Start routine", () => PlanBar.Begin(plan), "Primary"))); foreach (var t in plan.ToList()) { var q = t; list.Add(Ui.Row(12, RowLink(t.Title, (t.Shown ? "From your results. " : "") + t.Why, () => Links.Open(q.Link), $"{t.Minutes:0.#} min"), Ui.Button("Remove", () => { gone.Add(q.Link); plan.Remove(q); List(); }, "Quiet"))); }
    }
}

/// <summary>Keeps a mixed routine together. It shows the next step at the bottom of every page while one is running.</summary>
public partial class PlanBar : PanelContainer
{
    static PlanBar? bar; static List<Todo> steps = new(); static int at = -1; public static bool On => at >= 0 && at < steps.Count;
    public static void Begin(IEnumerable<Todo> l) { steps = l.ToList(); at = 0; if (steps.Count == 0) { at = -1; return; } Links.Open(steps[0].Link); }
    static void Step(int d) { at += d; if (at >= steps.Count) { at = -1; App.Toast("Routine done."); App.Open("custom"); return; } if (at < 0) at = 0; Links.Open(steps[at].Link); }
    public static void Show(bool chrome)
    {
        if (!On || !chrome) { if (bar != null) bar.Visible = false; return; } if (bar == null) { bar = new PlanBar(); bar.AddThemeStyleboxOverride("panel", Look.Panel(Look.Raised, 12, Look.Line)); App.Pin(bar); bar.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.Minsize, 24); bar.GrowHorizontal = GrowDirection.Both; bar.GrowVertical = GrowDirection.Begin; } bar.Clear(); var t = steps[at]; bar.AddChild(Ui.Row(16, Ui.Text($"{at + 1} of {steps.Count}", Ui.T.Body, Look.Muted), Ui.Text(t.Title, Ui.T.Strong), at > 0 ? Ui.Button("Previous step", () => Step(-1), "Quiet") : null, Ui.Button("Open again", () => Links.Open(steps[at].Link), "Quiet"), Ui.Button(at + 1 < steps.Count ? "Next step" : "Finish routine", () => Step(1), "Primary"), Ui.Button("End", () => { at = -1; bar!.Visible = false; }, "Quiet"))); bar.Visible = true; bar.OffsetTop = bar.OffsetBottom = -14; bar.ResetSize();
    }
}
