using Arcminute.Core;
using Arcminute.Core.Learn;
using Godot;

namespace Arcminute.Game;

/// <summary>Writes a strategy: the team, every phase, the changes of plan and what to say. A new one starts complete, so it can be saved at any moment.</summary>
public partial class StrategyEditor : LearnPage
{
    OwnStrategy o; readonly Stack<string> undo = new(), redo = new(); string now, saved, last = ""; string tab = "about"; int seat; bool leaving; Button undoB = null!, redoB = null!, saveB = null!; Label state = null!; static readonly System.Text.RegularExpressions.Regex url = new(@"^https://[^\s]+$");
    static readonly (string Id, string Name)[] parts = { ("about", "About"), ("team", "Operators and jobs"), ("phases", "The round"), ("changes", "If something changes"), ("talk", "Callouts and mistakes"), ("bans", "Bans"), ("why", "Why it works"), ("sources", "Sources"), ("board", "Try it on the board") };
    Strategy P => o.Plan; (SiegeMap Map, SiegeSite Site) At => Lib.Site(o.Site)!.Value;
    public StrategyEditor(OwnStrategy? from, string site, bool attack, bool copy = false)
    {
        o = from == null ? From(site, attack, new()) : Json.Clone(from); if (copy || from == null) { o.Plan.Id = NewId(); if (copy && from!.Plan.Name.Length > 0 && Shelf.Own.All(x => x.Plan.Id != from.Plan.Id)) { o.Plan.Name = Cut(from.Plan.Name, 52) + " (copy)"; if (Lib.Plan(from.Plan.Id) != null) { o.Plan.Basis = Cut($"Changed from the Arcminute strategy \"{from.Plan.Name}\".", 300); if (o.Plan.Evidence is "tournament" or "explained") o.Plan.Evidence = "adaptation"; } } } now = Json.Write(o); saved = from == null || copy ? "" : now;
    }
    /// <summary>Plans that were left while something in them was still missing. They are offered again under Your strategies.</summary>
    public static readonly Dictionary<string, OwnStrategy> Drafts = new(); bool resumed; public static StrategyEditor Resume(OwnStrategy d) => new(d, "", d.Plan.Attack) { saved = "", resumed = true };
    /// <summary>The player's own strategy, with the unfinished changes when there are any.</summary>
    public static StrategyEditor Edit(OwnStrategy x) => Drafts.TryGetValue(x.Plan.Id, out var d) ? Resume(d) : new(x, "", x.Plan.Attack);
    bool Untouched => now == saved || saved == "" && undo.Count == 0 && !resumed; /// <summary>The name of a strategy that cannot be saved yet, or nothing.</summary>
    public string? Unfinished => Untouched || Errors().Count == 0 ? null : P.Name.Trim() == "" ? "Unnamed strategy" : P.Name;
    static string NewId() => "own-" + Guid.NewGuid().ToString("N")[..10]; static string Cut(string s, int n) => s.Length <= n ? s : s[..n].TrimEnd();

