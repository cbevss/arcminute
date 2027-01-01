using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Arcminute.Core;

public sealed class AppSettings
{
    public string ActiveProfile { get; set; } = ""; public bool SetupDone { get; set; }
    public VideoSettings Video { get; set; } = new(); public AudioSettings Audio { get; set; } = new(); public AccessSettings Access { get; set; } = new(); public CrosshairSettings Crosshair { get; set; } = new(); public InputSettings Input { get; set; } = new();
    public Dictionary<string, List<string>> Bindings { get; set; } = new(); public List<string> Stars { get; set; } = new(); public List<string> Queue { get; set; } = new(); public Dictionary<string, List<string>> Routines { get; set; } = new(); public List<string> Dismissed { get; set; } = new();
    public string Theme { get; set; } = "clean"; public int ReplayKeep { get; set; } = 200; public int ReplayMb { get; set; } = 500; public bool SaveReplays { get; set; } = true; public bool Streaks { get; set; } /// <summary>The gun and sight chosen for each drill, and the last gun chosen anywhere. Drills without a choice start with that.</summary>
    public Dictionary<string, GunPick> Picks { get; set; } = new(); public GunPick LastGun { get; set; } = new();
    public bool ShowTimer { get; set; } public bool HitMarks { get; set; } = true; public HudSettings Hud { get; set; } = new(); public SiegeSettings Siege { get; set; } = new();
}
/// <summary>Where Siege exercises are played: the wish kept for each exercise, the last map and the favourite one.</summary>
public sealed class SiegeSettings { public Dictionary<string, Maps.MapWant> Want { get; set; } = new(); public string Last { get; set; } = ""; public string Favourite { get; set; } = ""; /// <summary>Playlists visit another Siege map with every step.</summary>
    public bool Rotate { get; set; } = true; }
/// <summary>What the player chose on a start screen. Sights go by their id in the setup, so they follow its settings.</summary>
public sealed class GunPick { /// <summary>A gun, "own" for the drill's own, or empty when nothing was chosen.</summary>
    public string Gun { get; set; } = ""; public string Barrel { get; set; } = ""; public string Grip { get; set; } = ""; public string Sight { get; set; } = ""; }
public sealed class VideoSettings { public string Mode { get; set; } = "borderless"; public int Width { get; set; } public int Height { get; set; } public int Monitor { get; set; } = -1; public bool VSync { get; set; } public int FpsCap { get; set; } public double RenderScale { get; set; } = 1; public int Msaa { get; set; } = 2; public double UiScale { get; set; } = 1; public string Output { get; set; } = "native"; /// <summary>How maps look: competitive, balanced or immersive. Never changes shapes, hits, scores or sound.</summary>
    public string MapStyle { get; set; } = "balanced"; /// <summary>How much of the material colours shows, from plain grey at 0 to full at 1.</summary>
    public double MapTint { get; set; } = .35; public bool MapGrid { get; set; } /// <summary>A colour for all walls of a map, or nothing to keep that of the material.</summary>
    public string MapWall { get; set; } = ""; public string MapFloor { get; set; } = ""; }
