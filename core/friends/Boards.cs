using System.Globalization;
using System.Text;
using System.Text.Json;
using Arcminute.Core.Audio;
using Arcminute.Core.Sixth;

namespace Arcminute.Core.Friends;

/// <summary>
/// Which leaderboard a score belongs to. Scores only share a board when the drill, its version, the level, the length or way of answering and the input type are the same.
/// Kind is aim, ear, sixth or quiz. Id is a drill, a game preset such as cs2/dust, the environment of a Sixth Sense run, or the address of a set of questions.
/// </summary>
public sealed record BoardKey(string Kind, string Id, int V, string Level, string Way, string Input)
{
    public override string ToString() => string.Join('~', Kind, Id, V.ToString(CultureInfo.InvariantCulture), Level, Way, Input);
    /// <summary>The highest score a board can hold. In Sixth Sense a new sound comes at most once a second, so the time sets the limit.</summary>
    public double Top => Kind == "aim" ? 1000 : Kind == "sixth" ? Seconds * SixthScoring.Current.Most : 100;
    static bool Word(string s, int n) => s.Length <= n && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or ':' or '/' or ' ' or '@');
    public static BoardKey? Parse(string? s)
    {
        var p = s?.Split('~'); if (p is not { Length: 6 } || s!.Length > 200 || !p.All(x => Word(x, 100)) || p[1] == "" || !int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out int v)) return null;
        bool ok = p[0] switch { "aim" => Enum.TryParse<Level>(p[3], out var l) && Enum.IsDefined(l) && l.ToString() == p[3] && AimWay(p[4]), "ear" => p[4].Split(' ') is [("aim" or "choice"), ("fixed" or "adaptive" or "benchmark")] || p[4].Split(' ') is [("aim" or "choice"), ("fixed" or "adaptive"), var g] && Guns.Find(g) != null, "quiz" => p[3] == "" && p[4].Length <= 12, "sixth" => SixthSetup.Of(p[3]) != null && SixthWay(p[4]), _ => false };
        return ok && (p[0] == "quiz" ? p[5] == "" : p[5] is "mouse" or "pad") ? new(p[0], p[1], v, p[3], p[4], p[5]) : null;
    }
    /// <summary>Full or short, then the gun when it is not the drill's own. Another gun is another task, so it has its own leaderboard.</summary>
    static bool AimWay(string w) => w.Split(' ') is ["full" or "short"] || w.Split(' ') is ["full" or "short", var g] && Guns.Find(g) != null;
    public static string WayOf(string variant, string gun) => gun == "" ? variant : $"{variant} {gun}"; public string Variant => Way.Split(' ')[0]; public string Gun => Way.Split(' ') is var w && Kind == "aim" && w.Length > 1 ? w[1] : Kind == "ear" && w.Length > 2 ? w[2] : Kind == "sixth" && w.Length > 4 ? w[4] : "";
    /// <summary>Seconds, movement, sound, whether it repeats, then the gun when one was chosen.</summary>
    static bool SixthWay(string w) { var p = w.Split(' '); return p.Length is 4 or 5 && int.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out int s) && s is >= 5 and <= 1800 && p[1] is "free" or "still" && (p[2].StartsWith("custom:") ? SixthCue.Allowed(p[2][7..]) : p[2] != "custom" && SixthCue.Known(p[2])) && p[3] is "once" or "repeat" && (p.Length == 4 || Guns.Find(p[4]) != null); }
    public int Seconds => Kind == "sixth" && int.TryParse(Way.Split(' ')[0], out int s) ? s : 0;
    /// <summary>The board of a Sixth Sense run. Custom rules, practice for one direction and odd lengths have none.</summary>
    public static BoardKey? Of(SixthSpec s, string input) => s.Kind != "standard" || s.Seconds % 1 != 0 ? null : new("sixth", s.Env, s.V, s.Level, $"{s.Seconds:0} {s.Move} {s.Cue}{(s.Cue == "custom" ? ":" + s.Sound : "")} {(s.Repeat ? "repeat" : "once")}{(s.Kit is { Gun: { Length: > 0 } g } ? " " + g : "")}", input); public static BoardKey? Of(SixthRecord r) => r.Fair && r.Answers > 0 ? Of(r.Spec, r.Input) : null;
    public static BoardKey Aim(string drill, int v, Level level, string variant, string input) => new("aim", drill, v, level.ToString(), variant, input);
    public static BoardKey Quiz(string link, string way = "") => new("quiz", link, 1, "", way, "");
    /// <summary>The board of a finished aim run, or nothing when its settings were changed, because such runs cannot be compared.</summary>
    public static BoardKey? Of(RunRecord r) => r.Tuned || r.Summary.Trials == 0 ? null : Aim(r.Drill, r.DrillV, r.Level, WayOf(r.Variant, r.Gun), r.Input);
    public static BoardKey? Of(RunSpec s, string input) => s.Tune != null || s.Source != null ? null : Aim(s.Drill, s.DrillV, s.Level, WayOf(s.Variant, s.Kit?.Gun ?? ""), input);
    public static string EarWay(string answer, bool bench, bool adaptive, string gun = "") => $"{(answer == "aim" ? "aim" : "choice")} {(bench ? "benchmark" : adaptive ? "adaptive" : "fixed")}{(gun == "" || bench ? "" : " " + gun)}";
    public static BoardKey? Of(PlayItem i, string input) => i.Aim != null ? Of(i.Aim, input) : i.Ear != null ? Of(i.Ear, input) : i.Six != null ? Of(i.Six, input) : Quiz(i.Quiz, Friends(i.N)); /// <summary>Questions played against friends have another number and a time limit, so they have boards of their own.</summary>
    public static string Friends(int n) => $"friends {n}";
    /// <summary>The board of a finished audio run. Runs with the helper ring, changed settings, another number of rounds or a benchmark layout heard before have none.</summary>
    public static BoardKey? Of(AudioRecord r) => r.Assisted || r.Tuned || r.Odd || r.Rounds == 0 || r.Kind is not ("practice" or "benchmark" or "custom") || r.Kind == "benchmark" && !r.Fresh ? null : new("ear", r.Preset != "" && !r.Drill.StartsWith("map.") ? r.Preset : r.Drill, r.Kind == "custom" ? Math.Max(1, r.Print) : r.V, r.Level, EarWay(r.Answer, r.Kind == "benchmark", r.Adaptive, r.Kit?.Gun ?? ""), r.Input);
    public static BoardKey? Of(AudioSpec s, string input) => s.Assisted || s.Odd || s.Source != null || s.Preset == "" && (s.Tune != null || s.Room != null) ? null : new("ear", s.Preset != "" && !s.Drill.StartsWith("map.") ? s.Preset : s.Scene != null ? "custom:" + s.Scene.Id : s.Drill, s.Scene?.Print ?? s.V, s.Level, EarWay(s.Answer, s.Bench, s.Adaptive, s.Kit?.Gun ?? ""), input);
}

