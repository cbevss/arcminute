using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Arcminute.Core.Audio;

namespace Arcminute.Core.Sixth;

/// <summary>One finished run of Sixth Sense with every sound and answer in it.</summary>
public sealed class SixthRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12]; public string When { get; set; } = ""; public SixthSpec Spec { get; set; } = new(); public string Place { get; set; } = ""; public string Input { get; set; } = "mouse"; public string Profile { get; set; } = ""; public string Device { get; set; } = ""; public OutMode Mode { get; set; } public string Ears { get; set; } = "";
    public int Score { get; set; } public int Right { get; set; } public int Wrong { get; set; } public int Misses { get; set; } public int Late { get; set; } public int Voids { get; set; } public int Streak { get; set; } public double Times { get; set; } = 1; public double Lost { get; set; } public int Pauses { get; set; } /// <summary>False when the player stopped before the time was up.</summary>
    public bool Whole { get; set; } = true; public double Played { get; set; } public bool HasReplay { get; set; } public List<Call> Calls { get; set; } = new();
    /// <summary>Runs that can be compared: the same rules, level, time, movement, sound, place and way of aiming.</summary>
    [JsonIgnore] public string Like => Spec.Like + "|" + Input; /// <summary>A run that was paused or left early is kept, but it cannot be a best.</summary>
    [JsonIgnore] public bool Fair => Whole && Pauses == 0; [JsonIgnore] public DateTime Local => DateTime.TryParse(When, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : default; [JsonIgnore] public int Answers => Right + Wrong + Misses + Late; [JsonIgnore] public double Accuracy => Answers == 0 ? double.NaN : Right / (double)Answers;
    public static SixthRecord From(SixthSim s, string place, SoundConfig c, string device, string profile, string input) => new() { When = DateTime.UtcNow.ToString("o"), Spec = s.S.Copy(), Place = place, Input = input, Profile = profile, Device = device, Mode = c.Mode, Ears = c.Mode == OutMode.Hrtf ? c.Ears : "", Score = s.Score, Right = s.Right, Wrong = s.Wrong, Misses = s.Misses, Late = s.Late, Voids = s.Voids, Streak = s.Best, Times = s.Top, Lost = s.Lost, Pauses = s.Pauses, Whole = s.Finished, Played = Math.Round(Math.Max(0, s.S.Seconds - s.Left), 2), Calls = s.Calls.Where(k => k.End is not (SixthEnd.None or SixthEnd.Over)).ToList() };
}

/// <summary>The figures of the results page for a set of sounds.</summary>
public sealed class SixthStats
{
    public int N, Right, Wrong, Misses, Late; public double Accuracy = double.NaN, React = double.NaN, ReactMid = double.NaN, ReactBest = double.NaN, ReactWorst = double.NaN, Acquire = double.NaN, Confirm = double.NaN, Total = double.NaN, TotalMid = double.NaN, Precision = double.NaN, Points;
    public static SixthStats Of(IEnumerable<Call> calls)
    {
        var l = calls.Where(c => c.Counts).ToList(); var s = new SixthStats { N = l.Count, Right = l.Count(c => c.End == SixthEnd.Hit), Wrong = l.Count(c => c.End == SixthEnd.Wrong), Misses = l.Count(c => c.End == SixthEnd.Miss), Late = l.Count(c => c.End == SixthEnd.Late), Points = l.Sum(c => c.Points) }; if (l.Count == 0) return s; s.Accuracy = s.Right / (double)s.N;
        static double Avg(List<double> x) => x.Count == 0 ? double.NaN : x.Average(); var re = l.Where(c => c.React != null).Select(c => c.React!.Value).ToList(); s.React = Avg(re); if (re.Count > 0) { s.ReactMid = Num.Median(re); s.ReactBest = re.Min(); s.ReactWorst = re.Max(); } var h = l.Where(c => c.End == SixthEnd.Hit).ToList(); s.Acquire = Avg(h.Where(c => c.Acquire != null).Select(c => c.Acquire!.Value).ToList()); s.Confirm = Avg(h.Where(c => c.Confirm != null).Select(c => c.Confirm!.Value).ToList()); var t = h.Select(c => c.Total!.Value).ToList(); s.Total = Avg(t); if (t.Count > 0) s.TotalMid = Num.Median(t); s.Precision = h.Count == 0 ? double.NaN : 1 - h.Average(c => c.Off!.Value); return s;
    }
    public static readonly string[] Six = { "Front right", "Right", "Rear right", "Rear left", "Left", "Front left" }; /// <summary>Name of a target's direction from the start.</summary>
    public static string Side(int i, int n) => n == 6 ? Six[i] : char.ToUpper(Gen.Sector(SixthSpec.Angle(i, n))[0]) + Gen.Sector(SixthSpec.Angle(i, n))[1..] + (n > 8 ? $" {i + 1}" : "");
    public static readonly string[] SixSeen = { "Ahead", "Front right", "Rear right", "Behind", "Rear left", "Front left" };
    /// <summary>Which way a sound came from, counted from where the player looked when it began. The first one is straight ahead, because after a hit the other targets lie at even steps from the view.</summary>
    public static int Seen(Call c, int n) => (int)Math.Floor((Ang.Wrap(c.Az) + 360 + 180.0 / n) % 360 / (360.0 / n)) % n; public static string SeenName(int i, int n) => n == 6 ? SixSeen[i] : i == 0 ? "Ahead" : $"{Math.Round(360.0 * i / n):0}° round";
    public static readonly (string Name, double To)[] Turns = { ("Under 45°", 45), ("45° to 90°", 90), ("90° to 135°", 135), ("Over 135°", 181) }; public static int TurnOf(Call c) { int i = 0; while (i < Turns.Length - 1 && c.Turn >= Turns[i].To) i++; return i; }
    public static SixthStats[] By(IReadOnlyList<Call> l, int n, bool view) => Enumerable.Range(0, n).Select(i => Of(l.Where(c => (view ? Seen(c, n) : c.Target) == i))).ToArray();
    /// <summary>The direction that costs the most, when there are enough answers to say so.</summary>
    public static int Weakest(SixthStats[] by) { int at = -1; double low = 1e9; for (int i = 0; i < by.Length; i++) { var s = by[i]; if (s.N < 3) continue; double v = s.Points / s.N; if (v < low) { low = v; at = i; } } return by.Count(s => s.N >= 3) < 2 ? -1 : at; }
}

