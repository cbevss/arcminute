using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Friends;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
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
    public static readonly (string Id, string Name)[] Tabs = { ("aim", "Aim"), ("ear", "Listening"), ("map", "Inside maps"), ("sixth", "Sixth Sense"), ("know", "Knowledge") }; static List<Thing>? built; static readonly Dictionary<string, Dictionary<string, Thing>> by = new();
    static IReadOnlyList<Thing> Built
    {
        get
        {
            if (built != null) return built; var l = new List<Thing>(); foreach (var p in Catalogue.Packs) foreach (var d in p.Drills) l.Add(new("aim", p.Name, "aim", d.Id, d.Name, Skills.Label(d.Skill))); foreach (var d in AudioDrills.All) l.Add(new("ear", "Every game", "ear", d.Id, d.Name, AudioDrills.SkillName(d.Skill))); foreach (var g in AudioGames.All) foreach (var p in g.Presets) l.Add(new("ear", Games.Find(g.Game)?.Name ?? g.Game, "ear", p.Full, p.Name, AudioDrills.Find(p.Drill)!.Name));
            foreach (var x in MapEx.All) l.Add(new("map", AudioFlow.EnvName(x.Env), x.Aim != null ? "aim" : "ear", x.Id, x.Name, x.KindName + (x.Room == "" ? "" : ", " + x.Room)));
            foreach (var e in EnvLibrary.All.Where(e => e.Map == null || SiegeDrills.Ready("sixth", e.Id))) if (SiegeDrills.IsSiege(e) || SiegeDrills.Areas("sixth", e.Id).Count > 0) l.Add(Six(e));
            var lib = Learn.Lib; l.Add(new("know", "Decisions", "quiz", "sense/topic/mixed", "Mixed decisions", "Situations of every kind")); foreach (var (id, name) in Situations.Topics) l.Add(new("know", "Decisions", "quiz", "sense/topic/" + id, name, "Situations")); foreach (var m in lib.Maps) l.Add(new("know", "Callouts", "quiz", "callouts/" + m.Id, m.Name + " callouts", "Room names")); foreach (var m in lib.Maps) foreach (var s in m.Sites) { l.Add(new("know", m.Name, "quiz", "quiz/" + s.Id, s.Name + " check", m.Name + ", questions")); l.Add(new("know", m.Name, "quiz", "sense/" + s.Id, s.Name + " decisions", m.Name + ", decisions")); }
            foreach (var o in lib.Loadouts.Operators) l.Add(new("know", "Operators", "quiz", $"op/{o.Id}/quiz", o.Name + " questions", "Operator")); foreach (var e in EnvLibrary.Maps.Where(e => !MapFiles.Mine(e.Id))) l.Add(new("know", "Buildings", "quiz", $"env/{e.Id}/rooms", e.Name + " rooms", "How the building fits together")); return built = l;
        }
    }
    /// <summary>Drills the player made are read every time, because they can change while the program runs.</summary>
    static IEnumerable<Thing> Mine() { foreach (var p in App.UserPacks) foreach (var d in p.Drills) yield return new("aim", p.Name, "aim", d.Id, d.Name, "Your own drill"); foreach (var s in App.Audio.Scenes()) yield return new("ear", "Your own drills", "ear", "custom:" + s.Id, s.Name, "Your own drill"); }
    static Thing Six(EnvDef e) => new("sixth", SiegeDrills.IsSiege(e) ? Games.Find(SiegeDrills.Game)!.Name : "Other places", "sixth", e.Id, e.Name, e.Map == null ? "Training room" : "Map");
    /// <summary>A Siege exercise on one of its maps, which is not in the lists by itself. The id may come from somebody else's file, so nothing is built from it.</summary>
    static Thing? Placed(string kind, string id) { if (kind is not ("aim" or "ear") || SiegeDrills.KeyOfBuilt(id) is not { } key) return null; string env = id[4..id.IndexOf(SiegeDrills.Mark, StringComparison.Ordinal)]; if (!SiegeDrills.IsSiege(env)) return null; return new(kind, Games.Find(SiegeDrills.Game)!.Name, kind, id, SiegeDrills.NameOf(key) + ", " + InSiege.MapName(env), SiegeDrills.Spot(id) is { } a ? InSiege.Say(a) : InSiege.MapName(env)); }
    /// <summary>The drill of a leaderboard. One that names an unchecked place is treated as not installed.</summary>
    public static (PackDoc Pack, DrillDef Drill)? Drill(string id) => SiegeDrills.Strange(id) ? null : App.Find(id);
    public static List<Thing> All(string tab) => Built.Concat(Mine()).Where(t => t.Tab == tab).ToList();
    public static Thing? Find(string kind, string id) { if (by.Count == 0) foreach (var g in Built.GroupBy(t => t.Kind)) by[g.Key] = g.GroupBy(t => t.Id).ToDictionary(x => x.Key, x => x.First()); return by.GetValueOrDefault(kind)?.GetValueOrDefault(id) ?? Placed(kind, id) ?? (kind == "sixth" && EnvLibrary.Find(id) is { } e ? Six(e) : null) ?? Mine().FirstOrDefault(t => t.Kind == kind && t.Id == id); }
    /// <summary>The page where this can be started and read about.</summary>
    public static string Link(Thing t) => t.Kind switch { "sixth" => SiegeDrills.IsSiege(t.Id) ? "siege/sixth" : "sixth", "aim" => "drill/" + t.Id, "ear" when t.Id.Contains('/') => "preset/" + t.Id, "ear" when t.Id.StartsWith("custom:") => "audiosec/custom", "ear" => "audio/" + t.Id, _ => t.Id.EndsWith("/rooms") ? t.Id[..^6] : t.Id };
    /// <summary>The run a leaderboard stands for, with a new layout, or nothing when the drill is not here or has moved on to another version.</summary>
    public static AudioSpec? Ear(BoardKey k) { bool bench = k.Way.EndsWith("benchmark"); var s = Routines.Spec(k.Id.Contains('/') ? new RoutineItem { Preset = k.Id, Level = k.Level } : new RoutineItem { Drill = k.Id, Level = k.Level == "benchmark" ? "auto" : k.Level, Bench = bench }, App.NewSeed(), null, id => App.Audio.Scenes().Find(x => x.Id == id)); if (s == null) return null; s.Answer = k.Way.StartsWith("aim") ? "aim" : "choice"; s.Adaptive = k.Way.Contains("adaptive"); s.Kit = Loadout.With(s, k.Gun); if (s.Adaptive) s.Weights = AudioCoach.Weights(App.Audio.History); return k.Equals(BoardKey.Of(s, k.Input)) ? s : null; }
    public static RunSpec? Aim(BoardKey k) { if (Drill(k.Id) is not { } f || !Enum.TryParse<Level>(k.Level, out var l)) return null; var s = App.Spec(f.Drill, l, k.Variant); s.Kit = Loadout.With(f.Drill, k.Gun); return k.Equals(BoardKey.Of(s, k.Input)) ? s : null; }
    /// <summary>Whether a set of questions comes out the same on two computers, which playing together needs.</summary>
    public static bool Shared(string quiz) => quiz.StartsWith("quiz/") || quiz.StartsWith("sense/") || quiz.StartsWith("callouts/");
    /// <summary>A Sixth Sense run for a leaderboard, still without the spot inside its environment.</summary>
    public static SixthSpec? Sixth(BoardKey k) { if (k.Kind != "sixth" || EnvLibrary.Find(k.Id) == null || k.V != SixthScoring.Current.V) return null; var w = k.Way.Split(' '); var s = new SixthSpec { Env = k.Id, Level = k.Level, Seconds = k.Seconds, Move = w[1], Cue = w[2].Split(':')[0], Sound = w[2].StartsWith("custom:") ? w[2][7..] : "", Repeat = w[3] == "repeat", Game = App.Me().GameId, Seed = App.NewSeed(), Kit = k.Gun == "" ? Loadout.ForSixth() is { } own ? new Kit { Sight = own.Sight, Zoom = own.Zoom } : null : new Kit { Gun = k.Gun } }; if (s.Kit is { Empty: true }) s.Kit = null; return k.Equals(BoardKey.Of(s, k.Input)) ? s : null; }
    /// <summary>The same run at the first good spot, when the places of that environment are known.</summary>
    public static SixthSpec? Placed(SixthSpec s) => SiegeDrills.Areas("sixth", s.Env, s.Level).FirstOrDefault() is { } a ? SixthFlow.Into(s, a) : null;
    public static PlayItem? Item(BoardKey k) => k.Kind == "sixth" ? Sixth(k) is { } x && Placed(x) is { } y ? PlayItem.Of(y) : null : k.Kind == "aim" ? Aim(k) is { } a ? PlayItem.Of(a) : null : k.Kind == "ear" ? Ear(k) is { } e ? PlayItem.Of(e) : null : Shared(k.Id) ? PlayItem.Of(Learn.Lib, k.Id, App.NewSeed()) : null;
    public static string Title(BoardKey k) => k.Kind == "sixth" ? $"{SixthSpec.Title}, {EnvLibrary.Find(k.Id)?.Name ?? "a map that is not installed"}" : Find(k.Kind, k.Id)?.Name ?? (k.Kind == "quiz" ? Together.Friends.Quiz.FindLast(q => q.Board == k.ToString())?.Title : null) ?? Together.Friends.Scores.Find(e => e.Title != "" && e.Board == k.ToString())?.Title ?? (k.Kind == "quiz" ? QuizSet.Title(Learn.Lib, k.Id) : "A drill that is not installed here");
    /// <summary>What sets this leaderboard apart from others of the same drill.</summary>
    public static string Detail(BoardKey k) { var l = new List<string>(); if (k.Kind == "sixth") { var w = k.Way.Split(' '); l.Add(SixthSetup.NameOf(k.Level)); l.Add(SixthFlow.Length(k.Seconds)); if (w[1] == "still") l.Add("stationary"); var sound = w[2].StartsWith("custom:") ? Core.Audio.Sounds.Find(w[2][7..])?.Name ?? w[2][7..] : SixthCue.NameOf(w[2]); l.Add(sound.ToLowerInvariant()); if (w[3] == "repeat") l.Add("repeating"); if (Guns.Find(k.Gun) is { } q) l.Add(q.Name); } else if (k.Kind == "aim") { l.Add(k.Level); if (k.Variant == "short") l.Add("short run"); if (Guns.Find(k.Gun) is { } g) l.Add(g.Name); } else if (k.Kind == "ear") { if (k.Way.EndsWith("benchmark")) l.Add("Benchmark"); else { l.Add(k.Level == "custom" ? "Your own drill" : AudioDrills.LevelName(k.Level)); if (k.Way.Contains("adaptive")) l.Add("adjusts to the player"); if (Guns.Find(k.Gun) is { } g) l.Add(g.Name); } if (k.Way.StartsWith("choice")) l.Add("answered by choosing a side"); } else l.Add(k.Way == "" && !Shared(k.Id) ? "Questions" : Way(k.Way)); if (k.Input == "pad") l.Add("controller"); return string.Join(", ", l); }
    public static readonly (string Id, string Name)[] Ways = { ("choose", "Multiple choice"), ("type", "Written"), ("cards", "Flashcards"), ("listen", "Listening"), ("timed", "Against the clock"), ("match", "Matching") }; static string Way(string w) { var p = w.Split(' '); string n = p.Length > 1 ? $", {p[1]} questions" : ""; return p[0] == "" ? "On your own" : p[0] == "friends" ? $"With friends{n}, 40 seconds each" : (Ways.FirstOrDefault(x => x.Id == p[0]).Name ?? p[0]) + n; }
}