/// <summary>How far a score is known to be real. A replayed score was worked out again from the player's recorded input.</summary>
public enum Seen { No, ByHost, Here }

/// <summary>A score of somebody else, as saved on this computer.</summary>
public sealed class BoardEntry
{
    public string Board { get; set; } = ""; public string Who { get; set; } = ""; public string Name { get; set; } = ""; public double Score { get; set; } public string When { get; set; } = ""; public string Sight { get; set; } = ""; public Seen Seen { get; set; } /// <summary>The drill's name, for player-made drills that are not installed here.</summary>
    public string Title { get; set; } = "";
    /// <summary>Why this entry cannot be used, or nothing. Text is cleaned on the way.</summary>
    public string? Check()
    {
        if (BoardKey.Parse(Board) is not { } k) return "It names a leaderboard that does not exist."; if (!FriendStore.IsWho(Who)) return "It does not say whose score it is."; if (!double.IsFinite(Score) || Score < 0 || Score > k.Top) return "It holds a score that is not possible."; if (!DateTime.TryParse(When, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) || t.ToUniversalTime() > DateTime.UtcNow.AddDays(1.5) || t.Year < 2020) return "It holds a date that is not possible.";
        When = t.ToUniversalTime().ToString("o"); Name = FriendStore.CleanName(Name); Sight = FriendStore.Clean(Sight, 24); Title = FriendStore.Clean(Title, 60); if (!Enum.IsDefined(Seen)) Seen = Seen.No; return null;
    }
}
/// <summary>One line of a leaderboard as shown.</summary>
public sealed record BoardRow(string Name, bool Mine, string Who, double Score, string When, string Sight, Seen Seen, string Run);
/// <summary>One finished set of questions by this player.</summary>
public sealed class QuizScore { public string Board { get; set; } = ""; public string Title { get; set; } = ""; public double Score { get; set; } public int N { get; set; } public string When { get; set; } = ""; }

