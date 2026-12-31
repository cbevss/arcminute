using System.Collections.Concurrent;

namespace Arcminute.Core.Audio;

/// <summary>A drill set up for one game: other rooms, movement, sounds, timing and scoring. Data only.</summary>
public sealed class AudioPreset
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string About { get; set; } = ""; public string Drill { get; set; } = ""; public string Env { get; set; } = ""; public string Level { get; set; } = "intermediate"; public List<string> Focus { get; set; } = new(); public AudioTune Tune { get; set; } = new(); public EnvTweak? Room { get; set; } public int Trials { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string Game { get; set; } = ""; [System.Text.Json.Serialization.JsonIgnore] public string Full => Game + "/" + Id;
    public AudioSpec Spec(ulong seed, string? level = null) { var s = AudioSpec.For(Drill, level ?? Level, seed); s.Env = Env; s.Room = Room == null ? null : Json.Clone(Room); s.Tune = Json.Clone(Tune); s.Preset = Full; if (Trials > 0) s.Trials = Trials; return s; }
}
public sealed class AudioGame { public string Schema { get; set; } = ""; public string Game { get; set; } = ""; public string About { get; set; } = ""; public List<AudioPreset> Presets { get; set; } = new(); }
public static class AudioGames
{
    static readonly Lazy<List<AudioGame>> all = new(() => { var l = Catalogue.Load<AudioGame>("audio-games/"); foreach (var g in l) foreach (var p in g.Presets) p.Game = g.Game; var o = Catalogue.GameOrder.ToList(); return l.OrderBy(g => o.IndexOf(g.Game)).ToList(); });
    public static IReadOnlyList<AudioGame> All => all.Value; public static AudioGame? Find(string id) => all.Value.Find(g => g.Game == id); public static AudioPreset? Preset(string full) { int i = full.IndexOf('/'); return i < 0 ? null : Find(full[..i])?.Presets.Find(p => p.Id == full[(i + 1)..]); }
    public static List<string> Check(AudioGame g)
    {
        var e = new List<string>(); if (g.Schema != "arcminute.audio-game/1") e.Add(g.Game + ": wrong format"); if (!Catalogue.Packs.Any(p => p.Id == g.Game)) e.Add($"unknown game '{g.Game}'"); foreach (var p in g.Presets) { string w = g.Game + "/" + p.Id + ": "; if (AudioDrills.Find(p.Drill) is not { } k) { e.Add(w + "unknown drill"); continue; } if (EnvLibrary.Find(p.Env) == null) e.Add(w + "unknown environment"); if (!AudioDrills.Levels.Any(l => l.Id == p.Level)) e.Add(w + "unknown level"); foreach (var x in AudioTune.Check(p.Tune)) e.Add(w + x); foreach (var x in p.Focus) if (!AudioDrills.Skills.Any(s => s.Id == x)) e.Add(w + $"unknown skill '{x}'"); foreach (var x in p.Tune.Set.Keys) if (!k.Num.ContainsKey(x) && !(x is "distract" or "repeats" or "speed" or "size" or "elev" or "moving" or "length" || x == "rear" && k.Rear || x == "lean" || x == "approach" && k.Id == "follow")) e.Add(w + $"'{x}' does nothing in {k.Name}"); if (p.Name.Length is 0 or > 40 || p.About.Length is 0 or > 160) e.Add(w + "name or text length"); }
        if (g.Presets.Select(p => p.Id).Distinct().Count() != g.Presets.Count) e.Add(g.Game + ": two presets share an id"); return e;
    }
}