    // ---- A complete plan to start from ----
    /// <summary>A plan for a site with these operators, or with a suggested five when fewer are given.</summary>
    public static OwnStrategy From(string site, bool attack, List<string> ops)
    {
        var m0 = Lib.Map("clubhouse") ?? Lib.Maps.First(m => m.Sites.Count > 0); var at = Lib.Site(site) ?? (m0, m0.Sites[0]); var b = new TeamBuilder(Lib); var ask = new TeamAsk { Site = at.Item2.Id, Attack = attack }; if (ops.Count != 5) { var full = b.Build(ask, 1); if (full.Count > 0) ops = full[0].Ops.ToList(); } var t = b.Review(ask, ops); string s = at.Item2.Name;
        var p = new Strategy { Id = NewId(), Name = Cut($"{s} {(attack ? "attack" : "defence")}", 60), Side = attack ? "attack" : "defend", Style = "coordinated", Level = 2, Evidence = "original", Summary = attack ? $"Take one side of {s} together, then plant behind cover." : $"Hold {s} with two anchors while the others cost the attackers time.", Needs = attack ? "Know where the plant spot and the main breach are." : "Know which walls to reinforce and where to open rotations." };
        (p.Prep, p.Early, p.Mid, p.Late) = attack ? ("Find the site with drones and leave two drones alive near it.", "Clear the first room together and tell each other what is left behind.", "Take the room that sees the plant spot and get the breach ready.", "With 45 seconds left, stop looking for kills. Cover and plant.") : ("Reinforce the outer walls, open the rotations and place the gadgets.", "Hold the rooms around the site and call the direction of the push.", "Fall back in pairs. Trade time for health.", "With 30 seconds left everybody watches the plant spots.");
        p.Why = t.Works.FirstOrDefault() ?? "The five jobs fit together."; p.Weak = t.Weak.FirstOrDefault() ?? "Losing the first fight costs more than usual."; p.Good = "When all five can talk to each other."; p.Beat = attack ? "Early pressure from roamers behind you." : "A slow attack that removes your gadgets one by one."; p.Planb = attack ? "Regroup outside and take the other side of the site together." : "Give up the lost room and hold crossfires on the bombs."; p.Turns.Add(new() { If = "The first player falls", Do = "Trade at once or leave the room. Do not go in one by one." }); p.Say.Add("Say who is where, how sure you are and what you will do."); p.Mistakes.Add("Doing your part without telling anybody that it is done.");
        foreach (var k in t.Picks) p.Team.Add(Fill(new() { Op = k.Op, Role = RoleKind.Get(k.Role, attack) != null ? k.Role : "flex" }, p)); for (int i = 0; i < p.Team.Count; i++) Stand_in(p, i); return new() { Map = at.Item1.Id, Site = at.Item2.Id, Season = Lib.Catalogue.Season, Checked = Today, Plan = p };
    }
    static string Today => DateTime.Now.ToString("yyyy-MM-dd");
    /// <summary>Default texts for one player, taken from the role.</summary>
    static Member Fill(Member t, Strategy p)
    {
        var r = RoleKind.Get(t.Role, p.Attack)!; var op = Lib.Op(t.Op)!; var g = Lib.Guide(t.Op); t.Gear = g?.Gear.Select(x => x.G).FirstOrDefault(op.Gadgets.Contains) ?? op.Gadgets[0]; t.Job = r.Does; t.Prep = p.Attack ? "Drone your way in and agree on it with the others." : $"Set up your part of the site first: {op.Name}'s gadget, then walls."; t.Early = r.Does; t.Mid = $"You have done your part when this is true: {char.ToLowerInvariant(r.Done[0])}{r.Done[1..]}"; t.Late = r.Fallback; t.Say = g?.Say.FirstOrDefault() ?? "Say what you see and where."; return t;
    }
    /// <summary>Makes sure everybody has a replacement who is not already playing.</summary>
    static void Stand_in(Strategy p, int i)
    {
        var t = p.Team[i]; if (t.Alt != "" && Lib.Op(t.Alt) is { } a && a.Attack == p.Attack && p.Team.All(q => q.Op != t.Alt)) return; var g = Lib.Guide(t.Op)?.Alts.FirstOrDefault(x => p.Team.All(q => q.Op != x.Op)); if (g != null) { t.Alt = g.Op; t.Swap = g.Change; if (t.Swap.Trim().Length > 5) return; } var roles = new TeamBuilder(Lib); t.Alt = Lib.Side(p.Attack).Where(x => p.Team.All(q => q.Op != x.Id)).OrderByDescending(x => roles.Roles(x.Id, p.Attack).Contains(t.Role)).First().Id; t.Swap = $"{Lib.OpName(t.Alt)} takes over the same job with a different gadget.";
    }