public sealed class Me
{
    /// <summary>A number from a random key that tells this player's scores from those of others. It says nothing about the person or the computer.</summary>
    public string Who { get; set; } = ""; /// <summary>The private key behind that number. It never leaves this computer, except in backups the player makes.</summary>
    public string Key { get; set; } = ""; public string Name { get; set; } = ""; /// <summary>Whether friends in the same room get this player's best scores.</summary>
    public bool Share { get; set; } = true; public int Port { get; set; } = 47615; /// <summary>An address the player typed for friends outside the home network.</summary>
    public string Address { get; set; } = ""; public bool Router { get; set; } /// <summary>Whether the scores of the others show while playing.</summary>
    public bool Live { get; set; } = true;
}
public sealed class MatchLine { public string Name { get; set; } = ""; public bool Mine { get; set; } public int Team { get; set; } public double Total { get; set; } public int Place { get; set; } }
public sealed class MatchRecord { public string When { get; set; } = ""; public string Mode { get; set; } = ""; public List<string> Items { get; set; } = new(); public string Outcome { get; set; } = ""; public List<MatchLine> Lines { get; set; } = new(); }

/// <summary>A file with scores for friends who are not connected. Replays inside let the other side work the scores out again.</summary>
public sealed class ScoreFile
{
    public const string Current = "arcminute.scores/1"; public const int Max = 18_000_000; public string Schema { get; set; } = Current; public string Who { get; set; } = ""; public string Name { get; set; } = ""; public List<BoardEntry> Scores { get; set; } = new(); /// <summary>Replays by leaderboard.</summary>
    public Dictionary<string, string> Replays { get; set; } = new(); /// <summary>How many scores were worked out again.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int Checked;
    public static ScoreFile Parse(string text)
    {
        if (text.Length > Max) throw new InvalidDataException("This score file is too large."); ScoreFile f; try { f = Json.Parse<ScoreFile>(text); } catch (JsonException e) { throw new InvalidDataException("This is not a valid score file. " + Json.Why(e), e); }
        if (f.Schema != Current) throw new InvalidDataException("This is not a score file, or it was made by a different version."); if (!FriendStore.IsWho(f.Who) || f.Scores.Count > FriendStore.MaxEach || f.Scores.DistinctBy(s => s.Board).Count() != f.Scores.Count) throw new InvalidDataException("This score file is not valid."); f.Name = FriendStore.CleanName(f.Name); foreach (var s in f.Scores) { s.Who = f.Who; s.Name = f.Name; s.Seen = Seen.No; if (s.Check() is { } why) throw new InvalidDataException("This score file is not valid. " + why); } return f;
    }
    public byte[]? Replay(string board) { if (!Replays.TryGetValue(board, out var s)) return null; try { return Convert.FromBase64String(s); } catch (FormatException) { return null; } }
}

