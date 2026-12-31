using System.Text.Json;
using System.Text.RegularExpressions;

namespace Arcminute.Core.Learn;

/// <summary>
/// All Siege learning content. The built-in files travel inside the program, so everything works offline. An installed update
/// replaces one file at a time and has to pass the same checks. Nothing in here can lock content: there is no such field.
/// </summary>
public sealed class SiegeLibrary
{
    public MapCatalogue Catalogue = new(); public LoadoutDoc Loadouts = new(); public JobDoc Jobs = new(); public OperatorDoc Guides = new(); public EvidenceDoc Evidence = new(); public readonly List<SiegeMap> Maps = new(); public readonly List<string> Problems = new(), Updates = new(); LoadoutDoc shipped = new(); MapCatalogue shippedMaps = new(); readonly Dictionary<string, string> doubt = new();
    readonly Dictionary<string, Loadout> ops = new(); readonly Dictionary<string, OperatorGuide> guides = new(); readonly Dictionary<string, ProRound> rounds = new(); readonly Dictionary<string, (SiegeMap Map, SiegeSite Site)> sites = new(); readonly Dictionary<string, (SiegeMap Map, SiegeSite Site, Strategy S)> plans = new();
    static SiegeLibrary? one; public static SiegeLibrary Built => one ??= new(null);
    public static string Text(string name) { using var r = new StreamReader(typeof(SiegeLibrary).Assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException(name)); return r.ReadToEnd(); }
    static IEnumerable<string> Names(string prefix) => typeof(SiegeLibrary).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix)).OrderBy(n => n, StringComparer.Ordinal);

    /// <param name="folder">Where installed content updates live, or nothing for the built-in content alone.</param>
    public SiegeLibrary(string? folder)
    {
        Catalogue = Json.Parse<MapCatalogue>(Text("siege/catalogue.json")); Loadouts = Json.Parse<LoadoutDoc>(Text("siege/loadouts.json")); Jobs = Json.Parse<JobDoc>(Text("siege/jobs.json")); Guides = Json.Parse<OperatorDoc>(Text("siege/operators.json")); Evidence = Json.Parse<EvidenceDoc>(Text("siege/evidence.json"));
        shipped = Loadouts; shippedMaps = Catalogue; foreach (var n in Names("siege-maps/")) Maps.Add(Json.Parse<SiegeMap>(Text(n))); Index();
        if (folder != null) { Situations.Use(null); Comms.Use(null); Practice.Use(null); }
        // Files can need each other in either order, so the ones that were refused get another try as long as something else was accepted.
        var wait = folder != null && Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json").OrderBy(Turn).ThenBy(f => f, StringComparer.Ordinal).ToList() : new(); for (bool more = true; more && wait.Count > 0;) { more = false; Problems.Clear(); foreach (var f in wait.ToList()) { try { var e = Apply(File.ReadAllText(f)); if (e.Count > 0) Problems.Add($"{Path.GetFileName(f)}: {e[0]}"); else { Updates.Add(Path.GetFileName(f)); wait.Remove(f); more = true; } } catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { Problems.Add($"{Path.GetFileName(f)}: {(e is JsonException j ? Json.Why(j) : e.Message)}"); } } }
    }
    /// <summary>The order updates are read in: first the files others refer to. A new operator must be known before the jobs, rounds and guides that name them.</summary>
    static int Turn(string f) { var n = Path.GetFileName(f); return n.Contains("siege-catalogue") ? 0 : n.Contains("siege-loadouts") ? 1 : n.Contains("siege-operators") ? 2 : n.Contains("siege-jobs") ? 3 : n.Contains("siege-evidence") ? 4 : 5; }
    void Index()
    {
        var order = Catalogue.Maps.Select((m, i) => (m.Id, i)).ToDictionary(x => x.Id, x => x.i); Maps.Sort((a, b) => order.GetValueOrDefault(a.Id, 999).CompareTo(order.GetValueOrDefault(b.Id, 999))); ops.Clear(); guides.Clear(); rounds.Clear(); sites.Clear(); plans.Clear();
        foreach (var o in Loadouts.Operators) ops[o.Id] = o; foreach (var g in Guides.Operators) guides[g.Id] = g; foreach (var r in Evidence.Rounds) rounds[r.Id] = r; foreach (var m in Maps) foreach (var s in m.Sites) { sites[s.Id] = (m, s); foreach (var p in s.Strategies) plans[p.Id] = (m, s, p); } Doubts();
    }
    /// <summary>After an update changed operators or maps, finds the strategies that were reviewed before it and may no longer be right.</summary>
    void Doubts()
    {
        doubt.Clear(); if (!ReferenceEquals(Loadouts, shipped)) { var was = shipped.Operators.ToDictionary(o => o.Id, o => Json.Write(o)); var now = Loadouts.Operators.ToDictionary(o => o.Id, o => Json.Write(o)); var moved = was.Keys.Where(k => !now.TryGetValue(k, out var x) || x != was[k]).ToHashSet(); foreach (var (m, _, p) in plans.Values) if (string.CompareOrdinal(m.Checked, Loadouts.Checked) < 0 && p.Team.Select(t => t.Op).FirstOrDefault(moved.Contains) is { } op) doubt[p.Id] = $"{(now.ContainsKey(op) ? OpName(op) : shipped.Operators.First(o => o.Id == op).Name)} {(now.ContainsKey(op) ? "changed" : "was removed")} in the update of {Loadouts.Checked}, after this strategy was reviewed."; }
        if (!ReferenceEquals(Catalogue, shippedMaps)) foreach (var f in Catalogue.Maps) if (shippedMaps.Maps.Find(x => x.Id == f.Id) is { } old && old.Reworked != f.Reworked && Map(f.Id) is { } m && string.CompareOrdinal(m.Checked, Catalogue.Checked) < 0) foreach (var p in m.Sites.SelectMany(s => s.Strategies)) doubt[p.Id] = $"{m.Name} was reworked after this strategy was reviewed.";
    }
    /// <summary>Why a strategy may be out of date, or nothing. It never hides the strategy.</summary>
    public string? Doubt(string plan) => doubt.GetValueOrDefault(plan) ?? (Plan(plan) is { } x ? Stale(x.Map, DateOnly.FromDateTime(DateTime.Now)) : null);
    public const int MaxFile = 3_000_000;
    /// <summary>Checks an update and, when it is sound, swaps it in. Returns what is wrong with it otherwise.</summary>
    public List<string> Apply(string text)
    {
        if (text.Length > MaxFile) return new() { "This file is larger than 3 MB." }; string schema; try { using var d = JsonDocument.Parse(text, new() { MaxDepth = 24, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); schema = d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("schema", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : ""; } catch (JsonException e) { return new() { Json.Why(e) }; }
        var keep = (Catalogue, Loadouts, Jobs, Guides, Evidence, Maps: Maps.ToList()); void Undo() { (Catalogue, Loadouts, Jobs, Guides, Evidence) = (keep.Catalogue, keep.Loadouts, keep.Jobs, keep.Guides, keep.Evidence); Maps.Clear(); Maps.AddRange(keep.Maps); Index(); }
        try
        {
            switch (schema)
            {
                case SiegeMap.Current: { var m = Json.Parse<SiegeMap>(text); var e = LearnCheck.Map(m, this); if (e.Count > 0) return e; if (Maps.FirstOrDefault(x => x.Id == m.Id) is { } old && string.CompareOrdinal(m.Checked, old.Checked) < 0) return new() { $"The installed guide for {m.Name} is newer." }; if (Catalogue.Maps.All(x => x.Id != m.Id)) Catalogue.Maps.Add(new() { Id = m.Id, Name = m.Name }); Maps.RemoveAll(x => x.Id == m.Id); Maps.Add(m); break; }
                case "arcminute.siege-loadouts/1": { var d = Json.Parse<LoadoutDoc>(text); var e = LearnCheck.Loadouts(d); if (e.Count > 0) return e; Loadouts = d; break; }
                case "arcminute.siege-operators/1": { var d = Json.Parse<OperatorDoc>(text); var e = LearnCheck.Operators(d, this); if (e.Count > 0) return e; Guides = d; break; }
                case "arcminute.siege-jobs/1": { var d = Json.Parse<JobDoc>(text); var e = LearnCheck.JobTable(d, this); if (e.Count > 0) return e; Jobs = d; break; }
                case "arcminute.siege-evidence/1": { var d = Json.Parse<EvidenceDoc>(text); var e = LearnCheck.EvidenceFile(d, this); if (e.Count > 0) return e; Evidence = d; break; }
                case "arcminute.siege-catalogue/1": { var d = Json.Parse<MapCatalogue>(text); if (d.Maps.Count is 0 or > 200 || d.Maps.Any(m => !LearnCheck.Id(m.Id) || m.Name == "") || d.Maps.Select(m => m.Id).Distinct().Count() != d.Maps.Count) return new() { "The map list is not valid." }; Catalogue = d; break; }
                case "arcminute.siege-situations/1": return Situations.Use(Json.Parse<SituationDoc>(text)); case "arcminute.siege-comms/1": return Comms.Use(Json.Parse<CommsDoc>(text)); case "arcminute.practice/1": return Practice.Use(Json.Parse<GamePracticeDoc>(text));
                default: return new() { "This is not an Arcminute content update." };
            }
            Index();
        }
        catch (JsonException e) { return new() { Json.Why(e) }; }
        catch (Exception e) when (e is NullReferenceException or ArgumentException or InvalidOperationException) { Undo(); return new() { "Part of the file is empty, or something is listed twice." }; }
        return new();
    }

    public Loadout? Op(string id) => ops.GetValueOrDefault(id); public string OpName(string id) => ops.TryGetValue(id, out var o) ? o.Name : id; public OperatorGuide? Guide(string id) => guides.GetValueOrDefault(id); public ProRound? Round(string id) => rounds.GetValueOrDefault(id);
    public IEnumerable<Loadout> Side(bool attack) => Loadouts.Operators.Where(o => o.Attack == attack).OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase); public IReadOnlyDictionary<string, int> JobsOf(string op) => Jobs.Operators.GetValueOrDefault(op) ?? new();
    public MapFact? Fact(string id) => Catalogue.Maps.FirstOrDefault(m => m.Id == id); public SiegeMap? Map(string id) => Maps.FirstOrDefault(m => m.Id == id); public (SiegeMap Map, SiegeSite Site)? Site(string id) => sites.TryGetValue(id, out var s) ? s : null; public (SiegeMap Map, SiegeSite Site, Strategy S)? Plan(string id) => plans.TryGetValue(id, out var s) ? s : null;
    public IEnumerable<(SiegeMap Map, SiegeSite Site)> Sites => sites.Values; public IEnumerable<(SiegeMap Map, SiegeSite Site, Strategy S)> Plans => plans.Values;

    // The match site names its rooms in its own short form, so a round belongs to a site when both short names point at its rooms.
    static readonly Dictionary<string, string> proNames = new() { ["bank|CEO/Lounge"] = "ceo,lounge", ["consulate|CEO/Meeting"] = "consul,meeting", ["bank|Open Area/Kitchen"] = "open,staff", ["border|Archives/Armory"] = "archives,armory", ["kafe-dostoyevsky|Mining/Dining"] = "mining,", ["kafe-dostoyevsky|Reading/Dining"] = "reading,", ["villa|Trophy/Statue"] = "trophy,statu", ["nighthaven-labs|Command Center/Servers"] = "command,server", ["clubhouse|Master/Gym"] = "gym,bedroom" };
    public bool Belongs(ProRound r, SiegeMap m, SiegeSite s) => r.Map == m.Id && Fits(r.Map, r.Site, s); static bool Fits(string map, string site, SiegeSite s)
    {
        if (proNames.TryGetValue(map + "|" + site, out var k)) return k.Split(',', StringSplitOptions.RemoveEmptyEntries).All(p => s.Rooms.Any(r => r.Contains(p, StringComparison.OrdinalIgnoreCase))); var p2 = site.Split('/').Select(p => Stem(p)).ToArray(); return p2.All(p => s.Rooms.Any(r => r.Split(' ', '\'', '/').Any(w => Stem(w).StartsWith(p) || p.StartsWith(Stem(w)) && Stem(w).Length > 3)));
    }
    static string Stem(string w) { w = Regex.Replace(w.Trim().ToLowerInvariant(), "'s?|[^a-z0-9 ]", "").Split(' ')[0]; return w.EndsWith('s') && w.Length > 4 ? w[..^1] : w; }
    public IEnumerable<ProRound> RoundsFor(SiegeMap m, SiegeSite s) => Evidence.Rounds.Where(r => Belongs(r, m, s)); public SiteTally? Tally(SiegeMap m, SiegeSite s) => Evidence.Tallies.FirstOrDefault(t => t.Map == m.Id && Fits(t.Map, t.Site, s));
    public IEnumerable<ProRound> RoundsWith(string op) => Evidence.Rounds.Where(r => r.Seen.Any(x => x.Op == op));
    /// <summary>Pro rounds whose site no longer exists under that name, or was never matched.</summary>
    public IEnumerable<ProRound> Unplaced => Evidence.Rounds.Where(r => Map(r.Map) is { } m && !m.Sites.Any(s => Belongs(r, m, s)));

    /// <summary>Everything that should be looked at again when an operator changes.</summary>
    public List<string> TouchedByOperator(string op)
    {
        var l = new List<string>(); foreach (var (m, s, p) in Plans) if (p.Team.Any(t => t.Op == op || t.Alt == op) || p.Bans.Any(b => b.Op == op || b.Swap == op)) l.Add($"strategy {p.Id}"); foreach (var (m, s) in Sites) if (s.Ops.Attack.Concat(s.Ops.Defend).Any(o => o.Op == op)) l.Add($"operator list {s.Id}");
        string name = OpName(op); foreach (var (m, s) in Sites) if (Mentions(s, name)) l.Add($"text in {s.Id}"); foreach (var g in Guides.Operators) if (g.Id == op || g.Pairs.Concat(g.Beats).Concat(g.LosesTo).Any(o => o.Op == op) || g.Alts.Any(a => a.Op == op)) l.Add($"operator guide {g.Id}"); return l;
    }
    static bool Mentions(SiegeSite s, string name) => s.Attack.Parts.Concat(s.Defend.Parts).Any(p => p.Text.Contains(name, StringComparison.Ordinal)) || s.Quiz.Any(q => q.Q.Contains(name) || q.Options.Any(o => o.Contains(name))) || s.Sense.Any(q => q.State.Contains(name));
    /// <summary>Everything that should be looked at again when a map is reworked.</summary>
    public List<string> TouchedByMap(string map) { var l = new List<string>(); if (Map(map) is not { } m) return l; l.Add($"map {m.Id}"); foreach (var s in m.Sites) { l.Add($"site guide {s.Id}"); l.Add($"practice plans {s.Id}"); l.AddRange(s.Strategies.Select(p => $"strategy {p.Id}")); } return l; }
    /// <summary>Why a guide should not be shown as current, or nothing when it is.</summary>
    public string? Stale(SiegeMap m, DateOnly today) { if (!DateOnly.TryParse(m.Checked, out var c)) return "This guide has no review date."; int d = today.DayNumber - c.DayNumber; return d > 200 ? $"Last checked {d} days ago. The map or its operators may have changed since." : null; }
}