    // ---- Page ----
    public override void _Ready()
    {
        undoB = Ui.Button("Undo", () => Turn(undo, redo), "Quiet", "Ctrl+Z"); redoB = Ui.Button("Redo", () => Turn(redo, undo), "Quiet", "Ctrl+Y"); saveB = Ui.Button("Save", Save, "Primary", "Ctrl+S"); state = Ui.Text("", Ui.T.Body, Look.Muted); Frame("Strategy editor", "", "", parts, tab, n => { tab = n; Fill(); }, saveB, undoB, redoB, Ui.Button("Duplicate", Copy, "Quiet"), Ui.Button("Export", () => { if (Errors().Count == 0) PlanPage.Export(o); else App.Toast(Errors()[0]); }, "Quiet"), state); Sync();
    }
    List<string> Errors() => OwnStrategy.Check(o, Lib);
    void Sync() { undoB.Disabled = undo.Count == 0; redoB.Disabled = redo.Count == 0; var e = Errors(); saveB.Disabled = e.Count > 0; state.Text = e.Count > 0 ? "Fix this first: " + e[0] : now == saved ? "Saved" : "Not saved yet"; state.AddThemeColorOverride("font_color", e.Count > 0 ? Look.Text : Look.Muted); }
    /// <summary>Records a change. Typing in one box is a single step.</summary>
    void Did(string key = "", bool redraw = false) { var n = Json.Write(o); if (n != now) { if (key == "" || key != last || undo.Count == 0) undo.Push(now); last = key; now = n; redo.Clear(); leaving = false; } if (redraw) Fill(); Sync(); }
    void Turn(Stack<string> a, Stack<string> b) { if (a.Count == 0) return; b.Push(now); now = a.Pop(); last = ""; o = Json.Parse<OwnStrategy>(now); Fill(); Sync(); }
    void Save() { if (Errors() is { Count: > 0 } e) { App.Toast(e[0]); return; } o.Checked = Today; try { Shelf.SaveOwn(o, Lib); } catch (Exception x) when (x is InvalidDataException or IOException or UnauthorizedAccessException) { App.Toast(x.Message.Split('\n')[0]); return; } saved = now = Json.Write(o); Drafts.Remove(o.Plan.Id); Learn.Reindex(); App.Toast("Saved under Your strategies."); Sync(); }
    void Copy() { var c = Json.Clone(o); c.Plan.Id = NewId(); c.Plan.Name = Cut(c.Plan.Name, 52) + " (copy)"; if (now != saved && Errors().Count == 0) Save(); if (now != saved) Drafts[o.Plan.Id] = Json.Clone(o); o = c; now = Json.Write(o); saved = ""; resumed = true; undo.Clear(); redo.Clear(); Fill(); Sync(); App.Toast("This is a copy now. The first one is kept."); }
    public override void _UnhandledKeyInput(InputEvent e) { if (e is not InputEventKey { Pressed: true, CtrlPressed: true } k) return; if (k.Keycode == Key.S) Save(); else if (k.Keycode == Key.Z && !k.ShiftPressed) Turn(undo, redo); else if (k.Keycode is Key.Y or Key.Z) Turn(redo, undo); else return; GetViewport().SetInputAsHandled(); }
    /// <summary>Leaving with unsaved work keeps it for this session.</summary>
    public override void _ExitTree() { if (leaving || Untouched) return; leaving = true; if (Errors().Count == 0) try { o.Checked = Today; Shelf.SaveOwn(o, Lib); Learn.Reindex(); Drafts.Remove(o.Plan.Id); App.Toast($"Saved {P.Name}."); return; } catch (Exception x) when (x is InvalidDataException or IOException or UnauthorizedAccessException) { } Drafts[o.Plan.Id] = Json.Clone(o); App.Toast("Your strategy is not finished. You can go on under Your strategies until you close Arcminute."); }