/// <summary>Everything about friends that is saved: who this player is, scores of others, question results and past matches. All of it stays in the data folder.</summary>
public sealed class FriendStore
{
    public const int MaxEach = 6000, MaxAll = 60_000; readonly Store st; public Me Me; public List<BoardEntry> Scores; public List<QuizScore> Quiz; public List<MatchRecord> Matches; Dictionary<(string, string), BoardEntry> by = new();
    public FriendStore(Store s)
    {
        st = s; Directory.CreateDirectory(Path.Combine(s.Root, "friends")); Me = s.Load("friends/me.json", 1, () => new Me()); if (Ident.Who(Me.Key) is not { } who) { Me.Key = Ident.New(); Me.Who = Ident.Who(Me.Key)!; SaveMe(); } else Me.Who = who; Me.Name = Me.Name == "" ? "" : CleanName(Me.Name); if (Me.Port is < 1024 or > 65535) Me.Port = new Me().Port;
        Scores = s.Load("friends/scores.json", 1, () => new List<BoardEntry>()); Scores.RemoveAll(e => e.Check() != null || e.Who == Me.Who); foreach (var e in Scores) by[(e.Who, e.Board)] = e; Quiz = s.Load("friends/quiz.json", 1, () => new List<QuizScore>()); Matches = s.Load("friends/matches.json", 1, () => new List<MatchRecord>());
    }
    public static bool IsWho(string? s) => s is { Length: 32 } && s.All(char.IsAsciiHexDigitLower);
    /// <summary>One line of plain text: no control, formatting or direction characters.</summary>
    public static string Clean(string? s, int max) { var b = new StringBuilder(); foreach (var r in (s ?? "").Normalize().EnumerateRunes()) { if (Rune.GetUnicodeCategory(r) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.Surrogate) continue; if (b.Length + r.Utf16SequenceLength > max) break; b.Append(r.ToString()); } return b.ToString().Trim(); }
    public static string CleanName(string? s) => Clean(s, 24) is { Length: > 0 } n ? n : "Player";
    public void SaveMe() => st.Save("friends/me.json", 1, Me); void SaveScores() => st.Save("friends/scores.json", 1, Scores);
    public void AddQuiz(BoardKey k, string title, double score, int n) { Quiz.Add(new() { Board = k.ToString(), Title = Clean(title, 80), Score = Math.Round(score, 1), N = n, When = DateTime.UtcNow.ToString("o") }); if (Quiz.Count > 5000) Quiz.RemoveRange(0, Quiz.Count - 5000); st.Save("friends/quiz.json", 1, Quiz); }
    public void AddMatch(MatchRecord m) { Matches.Add(m); if (Matches.Count > 200) Matches.RemoveAt(0); st.Save("friends/matches.json", 1, Matches); }