public sealed class AudioSettings { public double Master { get; set; } = 0.8; public double Effects { get; set; } = 0.8; public double Hits { get; set; } = 0.9; public double Cues { get; set; } = 1; public double Ui { get; set; } = 0.5; public string HitSound { get; set; } = "tick"; }
public sealed class AccessSettings { public bool ReducedMotion { get; set; } public bool NoFlash { get; set; } public bool HighContrast { get; set; } public string Palette { get; set; } = "default"; public bool CueText { get; set; } = true; public bool Shapes { get; set; } = true; public bool LowDistraction { get; set; } public bool DimStatic { get; set; } }
/// <summary>The live score over a drill. Places are shares of the picture, from its top left corner.</summary>
public sealed class HudSettings
{
    public bool On { get; set; } = true; public double Size { get; set; } = 1; public double Alpha { get; set; } = 1; public bool Score { get; set; } = true; public bool Points { get; set; } = true; public bool Stats { get; set; } = true; public bool Round { get; set; } = true; public bool Feedback { get; set; } = true; public bool Symbols { get; set; }
    public double[] ScoreAt { get; set; } = { .5, .03 }; public double[] StatsAt { get; set; } = { .016, .035 }; public double[] RoundAt { get; set; } = { .984, .035 }; public double[] FeedbackAt { get; set; } = { .6, .42 };
    /// <summary>Puts anything a damaged file could hold back into range.</summary>
    public HudSettings Clean() { var d = new HudSettings(); double In(double v, double lo, double hi, double or) => double.IsFinite(v) ? Math.Clamp(v, lo, hi) : or; double[] At(double[]? v, double[] or) => v is { Length: 2 } && double.IsFinite(v[0]) && double.IsFinite(v[1]) ? new[] { Math.Clamp(v[0], 0, 1), Math.Clamp(v[1], 0, 1) } : or; Size = In(Size, .6, 1.8, 1); Alpha = In(Alpha, .2, 1, 1); ScoreAt = At(ScoreAt, d.ScoreAt); StatsAt = At(StatsAt, d.StatsAt); RoundAt = At(RoundAt, d.RoundAt); FeedbackAt = At(FeedbackAt, d.FeedbackAt); return this; }
}
public sealed class CrosshairSettings { public string Style { get; set; } = "cross"; public double Size { get; set; } = 6; public double Gap { get; set; } = 3; public double Thick { get; set; } = 2; public double Dot { get; set; } public double Outline { get; set; } = 1; public string Color { get; set; } = "#F4F0E6"; public double Alpha { get; set; } = 1; }
public sealed class InputSettings { public string Backend { get; set; } = "raw"; public bool AdsToggle { get; set; } public bool LeanToggle { get; set; } public bool CrouchToggle { get; set; } public bool PadEnabled { get; set; } = true; public double StickYaw { get; set; } = 220; public double StickPitch { get; set; } = 150; public double StickDead { get; set; } = 0.08; public double StickOuter { get; set; } = 0.98; public double StickCurve { get; set; } = 1.8; public bool StickInvertY { get; set; } }

public sealed class RunRecord
{
    /// <summary>The drill this belongs to, whichever Siege map it was played on.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Root => Maps.SiegeDrills.Root(Drill);
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12]; public string When { get; set; } = ""; public string Drill { get; set; } = ""; public int DrillV { get; set; } = 1; public string DrillName { get; set; } = ""; public string Pack { get; set; } = ""; public string Skill { get; set; } = ""; public Level Level { get; set; } public string Variant { get; set; } = "full"; public ulong Seed { get; set; } public string Profile { get; set; } = ""; public string Game { get; set; } = ""; public string Input { get; set; } = "mouse"; public string Sight { get; set; } = ""; public double Gain { get; set; } public double Cm360 { get; set; }
    public double Seconds { get; set; } public RunSummary Summary { get; set; } = new(); public bool HasReplay { get; set; } public bool Daily { get; set; } public string? Session { get; set; } public string? Player { get; set; } public bool Tuned { get; set; } public string? Challenge { get; set; }
    /// <summary>Runs are only compared when every part of this key matches.</summary>
    public string LikeKey => $"{Drill}|{DrillV}|{Level}|{Variant}|{Input}|{Sight}|{Tuned}" + (Gun == "" ? "" : $"|{Gun}|{Parts}");
    /// <summary>The gun and sight the player chose for this run, or nothing for the drill's own.</summary>
    public Kit? Kit { get; set; } public string Gun => Kit?.Gun ?? ""; public string Parts => Kit == null ? "" : Guns.Parts(Kit.Barrel, Kit.Grip);
}

/// <summary>
/// Local storage. Every document is written to a temporary file, flushed, then swapped in, and the previous good copy is kept
/// as .bak. Each document carries its schema version and a checksum. Nothing here touches the network. Only core/friends does, and only after the player opens or joins a room.
/// </summary>
public sealed class Store
{
    public readonly string Root; public readonly List<string> Warnings = new(); static readonly Encoding U = new UTF8Encoding(false);
    public Store(string root) { Root = root; foreach (var d in new[] { "", "replays", "runs", "sessions", "packs", "backups", "exports" }) Directory.CreateDirectory(Path.Combine(root, d)); Settings = Load("settings.json", 2, () => new AppSettings()); Profiles = Load("profiles.json", 1, () => new List<PlayerProfile>()); History = LoadHistory(); Notes = Load("notes.json", 1, () => new Dictionary<string, string>()); }
    public AppSettings Settings; public List<PlayerProfile> Profiles; public List<RunRecord> History; public Dictionary<string, string> Notes;
    string P(string n) => Path.Combine(Root, n);

