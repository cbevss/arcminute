using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Friends;
using Godot;

namespace Arcminute.Game;

/// <summary>A leaderboard for every drill, level and way of playing it: this player, others who played on this computer, and friends whose scores have arrived.</summary>
public partial class BoardScreen : LearnPage
{
    static string tab = "played", find = "", group = "", kind = "aim", id = "", level = "Standard", way = "full", input = ""; static int version; static bool every; VBoxContainer list = null!, board = null!; const int Most = 300;
    /// <summary>The page with one leaderboard open.</summary>
    public static BoardScreen? At(string key) { if (BoardKey.Parse(key) is not { } k) return null; Set(k); tab = Training.Find(k.Kind, k.Id)?.Tab ?? (k.Kind == "aim" ? "aim" : k.Kind == "ear" ? "ear" : "know"); find = ""; group = Training.Find(k.Kind, k.Id)?.Group ?? ""; return new(); }
    static void Set(BoardKey k) { kind = k.Kind; id = k.Id; version = k.V; level = k.Level; way = k.Way; input = k.Input; }
    public static Button Open(Func<BoardKey?> k, string text = "Leaderboard", string look = "Outline") => Ui.Button(text, () => { if (k() is { } b) Links.Open("board/" + b); else App.Toast("Runs with changed settings have no leaderboard, because nobody else plays the same thing."); }, look, "Scores of you and your friends on exactly this");
    static FriendStore F => Together.Friends; static IReadOnlyList<RunRecord> AimRuns => App.Store.History; static IReadOnlyList<AudioRecord> EarRuns => App.Audio.History;
    /// <summary>The version of a drill that is installed now. Older versions keep their own leaderboards.</summary>
    static int Now(string kind, string id) => kind == "aim" ? App.Find(id)?.Drill.V ?? 1 : kind == "ear" ? id.StartsWith("custom:") ? App.Audio.Scenes().Find(x => "custom:" + x.Id == id)?.Print ?? 1 : AudioDrills.Find(id.Contains('/') ? AudioGames.Preset(id)?.Drill ?? "" : id)?.V ?? 1 : 1;
    static BoardKey Key => new(kind, id, version, kind == "quiz" ? "" : level, way, kind == "quiz" ? "" : input);

