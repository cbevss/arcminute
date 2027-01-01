using Arcminute.Core.Audio;
using Arcminute.Core.Sixth;

namespace Arcminute.Core.Maps;

/// <summary>One checked place on a Siege map where an exercise works. Id is the drill to start: everything else follows from it.</summary>
public sealed record Area(string Key, string Env, string Id, string Room, string Name, string Floor, double[] At, double R = 0);
/// <summary>Which map the player wants for an exercise: random, last, favourite or one map, and on it a floor or one place.</summary>
public sealed class MapWant { public string Mode { get; set; } = "random"; public string Env { get; set; } = ""; public string Floor { get; set; } = ""; public string Place { get; set; } = ""; public MapWant Copy() => Json.Clone(this); }
/// <summary>The checked places of one built-in map, found and played by "arcminute-tool places --write".</summary>
public sealed class PlaceDoc
{
    public string Env { get; set; } = ""; /// <summary>Changes when the map or the makers change, so old results cannot be used by mistake.</summary>
    public string Sum { get; set; } = ""; public SortedDictionary<string, List<double[]>> Aim { get; set; } = new(StringComparer.Ordinal); public SortedDictionary<string, List<string>> Audio { get; set; } = new(StringComparer.Ordinal); public SortedDictionary<string, List<PlaceSpot>> Sixth { get; set; } = new(StringComparer.Ordinal);
}
public sealed class PlaceSpot { public string Room { get; set; } = ""; public string Name { get; set; } = ""; public string Zone { get; set; } = ""; public double[] At { get; set; } = new double[4]; public double R { get; set; } }

/// <summary>
/// Gives every exercise of the Siege section a version inside a Siege map, built from the doorways, corners, floors and walks that are really there.
/// Keys: aim:&lt;drill&gt;, ear:&lt;preset or audio drill&gt; and sixth. The id of the built drill holds the map and the place, so replays, leaderboards and
/// friends find exactly the same one again.
/// </summary>
public static class SiegeDrills
{
    public const string Game = "r6siege", Mark = ".in-";
    /// <summary>How each aim drill is made from a real place: the kind of exercise and what differs from its usual settings.</summary>
    sealed record How(string Kind, double? Near = null, double? Far = null, double? Spread = null, Dictionary<string, double>? Num = null, bool Arms = false);
    static readonly Dictionary<string, How> table = new()
    {
        ["r6siege.two_heights"] = new("stance"), ["r6siege.slit_hold"] = new("slit"), ["r6siege.alternate_lean"] = new("lean"), ["r6siege.corner_slices"] = new("slice"), ["r6siege.door_transfer"] = new("transfer"), ["r6siege.scope_change"] = new("scope", 9),
        ["shared.crossing_rail"] = new("strafe"), ["shared.flick_field"] = new("close", 3, 14), ["shared.fine_marks"] = new("head", 9, 34, 30), ["shared.pair_switch"] = new("switch"), ["shared.scope_marks"] = new("long", 9), ["shared.scope_track"] = new("strafe", 7, 24, 30, null, true), ["shared.scope_entry"] = new("door", 5, 26, null, null, true),
    };
    static string Slug(string drill) => drill[(drill.IndexOf('.') + 1)..]; static readonly Dictionary<string, string> bySlug = table.Keys.ToDictionary(Slug);
    public static IEnumerable<string> Aim => table.Keys; /// <summary>Every preset made for Siege.</summary>
    public static IEnumerable<string> Presets => AudioGames.Find(Game)?.Presets.Select(p => p.Full) ?? Array.Empty<string>(); /// <summary>Every exercise that has to be able to start on a Siege map.</summary>
    public static IEnumerable<string> Keys => Aim.Select(d => "aim:" + d).Concat(Presets.Concat(AudioDrills.All.Select(d => d.Id)).Select(d => "ear:" + d)).Append("sixth");

    public static bool IsSiege(EnvDef? e) => e?.Map?.Games.Contains(Game) == true; public static bool IsSiege(string env) => IsSiege(EnvLibrary.Find(env));
    /// <summary>The maps an exercise may use, built in and imported.</summary>
    public static IEnumerable<EnvDef> Maps => EnvLibrary.Maps.Where(IsSiege);