    Control Write(string label, Func<string> get, Action<string> set, string help = "", int lines = 2, int max = 900)
    {
        Control box; if (lines <= 1) { var e = new LineEdit { Text = get(), MaxLength = max, CustomMinimumSize = new(Ui.Wide(620), 0) }; e.TextChanged += t => { set(t); Did(tab + seat + label); }; box = e; } else { var e = new TextEdit { Text = get(), CustomMinimumSize = new(Ui.Wide(740), 22 + lines * 27), WrapMode = TextEdit.LineWrappingMode.Boundary, SizeFlagsHorizontal = SizeFlags.ShrinkBegin }; e.TextChanged += () => { set(e.Text.Length > max ? e.Text[..max] : e.Text); Did(tab + seat + label); }; box = e; }
        return Ui.Col(4, Ui.Text(label, Ui.T.Strong), help == "" ? null : Note(help, 740), box);
    }
    static List<string> Lines(string s) => s.Split('\n').Select(x => x.Trim()).Where(x => x != "").Take(30).ToList(); static string Lines(List<string> l) => string.Join("\n", l);
    void Pick(string title, Action<string> f, IEnumerable<string> not) { var l = new List<string>(); App.Overlay(new OpPicker(title, P.Attack, l, () => { if (l.Count == 1) f(l[0]); }, 1, not)); }

