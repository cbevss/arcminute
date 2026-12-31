using System.Text;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;

/// <summary>Writes the reference documents that list content, from the content itself, so they cannot fall behind it.</summary>
static class Docs
{
    const string Head = "Written by `arcminute-tool docs` from the data in this repository. Do not edit by hand.\n"; static string C(string s) => s.Replace("|", "/").Replace("\n", " ").Trim(); static string List(IEnumerable<string> l) => string.Join(", ", l);
    static void Save(string name, StringBuilder b) { File.WriteAllText("docs/" + name, b.ToString().Replace("\r\n", "\n")); Console.WriteLine($"docs/{name} {b.Length / 1024} KB"); }
    static string Ev(string id) => EvidenceKind.Get(id).Name; static string Url(string u) => u == "" ? "" : $"<{u}>";

    public static int Run()
    {
        var lib = new SiegeLibrary(null); Sites(lib); Operators(lib); Strategies(lib); Teams(lib); Sources(lib); Evidence(lib); Totals(lib); return 0;
    }
    static void Sites(SiegeLibrary lib)
    {
        var b = new StringBuilder("# Siege site coverage\n\n" + Head + "\nEvery site has an attack guide, a defence guide, operators, sounds, questions and strategies. The app checks this before a release and the tests check it again.\n\n");
        foreach (var m in lib.Maps.Where(m => m.Sites.Count > 0))
        {
            b.Append($"## {m.Name}\n\nGuide for {C(m.Version)}. Checked {m.Checked}.\n\n| Site | Floor | Walls and hatches covered | Operators, attack and defence | Sounds | Questions | Decisions | Strategies, attack and defence | Professional rounds |\n|---|---|---:|---:|---:|---:|---:|---:|---:|\n");
            foreach (var s in m.Sites) b.Append($"| {C(s.Name)} | {s.Floor} | {s.Defend.Walls.Count} | {s.Ops.Attack.Count} and {s.Ops.Defend.Count} | {s.Audio.Count} | {s.Quiz.Count} | {s.Sense.Count} | {s.Side(true).Count()} and {s.Side(false).Count()} | {lib.RoundsFor(m, s).Count()} |\n"); b.Append('\n');
        }
        var none = lib.Maps.Where(m => m.Sites.Count == 0).ToList(); if (none.Count > 0) b.Append($"## No bomb sites\n\n{List(none.Select(m => m.Name))}: not played in Bomb mode, so the guide covers rooms, routes and callouts only.\n"); Save("SIEGE_SITE_COVERAGE.md", b);
    }
    static void Operators(SiegeLibrary lib)
    {
        var b = new StringBuilder($"# Operator database\n\n{Head}\nSeason {lib.Loadouts.Season}, checked {lib.Loadouts.Checked}. Health, speed, weapons and gadgets are Ubisoft's: {Url(lib.Loadouts.Source)}. Advice and the 1 to 3 ratings are Arcminute's own judgement, not statistics.\n\n");
        foreach (bool atk in new[] { true, false }) { b.Append($"## {(atk ? "Attackers" : "Defenders")}\n\n| Operator | Health | Speed | Main job | Other jobs | Gadgets | Strategies using them | Professional rounds | Open question |\n|---|---:|---:|---|---|---|---:|---:|---|\n"); foreach (var o in lib.Side(atk)) { var g = lib.Guide(o.Id); b.Append($"| {o.Name} | {o.Health} | {o.Speed} | {C(g?.Role ?? "missing")} | {C(List(g?.Others ?? new()))} | {C(List(o.Gadgets))} | {lib.Plans.Count(p => p.S.Team.Any(t => t.Op == o.Id))} | {lib.RoundsWith(o.Id).Count()} | {C(g?.Unsure ?? "")} |\n"); } b.Append('\n'); }
        b.Append("## Sources\n\n"); foreach (var s in lib.Guides.Sources) b.Append($"- {C(s.Claim)} {Url(s.Url)}, {s.Accessed}\n"); Save("OPERATOR_DATABASE.md", b);
    }
    static void Strategies(SiegeLibrary lib)
    {
        var all = lib.Plans.ToList(); var b = new StringBuilder($"# Strategy library\n\n{Head}\n{all.Count} strategies: {all.Count(p => p.S.Attack)} attacking, {all.Count(p => !p.S.Attack)} defending. Each one has five operators with a job, a gadget and instructions for every phase, a replacement for each operator, answers to bans, mistakes, how it is beaten and what to do when it fails.\n\n## What the labels mean\n\n| Label | Meaning | Strategies |\n|---|---|---:|\n");
        foreach (var k in EvidenceKind.All) b.Append($"| {k.Name} | {k.Means} | {all.Count(p => p.S.Evidence == k.Id)} |\n"); b.Append("\nNo strategy is labelled tournament verified or professional explanation: public match records show kills, plants and operators, not a team's setup or plan.\n\n## Styles\n\n| Style | Strategies |\n|---|---:|\n"); foreach (var (id, name) in Styles.All) b.Append($"| {name} | {all.Count(p => p.S.Style == id)} |\n");
        foreach (var m in lib.Maps.Where(m => m.Sites.Count > 0)) { b.Append($"\n## {m.Name}\n\n| Site | Side | Strategy | Style | Teamwork | Label |\n|---|---|---|---|---:|---|\n"); foreach (var s in m.Sites) foreach (var p in s.Strategies.OrderBy(p => p.Side, StringComparer.Ordinal)) b.Append($"| {C(s.Name)} | {(p.Attack ? "Attack" : "Defence")} | {C(p.Name)} | {Styles.Name(p.Style)} | {p.Level} | {Ev(p.Evidence)} |\n"); } Save("STRATEGY_LIBRARY.md", b);
    }
    static string Crew(Strategy p) => string.Join(",", p.Team.Select(t => t.Op).OrderBy(x => x, StringComparer.Ordinal));
    static void Teams(SiegeLibrary lib)
    {
        var all = lib.Plans.ToList(); var b = new StringBuilder($"# Five-stack compositions\n\n{Head}\n{all.Count} line-ups, one for each strategy, {all.Select(p => Crew(p.S)).Distinct().Count()} of them different sets of five. The app can also build a line-up for any site from your players' operators, roles and bans.\n");
        foreach (var m in lib.Maps.Where(m => m.Sites.Count > 0)) { b.Append($"\n## {m.Name}\n\n| Site | Strategy | Five operators and roles |\n|---|---|---|\n"); foreach (var s in m.Sites) foreach (var p in s.Strategies) b.Append($"| {C(s.Name)} | {C(p.Name)} | {List(p.Team.Select(t => $"{lib.OpName(t.Op)} ({(RoleKind.Get(t.Role, p.Attack)?.Name ?? t.Role).ToLowerInvariant()})"))} |\n"); } Save("TEAM_COMPOSITIONS.md", b);
    }
    static void Sources(SiegeLibrary lib)
    {
        var b = new StringBuilder($"# Strategy sources\n\n{Head}\nWhat each public page was used for. Text in the app is written in our own words. `official` is Ubisoft, `match` a match record, `player` a named player or coach, `guide` a written guide, `community` a player-made page.\n");
        foreach (var m in lib.Maps) { b.Append($"\n## {m.Name}\n\n"); foreach (var s in m.Sources) b.Append($"- `{s.Kind}` {C(s.Claim)} {Url(s.Url)}, {s.Accessed}\n"); if (m.Unsure.Count > 0) { b.Append("\nNot confirmed:\n\n"); foreach (var u in m.Unsure) b.Append($"- {C(u)}\n"); } }
        b.Append("\n# Practice plans for other games\n"); foreach (var g in Practice.Doc.Games) { b.Append($"\n## {g.Name}\n\n"); foreach (var s in g.Sources) b.Append($"- `{s.Kind}` {C(s.Claim)} {Url(s.Url)}, {s.Accessed}\n"); if (g.Unsure != "") b.Append($"\nNot confirmed: {C(g.Unsure)}\n"); } Save("STRATEGY_SOURCES.md", b);
    }
    static void Evidence(SiegeLibrary lib)
    {
        var e = lib.Evidence; var b = new StringBuilder($"# Professional evidence\n\n{Head}\n{e.Rounds.Count} rounds from {e.Reviewed} matches at {List(e.Events)}, checked {e.Checked}. {e.Note}\n\nEvery round links to its public match page. A video link is given only where an official upload was found, without a timestamp.\n\n## Rounds each site was built on\n\n| Map | Site as named by the match page | Rounds reviewed | Won by attack |\n|---|---|---:|---:|\n");
        foreach (var t in e.Tallies) b.Append($"| {lib.Map(t.Map)?.Name ?? t.Map} | {C(t.Site)} | {t.Rounds} | {t.Attack} |\n"); b.Append("\n## Rounds\n\n| Round | Map and site | Match | Winner | Operators named by the record | Strategies that refer to it | Links |\n|---|---|---|---|---|---:|---|\n");
        foreach (var r in e.Rounds) b.Append($"| {r.Id} | {lib.Map(r.Map)?.Name ?? r.Map}, {C(r.Site)} | {C(r.Atk)} attacking {C(r.Defn)}. {C(r.Where)} | {r.Win}, {C(r.How)} | {C(List(r.Seen.Select(x => $"{lib.OpName(x.Op)} {x.Did}")))} | {lib.Plans.Count(p => p.S.Refs.Contains(r.Id))} | {string.Join(" ", new[] { r.Official, r.Stats, r.Video }.Where(u => !string.IsNullOrEmpty(u)).Distinct().Select(u => Url(u!)))} |\n"); Save("PROFESSIONAL_EVIDENCE.md", b);
    }
    static void Totals(SiegeLibrary lib)
    {
        var refs = lib.Plans.SelectMany(p => p.S.Refs).ToHashSet(); var t = new Dictionary<string, object>
        {
            ["written"] = "arcminute-tool docs", ["version"] = Brand.Version, ["season"] = lib.Loadouts.Season, ["gameProfiles"] = Games.All.Count, ["gamesWithPracticePlans"] = Practice.Doc.Games.Count + 1, ["practicePlansOtherGames"] = Practice.Doc.Games.Sum(g => g.Plans.Count), ["siegeMapGuides"] = lib.Maps.Count, ["siegeSites"] = lib.Sites.Count(), ["trainingMaps"] = EnvLibrary.All.Count(d => d.Map != null), ["soundRooms"] = EnvLibrary.All.Count(d => d.Map == null),
            ["attackingStrategies"] = lib.Plans.Count(p => p.S.Attack), ["defendingStrategies"] = lib.Plans.Count(p => !p.S.Attack), ["strategiesByEvidence"] = EvidenceKind.All.ToDictionary(k => k.Id, k => lib.Plans.Count(p => p.S.Evidence == k.Id)), ["professionalRounds"] = lib.Evidence.Rounds.Count, ["professionalMatches"] = lib.Evidence.Reviewed, ["professionalRoundsUsed"] = lib.Evidence.Rounds.Count(r => refs.Contains(r.Id)),
            ["fiveStackLineups"] = lib.Plans.Count(), ["differentLineups"] = lib.Plans.Select(p => Crew(p.S)).Distinct().Count(), ["operatorGuides"] = lib.Guides.Operators.Count, ["responsibilityGuides"] = lib.Plans.Sum(p => p.S.Team.Count), ["mapAimExercises"] = Catalogue.MapPacks.Sum(p => p.Drills.Count), ["mapAudioExercises"] = MapSounds.All.Count(d => !d.Both), ["mapCombinedExercises"] = MapSounds.All.Count(d => d.Both), ["gameAimDrills"] = Catalogue.Packs.Sum(p => p.Drills.Count), ["audioDrills"] = AudioDrills.All.Count(), ["gameAudioPresets"] = AudioGames.All.Sum(g => g.Presets.Count),
            ["siteQuestions"] = lib.Sites.Sum(s => s.Site.Quiz.Count), ["siteDecisions"] = lib.Sites.Sum(s => s.Site.Sense.Count), ["situationTemplates"] = Situations.All.Count, ["communicationMoments"] = Comms.Doc.Moments.Count,
        };
        File.WriteAllText("docs/totals.json", Json.Write(t).Replace("\r\n", "\n") + "\n"); Console.WriteLine(Json.Write(t));
    }
}