    /// <summary>Takes in scores of others and keeps the best of each player on each board. Anything damaged, or claiming to be this player, is left out. Returns how many were new or better.</summary>
    public int Take(IEnumerable<BoardEntry> l)
    {
        int n = 0; var each = Scores.GroupBy(e => e.Who).ToDictionary(g => g.Key, g => g.Count()); foreach (var e in l)
        {
            if (e.Check() != null || e.Who == Me.Who) continue; if (by.TryGetValue((e.Who, e.Board), out var old)) { old.Name = e.Name; if (e.Score > old.Score) { old.Score = e.Score; old.When = e.When; old.Sight = e.Sight; old.Seen = e.Seen; old.Title = e.Title; n++; } else if (e.Score == old.Score && e.Seen > old.Seen) { old.Seen = e.Seen; n++; } continue; }
            int have = each.GetValueOrDefault(e.Who); if (have >= MaxEach || Scores.Count >= MaxAll && !MakeRoom(each)) continue; each[e.Who] = each.GetValueOrDefault(e.Who) + 1; Scores.Add(e); by[(e.Who, e.Board)] = e; n++;
        }
        if (n > 0) SaveScores(); return n;
    }
    /// <summary>When the store is full, the oldest scores that nobody checked make room for new ones.</summary>
    bool MakeRoom(Dictionary<string, int> each) { var old = Scores.Where(e => e.Seen == Seen.No).OrderBy(e => e.When, StringComparer.Ordinal).Take(2000).ToHashSet(); foreach (var e in old) { by.Remove((e.Who, e.Board)); each[e.Who] = each.GetValueOrDefault(e.Who) - 1; } return Scores.RemoveAll(old.Contains) > 0; }
    public void Forget(string who) { Scores.RemoveAll(e => e.Who == who); by = Scores.ToDictionary(e => (e.Who, e.Board)); SaveScores(); }
    public List<(string Who, string Name, int N)> People() => Scores.GroupBy(e => e.Who).Select(g => (g.Key, g.MaxBy(e => e.When, StringComparer.Ordinal)!.Name, g.Count())).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Every run of this player that counts on a board, best first. Runs somebody else played on this computer carry that name.</summary>
    public IEnumerable<BoardRow> Own(BoardKey k, IEnumerable<RunRecord> aim, IEnumerable<AudioRecord> ear, IEnumerable<SixthRecord>? six = null)
    {
        string mine = MyName; var l = k.Kind switch { "aim" => aim.Where(r => r.Drill == k.Id && k.Equals(BoardKey.Of(r))).Select(r => new BoardRow(r.Player is { Length: > 0 } p ? p : mine, r.Player is not { Length: > 0 }, "", r.Summary.Score, r.When, r.Sight, Seen.No, r.Id)), "ear" => ear.Where(r => (r.Drill == k.Id || r.Preset == k.Id) && k.Equals(BoardKey.Of(r))).Select(r => new BoardRow(mine, true, "", r.Score, r.When, "", Seen.No, r.Id)), "sixth" => (six ?? Array.Empty<SixthRecord>()).Where(r => r.Spec.Env == k.Id && k.Equals(BoardKey.Of(r))).Select(r => new BoardRow(mine, true, "", r.Score, r.When, r.Spec.Kit?.Sight ?? "", Seen.No, r.Id)), _ => Quiz.Where(q => q.Board == k.ToString()).Select(q => new BoardRow(mine, true, "", q.Score, q.When, "", Seen.No, "")) }; return l.OrderByDescending(r => r.Score).ThenBy(r => r.When, StringComparer.Ordinal);
    }
    public string MyName => Me.Name == "" ? "You" : Me.Name;
    /// <summary>The leaderboard: the best score of every player, or every run of this player beside the best of the others.</summary>
    public List<BoardRow> Board(BoardKey k, IEnumerable<RunRecord> aim, IEnumerable<AudioRecord> ear, bool every = false, IEnumerable<SixthRecord>? six = null)
    {
        var own = Own(k, aim, ear, six); var l = (every ? own : own.GroupBy(r => (r.Mine, r.Name)).Select(g => g.First())).ToList(); var key = k.ToString(); l.AddRange(Scores.Where(e => e.Board == key).Select(e => new BoardRow(e.Name, false, e.Who, e.Score, e.When, e.Sight, e.Seen, ""))); return l.OrderByDescending(r => r.Score).ThenBy(r => r.When, StringComparer.Ordinal).ToList();
    }
    /// <summary>Place of each line. Equal scores, as shown, share a place.</summary>
    public static int[] Places(IReadOnlyList<BoardRow> l) { var p = new int[l.Count]; for (int i = 0; i < l.Count; i++) p[i] = i > 0 && Math.Round(l[i].Score) == Math.Round(l[i - 1].Score) ? p[i - 1] : i + 1; return p; }
    /// <summary>Boards with at least one score, newest first, with how many players are on them.</summary>
    public List<(BoardKey Key, int Players, string When)> Used(IEnumerable<RunRecord> aim, IEnumerable<AudioRecord> ear, IEnumerable<SixthRecord>? six = null) => Every(aim, ear, six).GroupBy(x => x.Board).Select(g => (BoardKey.Parse(g.Key)!, g.Select(x => x.Who).Distinct().Count(), g.Select(x => x.When).Max(StringComparer.Ordinal)!)).Where(x => x.Item1 != null).OrderByDescending(x => x.Item3, StringComparer.Ordinal).ToList();
    IEnumerable<(string Board, string Who, string When)> Every(IEnumerable<RunRecord> aim, IEnumerable<AudioRecord> ear, IEnumerable<SixthRecord>? six) { foreach (var r in six ?? Array.Empty<SixthRecord>()) if (BoardKey.Of(r) is { } k) yield return (k.ToString(), "", r.When); foreach (var r in aim) if (BoardKey.Of(r) is { } k) yield return (k.ToString(), r.Player ?? "", r.When); foreach (var r in ear) if (BoardKey.Of(r) is { } k) yield return (k.ToString(), "", r.When); foreach (var q in Quiz) yield return (q.Board, "", q.When); foreach (var e in Scores) yield return (e.Board, e.Who, e.When); }