/// <summary>One step of a routine: an audio drill, an aim drill or a rest.</summary>
public sealed class RoutineItem { public string Kind { get; set; } = "audio"; public string Drill { get; set; } = ""; public string Level { get; set; } = "auto"; public string Preset { get; set; } = ""; public bool Bench { get; set; } public int Rounds { get; set; } public string Variant { get; set; } = "short"; public int Rest { get; set; } public AudioTune? Tune { get; set; } public string Why { get; set; } = ""; }
public sealed class Routine
{
    public const string Format = "arcminute.routine/1"; public string Schema { get; set; } = Format; public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string About { get; set; } = ""; public List<RoutineItem> Items { get; set; } = new(); /// <summary>Player-made drills the routine uses, carried along when it is shared.</summary>
    public List<AudioScene> Scenes { get; set; } = new();
    public static List<string> Check(Routine r)
    {
        var e = new List<string>(); if (r.Schema != Format) { e.Add("This routine was made by a different version."); return e; } if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 60 || r.About.Length > 300 || r.Id.Length > 48) e.Add("The name or text is missing or too long."); if (r.Items.Count is 0 or > 60) e.Add("A routine needs between 1 and 60 steps."); if (r.Scenes.Count > 20) e.Add("Too many drills are attached."); foreach (var s in r.Scenes) e.AddRange(AudioScene.Check(s));
        foreach (var i in r.Items) { if (i.Kind is not ("audio" or "aim" or "rest")) e.Add($"unknown step '{i.Kind}'"); if (i.Drill.Length > 80 || i.Why.Length > 120 || i.Preset.Length > 80) e.Add("a text is too long"); if (i.Kind == "rest" && i.Rest is < 5 or > 300) e.Add("a rest must be 5 to 300 seconds"); if (i.Rounds is < 0 or > 60) e.Add("a step can have up to 60 rounds"); if (i.Variant is not ("short" or "full")) e.Add($"unknown length '{i.Variant}'"); if (i.Level != "auto" && !AudioDrills.Levels.Any(l => l.Id == i.Level)) e.Add($"unknown difficulty '{i.Level}'"); if (i.Kind == "audio" && i.Preset != "" && AudioGames.Preset(i.Preset) == null) e.Add($"the preset '{i.Preset}' is not installed"); else if (i.Kind == "audio" && i.Preset == "" && !i.Drill.StartsWith("custom:") && AudioDrills.Find(i.Drill) == null) e.Add($"the audio drill '{i.Drill}' is not installed"); if (i.Tune != null) e.AddRange(AudioTune.Check(i.Tune)); } return e;
    }
    public static Routine Parse(string text) { if (text.Length > 4_000_000) throw new InvalidDataException("This file is larger than 4 MB."); Routine r; try { r = Json.Parse<Routine>(text); } catch (System.Text.Json.JsonException e) { throw new InvalidDataException("This is not a valid routine. " + Json.Why(e).Split(" Path:")[0], e); } var err = Check(r); if (err.Count > 0) throw new InvalidDataException(string.Join("\n", err.Take(6))); return r; }
    public Routine Copy(string? name = null) { var c = Json.Clone(this); c.Id = "r" + Guid.NewGuid().ToString("N")[..10]; if (name != null) c.Name = name; return c; }
}