    /// <summary>The key of an exercise, or nothing for one that is already inside a map or not known.</summary>
    public static string? KeyOf(string id) => id == SixthSpec.Drill ? "sixth" : table.ContainsKey(id) ? "aim:" + id : id.StartsWith("map.") ? null : AudioGames.Preset(id) is { Game: Game } || Array.Exists(All, d => d == id) ? "ear:" + id : null;
    static string[] All => AudioDrills.All.Select(d => d.Id).ToArray();
    /// <summary>Exercises that belong to Siege itself, so they never start anywhere else.</summary>
    public static bool Owned(string id) => id.StartsWith(Game + ".") || id.StartsWith(Game + "/");
    /// <summary>Whether a list of exercises is a Siege list: at least half of them belong to Siege and all of them have a Siege map version.</summary>
    public static bool Together(IEnumerable<string> ids) { var l = ids.Where(i => i != "" && !i.StartsWith("map.")).ToList(); return l.Count(Owned) * 2 >= l.Count && l.Any(Owned) && l.All(i => KeyOf(i) != null); }
    public static string NameOf(string key) => key == "sixth" ? SixthSpec.Title : key.StartsWith("aim:") ? Catalogue.Find(key[4..])?.Drill.Name ?? key : AudioGames.Preset(key[4..])?.Name ?? AudioDrills.Find(key[4..])?.Name ?? key;
    /// <summary>The exercise a built drill came from.</summary>
    public static string? KeyOfBuilt(string id) { int a = id.IndexOf(Mark, StringComparison.Ordinal), b = id.LastIndexOf('@'); if (!id.StartsWith("map.") || a < 0 || b < a) return null; var s = id[(a + Mark.Length)..b]; return bySlug.TryGetValue(s, out var d) ? "aim:" + d : s.StartsWith("ear-any.") ? KeyOf(s[8..]) : s.StartsWith("ear-") ? KeyOf(Game + "/" + s[4..]) : null; }

    /// <summary>The name an exercise is known by, whichever Siege map it was played on.</summary>
    public static string Root(string id) { if (!id.StartsWith("map.") || !id.Contains(Mark)) return id; return KeyOfBuilt(id) is { } k ? k[4..] : id; }

