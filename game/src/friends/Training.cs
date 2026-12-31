using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Friends;
using Arcminute.Core.Learn;
using Godot;

namespace Arcminute.Game;

/// <summary>One thing that can be trained and scored. Kind and Id are those of its leaderboards.</summary>
public sealed record Thing(string Tab, string Group, string Kind, string Id, string Name, string Sub)
{
    public bool Fits(string find) => find == "" || find.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w => (Name + " " + Group + " " + Sub).Contains(w, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Everything in Arcminute that has a score, for the leaderboards and for choosing what to play with friends.</summary>
public static class Training
{
    public static readonly (string Id, string Name)[] Tabs = { ("aim", "Aim"), ("ear", "Listening"), ("map", "Inside maps"), ("know", "Knowledge") }; static List<Thing>? built; static readonly Dictionary<string, Dictionary<string, Thing>> by = new();
    static IReadOnlyList<Thing> Built
    {
        get
        {
            if (built != null) return built; var l = new List<Thing>(); foreach (var p in Catalogue.Packs) foreach (var d in p.Drills) l.Add(new("aim", p.Name, "aim", d.Id, d.Name, Skills.Label(d.Skill))); foreach (var d in AudioDrills.All) l.Add(new("ear", "Every game", "ear", d.Id, d.Name, AudioDrills.SkillName(d.Skill))); foreach (var g in AudioGames.All) foreach (var p in g.Presets) l.Add(new("ear", Games.Find(g.Game)?.Name ?? g.Game, "ear", p.Full, p.Name, AudioDrills.Find(p.Drill)!.Name));
            foreach (var x in MapEx.All) l.Add(new("map", AudioFlow.EnvName(x.Env), x.Aim != null ? "aim" : "ear", x.Id, x.Name, x.KindName + (x.Room == "" ? "" : ", " + x.Room)));
            var lib = Learn.Lib; l.Add(new("know", "Decisions", "quiz", "sense/topic/mixed", "Mixed decisions", "Situations of every kind")); foreach (var (id, name) in Situations.Topics) l.Add(new("know", "Decisions", "quiz", "sense/topic/" + id, name, "Situations")); foreach (var m in lib.Maps) l.Add(new("know", "Callouts", "quiz", "callouts/" + m.Id, m.Name + " callouts", "Room names")); foreach (var m in lib.Maps) foreach (var s in m.Sites) { l.Add(new("know", m.Name, "quiz", "quiz/" + s.Id, s.Name + " check", m.Name + ", questions")); l.Add(new("know", m.Name, "quiz", "sense/" + s.Id, s.Name + " decisions", m.Name + ", decisions")); }
            foreach (var o in lib.Loadouts.Operators) l.Add(new("know", "Operators", "quiz", $"op/{o.Id}/quiz", o.Name + " questions", "Operator")); foreach (var e in EnvLibrary.Maps.Where(e => !MapFiles.Mine(e.Id))) l.Add(new("know", "Buildings", "quiz", $"env/{e.Id}/rooms", e.Name + " rooms", "How the building fits together")); return built = l;
        }
    }
    /// <summary>Drills the player made are read every time, because they can change while the program runs.</summary>
    static IEnumerable<Thing> Mine() { foreach (var p in App.UserPacks) foreach (var d in p.Drills) yield return new("aim", p.Name, "aim", d.Id, d.Name, "Your own drill"); foreach (var s in App.Audio.Scenes()) yield return new("ear", "Your own drills", "ear", "custom:" + s.Id, s.Name, "Your own drill"); }
    public static List<Thing> All(string tab) => Built.Concat(Mine()).Where(t => t.Tab == tab).ToList();
    public static Thing? Find(string kind, string id) { if (by.Count == 0) foreach (var g in Built.GroupBy(t => t.Kind)) by[g.Key] = g.GroupBy(t => t.Id).ToDictionary(x => x.Key, x => x.First()); return by.GetValueOrDefault(kind)?.GetValueOrDefault(id) ?? Mine().FirstOrDefault(t => t.Kind == kind && t.Id == id); }
    /// <summary>The page where this can be started and read about.</summary>
    public static string Link(Thing t) => t.Kind switch { "aim" => "drill/" + t.Id, "ear" when t.Id.Contains('/') => "preset/" + t.Id, "ear" when t.Id.StartsWith("custom:") => "audiosec/custom", "ear" => "audio/" + t.Id, _ => t.Id.EndsWith("/rooms") ? t.Id[..^6] : t.Id };
    /// <summary>The run a leaderboard stands for, with a new layout, or nothing when the drill is not here or has moved on to another version.</summary>
    public static AudioSpec? Ear(BoardKey k) { bool bench = k.Way.EndsWith("benchmark"); var s = Routines.Spec(k.Id.Contains('/') ? new RoutineItem { Preset = k.Id, Level = k.Level } : new RoutineItem { Drill = k.Id, Level = k.Level == "benchmark" ? "auto" : k.Level, Bench = bench }, App.NewSeed(), null, id => App.Audio.Scenes().Find(x => x.Id == id)); if (s == null) return null; s.Answer = k.Way.StartsWith("aim") ? "aim" : "choice"; s.Adaptive = k.Way.Contains("adaptive"); s.Kit = Loadout.With(s, k.Gun); if (s.Adaptive) s.Weights = AudioCoach.Weights(App.Audio.History); return k.Equals(BoardKey.Of(s, k.Input)) ? s : null; }
    public static RunSpec? Aim(BoardKey k) { if (App.Find(k.Id) is not { } f || !Enum.TryParse<Level>(k.Level, out var l)) return null; var s = App.Spec(f.Drill, l, k.Variant); s.Kit = Loadout.With(f.Drill, k.Gun); return k.Equals(BoardKey.Of(s, k.Input)) ? s : null; }
    /// <summary>Whether a set of questions comes out the same on two computers, which playing together needs.</summary>
    public static bool Shared(string quiz) => quiz.StartsWith("quiz/") || quiz.StartsWith("sense/") || quiz.StartsWith("callouts/");
    public static PlayItem? Item(BoardKey k) => k.Kind == "aim" ? Aim(k) is { } a ? PlayItem.Of(a) : null : k.Kind == "ear" ? Ear(k) is { } e ? PlayItem.Of(e) : null : Shared(k.Id) ? PlayItem.Of(Learn.Lib, k.Id, App.NewSeed()) : null;
    public static string Title(BoardKey k) => Find(k.Kind, k.Id)?.Name ?? (k.Kind == "quiz" ? Together.Friends.Quiz.FindLast(q => q.Board == k.ToString())?.Title : null) ?? Together.Friends.Scores.Find(e => e.Title != "" && e.Board == k.ToString())?.Title ?? (k.Kind == "quiz" ? QuizSet.Title(Learn.Lib, k.Id) : "A drill that is not installed here");
    /// <summary>What sets this leaderboard apart from others of the same drill.</summary>
    public static string Detail(BoardKey k) { var l = new List<string>(); if (k.Kind == "aim") { l.Add(k.Level); if (k.Variant == "short") l.Add("short run"); if (Guns.Find(k.Gun) is { } g) l.Add(g.Name); } else if (k.Kind == "ear") { if (k.Way.EndsWith("benchmark")) l.Add("Benchmark"); else { l.Add(k.Level == "custom" ? "Your own drill" : AudioDrills.LevelName(k.Level)); if (k.Way.Contains("adaptive")) l.Add("adjusts to the player"); if (Guns.Find(k.Gun) is { } g) l.Add(g.Name); } if (k.Way.StartsWith("choice")) l.Add("answered by choosing a side"); } else l.Add(k.Way == "" && !Shared(k.Id) ? "Questions" : Way(k.Way)); if (k.Input == "pad") l.Add("controller"); return string.Join(", ", l); }
    public static readonly (string Id, string Name)[] Ways = { ("choose", "Multiple choice"), ("type", "Written"), ("cards", "Flashcards"), ("listen", "Listening"), ("timed", "Against the clock"), ("match", "Matching") }; static string Way(string w) { var p = w.Split(' '); string n = p.Length > 1 ? $", {p[1]} questions" : ""; return p[0] == "" ? "On your own" : p[0] == "friends" ? $"With friends{n}, 40 seconds each" : (Ways.FirstOrDefault(x => x.Id == p[0]).Name ?? p[0]) + n; }
}