public static class Routines
{
    /// <summary>Seconds between two steps: the last result, loading and the countdown.</summary>
    public const double Between = 8; static readonly ConcurrentDictionary<string, double> cache = new();
    /// <summary>How long a run usually takes: its real rounds, normal answering time, the look back after each round and the short wait before the next.</summary>
    public static double Seconds(AudioSpec s)
    {
        string key = Key(s); if (s.Scene == null && cache.TryGetValue(key, out var v)) return v; int n = s.Trials > 0 ? s.Trials : s.Scene?.Rounds ?? s.Def!.Trials; double sum = 0; int m = Math.Min(n, 10); for (int i = 0; i < m; i++) sum += Round(Gen.Make(s, i, s.D, null), !s.Bench); v = sum / m * n; if (s.Scene == null) cache[key] = v; return v;
    }
    static string Key(AudioSpec s) => $"{s.Drill}|{s.D}|{s.Mode}|{s.Preset}|{s.Trials}|{s.Env}|{s.Scene?.Id}|{(s.Tune == null ? "" : Json.Write(s.Tune))}";
    /// <summary>The same when it was worked out before. Working it out can take seconds inside a large building, so pages ask for this first.</summary>
    public static double? Known(AudioSpec s) => s.Scene == null && cache.TryGetValue(Key(s), out var v) ? v : null;
    static double Round(Trial t, bool look)
    {
        double at = 0; foreach (var a in t.Asks) { double from = Math.Max(a.Open, at); at = a.K switch { AskKind.Track => from + a.Window, AskKind.React => a.Right < 0 ? from + a.Window : from + .35, AskKind.Shoot => Math.Max(from, (t.Pop?.At ?? from) + Math.Min(.9, t.Pop?.Stay ?? .9)), AskKind.Metres => from + Math.Min(a.Window, 2.6), _ => from + Math.Min(a.Window, Math.Max(1.6, (t.SoundEnd - from) * .58)) }; } var k = t.Asks[0].K; return t.Lead + at + (look ? k == AskKind.React ? .7 : k == AskKind.Track ? 4 : 3.2 : 0) + .35;
    }
    /// <summary>The run a step stands for, or nothing when it is an aim drill, a rest or a drill that is missing.</summary>
    public static AudioSpec? Spec(RoutineItem i, ulong seed, Func<string, string>? level = null, Func<string, AudioScene?>? scene = null)
    {
        if (i.Kind != "audio") return null; if (i.Preset != "") { var p = AudioGames.Preset(i.Preset); if (p == null) return null; var q = p.Spec(seed, i.Level == "auto" ? null : i.Level); if (i.Rounds > 0) q.Trials = i.Rounds; return q; } if (i.Drill.StartsWith("custom:")) { var c = scene?.Invoke(i.Drill[7..]); return c == null ? null : new() { Scene = c, Level = "custom", D = .5, Seed = seed, Trials = i.Rounds, Mode = "practice" }; } if (AudioDrills.Find(i.Drill) == null) return null; if (i.Bench) return AudioSpec.Benchmark(i.Drill, seed); var lv = i.Level == "auto" ? level?.Invoke(i.Drill) ?? "beginner" : i.Level; if (lv == "custom") lv = "intermediate"; var s = AudioSpec.For(i.Drill, lv, seed); s.Tune = i.Tune; if (i.Rounds > 0) s.Trials = i.Rounds; return s;
    }
    public static double Seconds(RoutineItem i, Func<string, string>? level = null, Func<string, AudioScene?>? scene = null, Func<string, DrillDef?>? aim = null) { if (i.Kind == "rest") return i.Rest; if (i.Kind == "aim") { var d = aim?.Invoke(i.Drill) ?? Catalogue.Find(i.Drill)?.Drill; return d == null ? 0 : cache.GetOrAdd($"aim|{d.Id}|{i.Variant}|{AimLevel(i.Level)}|{d.V}", _ => Playlists.Seconds(d, i.Variant, AimLevel(i.Level))); } return Spec(i, 1, level, scene) is { } s ? Seconds(s) : 0; }
    public static Level AimLevel(string l) => l switch { "beginner" => Core.Level.Beginner, "advanced" or "expert" => Core.Level.Advanced, _ => Core.Level.Standard };
    /// <summary>The whole routine with everything between its steps.</summary>
    public static double Seconds(Routine r, Func<string, string>? level = null, Func<string, AudioScene?>? scene = null, Func<string, DrillDef?>? aim = null) => r.Items.Sum(i => Seconds(i, level, scene, aim)) + Math.Max(0, r.Items.Count(i => i.Kind != "rest") - 1) * Between + 3;