    // ---- Building ----
    static string Num(double v) => ((long)Math.Round(v * 10)).ToString(System.Globalization.CultureInfo.InvariantCulture);
    public static string AimId(string env, string drill, double[] at) => $"map.{env}{Mark}{Slug(drill)}@{string.Join('_', at.Select(Num))}";
    public static string EarId(string env, string drill, string stand) => $"map.{env}{Mark}ear-{(drill.StartsWith(Game + "/") ? drill[(Game.Length + 1)..] : "any." + drill)}@{stand}";
    static (string Env, string What, string Place)? Cut(string id) { int a = id.IndexOf(Mark, StringComparison.Ordinal), b = id.LastIndexOf('@'); return !id.StartsWith("map.") || a < 5 || b < a ? null : (id[4..a], id[(a + Mark.Length)..b], id[(b + 1)..]); }
    static readonly Dictionary<string, (PackDoc, DrillDef)?> made = new(); static readonly Dictionary<string, Lazy<Dictionary<string, DrillDef>>> ready = new();
    /// <summary>The finished aim drills of the checked places, because working one out of its map takes up to two seconds. The content check makes them again and compares.</summary>
    public static IReadOnlyDictionary<string, DrillDef> Finished(string env) { Lazy<Dictionary<string, DrillDef>>? l; lock (ready) if (!ready.TryGetValue(env, out l)) ready[env] = l = new(() => Catalogue.Load<PackDoc>($"siegedrills/{env}.json").SelectMany(p => p.Drills).ToDictionary(d => d.Id)); return l.Value; }
    /// <summary>The aim drill behind an id, or nothing when the place does not hold it.</summary>
    public static (PackDoc Pack, DrillDef Drill)? Find(string id)
    {
        lock (made) if (made.TryGetValue(id, out var k)) return k; (PackDoc, DrillDef)? r = null;
        if (Cut(id) is { } c && bySlug.TryGetValue(c.What, out var src) && IsSiege(c.Env)) { var n = c.Place.Split('_'); var at = new double[4]; bool ok = n.Length == 4; for (int i = 0; ok && i < 4; i++) { ok = long.TryParse(n[i], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var v) && Math.Abs(v) < 40000; at[i] = v / 10.0; } if (ok && AimId(c.Env, src, at) == id) try { var d = Finished(c.Env).GetValueOrDefault(id) ?? Make(c.Env, src, at); r = (new PackDoc { Id = "map." + c.Env, Game = Game, Name = EnvLibrary.Find(c.Env)!.Name, Style = "Exercises inside " + EnvLibrary.Find(c.Env)!.Name, Drills = { d } }, d); } catch (FormatException) { } }
        lock (made) { if (made.Count > 400) made.Clear(); made[id] = r; } return r;
    }
    public static DrillDef Make(string env, string drill, double[] at)
    {
        var h = table[drill]; var s = Catalogue.Find(drill)!.Value.Drill; var id = AimId(env, drill, at);
        var d = DrillMaker.Make(env, new() { Id = id, Name = s.Name, Kind = h.Kind, At = at, Near = h.Near, Far = h.Far, Spread = h.Spread, Num = h.Num, Seed = 1, Game = Game, Why = s.Why }); d.V = s.V; d.Skill = s.Skill;
        // A drill that is about its sight keeps it.
        if (h.Arms) { d.Weapons = Json.Clone(s.Weapons); d.Task.NeedAds = s.Task.NeedAds; } return d;
    }
    /// <summary>The listening exercise behind an id. Called by MapSounds, which keeps it.</summary>
    public static AudioDrill? Ear(string id)
    {
        if (Cut(id) is not { } c || !c.What.StartsWith("ear-") || EnvLibrary.Find(c.Env) is not { } e || !IsSiege(e) || e.Stands.All(s => s.Id != c.Place)) return null; var w = c.What[4..]; bool plain = w.StartsWith("any."); var p = plain ? null : AudioGames.Preset(Game + "/" + w); var drill = plain ? w[4..] : p?.Drill ?? ""; if (plain && drill == "tone") return AudioDrills.Find(drill)! with { Id = id, Envs = new[] { c.Env }, Base = drill, Kind = drill, Stand = c.Place, Map = c.Env, Game = Game }; var t = Array.Find(MapSounds.Types, t => t.Base == drill && (t.Id == drill || t.Id is "locate" or "order")); if (t == null) return null;
        var d = MapSounds.Make(new() { Env = c.Env, Game = Game }, new() { Id = id[(5 + c.Env.Length)..], Name = p?.Name ?? AudioDrills.Find(drill)!.Name, Kind = t.Id, Stand = c.Place }); return p == null ? d : d with { About = p.About, Preset = p.Full };
    }