    /// <summary>This player's best score on every board, to give to friends. Only the score, date, sight and drill go along.</summary>
    public List<BoardEntry> Bests(IEnumerable<RunRecord> aim, IEnumerable<AudioRecord> ear, IEnumerable<SixthRecord>? six = null)
    {
        var best = new Dictionary<string, BoardEntry>(); void Put(BoardKey? k, double score, string when, string sight, string name) { if (k == null || !double.IsFinite(score)) return; var b = k.ToString(); if (BoardKey.Parse(b) == null || best.TryGetValue(b, out var o) && o.Score >= score) return; best[b] = new() { Board = b, Who = Me.Who, Name = CleanName(Me.Name), Score = score, When = when, Sight = sight, Title = name }; }
        foreach (var r in aim) if (r.Player is not { Length: > 0 }) Put(BoardKey.Of(r), r.Summary.Score, r.When, r.Sight, Catalogue.Find(r.Drill) == null ? r.DrillName : ""); foreach (var r in ear) Put(BoardKey.Of(r), r.Score, r.When, "", r.Kind == "custom" ? r.Name : ""); foreach (var r in six ?? Array.Empty<SixthRecord>()) Put(BoardKey.Of(r), r.Score, r.When, r.Spec.Kit?.Sight ?? "", ""); foreach (var q in Quiz) Put(BoardKey.Parse(q.Board), q.Score, q.When, "", q.Title); return best.Values.OrderByDescending(e => e.When, StringComparer.Ordinal).Take(MaxEach).ToList();
    }
    /// <summary>A score file. With a board, only that score and its replay when there is one.</summary>
    public string Export(IReadOnlyList<RunRecord> aim, AudioStore ear, BoardKey? only = null, SixthStore? six = null)
    {
        var f = new ScoreFile { Who = Me.Who, Name = CleanName(Me.Name), Scores = Bests(aim, ear.History, six?.History) }; if (only != null) { f.Scores.RemoveAll(e => e.Board != only.ToString()); if (f.Scores.Count == 0) throw new InvalidDataException("You have no score on this leaderboard yet."); var run = Own(only, aim, ear.History, six?.History).FirstOrDefault(r => r.Mine); try { byte[]? b = run == null || run.Run == "" ? null : only.Kind == "aim" ? st.LoadReplay(run.Run).ToBytes() : only.Kind == "sixth" ? six!.Replay(run.Run).ToBytes() : ear.Replay(run.Run).ToBytes(); if (b is { Length: <= ScoreCheck.MaxBytes }) f.Replays[only.ToString()] = Convert.ToBase64String(b); } catch (InvalidDataException) { } }
        if (f.Scores.Count == 0) throw new InvalidDataException("There are no scores to send yet. Play a drill first."); return Json.Write(f, true);
    }
    /// <summary>Reads a score file. Scores that come with a replay are worked out again first. Returns whose it was and how many scores were new or better.</summary>
    public (string Name, int New, int Checked) Import(string text) => Import(Read(text)); public (string Name, int New, int Checked) Import(ScoreFile f) { if (f.Who == Me.Who) throw new InvalidDataException("These are your own scores. Send the file to a friend instead."); return (f.Name, Take(f.Scores), f.Checked); }
    /// <summary>The slow part of reading a score file, which touches nothing that is saved. Files hold one replay, so only a few are ever played again.</summary>
    public static ScoreFile Read(string text)
    {
        var f = ScoreFile.Parse(text); int left = 8; foreach (var s in f.Scores) if (left > 0 && f.Replay(s.Board) is { } b) { left--; var v = ScoreCheck.Board(b, BoardKey.Parse(s.Board)!); if (v.Ok && Math.Abs(v.Score - s.Score) < .51) { s.Seen = Seen.Here; f.Checked++; } } return f;
    }
}