    static RoutineItem A(string d, int rounds = 0, string level = "auto", string why = "") => new() { Drill = d, Rounds = rounds, Level = level, Why = why }; static RoutineItem P(string full, int rounds = 0, string why = "") => new() { Preset = full, Drill = AudioGames.Preset(full)!.Drill, Rounds = rounds, Why = why }; static RoutineItem Aim(string d, string v = "full") => new() { Kind = "aim", Drill = d, Variant = v }; static RoutineItem Rest(int s) => new() { Kind = "rest", Rest = s };
    static readonly Lazy<List<(string Id, string Name, string About, Lazy<Routine> Made)>> plans = new(Build); static readonly Lazy<List<Routine>> made = new(() => plans.Value.AsParallel().AsOrdered().Select(p => p.Made.Value).ToList()); /// <summary>Their names alone, without working out how many rounds each step needs.</summary>
    public static IEnumerable<(string Id, string Name, string About)> Titles => plans.Value.Select(p => (p.Id, p.Name, p.About)); public static Routine? Find(string id) => plans.Value.Where(p => p.Id == id).Select(p => p.Made.Value).FirstOrDefault(); /// <summary>Routines that come with the program. Lengths in their names are targets. The time shown is always worked out from the steps.</summary>
    public static IReadOnlyList<Routine> Ready => made.Value;
    /// <summary>Changes the number of rounds until the routine lasts as long as its name says.</summary>
    static Routine Fit(string id, string name, string about, double minutes, params RoutineItem[] items)
    {
        var r = new Routine { Id = id, Name = name, About = about, Items = items.ToList() }; foreach (var i in r.Items) if (i.Kind == "audio" && i.Rounds == 0) i.Rounds = Spec(i, 1)!.Trials; double want = minutes * 60; for (int k = 0; k < 200; k++)
        {
            double now = Seconds(r); var l = r.Items.Where(i => i.Kind == "audio").Select(i => (I: i, One: Seconds(i) / i.Rounds)).ToList(); var best = l.Select(x => (x.I, Up: Math.Abs(now + x.One - want), Down: x.I.Rounds > Least(x.I) ? Math.Abs(now - x.One - want) : 1e9, Full: x.I.Rounds / (double)Spec(new() { Drill = x.I.Drill, Preset = x.I.Preset }, 1)!.Trials)).ToList(); double err = Math.Abs(now - want); if (now < want) { var u = best.Where(x => x.Up < err && x.I.Rounds < 60).OrderBy(x => x.Full).FirstOrDefault(); if (u.I == null) break; u.I.Rounds++; } else { var d = best.Where(x => x.Down < err).OrderByDescending(x => x.Full).FirstOrDefault(); if (d.I == null) break; d.I.Rounds--; }
        } return r;
    }
    static int Least(RoutineItem i) => i.Drill is "follow" or "routes" ? 1 : 3;
    static (string, string, string, Lazy<Routine>) F(string id, string name, string about, double minutes, params RoutineItem[] items) => (id, name, about, new(() => Fit(id, name, about, minutes, items)));
    static List<(string Id, string Name, string About, Lazy<Routine> Made)> Build() => new()
    {
        F("warm3", "3-minute audio warm-up", "Two quick drills to wake up your ears.", 3, A("blindturn"), A("tone")), F("warm5", "5-minute audio warm-up", "Direction, a moving source and reactions.", 5, A("blindturn"), A("follow"), A("tone")), F("train10", "10-minute audio training", "A balanced set: rooms, direction, height and tracking.", 10, A("blindturn"), A("partition"), A("whichfloor"), A("follow")), F("train15", "15-minute audio training", "The basics plus distance and picking sounds out.", 15, A("blindturn"), A("partition"), A("whichfloor"), A("nearfar"), A("signal"), A("follow")), F("train20", "20-minute audio training", "Eight drills with a short rest in the middle.", 20, A("tone"), A("blindturn"), A("partition"), A("whichfloor"), Rest(30), A("signal"), A("follow"), A("exit"), A("sight")),
        F("adv30", "30-minute advanced training", "Every hard skill at Advanced, with two rests.", 30, A("blindturn", 0, "advanced"), A("partition", 0, "advanced"), A("blocked", 0, "advanced"), Rest(40), A("whichfloor", 0, "advanced"), A("follow", 0, "advanced"), A("routes", 0, "advanced"), A("signal", 0, "advanced"), Rest(40), A("exit", 0, "advanced"), A("sight", 0, "advanced"), A("echo", 0, "advanced")),
        ("assess", "Full audio assessment", "All twelve benchmarks at their fixed settings. This is what fills your Audio Skill Rating.", new(() => new() { Id = "assess", Name = "Full audio assessment", About = "All twelve benchmarks at their fixed settings. This is what fills your Audio Skill Rating.", Items = AudioDrills.All.SelectMany((d, i) => i is 4 or 8 ? new[] { Rest(30), new RoutineItem { Drill = d.Id, Bench = true } } : new[] { new RoutineItem { Drill = d.Id, Bench = true } }).ToList() })),
        F("direction", "Directional awareness", "All about where a sound comes from.", 10, A("blindturn"), A("partition"), A("sight")), F("vertical", "Vertical awareness", "Floors, stairs and sounds from above.", 8, A("whichfloor"), P("overwatch2/high"), P("marvelrivals/flyer")), F("reaction", "Reaction time", "Short sets with rests, so you stay fresh.", 7, A("tone"), Rest(20), A("sight"), Rest(20), A("tone")), F("footsteps", "Footstep recognition", "Which steps are these, and where are they?", 12, P("cs2/surface"), A("partition"), P("overwatch2/who"), A("routes")), F("distance", "Distance recognition", "Indoors first, then out to a hundred metres.", 9, A("nearfar"), P("r6siege/nearfar"), P("apex/fight")), F("tracking", "Sound tracking", "Keep your crosshair on what you hear.", 9, A("follow"), P("r6siege/approach"), A("routes")), F("multi", "Multi-source awareness", "Hold on to one sound while others play.", 11, A("signal"), A("routes"), A("echo")),
        F("siege", "Rainbow Six Siege audio", "Floors, drywall, doorways and gadgets.", 14, P("r6siege/above_below"), P("r6siege/crouch"), P("r6siege/doors"), P("r6siege/gadget"), P("r6siege/approach"), P("r6siege/opening")), F("tactical", "Tactical shooters", "Clear steps, tight angles and short reads.", 14, P("valorant/lane"), P("cs2/surface"), P("cs2/site"), P("valorant/angle"), P("cs2/runwalk")), F("royale", "Battle royale", "Far shots, stairs, and one squad among several.", 14, P("pubg/range"), P("warzone/room"), P("apex/third"), P("fortnite/floors"), P("warzone/far")), F("fast", "Fast-paced shooters", "Little time, a lot of movement.", 12, P("bo7/spin"), P("titanfall2/wallrun"), P("doometernal/horde"), P("bo7/chain"), P("quakechampions/levels")),
        ("siegemix", "Siege warm-up: aim and audio", "Small corrections, head height, floors, following steps and holding a doorway. About two minutes each.", new(() => new() { Id = "siegemix", Name = "Siege warm-up: aim and audio", About = "Small corrections, head height, floors, following steps and holding a doorway. About two minutes each.", Items = { Aim("shared.fine_marks"), Aim("r6siege.slit_hold"), P("r6siege/above_below"), P("r6siege/approach"), P("r6siege/doors") } })),
    };
    /// <summary>A routine from the coach's advice, or from what has been played least when there is none yet.</summary>
    public static Routine Personal(IReadOnlyList<AudioRecord> h, double minutes, Func<string, string>? level = null, Advice? only = null)
    {
        var adv = only != null ? new List<Advice> { only } : AudioCoach.Find(h).Take(3).ToList(); var items = new List<RoutineItem>(); foreach (var a in adv) foreach (var (d, share, tune) in a.Plan) { if (items.Any(i => i.Drill == d)) continue; items.Add(new() { Drill = d, Tune = tune, Why = a.Title }); if (items.Count >= 6) break; }
        if (items.Count == 0) foreach (var d in AudioDrills.All.OrderBy(d => h.Where(r => r.Drill == d.Id).Sum(r => r.Rounds)).Take(4)) items.Add(new() { Drill = d.Id, Why = h.Any(r => r.Drill == d.Id) ? "Played least" : "Not played yet" });
        foreach (var i in items) i.Level = level?.Invoke(i.Drill) is { } l && l != "custom" ? l : "beginner"; while (items.Count > 1 && items.Sum(i => Seconds(i) / Math.Max(1, Spec(i, 1)!.Trials) * Least(i)) + items.Count * Between > minutes * 60) items.RemoveAt(items.Count - 1); return Fit("personal", only != null ? "Routine: " + only.Title.ToLowerInvariant() : "Personalised training", adv.Count > 0 ? "Built from your own results: " + string.Join(", ", adv.Select(a => a.Title.ToLowerInvariant())) + "." : "There are not enough results for advice yet, so this covers what you have played least.", minutes, items.ToArray());
    }
}
