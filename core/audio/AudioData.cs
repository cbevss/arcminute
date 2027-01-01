using System.Text;
using System.Text.Json;

namespace Arcminute.Core.Audio;

/// <summary>One finished audio run with every answer in it.</summary>
public sealed class AudioRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12]; public string When { get; set; } = ""; public string Drill { get; set; } = ""; public int V { get; set; } = 1; public string Name { get; set; } = ""; public string Level { get; set; } = ""; public double D { get; set; } public double DEnd { get; set; } /// <summary>practice, benchmark, repeat or custom.</summary>
    public string Kind { get; set; } = "practice"; public string Set { get; set; } = ""; public int BenchV { get; set; } public bool Fresh { get; set; } = true; public string Answer { get; set; } = "aim"; public string Env { get; set; } = ""; public string Game { get; set; } = ""; public string Preset { get; set; } = ""; public string Profile { get; set; } = ""; public string Input { get; set; } = "mouse"; public string Device { get; set; } = ""; public Kit? Kit { get; set; } public OutMode Mode { get; set; } public string Ears { get; set; } = ""; public string Config { get; set; } = ""; /// <summary>Every sound setting the run was played with, so an old result still says how it was heard.</summary>
    public SoundConfig? Sound { get; set; } /// <summary>The score a player-made drill asks for.</summary>
    public double? Goal { get; set; }
    /// <summary>For a player-made drill: which form of it was played. Zero in runs from before 1.2.</summary>
    public int Print { get; set; } /// <summary>Played with another number of rounds than the drill normally has.</summary>
    public bool Odd { get; set; }
    public double Score { get; set; } public int Rounds { get; set; } public int Voids { get; set; } public double Seconds { get; set; } public bool Assisted { get; set; } public bool Adaptive { get; set; } public bool Tuned { get; set; } public ulong Seed { get; set; } public bool HasReplay { get; set; } public List<double> Scores { get; set; } = new(); public List<Obs> Obs { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public DateTime Local => DateTime.TryParse(When, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : default;
    /// <summary>The exercise this belongs to, whichever Siege map it was played on.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Root => Preset != "" ? Preset : Maps.SiegeDrills.Root(Drill);
    /// <summary>The listening drill behind it, such as blindturn, also when it was played on a Siege map.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Plain => Maps.SiegeDrills.Root(Drill) is var d && AudioGames.Preset(d) is { } p ? p.Drill : d;
    /// <summary>Runs that can be compared with each other: same drill and version, difficulty, way of answering, preset and presentation.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Like => $"{Kind}|{Drill}|{V}|{Level}|{Answer}|{Preset}|{Mode}|{Input}|{Adaptive}|{Tuned}|{BenchV}|{Assisted}" + (Kit == null ? "" : $"|{Kit.Gun}|{Kit.Sight}|{Guns.Parts(Kit.Barrel, Kit.Grip)}");
    /// <summary>Practice of one repeated sound and assisted runs say nothing fair about how well someone hears.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Counts => Kind is "practice" or "benchmark" && !Assisted;
    public static AudioRecord From(AudioSim s, double seconds, SoundConfig c, string device, string profile, string game, string input) { var q = s.S; return new() { When = DateTime.UtcNow.ToString("o"), Drill = q.Scene != null ? "custom:" + q.Scene.Id : q.Drill != "" ? q.Drill : q.Source?.Scene?.Id ?? "", V = q.V, Name = q.Source != null ? "Practise this sound: " + q.Source.Title : q.Title, Level = q.Level, D = q.D, DEnd = Math.Round(s.D, 3), Kind = q.Source != null ? "repeat" : q.Scene != null ? "custom" : q.Bench ? "benchmark" : "practice", BenchV = q.Bench ? AudioRating.Version : 0, Answer = q.Answer, Kit = q.Kit, Env = s.Cur.EnvId, Game = q.Preset != "" ? q.Preset.Split('/')[0] : game, Preset = q.Preset, Profile = profile, Input = input, Device = device, Mode = c.Mode, Ears = c.Mode == OutMode.Hrtf ? c.Ears : "", Config = c.Name, Sound = c.Copy(), Goal = q.Scene?.Pass, Print = q.Scene?.Print ?? 0, Odd = q.Odd, Score = s.Score, Rounds = s.Done, Voids = s.Voids, Seconds = Math.Round(seconds, 1), Assisted = q.Assisted, Adaptive = q.Adaptive && !q.Bench, Tuned = q.Tune != null && q.Preset == "" || q.Room != null && q.Preset == "", Seed = q.Seed, Scores = s.Rounds.Where(r => r.Valid).Select(r => r.Score).ToList(), Obs = s.Rounds.Where(r => r.Valid).SelectMany(r => r.Obs).ToList() }; }
}

/// <summary>What the calibration found on one output device.</summary>
public sealed class Calibration
{
    public string Device { get; set; } = ""; public string Name { get; set; } = ""; public string When { get; set; } = ""; public int SidesN { get; set; } public int SidesRight { get; set; } public bool Swapped { get; set; } /// <summary>Shares answered correctly, or nothing when that part was skipped.</summary>
    public double? Rear { get; set; } public double? Height { get; set; } public double? Distance { get; set; } public int RearN { get; set; } public int HeightN { get; set; } public int DistanceN { get; set; } public string Ears { get; set; } = ""; public List<EarTrial> Compare { get; set; } = new(); public double Volume { get; set; } = .5; public double ExtraMs { get; set; } public OutMode Mode { get; set; }
}
public static class CalWords
{
    /// <summary>What the left and right check found, never calling a failed check skipped.</summary>
    public static string Sides(Calibration c) => c.SidesN == 0 ? "Skipped" : c.SidesRight == c.SidesN ? c.Swapped ? "Right, with the channels reversed in Arcminute" : "Right" : c.SidesRight == 0 ? "The wrong way round" : $"{c.SidesRight} of {c.SidesN} right";
}
public sealed class EarTrial { public string Ears { get; set; } = ""; public double Az { get; set; } public double El { get; set; } public double Err { get; set; } public double? Like { get; set; } }
public sealed class Accepted { public string Id { get; set; } = ""; public string When { get; set; } = ""; public double Value { get; set; } public int N { get; set; } public string Unit { get; set; } = ""; public bool Lower { get; set; } = true; public string Title { get; set; } = ""; }

public sealed class TrainSettings
{
    public List<SoundConfig> Configs { get; set; } = new() { new() }; /// <summary>Benchmark layouts that have been started, as drill and seed. A layout counts only the first time it is started, finished or not.</summary>
    public List<string> Opened { get; set; } = new(); public string Config { get; set; } = "My headphones"; /// <summary>Which configuration to load when a device is in use.</summary>
    public Dictionary<string, string> ByDevice { get; set; } = new(); public Dictionary<string, Calibration> Calibrations { get; set; } = new(); public List<string> Stars { get; set; } = new(); public List<string> Learned { get; set; } = new(); public Dictionary<string, string> Dismissed { get; set; } = new(); public List<Accepted> Accepted { get; set; } = new(); public List<Routine> Routines { get; set; } = new(); public List<string> RoutineStars { get; set; } = new(); public bool Overlay { get; set; } public bool Assist { get; set; } public bool Adaptive { get; set; } = true; public Dictionary<string, string> LevelOf { get; set; } = new(); public Dictionary<string, AudioTune> Custom { get; set; } = new(); public string Answer { get; set; } = "aim"; public AudioSpec? Last { get; set; } public int ReplayKeep { get; set; } = 300;
    public SoundConfig Current { get { var c = Configs.FirstOrDefault(x => x.Name == Config) ?? Configs.FirstOrDefault(); if (c == null) Configs.Add(c = new()); return c; } }
}

/// <summary>Everything the audio section saves, in its own folder beside the rest of the player's data.</summary>
public sealed class AudioStore
{
    readonly Store st; static readonly UTF8Encoding U = new(false); public TrainSettings Settings; public readonly List<AudioRecord> History = new(); string P(string n) => Path.Combine(st.Root, "audio", n.Replace('/', Path.DirectorySeparatorChar)); static string Sum(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(U.GetBytes(s)))[..16];
    public static readonly string[] Docs = { "audio/settings.json", "audio/history.jsonl" }, Dirs = { "audio/replays", "audio/drills" };
    public AudioStore(Store s)
    {
        st = s; foreach (var d in new[] { "", "replays", "drills" }) Directory.CreateDirectory(P(d)); Settings = st.Load("audio/settings.json", 1, () => new TrainSettings()); foreach (var c in Settings.Configs) Clean(c); Settings.Routines.RemoveAll(r => Routine.Check(r).Count > 0); var path = P("history.jsonl"); if (!File.Exists(path)) return; int bad = 0; foreach (var line in File.ReadLines(path, U)) { if (line.Length < 18) { if (line.Length > 0) bad++; continue; } try { var body = line[17..]; if (line[..16] != Sum(body)) { bad++; continue; } History.Add(JsonSerializer.Deserialize<AudioRecord>(body, Json.Data)!); } catch (JsonException) { bad++; } } if (bad > 0) { st.Warnings.Add($"{bad} damaged audio history line(s) were skipped."); Rewrite(); }
    }
    /// <summary>Brings a configuration back into range, whatever was in the file.</summary>
    public static void Clean(SoundConfig c)
    {
        static double R(double v, double lo, double hi, double d) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : d; var n = new SoundConfig(); c.Master = R(c.Master, 0, 1, n.Master); c.Train = R(c.Train, 0, 2, 1); c.Steps = R(c.Steps, 0, 2, 1); c.Equip = R(c.Equip, 0, 2, 1); c.Env = R(c.Env, 0, 2, 1); c.Bed = R(c.Bed, 0, 2, 1); c.Feedback = R(c.Feedback, 0, 2, n.Feedback); c.Ui = R(c.Ui, 0, 2, n.Ui); c.Reverb = R(c.Reverb, 0, 2, 1); c.ExtraMs = R(c.ExtraMs, 0, 500, 0); c.Buffer = Math.Clamp(c.Buffer, 0, 4800); if (!Enum.IsDefined(c.Mode)) c.Mode = OutMode.Hrtf; if (!Hrtf.Profiles.Any(p => p.Id == c.Ears)) c.Ears = "medium"; if (c.Range is not ("full" or "reduced" or "night")) c.Range = "full"; if (c.Falloff is not ("standard" or "free" or "gentle")) c.Falloff = "standard"; if (c.Quality is not ("high" or "medium" or "low")) c.Quality = "high"; c.Name = string.IsNullOrWhiteSpace(c.Name) ? "My headphones" : c.Name.Length > 40 ? c.Name[..40] : c.Name; c.Device ??= "";
    }
    public void Save() => st.Save("audio/settings.json", 1, Settings); static string Line(AudioRecord r) { var b = JsonSerializer.Serialize(r, Json.Data); return Sum(b) + " " + b + "\n"; } void Rewrite() => Store.WriteAtomic(P("history.jsonl"), U.GetBytes(string.Concat(History.Select(Line))));
    static string Layout(string drill, ulong seed) => $"{drill}:{seed}"; public bool Started(AudioSpec s) => Settings.Opened.Contains(Layout(s.Drill, s.Seed));
    /// <summary>Marks a benchmark layout as started, on disk, before its first sound. False when it had been started before, so hearing the rounds and starting again cannot raise a rating.</summary>
    public bool Claim(AudioSpec s) { if (Started(s)) return false; Settings.Opened.Add(Layout(s.Drill, s.Seed)); if (Settings.Opened.Count > 3000) Settings.Opened.RemoveAt(0); Save(); return !History.Any(h => h.Kind == "benchmark" && h.Drill == s.Drill && h.Seed == s.Seed); }
    /// <summary>Saves a run. A benchmark only counts as fresh the first time its layout is played.</summary>
    public void Add(AudioRecord r, AudioReplay? replay) { if (r.Kind == "benchmark" && History.Any(h => h.Kind == "benchmark" && h.Drill == r.Drill && h.Seed == r.Seed)) r.Fresh = false; if (replay != null) { replay.Id = r.Id; Store.WriteAtomic(P($"replays/{r.Id}.aar"), replay.ToBytes()); r.HasReplay = true; } using (var f = new FileStream(P("history.jsonl"), FileMode.Append, FileAccess.Write)) { f.Write(U.GetBytes(Line(r))); f.Flush(true); } History.Add(r); if (replay != null) Trim(); }
    void Trim() { var files = new DirectoryInfo(P("replays")).EnumerateFiles("*.aar").OrderBy(f => f.LastWriteTimeUtc).ToList(); int n = files.Count; if (n <= Settings.ReplayKeep) return; var best = History.Where(h => h.HasReplay).GroupBy(h => h.Like).Select(g => g.MaxBy(h => h.Score)!.Id).ToHashSet(); bool cut = false; foreach (var f in files) { if (n <= Settings.ReplayKeep) break; var id = Path.GetFileNameWithoutExtension(f.Name); if (best.Contains(id)) continue; f.Delete(); n--; foreach (var h in History) if (h.Id == id) h.HasReplay = false; cut = true; } if (cut) Rewrite(); }
    public AudioReplay Replay(string id) { var p = P($"replays/{Safe(id)}.aar"); if (!File.Exists(p)) throw new InvalidDataException("The replay for this run was removed to save space."); return AudioReplay.FromBytes(File.ReadAllBytes(p)); } public void DropReplay(string id) { File.Delete(P($"replays/{Safe(id)}.aar")); foreach (var h in History) if (h.Id == id) h.HasReplay = false; Rewrite(); }
    public AudioRecord? Best(AudioRecord like, bool others = true) => History.Where(h => h.Like == like.Like && (!others || h.Id != like.Id)).MaxBy(h => h.Score); static string Safe(string id) => new(id.Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-').Take(48).ToArray());

    // ---- Player-made drills ----
    public const int MaxFile = 1_000_000; public static AudioScene ParseScene(string text) { if (text.Length > MaxFile) throw new InvalidDataException("This file is larger than 1 MB."); AudioScene s; try { s = Json.Parse<AudioScene>(text); } catch (Exception e) when (e is JsonException or NotSupportedException) { throw new InvalidDataException("This is not a valid audio drill. " + (e is JsonException j ? Json.Why(j) : "It is damaged."), e); } var err = AudioScene.Check(s); if (err.Count > 0) throw new InvalidDataException(string.Join("\n", err.Take(6))); return s; }
    public List<AudioScene> Scenes() { var l = new List<AudioScene>(); foreach (var f in Directory.EnumerateFiles(P("drills"), "*.json")) try { l.Add(ParseScene(File.ReadAllText(f, U))); } catch (InvalidDataException e) { var m = $"{Path.GetFileName(f)}: {e.Message}"; if (!st.Warnings.Contains(m)) st.Warnings.Add(m); } return l.OrderBy(s => s.Name).ToList(); }
    public void SaveScene(AudioScene s) { if (Safe(s.Id) == "") s.Id = "a" + Guid.NewGuid().ToString("N")[..10]; var e = AudioScene.Check(s); if (e.Count > 0) throw new InvalidDataException(e[0]); Store.WriteAtomic(P($"drills/{Safe(s.Id)}.json"), U.GetBytes(Json.Write(s, true))); } public void DeleteScene(string id) { foreach (var x in new[] { "", ".bak" }) File.Delete(P($"drills/{Safe(id)}.json{x}")); }
}