    void Fill()
    {
        Body.Clear(); switch (tab)
        {
            case "about":
                {
                    var maps = Lib.Maps.Where(m => m.Sites.Count > 0).OrderBy(m => m.Name).ToList(); int mi = maps.FindIndex(m => m.Id == o.Map); var sites = maps[Math.Max(0, mi)].Sites; Body.Add(Write("Name", () => P.Name, t => P.Name = t, "", 1, 60), Ui.Text("Where it is played", Ui.T.Strong), Ui.Flow(12, Ui.Choice(maps.Select(m => m.Name).ToList(), mi, i => { o.Map = maps[i].Id; o.Site = maps[i].Sites[0].Id; Did("", true); }, 240), Ui.Choice(sites.Select(s => s.Name).ToList(), sites.FindIndex(s => s.Id == o.Site), i => { o.Site = sites[i].Id; Did(); }, 320), Ui.Choice(new[] { "Attack", "Defence" }, P.Attack ? 0 : 1, i => { bool atk = i == 0; if (atk == P.Attack) return; var f = From(o.Site, atk, new()); f.Plan.Id = P.Id; f.Plan.Name = P.Name; o.Plan = f.Plan; Did("", true); App.Toast("The team and texts were replaced, because the other side has other operators. Undo brings them back."); }, 150)));
                    Body.Add(Ui.Text("Kind", Ui.T.Strong), Ui.Flow(12, Ui.Choice(Styles.All.Select(s => s.Name).ToList(), Array.FindIndex(Styles.All, s => s.Id == P.Style), i => { P.Style = Styles.All[i].Id; Did(); }, 290), Ui.Choice(new[] { 1, 2, 3 }.Select(PlanPage.LevelName).ToList(), P.Level - 1, i => { P.Level = i + 1; Did(); }, 170)), Write("In one or two sentences", () => P.Summary, t => P.Summary = t), Write("What the team needs", () => P.Needs, t => P.Needs = t), Write("Written by", () => o.By, t => o.By = t, "Optional. Shown to people you share the file with.", 1, 60)); break;
                }
            case "team":
                {
                    Body.Add(Ui.Flow(8).Add(P.Team.Select((t, i) => { var b = Ui.Button($"{i + 1}. {Lib.OpName(t.Op)}", () => { seat = i; Fill(); }, "Tab"); b.ToggleMode = true; b.ButtonPressed = i == seat; return (Node?)b; }).ToArray())); seat = Math.Clamp(seat, 0, P.Team.Count - 1); var m = P.Team[seat]; var op = Lib.Op(m.Op)!; var roles = RoleKind.All.Where(r => r.Attack == P.Attack).ToList();
                    Body.Add(Ui.Flow(12, Ui.Button("Change operator", () => Pick($"Who plays instead of {op.Name}?", id => { m.Op = id; m.Alt = m.Alt == id ? "" : m.Alt; var g = Lib.Op(id)!.Gadgets; if (!g.Contains(m.Gear)) m.Gear = g[0]; foreach (var (x, i) in P.Team.Select((x, i) => (x, i))) Stand_in(P, i); P.Bans.RemoveAll(b => P.Team.All(q => q.Op != b.Op) || P.Team.Any(q => q.Op == b.Swap)); Did("", true); }, P.Team.Select(q => q.Op)), "Outline"), Ui.Button("Read about this operator", () => Links.Open("op/" + m.Op), "Quiet"), Ui.Button("Use the standard texts for this role", () => { Fill(m, P); Did("", true); }, "Quiet")));
                    Body.Add(Ui.Flow(20, Ui.Col(4, Ui.Text("Role", Ui.T.Strong), Ui.Choice(roles.Select(r => r.Name).ToList(), roles.FindIndex(r => r.Id == m.Role), i => { m.Role = roles[i].Id; Did("", true); }, 260)), Ui.Col(4, Ui.Text("Gadget", Ui.T.Strong), Ui.Choice(op.Gadgets, op.Gadgets.IndexOf(m.Gear), i => { m.Gear = op.Gadgets[i]; Did(); }, 260))), Write("Main job", () => m.Job, t => m.Job = t), Write("Also responsible for", () => m.Also, t => m.Also = t, "Optional", 1, 300)); for (int k = 0; k < 4; k++) { int n = k; Body.Add(Write(Strategy.Phases[k], () => m.Phase(n), t => { if (n == 0) m.Prep = t; else if (n == 1) m.Early = t; else if (n == 2) m.Mid = t; else m.Late = t; })); }
                    Body.Add(Write("What this player says", () => m.Say, t => m.Say = t, "", 1, 300), Ui.Text("Replacement if this operator is taken", Ui.T.Strong), Ui.Flow(12, Ui.Button(Lib.OpName(m.Alt), () => Pick("Who replaces them?", id => { m.Alt = id; m.Swap = Lib.Guide(m.Op)?.Alts.Find(a => a.Op == id)?.Change is { Length: > 5 } c ? c : $"{Lib.OpName(id)} takes over the same job with a different gadget."; Did("", true); }, P.Team.Select(q => q.Op)))), Write("What changes with the replacement", () => m.Swap, t => m.Swap = t)); break;
                }
            case "phases": for (int k = 0; k < 4; k++) { int n = k; Body.Add(Write(Strategy.Phases[k], () => P.Phase(n), t => { if (n == 0) P.Prep = t; else if (n == 1) P.Early = t; else if (n == 2) P.Mid = t; else P.Late = t; }, new[] { P.Attack ? "Drones, entry points and jobs before the round starts." : "Walls, rotations, gadgets and starting places.", "The first minute.", "Until about 45 seconds are left.", "The last 45 seconds, the plant and what follows." }[k], 3)); } break;
            case "changes":
                Body.Add(Note("Decide now what you do when the plan breaks, so nobody has to discuss it during the round.")); for (int i = 0; i < P.Turns.Count; i++) { var t = P.Turns[i]; int k = i; Body.Add(Ui.Col(8, Write($"If this happens ({i + 1})", () => t.If, x => t.If = x, "", 1, 300), Write($"Do this ({i + 1})", () => t.Do, x => t.Do = x, "", 2, 600), Ui.Button("Remove", () => { P.Turns.RemoveAt(k); Did("", true); }, "Quiet")), Ui.Rule()); }
                if (P.Turns.Count < 12) Body.Add(Ui.Button("Add a change of plan", () => { P.Turns.Add(new()); Did("", true); })); Body.Add(Write("The other plan, if this one fails", () => P.Planb, t => P.Planb = t)); break;
            case "talk": Body.Add(Write("Callouts the team uses", () => Lines(P.Say), t => P.Say = Lines(t), "One on each line.", 6, 4000), Write("Mistakes to avoid", () => Lines(P.Mistakes), t => P.Mistakes = Lines(t), "One on each line.", 6, 4000)); break;
            case "bans":
                Body.Add(Note("Who steps in when one of the five is banned, and what changes for the team.")); foreach (var x in P.Bans.ToList()) { var b = x; Body.Add(Ui.Col(8, Ui.Text($"{Lib.OpName(b.Op)} is banned", Ui.T.Lead), Ui.Flow(12, Ui.Text("Take", Ui.T.Body, Look.Muted), Ui.Button(Lib.OpName(b.Swap), () => Pick($"Who replaces {Lib.OpName(b.Op)}?", id => { b.Swap = id; Did("", true); }, P.Team.Select(q => q.Op))), Ui.Button("Remove", () => { P.Bans.Remove(b); Did("", true); }, "Quiet")), Write($"What changes without {Lib.OpName(b.Op)}", () => b.Change, t => b.Change = t)), Ui.Rule()); }
                { var free = P.Team.Where(t => P.Bans.All(b => b.Op != t.Op)).ToList(); if (free.Count > 0) Body.Add(Ui.Text("Plan for a ban on", Ui.T.Strong), Ui.Flow(10).Add(free.Select(t => (Node?)Ui.Button(Lib.OpName(t.Op), () => { P.Bans.Add(new() { Op = t.Op, Swap = t.Alt, Change = t.Swap }); Did("", true); })).ToArray())); } break;
            case "why": Body.Add(Write("Why it works", () => P.Why, t => P.Why = t), Write("Where it is weak", () => P.Weak, t => P.Weak = t), Write("When to choose it", () => P.Good, t => P.Good = t), Write("What beats it", () => P.Beat, t => P.Beat = t), Fold.Make("What the operators cover", TeamScreen.WhyBox(new TeamBuilder(Lib).Review(new() { Site = o.Site, Attack = P.Attack }, P.Team.Select(t => t.Op).ToList()), "Coverage of this five"))); break;
            case "sources":
                {
                    var kinds = new[] { "original", "adaptation", "ranked", "review" }; Body.Add(Ui.Text("What it rests on", Ui.T.Strong), Ui.Choice(kinds.Select(k => EvidenceKind.Get(k).Name).ToList(), Math.Max(0, Array.IndexOf(kinds, P.Evidence)), i => { P.Evidence = kinds[i]; Did("", true); }, 300), Note(EvidenceKind.Get(P.Evidence).Means), Note("Choose the first one unless you can link to where the idea comes from. The two professional labels need a match record or an explanation by the player, so your own strategies cannot carry them."), Ui.Text("Links", Ui.T.Strong)); foreach (var r in P.Refs.ToList()) { var x = r; Body.Add(Ui.Row(12, Ui.Text(Lib.Round(x) is { } q ? q.Where : x, Ui.T.Body, null, true).Grow(), Ui.Button("Remove", () => { P.Refs.Remove(x); if (P.Refs.Count == 0 && P.Evidence is not ("original" or "review")) P.Evidence = "original"; Did("", true); }, "Quiet"))); }
                    var e = new LineEdit { PlaceholderText = "https://", MaxLength = 300, CustomMinimumSize = new(Ui.Wide(520), 0) }; void Add() { var t = e.Text.Trim(); if (!url.IsMatch(t) || !Learn.WebSafe(t)) { App.Toast("Enter a full address that starts with https://"); return; } if (P.Refs.Count >= 20) return; if (!P.Refs.Contains(t)) P.Refs.Add(t); Did("", true); } e.TextSubmitted += _ => Add(); Body.Add(Ui.Row(10, e, Ui.Button("Add link", Add)), Write("What you took from it", () => P.Basis, t => P.Basis = t, "Optional")); break;
                }
            case "board": if (Errors() is { Count: > 0 } err) Body.Add(Para("Fix this first: " + err[0])); else { var b = new BoardView(At.Map, At.Site, P); b.Grow(); Body.Add(b); } break;
        }
    }
}