    // ---- Places ----
    static readonly Lazy<Dictionary<string, PlaceDoc>> docs = new(() => Catalogue.Load<PlaceDoc>("places/").ToDictionary(d => d.Env)); static readonly Dictionary<string, Lazy<IReadOnlyList<Area>>> found = new();
    public static PlaceDoc? Doc(string env) => docs.Value.GetValueOrDefault(env) is { } d && EnvLibrary.All.Any(e => e.Id == env) ? d : null;
    public static List<PlaceSpot> Spots(string env, SixthSetup s) => Formation.Spots(env, s).Select(s => new PlaceSpot { Room = s.Room, Name = s.Name, Zone = s.Zone, At = s.At, R = s.R }).ToList();
    /// <summary>A number for everything the checked places depend on.</summary>
    public static string SumOf(string env) => Rng.Hash(Json.Write(EnvLibrary.Find(env)!) + string.Join(",", table.Select(t => t.Key + Json.Write(t.Value.Kind) + t.Value.Near + t.Value.Far + t.Value.Spread + t.Value.Arms)) + string.Join(",", AudioGames.Find(Game)!.Presets.Select(p => p.Id + p.Drill + Json.Write(p.Tune)))).ToString("x");
    public static void Forget(string env) { lock (own) own.Remove(env); lock (made) foreach (var k in made.Keys.Where(k => k.StartsWith($"map.{env}.")).ToList()) made.Remove(k); lock (found) foreach (var k in found.Keys.Where(k => k.StartsWith(env + "|")).ToList()) found.Remove(k); Formation.Forget(env); }
    /// <summary>Whether the places are known already. Imported maps are searched the first time, which takes a few seconds.</summary>
    static string Name(string key, string env, string level, SixthSetup? own) => key != "sixth" ? $"{env}|{key}|" : own == null ? $"{env}|{key}|{level}" : $"{env}|{key}|{Rng.Hash(Json.Write(own)):x}";
    public static bool Ready(string key, string env, string level = "intermediate", SixthSetup? rules = null) { if (key == "sixth" && rules != null) { lock (found) return found.TryGetValue(Name(key, env, level, rules), out var c) && c.IsValueCreated; } if (Doc(env) is { } d && Has(d, key, level)) return true; lock (own) if (key != "sixth" && own.TryGetValue(env, out var o) && Has(o, key, level)) return true; lock (found) return found.TryGetValue(Name(key, env, level, null), out var l) && l.IsValueCreated; }
    static bool Has(PlaceDoc d, string key, string level) => key == "sixth" ? d.Sixth.ContainsKey(level) : key.StartsWith("aim:") ? d.Aim.ContainsKey(key[4..]) : d.Audio.ContainsKey(key[4..]);
    /// <summary>Every checked place for an exercise on a map, best first. Empty when the map has none.</summary>
    public static IReadOnlyList<Area> Areas(string key, string env, string level = "intermediate", SixthSetup? own = null)
    {
        if (EnvLibrary.Find(env) is not { } e) return Array.Empty<Area>(); var k = Name(key, env, level, own); Lazy<IReadOnlyList<Area>>? l; lock (found) if (!found.TryGetValue(k, out l)) { if (found.Count > 600) found.Clear(); found[k] = l = new(() => Named(key == "sixth" ? Circles(e, level, own) : Doc(env) is { } d && Has(d, key, level) ? Known(d, key) : Owned(key, env))); } try { return l.Value; } catch { lock (found) if (found.GetValueOrDefault(k) == l) found.Remove(k); throw; }
    }
    static readonly Dictionary<string, PlaceDoc> own = new(); /// <summary>Called with every place found on a map of the player, so a map is searched once and not at every start.</summary>
    public static Action<PlaceDoc>? Keep;
    /// <summary>Takes places back that were found earlier. They are dropped when the map has changed since.</summary>
    public static bool Remember(PlaceDoc d) { if (EnvLibrary.Find(d.Env) is not { } e || d.Sum != SumOf(d.Env) || d.Aim.Any(a => !table.ContainsKey(a.Key) || a.Value.Any(v => v is not { Length: 4 } || !v.All(double.IsFinite))) || d.Audio.Any(a => a.Value.Any(s => e.Stands.All(x => x.Id != s)))) return false; lock (own) own[d.Env] = d; return true; }
    static IEnumerable<Area> Owned(string key, string env)
    {
        lock (own) if (own.TryGetValue(env, out var o) && Has(o, key, "")) return Known(o, key).ToList(); string sum = SumOf(env); var l = Search(key, env, 3, 1, null, true); PlaceDoc c;
        // The map may have been changed or deleted during the search. What was found then belongs to a map that is gone.
        lock (own) { if (EnvLibrary.Find(env) == null || SumOf(env) != sum) return l; if (!own.TryGetValue(env, out var d) || d.Sum != sum) own[env] = d = new() { Env = env, Sum = sum }; if (key.StartsWith("aim:")) d.Aim[key[4..]] = l.Select(a => a.At).ToList(); else d.Audio[key[4..]] = l.Select(a => a.Id[(a.Id.LastIndexOf('@') + 1)..]).ToList(); c = Json.Clone(d); } Keep?.Invoke(c); return l;
    }
    static IEnumerable<Area> Known(PlaceDoc d, string key) => key.StartsWith("aim:") ? d.Aim[key[4..]].Select(a => At(key, d.Env, AimId(d.Env, key[4..], a), a)) : d.Audio[key[4..]].Select(s => OfStand(key, d.Env, s));
    static IEnumerable<Area> Circles(EnvDef e, string level, SixthSetup? own) { var l = own == null && Doc(e.Id) is { } d && d.Sixth.TryGetValue(level, out var s) ? s.Select(x => new Spot(e.Id, x.Room, x.Name, x.Zone, x.At, x.R)) : Formation.Spots(e.Id, own ?? SixthSetup.Of(level) ?? SixthSetup.Of("intermediate")!); return l.Select(x => new Area("sixth", e.Id, "sixth", x.Room, x.Name, FloorAt(e, Vec3.Of(x.At[..3])).Floor, x.At, x.R)); }
    static Area OfStand(string key, string env, string stand) { var s = EnvLibrary.Find(env)!.Stands.First(x => x.Id == stand); return At(key, env, EarId(env, key[4..], stand), new[] { s.At[0], s.At[1], s.At[2], s.Yaw }); }
    static Area At(string key, string env, string id, double[] at) { var e = EnvLibrary.Find(env)!; var (r, f) = FloorAt(e, Vec3.Of(at[..3])); return new(key, env, id, r?.Id ?? "", r?.Name ?? e.Name, f, at); }
    /// <summary>Two places in the same room get numbers, so a choice always names one place.</summary>
    static IReadOnlyList<Area> Named(IEnumerable<Area> a) { var l = a.ToList(); var n = new Dictionary<string, int>(); for (int i = 0; i < l.Count; i++) { int k = n[l[i].Name] = n.GetValueOrDefault(l[i].Name) + 1; if (k > 1) l[i] = l[i] with { Name = $"{l[i].Name}, spot {k}" }; } return l; }
    public static (RoomDef? Room, string Floor) FloorAt(EnvDef e, Vec3 p) { foreach (var l in Learn.EnvQuiz.Levels(e)) { var r = l.Rooms.Where(r => p.X >= r.Box[0] && p.X <= r.Box[3] && p.Z >= r.Box[2] && p.Z <= r.Box[5] && p.Y >= r.Box[1] - .3 && p.Y < r.Box[4] - .5).MinBy(r => (r.Box[3] - r.Box[0]) * (r.Box[5] - r.Box[2])); if (r != null) return (r, l.Name); } return (null, ""); }

