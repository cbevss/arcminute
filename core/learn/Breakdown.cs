using Arcminute.Core.Audio;
using Arcminute.Core.Maps;

namespace Arcminute.Core.Learn;

/// <summary>One line of a table of results: what it is about, and how it went.</summary>
public sealed record StatLine(string Key, string Name, string Kind, int Runs, double Mean, double Best, double? Change, string Last, string Link);

/// <summary>
/// Groups everything the player has done by one thing at a time: a map, a site, an operator, a difficulty and so on.
/// Aim scores, listening scores and answers are never averaged together, and results typed in after a real match stay apart from measured ones.
/// </summary>
public static class Breakdown
{
    public static readonly (string Id, string Name)[] By = { ("game", "Game"), ("map", "Map"), ("site", "Bomb site"), ("side", "Side"), ("op", "Operator"), ("strategy", "Strategy"), ("role", "Role"), ("skill", "Skill"), ("level", "Difficulty"), ("input", "Mouse or controller"), ("profile", "Sensitivity setup"), ("sound", "Sound setup"), ("version", "Exercise version") };
    public static readonly (string Id, string Name)[] Kinds = { ("aim", "Aim"), ("audio", "Listening"), ("both", "Combined"), ("know", "Knowledge"), ("typed", "Entered by you") };
    static string EnvOf(string drill) => drill.StartsWith("map.") && drill.Split('.') is { Length: > 2 } p ? p[1] : "";
    static readonly HashSet<string> going = new() { "entry", "slice", "stop", "lean", "leanhead", "swing", "hipads", "sweep", "stairs", "transfer" }, coming = new() { "head", "door", "window", "hold", "jiggle", "slit", "low", "retreat", "stance", "long", "scope" };
    /// <summary>Whether a map exercise is about going in or about holding a place. Empty when it is neither.</summary>
    public static string RoleOf(string drill) { if (!drill.StartsWith("map.")) return ""; var k = drill.Split('.')[^1].Split('@')[0].Replace("any-", "").Replace("in-", ""); return going.Contains(k) ? "in" : coming.Contains(k) ? "hold" : ""; }
    static string Aim(string by, RunRecord r) => by switch { "game" => r.Game, "map" => EnvOf(r.Drill), "role" => RoleOf(r.Drill), "skill" => r.Skill, "level" => r.Tuned ? "own" : r.Level.ToString().ToLowerInvariant(), "input" => r.Input, "profile" => r.Profile, "version" => $"{r.Drill}|{r.DrillV}", _ => "" };
    static string Sound(string by, AudioRecord r) => by switch { "game" => r.Game, "map" => EnvOf(r.Drill), "skill" => AudioDrills.Find(r.Drill)?.Skill ?? "", "level" => r.Kind == "benchmark" ? "benchmark" : r.Level == "" ? "own" : r.Level, "input" => r.Input, "profile" => r.Profile, "sound" => r.Config, "version" => $"{r.Drill}|{r.V}", _ => "" };
    static string Know(string by, LearnRecord r) => by switch { "game" => r.Game, "map" => r.Map, "site" => r.Site, "side" => r.Side, "op" => r.Op, "strategy" => r.Strategy, "role" => r.Role, "skill" => r.Topic != "" ? r.Topic : r.Kind, _ => "" };
    /// <summary>Every group of one kind, busiest first. Groups without a name are left out.</summary>
    public static List<StatLine> Of(string by, string kind, IReadOnlyList<RunRecord> aim, IReadOnlyList<AudioRecord> audio, IReadOnlyList<LearnRecord> log, Func<string, string, string> name)
    {
        IEnumerable<(string Key, double Score, string When)> l = kind switch
        {
            "aim" => aim.Where(r => r.Session == null).Select(r => (Aim(by, r), r.Summary.Score / 10, r.When)),
            "audio" => audio.Where(r => r.Counts && AudioDrills.Find(r.Drill) is not { Both: true }).Select(r => (Sound(by, r), r.Score, r.When)),
            "both" => audio.Where(r => r.Counts && AudioDrills.Find(r.Drill) is { Both: true }).Select(r => (Sound(by, r), r.Score, r.When)),
            "typed" => log.Where(r => r.Typed).Select(r => (Know(by, r), r.Mark * 100, r.When)),
            _ => log.Where(r => !r.Typed).Select(r => (Know(by, r), r.Mark * 100, r.When))
        };
        return l.Where(x => x.Key != "" && double.IsFinite(x.Score)).GroupBy(x => x.Key).Select(g =>
        {
            var s = g.OrderBy(x => x.When, StringComparer.Ordinal).ToList(); int n = Math.Min(10, s.Count / 2); double? change = n >= 3 ? s.TakeLast(n).Average(x => x.Score) - s.SkipLast(n).TakeLast(n).Average(x => x.Score) : null;
            return new StatLine(g.Key, name(by, g.Key), kind, s.Count, s.Average(x => x.Score), s.Max(x => x.Score), change, s[^1].When, Link(by, kind, g.Key));
        }).OrderByDescending(x => x.Runs).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
    }
    /// <summary>The page that trains what a line is about, or nothing when there is no single place for it.</summary>
    public static string Link(string by, string kind, string key) => by switch { "map" => EnvLibrary.Find(key) != null ? "env/" + key : "map/" + key, "site" => "site/" + key, "op" => "op/" + key, "strategy" => "plan/" + key, "side" => "sense/topic/" + (key == "attack" ? "attacking" : "defending"), "version" => (kind == "aim" ? "drill/" : "audio/") + key.Split('|')[0], "skill" when kind == "know" => Situations.Topics.Any(t => t.Id == key) ? "sense/topic/" + key : "", "skill" when kind == "audio" => AudioDrills.All.FirstOrDefault(d => d.Skill == key) is { } d ? "audio/" + d.Id : "", "skill" when kind == "aim" => Catalogue.Packs.SelectMany(p => p.Drills).FirstOrDefault(d => d.Skill == key) is { } d ? "drill/" + d.Id : "", _ => "" };
}
