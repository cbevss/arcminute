using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

public partial class AudioScreen
{
    static readonly (string Name, string[] Ids)[] shelves = { ("Warm-ups and full sessions", new[] { "warm3", "warm5", "train10", "train15", "train20", "adv30", "assess" }), ("One skill at a time", new[] { "direction", "vertical", "reaction", "footsteps", "distance", "tracking", "multi" }), ("For a kind of game", new[] { "siege", "tactical", "royale", "fast" }), ("Aim and audio together", new[] { "siegemix" }) };
    void Featured()
    {
        if (SixthFlow.Siege) body.Add(InSiege.TourChoice());
        body.Add(Ui.Row(14, Head("Your routines"), Ui.Spring(), Ui.Button("New routine", () => App.Go(new RoutineEditor(new Routine { Id = "", Name = "My routine" }, Here))), Ui.Button("Import", () => Files.Open("*.json", f => { var r = Import(File.ReadAllText(f)); TS.Routines.Add(r); St.Save(); App.Toast($"Added {r.Name}."); if (App.Current is AudioScreen) Here(); }), "Quiet"))); if (TS.Routines.Count == 0) body.Add(Note("Build your own from any audio or aim drill, or copy one of the routines below.")); foreach (var r in TS.Routines.OrderByDescending(r => TS.RoutineStars.Contains(r.Id))) body.Add(RoutineRow(r, true)); body.Add(Ui.Rule());
        var known = shelves.SelectMany(s => s.Ids).ToHashSet(); foreach (var (name, ids) in shelves) { body.Add(Head(name)); foreach (var r in Routines.Ready.Where(r => ids.Contains(r.Id) || name == shelves[1].Name && !known.Contains(r.Id)).OrderByDescending(r => TS.RoutineStars.Contains(r.Id))) body.Add(RoutineRow(r, false)); body.Add(Ui.Gap(0, 6)); }
    }
    Control RoutineRow(Routine r, bool own)
    {
        bool star = TS.RoutineStars.Contains(r.Id); var acts = Ui.Row(6, Ui.Button("Start", () => RoutineRun.Start(r, Here))); if (Section == "featured") { acts.Add(own ? Ui.Button("Edit", () => App.Go(new RoutineEditor(r.Copy(r.Name), Here, r.Id)), "Quiet") : null, Ui.Button("Copy", () => { TS.Routines.Add(r.Copy(own ? r.Name + " copy" : r.Name)); St.Save(); Fill(); }, "Quiet", "Adds a copy to your routines, which you can change"), Ui.Button(star ? "Unfavourite" : "Favourite", () => { if (!TS.RoutineStars.Remove(r.Id)) TS.RoutineStars.Add(r.Id); St.Save(); Fill(); }, "Quiet"), Ui.Button("Export", () => Files.Save(FileName(r.Name) + ".json", "*.json", f => File.WriteAllText(f, Export(r))), "Quiet"), own ? Ask.Button("Delete", "Delete this routine?", "Delete routine", () => { TS.Routines.Remove(r); TS.RoutineStars.Remove(r.Id); St.Save(); Fill(); }) : null); } var top = Ui.Row(16, Ui.Col(1, Ui.Text(r.Name, Ui.T.Strong), Ui.Text($"{Fmt.Time(Length(r))}. {r.About}", Ui.T.Body, Look.Muted, true, 460)).Grow(), acts); return Section == "featured" ? Ui.Col(2, top, Fold.Make("Steps", RoutineSteps(r)), Ui.Rule()) : Ui.Col(2, top, Ui.Rule());
    }
    static Control RoutineSteps(Routine r) { var g = Ui.Grid(3, 26, 3); for (int i = 0; i < r.Items.Count; i++) { var s = r.Items[i]; g.Add(Ui.Text(StepName(s), Ui.T.Body, s.Kind == "rest" ? Look.Muted : null), Ui.Text(Fmt.Time(Length(s)), Ui.T.Body, Look.Muted), Ui.Text(s.Kind == "aim" ? "Aim drill" : s.Bench ? "Benchmark" : s.Why, Ui.T.Body, Look.Muted)); } return g; }
    /// <summary>A step in words.</summary>
    public static string StepName(RoutineItem i) => i.Kind switch { "rest" => "Rest", "aim" => AimDrill(i.Drill)?.Name ?? "A drill that is not installed", _ => i.Preset != "" ? AudioGames.Preset(i.Preset) is { } p ? $"{p.Name}, {Games.Find(p.Game)?.Name}" : "A game drill that is not installed" : i.Drill.StartsWith("custom:") ? Scene(i.Drill[7..])?.Name ?? "A custom drill that is missing" : AudioDrills.Find(i.Drill)?.Name ?? "A drill that is not installed" };
    public static string FileName(string s) { var t = new string(s.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-').ToArray()).Trim(); return t == "" ? "arcminute" : t; }
    /// <summary>Player-made drills travel inside the file, so the routine works on another computer.</summary>
    public static string Export(Routine r) { var c = Json.Clone(r); c.Scenes = r.Items.Where(i => i.Drill.StartsWith("custom:")).Select(i => Scene(i.Drill[7..])).Where(s => s != null).Select(s => s!).DistinctBy(s => s.Id).ToList(); return Json.Write(c, true); }
    public static Routine Import(string text)
    {
        var r = Routine.Parse(text).Copy(); var have = St.Scenes(); foreach (var s in r.Scenes) { var same = have.Find(x => x.Id == s.Id); if (same != null && Json.Write(same) == Json.Write(s)) continue; string was = s.Id; if (same != null || was == "") s.Id = "a" + Guid.NewGuid().ToString("N")[..10]; St.SaveScene(s); foreach (var i in r.Items) if (i.Drill == "custom:" + was) i.Drill = "custom:" + s.Id; } r.Scenes.Clear(); return r;
    }
}

/// <summary>Plays the steps of a routine one after another, audio and aim drills alike.</summary>
public static class RoutineRun
{
    public sealed class Step { public required RoutineItem It; public string Name = ""; public double Score, Top, Seconds; public double? Usual; public AudioRecord? Audio; public Action<Action>? Open; }
    static AudioStore St => App.Audio;
    public static void Start(Routine r, Action back) { if (!AudioFlow.Setup()) return; if (r.Items.Count == 0) { App.Toast("This routine has no steps yet."); return; } Next(r, 0, new(), back, DateTime.UtcNow.ToString("o")); }
    static void Next(Routine r, int i, List<Step> done, Action back, string began)
    {
        void Leave() { if (done.Count > 0) App.Go(new RoutineDone(r, done, back, began), false); else back(); } if (i >= r.Items.Count) { Leave(); return; } var it = r.Items[i]; void On() => Next(r, i + 1, done, back, began); int n = r.Items.Count(x => x.Kind != "rest"), k = r.Items.Take(i + 1).Count(x => x.Kind != "rest"); bool siege = Core.Maps.SiegeDrills.Together(r.Items.Where(x => x.Kind != "rest").Select(x => x.Preset != "" ? x.Preset : x.Drill)); string note = $"{k} of {n} in {r.Name}." + (it.Why != "" && it.Kind == "audio" ? $" {it.Why}." : "");
        if (it.Kind == "rest") { if (i + 1 >= r.Items.Count) { On(); return; } App.Go(new RestScreen(it.Rest, AudioScreen.StepName(r.Items[i + 1]), On, Leave), false); return; }
        if (it.Kind == "aim") { if (App.Find(it.Drill) is not { } f) { App.Toast("Skipped a drill that is not installed."); On(); return; } App.Play(App.Spec(f.Drill, Routines.AimLevel(it.Level), it.Variant, it.Bench ? MapEx.BenchSeed(it.Drill) : null), Leave, "", note, null, (res, rec) => { var h = App.Store.History.Where(x => x.LikeKey == rec.LikeKey && x.Id != rec.Id).TakeLast(5).ToList(); done.Add(new() { It = it, Name = rec.DrillName, Score = rec.Summary.Score, Top = 1000, Seconds = res.Seconds, Usual = h.Count > 0 ? h.Average(x => x.Summary.Score) : null, Open = b => App.Go(new ResultsScreen(res, rec, b), false) }); On(); }, siege: siege, fixedPlace: it.Bench, want: InSiege.Tour); return; }
        var s = Routines.Spec(it, App.NewSeed(), AudioFlow.LevelFor, id => St.Scenes().Find(x => x.Id == id)); if (s == null) { App.Toast("Skipped a drill that is not installed."); On(); return; }
        void After(AudioResult a) { if (a.Record.Rounds > 0) { var rec = a.Record; var h = St.History.Where(x => x.Like == rec.Like && x.Id != rec.Id).TakeLast(5).ToList(); done.Add(new() { It = it, Name = rec.Name, Score = rec.Score, Top = 100, Seconds = rec.Seconds, Usual = h.Count > 0 ? h.Average(x => x.Score) : null, Audio = rec, Open = b => App.Go(new AudioResultsScreen(rec, a.Replay, b, a), false) }); } On(); }
        if (s.Bench) AudioFlow.Play(s, Leave, s.Title, note + " Benchmark, fixed difficulty.", After, false, "Leave routine", "Start benchmark", r.Id, siege: siege); else { if (s.Def is { Choice: true } && s.Preset == "") s.Answer = App.Audio.Settings.Answer; s.Assisted = App.Audio.Settings.Assist; s.Adaptive = App.Audio.Settings.Adaptive && s.Scene == null; if (s.Adaptive) s.Weights = AudioCoach.Weights(St.History); AudioFlow.Play(s, Leave, "", note, After, false, "Leave routine", siege: siege, want: InSiege.Tour); }
    }
}
/// <summary>A pause between steps that counts down by itself.</summary>
public partial class RestScreen : Control
{
    readonly double secs; readonly string next; readonly Action on, leave; double left; Label count = null!; bool gone; public RestScreen(double s, string next, Action on, Action leave) { secs = left = s; this.next = next; this.on = on; this.leave = leave; }
    public override void _Ready() { count = Ui.Text($"{secs:0}", Ui.T.Huge); var go = Ui.Button("Go on now", () => { gone = true; on(); }, "Primary"); var c = Ui.Col(12, Ui.Text("Rest", Ui.T.Title), count, Ui.Text("Take your headphones off for a moment if you like. Next: " + next, Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), Ui.Row(12, go, Ui.Button("Leave routine", () => { gone = true; leave(); }, "Outline"))); var m = AudioRunner.Veil(c, 0); m.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(m); go.CallDeferred(Control.MethodName.GrabFocus); }
    public override void _Process(double d) { if (gone) return; left -= d; count.Text = $"{Math.Max(0, Math.Ceiling(left)):0}"; if (left <= 0) { gone = true; on(); } }
}
/// <summary>What a finished routine came to, step by step.</summary>
public partial class RoutineDone : Control
{
    readonly Routine r; readonly List<RoutineRun.Step> done; readonly Action back; readonly string began; public RoutineDone(Routine r, List<RoutineRun.Step> d, Action back, string began) { this.r = r; done = d; this.back = back; this.began = began; }
    public override void _Ready()
    {
        void Here() => App.Go(new RoutineDone(r, done, back, began), false); int all = r.Items.Count(i => i.Kind != "rest"); var c = Ui.Col(10, Ui.Text(r.Name, Ui.T.Title), Ui.Text($"{done.Count} of {all} finished, {Fmt.Time(done.Sum(d => d.Seconds))} of play", Ui.T.Lead, Look.Muted));
        var b = done.Where(d => d.Audio is { Kind: "benchmark" }).ToList(); if (b.Count > 0) { var h = App.Audio.History; string set = AudioRating.Setup(b[0].Audio!); var now = AudioRating.Of(h, set); var was = AudioRating.Of(h.Where(x => string.CompareOrdinal(x.When, began) < 0).ToList(), set); var (v, have, _) = AudioRating.Overall(now); var (o, _, _) = AudioRating.Overall(was); if (v is { } q) c.Add(Ui.Row(20, Ui.Text($"{q:0}", Ui.T.Huge), Ui.Col(0, Ui.Text(AudioRating.RankOf(q).Text, Ui.T.Head), Ui.Text(o is { } z ? $"{q - z:+0;-0;0} against your rating before this" : "Your first rating", Ui.T.Body, Look.Muted)))); else c.Add(Ui.Text($"{have} skills measured so far. A rating needs {AudioRating.NeedForOverall}.", Ui.T.Lead)); var g = Ui.Grid(4, 26, 6); foreach (var k in now.Where(k => k.Value != null)) { var w = was.First(x => x.C.Id == k.C.Id).Value; g.Add(Ui.Text(k.C.Name).Min(170), new SkillBar(k.Value, w).Min(300, 22), Ui.Text($"{k.Value:0}", Ui.T.Strong), Ui.Text(w == null ? "First measured" : $"{k.Value - w:+0;-0;0}", Ui.T.Body, Look.Muted)); } c.Add(g); }
        c.Add(Ui.Gap(0, 8)); foreach (var d in done) { var x = d; c.Add(Ui.Row(18, Ui.Text(d.Name, Ui.T.Strong).Trim(), Ui.Text($"{d.Score:0}", Ui.T.Reading).Min(80), Ui.Text($"of {d.Top:0}", Ui.T.Body, Look.Muted), Ui.Text(d.Usual is { } u ? $"{d.Score - u:+0;-0;0} on your average" : "First run", Ui.T.Body, Look.Muted).Min(210), Ui.Button("Open", () => x.Open!(Here))), Ui.Rule()); } var ok = Ui.Button("Done", back, "Primary"); c.Add(Ui.Gap(0, 8), Ui.Row(12, ok, Ui.Button("Start it again", () => RoutineRun.Start(r, back), "Outline"))); c.CustomMinimumSize = new(Ui.W(1000), 0); var s = Ui.Scroll(Ui.Pad(c, 96, 56, 96, 40)); s.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(s); ok.CallDeferred(Control.MethodName.GrabFocus);
    }
}

/// <summary>Builds a routine from audio drills, game drills, the player's own drills, aim drills and rests.</summary>
public partial class RoutineEditor : Control
{
    readonly Routine r; readonly Action back; readonly string? over; readonly VBoxContainer list = Ui.Col(6); Label total = null!; readonly VBoxContainer adder = Ui.Col(10); static int kind; string pick = ""; bool dirty; static readonly string[] levels = { "auto", "beginner", "intermediate", "advanced", "expert" }, levelNames = { "My level", "Beginner", "Intermediate", "Advanced", "Expert" };
    public RoutineEditor(Routine r, Action back, string? over = null) { this.r = r; this.back = back; this.over = over; }
    public override void _Ready()
    {
        var name = new LineEdit { Text = r.Name, MaxLength = 60, CustomMinimumSize = new(Ui.W(420), 0) }; name.TextChanged += t => { r.Name = t; dirty = true; }; var about = new LineEdit { Text = r.About, PlaceholderText = "What it is for", MaxLength = 200, CustomMinimumSize = new(Ui.W(420), 0) }; about.TextChanged += t => { r.About = t; dirty = true; }; total = Ui.Text("", Ui.T.Lead);
        var left = Ui.Col(14, Ui.Text(over == null ? "New routine" : "Edit routine", Ui.T.Title), Ui.Field("Name", name, null, 110), Ui.Field("About", about, null, 110), total, list, Ui.Gap(0, 6), Ui.Flow(12, Ui.Button("Save routine", Save, "Primary"), Ui.Button("Start without saving", () => { if (Good()) RoutineRun.Start(r, () => App.Go(new RoutineEditor(r, back, over))); }, "Outline"), Ask.Button("Cancel", "Leave without saving your changes?", "Leave", back, () => dirty))); var row = Ui.W(1000) < 860 ? Ui.Col(30, left, adder) : (Control)Ui.Row(60, left.Grow(), adder.Min(420)); var s = Ui.Scroll(Ui.Pad(row, 96, 44, 60, 60)); s.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(s); Adder(); Fill();
    }
    bool Good() { if (string.IsNullOrWhiteSpace(r.Name)) r.Name = "My routine"; var k = Json.Clone(r); if (k.Id == "") k.Id = "new"; var e = Routine.Check(k); if (r.Items.Count == 0) { App.Toast("Add at least one step first."); return false; } if (e.Count > 0) { App.Toast(string.Join("\n", e.Take(3))); return false; } return true; }
    void Save() { if (!Good()) return; var set = App.Audio.Settings; if (over != null && set.Routines.FindIndex(x => x.Id == over) is >= 0 and var i) { r.Id = over; set.Routines[i] = r; } else { if (r.Id == "") r.Id = "r" + Guid.NewGuid().ToString("N")[..10]; set.Routines.Add(r); } App.Audio.Save(); App.Toast("Routine saved."); back(); }
    void Fill(int focus = -1, string at = "")
    {
        list.Clear(); total.Text = Total(); if (r.Items.Count == 0) list.Add(Ui.Text("Add steps from the list beside this.", Ui.T.Body, Look.Muted));
        for (int i = 0; i < r.Items.Count; i++)
        {
            int k = i; var s = r.Items[i]; void Ch(int f, string a) { dirty = true; Fill(f, a); } var opt = Ui.Row(8); if (s.Kind == "rest") opt.Add(Ui.Slider(s.Rest, 5, 300, 5, v => { s.Rest = (int)v; dirty = true; Sum(); }, v => $"{v:0} s", 160)); else if (s.Kind == "aim") opt.Add(Ui.Choice(new[] { "Beginner", "Standard", "Advanced" }, (int)Routines.AimLevel(s.Level), j => { s.Level = new[] { "beginner", "intermediate", "advanced" }[j]; Ch(k, ""); }, 150), Ui.Choice(new[] { "Short", "Full" }, s.Variant == "full" ? 1 : 0, j => { s.Variant = j == 1 ? "full" : "short"; Ch(k, ""); }, 110));
            else { bool own = s.Drill.StartsWith("custom:"); if (!own && !s.Bench) opt.Add(Ui.Choice(levelNames, Math.Max(0, Array.IndexOf(levels, s.Level)), j => { s.Level = levels[j]; Ch(k, ""); }, 160)); if (!s.Bench) opt.Add(Ui.Slider(s.Rounds > 0 ? s.Rounds : Routines.Spec(s, 1, AudioFlow.LevelFor, id => App.Audio.Scenes().Find(x => x.Id == id)) is { } q ? q.Trials > 0 ? q.Trials : q.Scene?.Rounds ?? q.Def!.Trials : 10, 1, 60, 1, v => { s.Rounds = (int)v; dirty = true; Sum(); }, v => $"{v:0} rounds", 110)); if (!own && s.Preset == "") opt.Add(Ui.Toggle("Benchmark", s.Bench, v => { s.Bench = v; Ch(k, ""); })); }
            var time = Ui.Text(Fmt.Time(AudioScreen.Length(s)), Ui.T.Body, Look.Muted).Min(100); time.Name = "time" + i; void Move(int d) { (r.Items[k], r.Items[k + d]) = (r.Items[k + d], r.Items[k]); Ch(k + d, d < 0 ? "Up" : "Down"); } var up = Ui.Button("Up", () => Move(-1), "Quiet"); up.Disabled = i == 0; var dn = Ui.Button("Down", () => Move(1), "Quiet"); dn.Disabled = i == r.Items.Count - 1; var acts = Ui.Row(2, up, dn, Ui.Button("Duplicate", () => { r.Items.Insert(k + 1, Json.Clone(s)); Ch(k + 1, "Duplicate"); }, "Quiet"), Ui.Button("Remove", () => { r.Items.RemoveAt(k); Ch(Math.Min(k, r.Items.Count - 1), "Remove"); }, "Quiet")); list.Add(Ui.Row(12, Ui.Text($"{i + 1}", Ui.T.Strong, Look.Muted).Min(26), Ui.Text(AudioScreen.StepName(s), Ui.T.Strong).Trim(), time), Ui.Flow(14, opt, acts), Ui.Rule());
            if (i == focus && at != "") foreach (var b in acts.GetChildren().OfType<Button>()) if (b.Text == at && !b.Disabled) b.CallDeferred(Control.MethodName.GrabFocus);
        }
    }
    string Total() => r.Items.Count == 0 ? "No steps yet" : $"{Fmt.Time(AudioScreen.Length(r))}, {r.Items.Count} step{(r.Items.Count == 1 ? "" : "s")}, with the time between steps included";
    void Sum() { total.Text = Total(); for (int i = 0; i < r.Items.Count; i++) if (list.FindChild("time" + i, true, false) is Label l) l.Text = Fmt.Time(AudioScreen.Length(r.Items[i])); }
    void Adder()
    {
        adder.Clear(); var kinds = new[] { "Audio drill", "Game-specific audio drill", "Your own audio drill", "Aim drill", "Rest" }; adder.Add(Ui.Text("Add a step", Ui.T.Head), Ui.Choice(kinds, kind, i => { kind = i; pick = ""; Adder(); }, 360)); List<(string Id, string Name)> l = kind switch { 0 => AudioDrills.All.Select(d => (d.Id, d.Name)).ToList(), 1 => AudioGames.All.SelectMany(g => g.Presets.Select(p => (p.Full, $"{Games.Find(g.Game)?.Name}: {p.Name}"))).OrderBy(x => x.Item2).ToList(), 2 => App.Audio.Scenes().Select(s => ("custom:" + s.Id, s.Name)).ToList(), 3 => App.Drills().Select(d => (d.Drill.Id, $"{d.Pack.Name}: {d.Drill.Name}")).OrderBy(x => x.Item2).ToList(), _ => new() }; if (kind == 2 && l.Count == 0) { adder.Add(Ui.Text("Drills you make under Custom drills appear here.", Ui.T.Body, Look.Muted, true, 380)); return; }
        if (kind != 4) { var find = new LineEdit { PlaceholderText = "Search", CustomMinimumSize = new(Ui.W(360), 0), ClearButtonEnabled = true }; var items = new ItemList { CustomMinimumSize = new(Ui.W(400), 380), FocusMode = FocusModeEnum.All }; void Show_(string f) { items.Clear(); foreach (var (id, name) in l.Where(x => x.Name.Contains(f, StringComparison.OrdinalIgnoreCase))) { int j = items.AddItem(name); items.SetItemMetadata(j, id); items.SetItemTooltip(j, name); } if (items.ItemCount > 0) { items.Select(0); pick = items.GetItemMetadata(0).AsString(); } else pick = ""; } find.TextChanged += Show_; items.ItemSelected += i => pick = items.GetItemMetadata((int)i).AsString(); items.ItemActivated += i => { pick = items.GetItemMetadata((int)i).AsString(); Add_(); }; adder.Add(find, items); Show_(""); } adder.Add(Ui.Button(kind == 4 ? "Add a 30-second rest" : "Add to routine", Add_)); if (kind != 4) adder.Add(Ui.Button("Import a drill", () => Files.Open("*.json", f => { var s = AudioStore.ParseScene(File.ReadAllText(f)); s.Id = ""; App.Audio.SaveScene(s); kind = 2; Adder(); }), "Quiet"));
    }
    void Add_() { if (kind != 4 && pick == "") return; r.Items.Add(kind switch { 1 => new() { Preset = pick, Drill = AudioGames.Preset(pick)!.Drill }, 3 => new() { Kind = "aim", Drill = pick, Level = "intermediate", Variant = "short" }, 4 => new() { Kind = "rest", Rest = 30 }, _ => new() { Drill = pick } }); dirty = true; Fill(); }
}