    /// <summary>The checked place behind an id, or nothing. Ids can come from other people, so nothing is built or searched to answer.</summary>
    public static Area? Spot(string id) { if (KeyOfBuilt(id) is not { } key || Cut(id) is not { } c || EnvLibrary.Find(c.Env) == null || !Ready(key, c.Env)) return null; return Areas(key, c.Env).FirstOrDefault(a => a.Id == id); }
    /// <summary>Whether an id claims a place on a Siege map that nobody has checked here.</summary>
    public static bool Strange(string id) => KeyOfBuilt(id) != null && Spot(id) == null;

    // ---- Choosing ----
    /// <summary>
    /// The place for a run. A wish that cannot be met on its own map moves to another place of that map. When the whole map has none the answer is empty
    /// and says why, so the player can take another Siege map. It never answers with a place outside the Siege maps.
    /// </summary>
    public static (Area? Area, string Why) Choose(string key, MapWant w, string last, string favourite, ulong seed, string level = "intermediate", SixthSetup? own = null, string avoid = "")
    {
        var maps = Maps.Select(e => e.Id).ToList(); string env = w.Mode switch { "map" => w.Env, "last" => last, "favourite" => favourite, _ => "" }; if (w.Mode == "map" && !maps.Contains(env)) return (null, "That map is not installed, or it was not made for Siege."); if (!maps.Contains(env)) env = "";
        if (env == "") { var l = maps.Where(m => Doc(m) != null).OrderBy(m => Rng.Hash(m, seed)).ToList(); if (l.Count > 1) l.Remove(avoid); foreach (var m in l) if (Areas(key, m, level, own) is { Count: > 0 } a) return (a[0], ""); return (null, "No Siege map has a place for this exercise."); }
        var all = Areas(key, env, level, own); string name = EnvLibrary.Find(env)!.Name; if (all.Count == 0) return (null, $"{name} has no place for this exercise."); if (w.Mode != "map" || w.Place == "" && w.Floor == "") return (all[0], "");
        if (w.Place != "" && all.FirstOrDefault(a => a.Name == w.Place) is { } hit) return (hit, ""); var on = all.Where(a => w.Floor == "" || a.Floor == w.Floor).ToList(); return on.Count > 0 ? (on[0], w.Place == "" ? "" : $"{w.Place} does not fit this exercise, so it starts in {on[0].Name}.") : (all[0], $"{w.Floor} has no place for this exercise, so it starts in {all[0].Name}.");
    }
    /// <summary>A fixed place for benchmarks and daily challenges: the same for everybody, whatever they usually choose.</summary>
    public static Area Fixed(string key, ulong seed = 0, string level = "intermediate") { var l = docs.Value.Keys.Where(IsSiege).OrderBy(m => Rng.Hash(m + key, seed), Comparer<ulong>.Default).ThenBy(m => m, StringComparer.Ordinal).ToList(); foreach (var m in l) if (Areas(key, m, level) is { Count: > 0 } a) return a[0]; throw new InvalidDataException($"No Siege map holds {key}."); }
    /// <summary>The same run inside a Siege map.</summary>
    public static RunSpec Into(RunSpec s, Area a) { var q = Json.Clone(s); var d = Find(a.Id)!.Value.Drill; q.Drill = d.Id; q.DrillV = d.V; q.Custom = null; q.Mirror = false; return q; }
    public static AudioSpec Into(AudioSpec s, Area a) { var q = AudioSpec.For(a.Id, s.Level == "benchmark" ? "advanced" : s.Level, s.Seed, s.Bench); q.Level = s.Level; q.D = s.D; q.Answer = s.Answer; q.Adaptive = s.Adaptive; q.Assisted = s.Assisted; q.Weights = s.Weights; q.Kit = s.Kit; if (s.Trials > 0 && !s.Bench) q.Trials = s.Trials; if (q.Def is { Choice: false } && q.Answer == "choice") q.Answer = "aim"; if (s.Preset == "" && s.Tune != null) q.Tune = Json.Clone(s.Tune); return q; }