    /// <summary>Steps from one schema version to the next, applied in order when an older file is opened.</summary>
    static readonly Dictionary<(string, int), Action<JsonObject>> migrations = new()
    {
        // Version 1 stored one volume and the crosshair as a flat list of fields.
        [("settings.json", 1)] = o => { if (o["volume"] is JsonValue v) { o["audio"] = new JsonObject { ["master"] = v.GetValue<double>() }; o.Remove("volume"); } if (o["crosshairSize"] is JsonValue c) { o["crosshair"] = new JsonObject { ["size"] = c.GetValue<double>() }; o.Remove("crosshairSize"); } },
    };
    public static void WriteAtomic(string path, byte[] data)
    {
        string tmp = path + ".tmp"; using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.WriteThrough)) { f.Write(data); f.Flush(true); } // A virus scanner can hold a file for a moment right after it was written.
        for (int n = 0; ; n++) try { if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", true); else File.Move(tmp, path); return; } catch (Exception e) when (n < 8 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(5 << n); }
    }
    static string Sum(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(U.GetBytes(s)))[..16];
    public void Save<T>(string name, int version, T value) { var body = JsonSerializer.Serialize(value, Json.Data); WriteAtomic(P(name), U.GetBytes($"{{\"schema\":{version},\"sum\":\"{Sum(body)}\",\"data\":{body}}}")); }
    public T Load<T>(string name, int version, Func<T> fresh)
    {
        foreach (var path in new[] { P(name), P(name) + ".bak" }) { if (!File.Exists(path)) continue; try { var v = Read<T>(name, version, File.ReadAllText(path, U)); if (path.EndsWith(".bak")) Warnings.Add($"{name} was damaged, so the previous copy was restored."); return v; } catch (Exception e) when (e is JsonException or InvalidDataException or IOException or FormatException or InvalidOperationException) { Warnings.Add($"{Path.GetFileName(path)} could not be read: {e.Message}"); try { File.Copy(path, path + ".damaged", true); } catch (IOException) { } } } return fresh();
    }
    static T Read<T>(string name, int version, string text)
    {
        int i = text.IndexOf("\"data\":", StringComparison.Ordinal); if (i < 0 || !text.EndsWith('}')) throw new InvalidDataException("the file is incomplete"); var head = JsonNode.Parse(text[..i].TrimEnd(',', ' ') + "}")!.AsObject(); var body = text[(i + 7)..^1]; int v = head["schema"]!.GetValue<int>(); if (head["sum"]?.GetValue<string>() != Sum(body)) throw new InvalidDataException("the checksum does not match"); if (v > version) throw new InvalidDataException("it was saved by a newer version");
        if (v < version) { var o = JsonNode.Parse(body)!; for (; v < version; v++) if (migrations.TryGetValue((name, v), out var m)) m(o.AsObject()); body = o.ToJsonString(); } return JsonSerializer.Deserialize<T>(body, Json.Data) ?? throw new InvalidDataException("the file is empty");
    }
    public void SaveSettings() => Save("settings.json", 2, Settings); public void SaveProfiles() => Save("profiles.json", 1, Profiles); public void SaveNotes() => Save("notes.json", 1, Notes);
    public PlayerProfile? Active => Profiles.FirstOrDefault(p => p.Id == Settings.ActiveProfile) ?? Profiles.FirstOrDefault();

    // History is one checksummed JSON line per run, so a power cut can only lose the line being written.
    List<RunRecord> LoadHistory()
    {
        var l = new List<RunRecord>(); var path = P("history.jsonl"); if (!File.Exists(path)) return l; int bad = 0; foreach (var line in File.ReadLines(path, U)) { if (line.Length < 18) { if (line.Length > 0) bad++; continue; } try { var body = line[17..]; if (line[..16] != Sum(body)) { bad++; continue; } l.Add(JsonSerializer.Deserialize<RunRecord>(body, Json.Data)!); } catch (JsonException) { bad++; } } if (bad > 0) { Warnings.Add($"{bad} damaged history line(s) were skipped."); RewriteHistory(l); } return l;
    }
    static string Line(RunRecord r) { var b = JsonSerializer.Serialize(r, Json.Data); return Sum(b) + " " + b + "\n"; }
    void RewriteHistory(List<RunRecord> l) => WriteAtomic(P("history.jsonl"), U.GetBytes(string.Concat(l.Select(Line))));
    public void AddRun(RunRecord r, List<OppResult> opps, Replay? replay)
    {
        WriteAtomic(P($"runs/{r.Id}.json.gz"), Pack(JsonSerializer.SerializeToUtf8Bytes(opps, Json.Data))); if (replay != null) { WriteAtomic(P($"replays/{r.Id}.amr"), replay.ToBytes()); r.HasReplay = true; }
        using (var f = new FileStream(P("history.jsonl"), FileMode.Append, FileAccess.Write)) { f.Write(U.GetBytes(Line(r))); f.Flush(true); } History.Add(r); if (replay != null) Trim();
    }
    static byte[] Pack(byte[] d) { using var m = new MemoryStream(); using (var z = new GZipStream(m, CompressionLevel.Fastest, true)) z.Write(d); return m.ToArray(); }
    public List<OppResult> Opps(string id) { try { using var z = new GZipStream(File.OpenRead(P($"runs/{id}.json.gz")), CompressionMode.Decompress); return JsonSerializer.Deserialize<List<OppResult>>(z, Json.Data) ?? new(); } catch (Exception e) when (e is IOException or JsonException or InvalidDataException) { return new(); } }
    public Replay LoadReplay(string id) { var p = P($"replays/{id}.amr"); if (!File.Exists(p)) throw new InvalidDataException("The replay for this run was removed to save space."); return Replay.FromBytes(File.ReadAllBytes(p)); }
    public void DeleteReplay(string id) { var p = P($"replays/{id}.amr"); if (File.Exists(p)) File.Delete(p); var r = History.FirstOrDefault(x => x.Id == id); if (r != null) { r.HasReplay = false; RewriteHistory(History); } }
    public long ReplayBytes => new DirectoryInfo(P("replays")).EnumerateFiles("*.amr").Sum(f => f.Length);
    /// <summary>Deletes the oldest replays past the limits. Personal bests are kept for ghosts.</summary>
    public int Trim()
    {
        var best = History.Where(h => h.HasReplay).GroupBy(h => h.LikeKey).Select(g => g.MaxBy(h => h.Summary.Score)!.Id).ToHashSet(); var files = new DirectoryInfo(P("replays")).EnumerateFiles("*.amr").OrderBy(f => f.LastWriteTimeUtc).ToList(); long size = files.Sum(f => f.Length); int n = files.Count, cut = 0; foreach (var f in files) { if (n <= Settings.ReplayKeep && size <= (long)Settings.ReplayMb << 20) break; var id = Path.GetFileNameWithoutExtension(f.Name); if (best.Contains(id)) continue; size -= f.Length; n--; f.Delete(); foreach (var h in History) if (h.Id == id) h.HasReplay = false; cut++; } if (cut > 0) RewriteHistory(History); foreach (var b in new DirectoryInfo(P("replays")).EnumerateFiles("*.bak")) b.Delete(); return cut;
    }
    // Test sessions
    public void SaveSession(TestSession s) => Save($"sessions/{s.Id}.json", 1, s);
    public List<TestSession> Sessions() { var l = new List<TestSession>(); foreach (var f in Directory.EnumerateFiles(P("sessions"), "*.json")) { var s = Load<TestSession?>("sessions/" + Path.GetFileName(f), 1, () => null); if (s != null) l.Add(s); } return l.OrderByDescending(s => s.Started, StringComparer.Ordinal).ToList(); }
    public void DeleteSession(string id) { foreach (var e in new[] { "", ".bak" }) File.Delete(P($"sessions/{id}.json{e}")); }

    // User packs
    public static PackDoc ParsePack(string text) => ParsePack(text, null);
    /// <summary>Drills of the player's packs whose map is not installed. They stay in their file and are only left out of the lists.</summary>
    readonly Dictionary<string, List<DrillDef>> away = new(); public int Away => away.Sum(a => a.Value.Count);
    static PackDoc ParsePack(string text, List<DrillDef>? gone)
    {
        if (text.Length > 4_000_000) throw new InvalidDataException("This pack is larger than 4 MB."); PackDoc p; try { p = Json.Parse<PackDoc>(text); } catch (JsonException e) { throw new InvalidDataException("This is not a valid drill pack. " + Json.Why(e).Split(" Path:")[0], e); } if (gone != null && p.Drills != null) { gone.AddRange(p.Drills.Where(d => d?.Env is { } e && Audio.EnvLibrary.Find(e) == null)); if (gone.Count > 0) p.Drills.RemoveAll(gone.Contains); if (p.Drills.Count == 0 && gone.Count > 0) return p; } var err = DrillCheck.Validate(p); if (err.Count > 0) throw new InvalidDataException(string.Join("\n", err.Take(6))); return p;
    }
    static string Safe(string id) => new(id.Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-').Take(48).ToArray());
    public void SavePack(PackDoc p) { var e = DrillCheck.Validate(p); if (e.Count > 0) throw new InvalidDataException(e[0]); if (Catalogue.Packs.Any(b => b.Id == p.Id) || p.Drills.Any(d => Catalogue.Find(d.Id) != null)) throw new InvalidDataException("This pack uses an id that belongs to a built-in pack."); if (away.TryGetValue(p.Id, out var gone)) { p = Json.Clone(p); p.Drills.AddRange(gone.Where(g => p.Drills.All(d => d.Id != g.Id))); if (p.Drills.Count > DrillCheck.MaxDrills) throw new InvalidDataException($"This pack is full. {gone.Count} of its drills are on maps that are not installed."); } WriteAtomic(P($"packs/{Safe(p.Id)}.json"), U.GetBytes(Json.Write(p, true))); }
    public List<PackDoc> UserPacks() { away.Clear(); var l = new List<PackDoc>(); foreach (var f in Directory.EnumerateFiles(P("packs"), "*.json")) try { var gone = new List<DrillDef>(); var p = ParsePack(File.ReadAllText(f, U), gone); if (gone.Count > 0) away[p.Id] = gone; if (p.Drills.Count > 0 || gone.Count == 0) l.Add(p); } catch (InvalidDataException e) { Warnings.Add($"{Path.GetFileName(f)}: {e.Message}"); } return l; }
    public void DeletePack(string id) { away.Remove(id); foreach (var e in new[] { "", ".bak" }) File.Delete(P($"packs/{Safe(id)}.json{e}")); }

    // Backup, restore, export, delete
    static readonly string[] docs = { "settings.json", "profiles.json", "history.jsonl", "notes.json", "audio/settings.json", "audio/history.jsonl", "learn/state.json", "learn/log.jsonl", "audio/sixth.json", "audio/sixth.jsonl" }, kept = { "sessions", "packs", "runs", "audio/drills", "learn/strategies", "learn/updates", "maps", "friends" }; static IEnumerable<string> Files(string d) => Directory.Exists(d) ? Directory.EnumerateFiles(d) : Array.Empty<string>();
    static readonly string[] Replays = { "replays", "audio/replays", "audio/sixth" };
    public string Backup(string? to = null, bool replays = false)
    {
        to ??= P($"backups/{DateTime.Now:yyyyMMdd-HHmmss-fff}.zip"); string tmp = to + ".tmp"; using (var z = ZipFile.Open(tmp, File.Exists(tmp) ? ZipArchiveMode.Update : ZipArchiveMode.Create)) { foreach (var d in docs) if (File.Exists(P(d))) z.CreateEntryFromFile(P(d), d); foreach (var dir in replays ? kept.Concat(Replays) : kept) foreach (var f in Files(P(dir)).Where(f => !f.EndsWith(".bak") && !f.EndsWith(".tmp") && !f.EndsWith(".damaged"))) z.CreateEntryFromFile(f, dir + "/" + Path.GetFileName(f)); } File.Move(tmp, to, true); foreach (var old in new DirectoryInfo(P("backups")).EnumerateFiles("*.zip").OrderByDescending(f => f.Name).Skip(8)) old.Delete(); return to;
    }
    /// <summary>Replaces local data with a backup. The current data is backed up first. Returns a store opened on the restored files.</summary>
    public Store Restore(string zip)
    {
        using (var z = ZipFile.OpenRead(zip)) { if (!z.Entries.Any(e => e.FullName is "settings.json" or "profiles.json")) throw new InvalidDataException("This is not a backup made by " + Brand.Name + "."); long total = 0; foreach (var e in z.Entries) { total += e.Length; string dir = Path.GetDirectoryName(e.FullName)?.Replace('\\', '/') ?? ""; if (total > 4L << 30 || e.FullName.Contains("..") || e.Name.Length == 0 || !(docs.Contains(e.FullName) || kept.Contains(dir) || Replays.Contains(dir))) throw new InvalidDataException("This backup contains unexpected files."); } Backup(); foreach (var e in z.Entries) { Directory.CreateDirectory(Path.GetDirectoryName(P(e.FullName))!); using var s = e.Open(); using var m = new MemoryStream(); s.CopyTo(m); WriteAtomic(P(e.FullName), m.ToArray()); } } return new Store(Root);
    }
    public string ExportCsv(string path)
    {
        var c = CultureInfo.InvariantCulture; string N(double v) => double.IsFinite(v) ? v.ToString("0.####", c) : ""; string Q(string s) => s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 || s.Length > 0 && s[0] is '=' or '+' or '-' or '@' ? "\"" + (s.Length > 0 && s[0] is '=' or '+' or '-' or '@' ? "'" : "") + s.Replace("\"", "\"\"") + "\"" : s; var b = new StringBuilder("when,drill,name,skill,level,variant,input,sight,gun,attachments,deg_per_count,cm_per_360,score,trials,hit_rate,first_shot,first_hit_s,on_target,error_radii,reacquire_s,misses,timeouts,no_shoot_hits,note\n"); foreach (var h in History) { var s = h.Summary; b.AppendJoin(',', h.When, Q(h.Drill), Q(h.DrillName), h.Skill, h.Level, Q(h.Variant), h.Input, Q(h.Sight), Q(h.Gun), Q(h.Parts), h.Gain.ToString("R", c), N(h.Cm360), N(s.Score), s.Trials, N(s.HitRate), N(s.FirstShot), N(s.FirstHit), N(s.OnTarget), N(s.ErrRadii), N(s.Reacquire), s.Misses, s.Timeouts, s.NoShootHits, Q(Notes.GetValueOrDefault(h.Id, ""))).Append('\n'); } WriteAtomic(path, U.GetBytes(b.ToString())); return path;
    }
    public string ExportJson(string path) { WriteAtomic(path, JsonSerializer.SerializeToUtf8Bytes(new { app = Brand.Name, version = Brand.Version, exported = DateTime.UtcNow.ToString("o"), profiles = Profiles, runs = History, tests = Sessions(), notes = Notes, audio = new Audio.AudioStore(this).History, sixth = new Sixth.SixthStore(this).History, learning = new Learn.Shelf(this).Log }, new JsonSerializerOptions(Json.Data) { WriteIndented = true })); return path; }
    /// <summary>Removes only files this program creates, then recreates an empty store.</summary>
    public Store DeleteAll() { foreach (var d in docs) foreach (var e in new[] { "", ".bak", ".tmp", ".damaged", ".bak.damaged" }) if (File.Exists(P(d + e))) File.Delete(P(d + e)); foreach (var d in new[] { "replays", "runs", "sessions", "packs", "backups", "exports", "audio", "learn", "maps", "friends" }) if (Directory.Exists(P(d))) Directory.Delete(P(d), true); return new Store(Root); }
}