public sealed class SixthSettings
{
    /// <summary>What was chosen last, used when the page opens again.</summary>
    public string Level { get; set; } = "intermediate"; public double Seconds { get; set; } = 60; public string Move { get; set; } = "free"; public string Cue { get; set; } = "beep"; public string Sound { get; set; } = "tone.burst"; public bool Repeat { get; set; } public SixthSetup Own { get; set; } = new(); /// <summary>Where it takes place outside Siege: an environment and, when one was picked, the name of the area.</summary>
    public string Env { get; set; } = "ring"; public string Area { get; set; } = ""; public int ReplayKeep { get; set; } = 200;
}

/// <summary>Results and replays of Sixth Sense, kept in the audio folder with the same care as other results.</summary>
public sealed class SixthStore
{
    readonly Store st; static readonly UTF8Encoding U = new(false); public SixthSettings Settings; public readonly List<SixthRecord> History = new(); string P(string n) => Path.Combine(st.Root, "audio", n.Replace('/', Path.DirectorySeparatorChar)); static string Sum(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(U.GetBytes(s)))[..16]; static string Line(SixthRecord r) { var b = JsonSerializer.Serialize(r, Json.Data); return Sum(b) + " " + b + "\n"; }
    public static readonly string[] Docs = { "audio/sixth.json", "audio/sixth.jsonl" }, Dirs = { "audio/sixth" };
    public SixthStore(Store s)
    {
        st = s; Directory.CreateDirectory(P("sixth")); Settings = st.Load("audio/sixth.json", 1, () => new SixthSettings()); if (Settings.Own == null || Settings.Own.Problem() != null) Settings.Own = new(); Settings.ReplayKeep = Math.Clamp(Settings.ReplayKeep, 20, 5000); if (!double.IsFinite(Settings.Seconds) || Settings.Seconds is < 5 or > 1800) Settings.Seconds = 60; if (!SixthCue.Known(Settings.Cue ?? "")) Settings.Cue = "beep"; if (!SixthCue.Allowed(Settings.Sound ?? "")) Settings.Sound = "tone.burst"; if (Settings.Move is not ("free" or "still")) Settings.Move = "free"; if (Settings.Level != "custom" && SixthSetup.Of(Settings.Level ?? "") == null) Settings.Level = "intermediate"; if (EnvLibrary.Find(Settings.Env ?? "") == null) { Settings.Env = "ring"; Settings.Area = ""; }
        if (!File.Exists(P("sixth.jsonl"))) return; int bad = 0; foreach (var line in File.ReadLines(P("sixth.jsonl"), U)) { if (line.Length == 0) continue; try { if (line.Length < 18 || line[..16] != Sum(line[17..])) { bad++; continue; } History.Add(JsonSerializer.Deserialize<SixthRecord>(line[17..], Json.Data)!); } catch (JsonException) { bad++; } } if (bad > 0) { st.Warnings.Add($"{bad} damaged Sixth Sense result(s) were skipped."); Rewrite(); }
    }
    public void Save() => st.Save("audio/sixth.json", 1, Settings); void Rewrite() => Store.WriteAtomic(P("sixth.jsonl"), U.GetBytes(string.Concat(History.Select(Line))));
    public void Add(SixthRecord r, SixthReplay? replay) { if (replay != null) { replay.Id = r.Id; Store.WriteAtomic(P($"sixth/{r.Id}.asr"), replay.ToBytes()); r.HasReplay = true; } using (var f = new FileStream(P("sixth.jsonl"), FileMode.Append, FileAccess.Write)) { f.Write(U.GetBytes(Line(r))); f.Flush(true); } History.Add(r); if (replay != null) Trim(); }
    void Trim() { var files = new DirectoryInfo(P("sixth")).EnumerateFiles("*.asr").OrderBy(f => f.LastWriteTimeUtc).ToList(); int n = files.Count; if (n <= Settings.ReplayKeep) return; var best = History.Where(h => h.HasReplay && h.Fair).GroupBy(h => h.Like).Select(g => g.MaxBy(h => h.Score)!.Id).ToHashSet(); bool cut = false; foreach (var f in files) { if (n <= Settings.ReplayKeep) break; var id = Path.GetFileNameWithoutExtension(f.Name); if (best.Contains(id)) continue; f.Delete(); n--; foreach (var h in History) if (h.Id == id) h.HasReplay = false; cut = true; } if (cut) Rewrite(); }
    public SixthReplay Replay(string id) { var p = P($"sixth/{new string(id.Where(char.IsAsciiLetterOrDigit).Take(48).ToArray())}.asr"); if (!File.Exists(p)) throw new InvalidDataException("The replay for this run was removed to save space."); return SixthReplay.FromBytes(File.ReadAllBytes(p)); }
    /// <summary>The best earlier run that can be compared with this one.</summary>
    public SixthRecord? Best(string like, string but = "") => History.Where(h => h.Fair && h.Id != but && h.Like == like).MaxBy(h => h.Score);
}