    // ---- Searching ----
    /// <summary>Looks for places on any map: real spots in every room are tried, and only those a scripted player can finish are kept.</summary>
    public static List<Area> Search(string key, string env, int want, int seeds = 1, Action<string>? say = null, bool quick = false)
    {
        var o = new List<Area>(); if (key == "sixth" || !IsSiege(env)) return o; var e = EnvLibrary.Find(env)!;
        if (key.StartsWith("ear:")) { foreach (var x in e.Stands.AsParallel().AsOrdered().Select(s => (S: s, P: Heard(EarId(env, key[4..], s.Id), seeds))).ToList()) if (x.P == "") o.Add(OfStand(key, env, x.S.Id)); else say?.Invoke($"{key} at {x.S.Id}: {x.P}"); return o.Take(Math.Max(want, 8)).ToList(); }
        string drill = key[4..]; var nav = Nav.Of(env); var r = new Rng(Rng.Hash(env + drill, 3)); var at = e.Stands.Select(s => Vec3.Of(s.At)).ToList(); var by = Enumerable.Range(0, nav.P.Count).Where(i => nav.Walked(i)).GroupBy(i => nav.Room[i]).ToList(); foreach (var g in by) { var l = g.ToList(); r.Shuffle(l); int n = 0; foreach (int i in l) { var p = nav.P[i]; if (at.Any(q => (q - p).Length < 2)) continue; at.Add(p); if (++n >= 4) break; } }
        if (quick)
        {
            // Good enough at once instead of the best after a minute: spots in random order, a few rooms at a time, until there are enough.
            var all = at.SelectMany(p => Enumerable.Range(0, 8).Select(k => new[] { Math.Round(p.X, 1), Math.Round(p.Y, 1), Math.Round(p.Z, 1), Ang.Wrap(k * 45.0) })).ToList(); r.Shuffle(all);
            for (int i = 0; i < all.Count && o.Count < want; i += 32)
            {
                var used = o.Select(a => a.Room).ToHashSet(); var some = all.Skip(i).Take(32).Where(a => !used.Contains(At(key, env, "", a).Room)).AsParallel().AsOrdered().Select(a => { try { return (A: a, D: (DrillDef?)Make(env, drill, a)); } catch (FormatException) { return (A: a, D: null); } }).Where(x => x.D != null).GroupBy(x => At(key, env, "", x.A).Room).SelectMany(g => g.OrderByDescending(x => x.D!.Waves.Count).Take(2)).ToList();
                foreach (var x in some.AsParallel().AsOrdered().Select(x => (x.A, P: Played(x.D!, seeds))).ToList()) if (x.P == "" && o.Count < want && o.All(a => a.Room != At(key, env, "", x.A).Room)) o.Add(At(key, env, AimId(env, drill, x.A), x.A));
            }
            return o;
        }
        var c = at.SelectMany(p => Enumerable.Range(0, 8).Select(k => new[] { Math.Round(p.X, 1), Math.Round(p.Y, 1), Math.Round(p.Z, 1), Ang.Wrap(k * 45.0) })).AsParallel().AsOrdered().Select(a => { try { var d = Make(env, drill, a); int names = d.Waves.SelectMany(w => (w.Tag ?? "").Split(new[] { " and ", ", then ", ", " }, StringSplitOptions.None)).Distinct().Count(); return (A: a, D: (DrillDef?)d, S: Math.Min(names, 6) * 2.0 + Math.Min(d.Waves.Count, 9)); } catch (FormatException) { return (A: a, D: null, S: -1); } }).Where(x => x.D != null).OrderByDescending(x => x.S).ThenBy(x => string.Join(",", x.A), StringComparer.Ordinal).Take(200).ToList(); string why = "nothing fits";
        while (c.Count > 0 && o.Count < want)
        {
            // The next few candidates from rooms that are not used yet.
            var part = new List<(double[] A, DrillDef? D, double S)>(); var rooms = new HashSet<string>(o.Select(a => a.Room)); foreach (var x in c) { var q = At(key, env, "", x.A); if (!rooms.Contains(q.Room) && part.Count(p => At(key, env, "", p.A).Room == q.Room) < 2) { part.Add(x); if (part.Count >= 8) break; } } if (part.Count == 0) break; foreach (var x in part) c.Remove(x);
            foreach (var x in part.AsParallel().AsOrdered().Select(x => (x.A, P: Played(x.D!, seeds))).ToList()) if (x.P != "") why = x.P; else if (o.Count < want && o.All(a => a.Room != At(key, env, "", x.A).Room)) o.Add(At(key, env, AimId(env, drill, x.A), x.A));
        }
        if (o.Count == 0) say?.Invoke($"{key}: {why}"); return o;
    }
    /// <summary>Why a drill cannot be used, or nothing when a scripted player finishes it at every level.</summary>
    public static string Played(DrillDef d, int seeds) { var e = DrillCheck.Validate(new PackDoc { Id = "map." + d.Env, Name = d.Env!, Style = "s", Game = Game, Drills = { d } }); if (e.Count > 0) return e[0]; foreach (var l in Enum.GetValues<Level>()) for (int s = 1; s <= seeds; s++) try { if (ContentCheck.Play(d, l, (ulong)s * 7919, s == 1).Problems is { Count: > 0 } p) return $"{l}: {p[0]}"; } catch (Exception x) when (x is InvalidOperationException or ArgumentException or IndexOutOfRangeException or FormatException) { return "crashed: " + x.Message; } return ""; }
    public static string Heard(string id, int seeds) { if (AudioDrills.Find(id) == null) return "cannot be made here"; foreach (var v in new[] { "beginner", "advanced", "expert" }) for (int s = 1; s <= seeds; s++) if (DrillTool.Listen(AudioSpec.For(id, v, (ulong)s * 6151)).Problems is { Count: > 0 } p) return $"{v}: {p[0]}"; return ""; }
}