/// <summary>A challenge one player can send another as a single file. Results inside are always labelled unverified.</summary>
public sealed class ChallengeFile
{
    public string Schema { get; set; } = "arcminute.challenge/1"; public string Title { get; set; } = ""; public string Drill { get; set; } = ""; public int DrillV { get; set; } = 1; public string DrillName { get; set; } = ""; public DrillDef? Custom { get; set; } public Level Level { get; set; } = Level.Standard; public ulong Seed { get; set; } public string Variant { get; set; } = "full"; public Kit? Kit { get; set; } public string From { get; set; } = ""; public double? Score { get; set; } public string? Ghost { get; set; } public string Rules { get; set; } = "Same drill, same layout, one attempt counts.";
    public RunSpec Spec() => new() { Drill = Drill, DrillV = DrillV, Level = Level, Seed = Seed, Variant = Variant, Custom = Custom, Kit = Kit };
    public static ChallengeFile Parse(string text)
    {
        if (text.Length > 24_000_000) throw new InvalidDataException("This challenge file is too large."); ChallengeFile c; try { c = Json.Parse<ChallengeFile>(text); } catch (JsonException e) { throw new InvalidDataException("This is not a valid challenge file.", e); } if (c.Schema != "arcminute.challenge/1") throw new InvalidDataException("This challenge was made by a different version."); if (c.Title.Length > 80 || c.From.Length > 40 || c.Rules.Length > 300 || c.DrillName.Length > 60) throw new InvalidDataException("A text field in this challenge is too long."); if (c.Variant is not ("full" or "short")) throw new InvalidDataException("Unknown variant."); if (c.Score is double s && (!double.IsFinite(s) || s is < 0 or > 1000)) throw new InvalidDataException("The score in this challenge is not possible.");
        if (c.Custom != null) { var e = DrillCheck.Validate(c.Custom); if (e.Count > 0) throw new InvalidDataException(e[0]); if (Catalogue.Find(c.Custom.Id) != null) throw new InvalidDataException("This challenge replaces a built-in drill, which is not allowed."); } else { var f = Catalogue.Find(c.Drill) ?? throw new InvalidDataException("The drill for this challenge is not installed."); if (f.Drill.V != c.DrillV) throw new InvalidDataException("This challenge uses a different version of the drill."); } if (c.Kit != null && Guns.Problem(c.Kit, c.Spec().Def) is { } bad) throw new InvalidDataException(bad); if (c.Ghost != null) { var r = c.GhostReplay()!; if (r.Spec.Seed != c.Seed || r.Spec.Drill != c.Drill || r.Spec.Level != c.Level) throw new InvalidDataException("The ghost does not belong to this challenge."); } return c;
    }
    public Replay? GhostReplay() { if (Ghost == null) return null; try { return Replay.FromBytes(Convert.FromBase64String(Ghost)); } catch (FormatException e) { throw new InvalidDataException("The ghost in this challenge is damaged.", e); } }
}