    public override void _Ready()
    {
        if (input == "") input = App.InputKind; Frame("Leaderboards", "One for every drill, level and way of playing. Friends appear once you have played together or opened their score file", "", null, "", null, Ui.Button("Play with friends", () => App.Open("friends")), Ui.Button("Open a friend's scores", Take, "Quiet", "A file a friend saved from this page")); if (id == "") First(); Fill();
    }
    static void Take() => Files.Open("*.arcscores", f => { if (new FileInfo(f).Length > ScoreFile.Max) throw new InvalidDataException("This score file is too large."); var text = File.ReadAllText(f); App.Later(() => FriendStore.Read(text), t => { if (!t.IsCompletedSuccessfully) { App.Toast(t.Exception?.GetBaseException() is InvalidDataException e ? e.Message : "This score file could not be read."); return; } string name; int n, ok; try { (name, n, ok) = F.Import(t.Result); } catch (InvalidDataException e) { App.Toast(e.Message); return; } App.Toast(n == 0 ? $"Nothing new from {name}." : $"{n} score{(n == 1 ? "" : "s")} from {name}" + (ok > 0 ? $", {ok} worked out again from the replay" : "") + "."); if (App.Current is not BoardScreen) return; tab = "played"; id = ""; App.Open("boards"); }); });
    static void First() { if (F.Used(AimRuns, EarRuns).FirstOrDefault().Key is { } k) { Set(k); return; } var d = HomeScreen.Continue(App.Me()).Drill; Set(BoardKey.Of(App.Spec(d), App.InputKind)!); tab = "aim"; }
    void Fill()
    {
        Body.Clear(); Body.Add(Tabs(Training.Tabs.Prepend(("played", "With scores")).Append(("people", "Names and sharing")), tab, t => { tab = t; group = ""; find = ""; Fresh(); Fill(); })); if (tab == "people") { People(); return; } board = Ui.Col(14); board.SizeFlagsHorizontal = SizeFlags.ExpandFill; list = Ui.Col(0); var left = Ui.Col(12); left.CustomMinimumSize = new(Ui.W(430), 0);
        if (tab != "played") { var all = Training.All(tab); var gs = all.Select(t => t.Group).Distinct().ToList(); if (!gs.Contains(group)) group = gs.Contains(Games.Find(App.Me().GameId)?.Name ?? "") ? Games.Find(App.Me().GameId)!.Name : gs[0]; var box = new LineEdit { PlaceholderText = "Search all of them", Text = find, ClearButtonEnabled = true }; box.TextChanged += t => { find = t; List(); }; left.Add(box, Ui.Choice(gs, gs.IndexOf(group), i => { group = gs[i]; find = ""; box.Text = ""; List(); }, 430)); }
        left.Add(list); Body.Add(Narrow ? Ui.Col(26, board, left) : Ui.Row(48, left.Top(), board)); List(); Board();
    }
    /// <summary>After a change of tab the leaderboard shown is one of that tab.</summary>
    static void Fresh()
    {
        if (tab == "people") return; if (tab == "played") { var l = F.Used(AimRuns, EarRuns); if (l.Count > 0 && !l.Any(x => x.Key.Equals(Key))) Set(l[0].Key); return; } var all = Training.All(tab); if (all.Find(t => t.Kind == kind && t.Id == id) is { } on) { group = on.Group; return; } string game = Games.Find(App.Me().GameId)?.Name ?? ""; if ((all.Find(t => t.Group == game) ?? all.FirstOrDefault()) is { } first) Choose(first);
    }
    void List()
    {
        list.Clear(); if (tab == "played") { var used = F.Used(AimRuns, EarRuns); if (used.Count == 0) { list.Add(Note("Nobody has a score yet. Play any drill and it shows here.", 400)); return; } foreach (var (k, n, _) in used.Take(60)) { var q = k; var (place, of) = Place(k); list.AddChild(Row(Training.Title(k), Training.Detail(k), place == 0 ? $"{of} player{(of == 1 ? "" : "s")}" : of == 1 ? "Only you" : $"{Nth(place)} of {of}", k.Equals(Key), () => { Set(q); List(); Board(); })); } if (used.Count > 60) list.Add(Note($"The {60} newest of {used.Count}. Choose a tab above to find the others.", 400)); return; }
        var l = Training.All(tab).Where(t => find == "" ? t.Group == group : t.Fits(find)).ToList(); if (l.Count == 0) list.Add(Note($"Nothing matches \"{find}\".", 400)); foreach (var t in l.Take(120)) { var q = t; list.AddChild(Row(t.Name, find == "" ? t.Sub : t.Sub.StartsWith(t.Group) ? t.Sub : $"{t.Group}. {t.Sub}", "", t.Kind == kind && t.Id == id, () => { Choose(q); List(); Board(); })); }
    }
    static Button Row(string a, string b, string right, bool on, Action f) { var r = RowLink(a, b, f, right, on); r.ToggleMode = true; r.ButtonPressed = on; return r; }
    static (int Place, int Of) Place(BoardKey k) { var l = F.Board(k, AimRuns, EarRuns); var p = FriendStore.Places(l); int i = l.FindIndex(r => r.Mine); return (i < 0 ? 0 : p[i], l.Count); }
    public static string Nth(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
    /// <summary>Opens another drill at the level and way the player last used for it, or the usual one.</summary>
    static void Choose(Thing t)
    {
        var last = F.Used(AimRuns.Where(r => r.Drill == t.Id), EarRuns.Where(r => (r.Preset != "" ? r.Preset : r.Drill) == t.Id)).Select(x => x.Key).FirstOrDefault(k => k.Kind == t.Kind && k.Id == t.Id && k.V == Now(t.Kind, t.Id)); if (last != null) { Set(last); return; }
        kind = t.Kind; id = t.Id; version = Now(t.Kind, t.Id); input = App.InputKind; if (kind == "aim") { if (!Enum.TryParse<Level>(level, out _)) level = "Standard"; way = BoardKey.WayOf(way.Split(' ')[0] == "short" ? "short" : "full", App.Find(id) is { } f ? Loadout.For(f.Drill)?.Gun ?? "" : ""); } else if (kind == "ear") { var p = AudioGames.Preset(id); level = p?.Level ?? (id.StartsWith("custom:") ? "custom" : AudioFlow.LevelFor(id) is var v && v != "custom" ? v : "intermediate"); way = $"{(AudioDrills.Find(p?.Drill ?? id) is { Choice: true } ? AudioFlow.Set.Answer : "aim")} {(AudioFlow.Set.Adaptive && level != "custom" ? "adaptive" : "fixed")}"; if (Shot(id) is { } shot && Loadout.For(shot)?.Gun is { Length: > 0 } g) way += " " + g; } else { level = ""; way = id.StartsWith("callouts/") ? "choose 12" : ""; }
    }
    void Board()
    {
        board.Clear(); var k = Key; var rows = F.Board(k, AimRuns, EarRuns, every); var places = FriendStore.Places(rows); var t = Training.Find(kind, id); int now = Now(kind, id); board.Add(Ui.Text(Training.Title(k), Ui.T.Title, null, true), Ui.Text(t == null ? "This drill is not installed here, so it can only be looked at." : version != now ? $"{(id.StartsWith("custom:") ? "An earlier form" : $"Version {version}")} of this drill. The drill has changed since, so new runs go on another leaderboard." : (t.Sub.StartsWith(t.Group) ? t.Sub : $"{t.Group}. {t.Sub}") + (way.StartsWith("friends ") ? $". {way[8..]} questions, 40 seconds each" : ""), Ui.T.Body, Look.Muted, true)); var f = Ui.Flow(12); void Pick(IReadOnlyList<(string Id, string Name)> l, string on, Action<string> set, float w) { int i = l.ToList().FindIndex(x => x.Id == on); f.AddChild(Ui.Choice(l.Select(x => x.Name).ToList(), i, j => { set(l[j].Id); List(); Board(); }, w)); }
        if (kind == "aim") { Pick(Enum.GetNames<Level>().Select(n => (n, n)).ToList(), level, v => level = v, 160); Pick(new[] { ("full", "Full run"), ("short", "Short run") }, k.Variant, v => way = BoardKey.WayOf(v, k.Gun), 160); if (App.Find(id) is { } taken && Guns.Takes(taken.Drill)) foreach (var c in Loadout.GunChoice(k.Gun, g => { way = BoardKey.WayOf(k.Variant, g); List(); Board(); }, "The drill's own weapon", false)) f.AddChild(c); }
        else if (kind == "ear")
        {
            var w = way.Split(' '); string gun = k.Gun == "" ? "" : " " + k.Gun; bool own = id.StartsWith("custom:"), preset = id.Contains('/'); if (!own) { var lv = AudioDrills.Levels.Take(4).Select(x => (x.Id, x.Name)).ToList(); if (!preset) lv.Add(("benchmark", "Benchmark")); Pick(lv, level, v => { level = v; way = $"{(v == "benchmark" ? "aim" : w[0])} {(v == "benchmark" ? "benchmark" : w[1] == "benchmark" ? AudioFlow.Set.Adaptive ? "adaptive" : "fixed" : w[1])}{(v == "benchmark" ? "" : gun)}"; }, 170); }
            if (level != "benchmark") { if (AudioDrills.Find(AudioGames.Preset(id)?.Drill ?? id) is { Choice: true }) Pick(new[] { ("aim", "Answer by aiming"), ("choice", "Answer by choosing a side") }, w[0], v => way = $"{v} {w[1]}{gun}", 270); if (!own) Pick(new[] { ("fixed", "Fixed difficulty"), ("adaptive", "Adjusts to the player") }, w[1], v => way = $"{w[0]} {v}{gun}", 230); if (Shot(id) != null) foreach (var c in Loadout.GunChoice(k.Gun, g => { way = $"{w[0]} {w[1]}{(g == "" ? "" : " " + g)}"; List(); Board(); }, "The drill's own weapon", false)) f.AddChild(c); }
        }
        else if (Training.Shared(id))
        {
            var w = way.Split(' '); bool own = !id.StartsWith("callouts/"); int n = w.Length > 1 && int.TryParse(w[1], out int m) ? m : 12; Pick((own ? new[] { ("", "On your own") } : Training.Ways).Append(("friends", "With friends")).ToList(), w[0], v => way = v switch { "" or "match" => v, "friends" => BoardKey.Friends(10), _ => $"{v} {(CalloutPage.Counts.Contains(n) ? n : 12)}" }, 230); if (w[0] is not ("" or "match" or "friends")) Pick(CalloutPage.Counts.Select(c => (c.ToString(), $"{c} questions")).ToList(), n.ToString(), v => way = $"{w[0]} {v}", 170);
        } if (kind != "quiz" && (App.Store.Settings.Input.PadEnabled || input == "pad" || F.Used(AimRuns, EarRuns).Any(x => x.Key.Id == id && x.Key.Input == "pad"))) Pick(new[] { ("mouse", "Mouse"), ("pad", "Controller") }, input, v => input = v, 160); if (f.GetChildCount() > 0) board.Add(f); else f.Free();
        if (rows.Count == 0) board.Add(Ui.Gap(0, 6), Ui.Text("No scores yet", Ui.T.Head), Note("Set the first one, or play it with friends. Everybody in the room lands here.", 620)); else { if (rows.Any(r => r.Mine)) board.Add(Ui.Toggle("Show all my runs", every, v => { every = v; Board(); })); var g = Ui.Col(2); for (int i = 0; i < Math.Min(rows.Count, Most); i++) g.AddChild(Line(rows[i], places[i], k)); board.Add(g); if (rows.Count > Most) board.Add(Note($"The best {Most} of {rows.Count}.")); }
        bool can = t != null && version == now; var acts = Ui.Flow(12); if (can) { bool group = k.Kind == "quiz" && k.Way.StartsWith("friends"); if (!group) acts.Add(Ui.Button("Play", () => Play(k), "Primary")); if (Training.Shared(id) || kind != "quiz") acts.Add(Ui.Button("Play this with friends", () => { try { if (Training.Item(k) is { } i) Together.Add(i); else App.Toast("This cannot be played together."); } catch (InvalidDataException e) { App.Toast(e.Message); } }, group ? "Primary" : "Outline", "Adds it to the list for your room")); if (kind != "quiz" || !id.StartsWith("callouts/")) acts.Add(Ui.Button("About this drill", () => Links.Open(Training.Link(t!)), "Quiet")); }
        if (F.Own(k, AimRuns, EarRuns).Any(r => r.Mine)) acts.Add(Ui.Button("Save my score for a friend", () => Send(k), "Quiet", "A small file with this score and its replay. Your friend opens it on this page")); board.Add(Ui.Gap(0, 4), acts);
    }
    static void Send(BoardKey? k) { string text; try { text = F.Export(AimRuns, App.Audio, k); } catch (InvalidDataException e) { App.Toast(e.Message); return; } var n = string.Concat((k == null ? "my scores" : Training.Title(k)).ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')); Files.Save(n + ".arcscores", "*.arcscores", f => Store.WriteAtomic(f, System.Text.Encoding.UTF8.GetBytes(text))); }
    static Control Line(BoardRow r, int place, BoardKey k)
    {
        var (word, why) = r.Mine || r.Who == "" ? ("", "") : r.Seen switch { Seen.Here => ("Checked", "Worked out again on this computer from the recorded mouse movement."), Seen.ByHost => ("Checked by host", "The host of the room worked this score out again from the recorded mouse movement."), _ => ("As sent", "This is what the player's own copy reported. There was no replay to check it with.") }; var note = Ui.Text(word, Ui.T.Body, Look.Muted).Min(130); note.TooltipText = why; note.MouseFilter = MouseFilterEnum.Pass; Action? watch = !r.Mine && r.Who != "" || r.Run == "" ? null : k.Kind == "aim" ? AimRuns.FirstOrDefault(x => x.Id == r.Run) is { HasReplay: true } a ? () => ReplaysScreen.Watch(a) : null : EarRuns.FirstOrDefault(x => x.Id == r.Run) is { HasReplay: true } e ? () => AudioFlow.Replay(e, Links.Return) : null;
        var row = Ui.Row(18, Num(place.ToString(), 34, Look.Muted), Ui.Text(r.Name, r.Mine ? Ui.T.Strong : Ui.T.Body).Trim(), r.Sight == "" || Narrow ? null : Ui.Text(Guns.SightName(r.Sight), Ui.T.Body, Look.Muted), Num($"{r.Score:0}", 54, null), Ui.Text(Fmt.When(r.When), Ui.T.Body, Look.Muted).Min(180), Narrow ? null : note, watch == null ? Ui.Gap(Ui.W(84)) : Ui.Button("Watch", watch, "Quiet").Min(84)); row.CustomMinimumSize = new(0, 46); return Ui.Panel(row, r.Mine ? Look.Raised : Colors.Transparent, 8);
    }
    /// <summary>The settings of a listening drill whose rounds end with a shot, or nothing for any other drill.</summary>
    static Core.Audio.AudioSpec? Shot(string id) { var s = id.StartsWith("custom:") ? App.Audio.Scenes().Find(x => "custom:" + x.Id == id) is { } c ? new Core.Audio.AudioSpec { Scene = c } : null : id.Contains('/') ? AudioGames.Preset(id)?.Spec(1) : AudioDrills.Find(id) != null ? new Core.Audio.AudioSpec { Drill = id } : null; return s is { Shoots: true } ? s : null; }
    static Label Num(string s, float w, Color? c) { var l = Ui.Text(s, Ui.T.Strong, c); l.HorizontalAlignment = HorizontalAlignment.Right; l.CustomMinimumSize = new(w, 0); return l; }
    static void Play(BoardKey k)
    {
        if (k.Kind == "quiz") { if (k.Id.EndsWith("/rooms")) MapHub.Rooms(EnvLibrary.Find(k.Id.Split('/')[1])!, Links.Return); else if (k.Id.StartsWith("callouts/")) { CalloutPage.Way(k.Way); Links.Open(k.Id); } else Links.Open(k.Id); return; } if (k.Input != App.InputKind) App.Toast(k.Input == "pad" ? "You are set to aim with the mouse, so this run goes on the mouse leaderboard." : "You are set to aim with a controller, so this run goes on the controller leaderboard.");
        if (k.Kind == "aim") { if (Training.Aim(k) is { } a) App.Play(a, Links.Return); } else if (Training.Ear(k) is { } e) { if (e.Bench) AudioFlow.Benchmark(e, Links.Return); else AudioFlow.Play(e, Links.Return, asIs: true); }
    }

    // ---- Names and sharing ----
    void People()
    {
        var me = F.Me; var name = new LineEdit { Text = me.Name, PlaceholderText = "Your name for friends", MaxLength = 24, CustomMinimumSize = new(Ui.W(300), 0) }; name.TextChanged += t => { me.Name = FriendStore.Clean(t, 24); }; name.FocusExited += F.SaveMe; name.TreeExiting += F.SaveMe; Body.Add(Ui.Field("Your name", name, "Friends see it on leaderboards and in rooms", 300), Ui.Field("Share my best scores", Ui.Toggle("With friends in the same room", me.Share, v => { me.Share = v; F.SaveMe(); }), "Only the score, date and drill. Without this, friends still get the scores you make in the room", 300), Ui.Field("Send scores without a room", Ui.Button("Save all my best scores", () => Send(null), "Outline"), "One file. Your friend opens it on this page", 300), Ui.Rule(), Head("Friends whose scores are here")); var l = F.People(); if (l.Count == 0) Body.Add(Note("Nobody yet. Play in a room together, or open a score file from a friend."));
        foreach (var (who, n, c) in l) { var w = who; Body.Add(Ui.Row(18, Ui.Text(n, Ui.T.Strong).Min(260), Ui.Text($"{c} score{(c == 1 ? "" : "s")}", Ui.T.Body, Look.Muted).Min(140), Ask.Button("Remove", $"Remove every score of {n} from this computer?", "Remove", () => { F.Forget(w); Fill(); }))); } Body.Add(Ui.Gap(0, 4), Note("Leaderboards live on each player's computer. There is no worldwide one, because that would need a server and accounts."));
    }
}