public static class Daily
{
    /// <summary>Everyone with the same version gets the same drill and layout on a given date.</summary>
    public static (DrillDef Drill, ulong Seed) For(DateOnly day) { var l = Catalogue.Packs.Where(p => p.Id != "shared").SelectMany(p => p.Drills).OrderBy(d => d.Id, StringComparer.Ordinal).ToList(); ulong h = Rng.Hash("daily", (ulong)day.DayNumber); return (l[(int)(h % (ulong)l.Count)], Rng.Hash(h, 2)); }
    public static int Streak(IEnumerable<RunRecord> h, DateOnly today) { var d = h.Select(r => DateTime.TryParse(r.When, null, DateTimeStyles.AdjustToUniversal, out var t) ? DateOnly.FromDateTime(t.ToLocalTime()) : default).ToHashSet(); int n = 0; var c = d.Contains(today) ? today : today.AddDays(-1); while (d.Contains(c)) { n++; c = c.AddDays(-1); } return n; }
}
public sealed record PlaylistItem(string Drill, Level Level, string Variant, string Why);
public static class Playlists
{
    /// <summary>Seconds a person usually needs for a run, including the time between opportunities and an introduction.</summary>
    public static double Seconds(DrillDef d, string variant, Level l = Level.Standard) => Scenario.Build(d, l, 1, variant).EstimatedSeconds + 8;
    public static List<PlaylistItem> Build(PackDoc p, int minutes, bool rests, IReadOnlyList<RunRecord> hist, IReadOnlyCollection<string> stars, ulong seed)
    {
        double budget = minutes * 60, used = 0; var r = new Rng(seed); double Avg(DrillDef d) { var h = hist.Where(x => x.Root == d.Id).TakeLast(6).ToList(); return h.Count == 0 ? 500 : h.Average(x => x.Summary.Score); } var weak = p.Drills.OrderBy(Avg).ToList(); var fav = p.Drills.FirstOrDefault(d => stars.Contains(d.Id)); var o = new List<PlaylistItem>(); int i = 0; var rest = p.Drills.ToList(); r.Shuffle(rest);
        bool Put(DrillDef d, string v, string why) { double s = Seconds(d, v); if (used + s > budget * 1.04) return false; used += s; o.Add(new(d.Id, Level.Standard, v, why)); if (rests && o.Count % 3 == 0) used += 20; return true; } Put(rest[0], "short", "Warm-up"); while (i < 60) { var d = i % 4 is 0 or 1 ? weak[(i / 2) % Math.Min(3, weak.Count)] : i % 4 == 2 ? rest[(i / 4 + 1) % rest.Count] : fav ?? rest[(i / 4 + 2) % rest.Count]; string why = i % 4 is 0 or 1 ? (hist.Any(h => h.Root == d.Id) ? "One of your weaker drills" : "Not played yet") : i % 4 == 2 ? "Maintenance" : fav != null ? "Favourite" : "Variety"; if (!Put(d, "full", why) && !Put(d, "short", why)) break; i++; } return o;
    }
}
