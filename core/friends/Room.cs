using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;

namespace Arcminute.Core.Friends;

/// <summary>One thing everybody plays at the same time: an aim drill, an audio drill or a set of questions. The seed makes the layout the same on every computer.</summary>
public sealed class PlayItem
{
    public RunSpec? Aim { get; set; } public AudioSpec? Ear { get; set; } /// <summary>A run of Sixth Sense. Place, sounds and their order are the same for everybody.</summary>
    public SixthSpec? Six { get; set; } /// <summary>The address of a set of questions: quiz/site, sense/site, sense/topic/name or callouts/map.</summary>
    public string Quiz { get; set; } = ""; public ulong Seed { get; set; } public int N { get; set; } = 10; /// <summary>Tells whether two computers hold the same questions.</summary>
    public string Sum { get; set; } = "";
    [JsonIgnore] public string Kind => Aim != null ? "aim" : Ear != null ? "ear" : Six != null ? "sixth" : "quiz"; public static PlayItem Of(SixthSpec s) => new() { Six = s };
    public static PlayItem Of(RunSpec s) => new() { Aim = s }; public static PlayItem Of(AudioSpec s) { s = s.Copy(); s.Adaptive = false; s.Weights = null; s.Assisted = false; return new() { Ear = s }; }
    public static PlayItem Of(SiegeLibrary lib, string quiz, ulong seed, int n = 10) { var i = new PlayItem { Quiz = quiz, Seed = seed, N = n }; i.Sum = QuizSet.Sum(QuizSet.Make(lib, i)); return i; }
    public PlayItem With(SiegeLibrary lib, ulong seed) { var i = Json.Clone(this); if (i.Aim != null) i.Aim.Seed = seed; else if (i.Ear != null) i.Ear.Seed = seed; else if (i.Six != null) i.Six.Seed = seed; else return Of(lib, Quiz, seed, N); return i; }
    /// <summary>Where a Siege exercise takes place, because its name alone does not say so.</summary>
    string Map => (Aim?.Drill ?? Ear?.Drill) is { } id && SiegeDrills.KeyOfBuilt(id) != null && EnvLibrary.Find(id[4..id.IndexOf(SiegeDrills.Mark, StringComparison.Ordinal)]) is { } e ? ", " + e.Name : "";
    public string Title(SiegeLibrary lib) => Name(lib) + Map; string Name(SiegeLibrary lib) => Six != null ? $"{SixthSpec.Title}, {EnvLibrary.Find(Six.Env)?.Name ?? Six.Env}" : Aim != null ? Aim.Custom?.Name ?? Catalogue.Find(Aim.Drill)?.Drill.Name ?? Aim.Drill : Ear != null ? Ear.Preset != "" ? AudioGames.Preset(Ear.Preset)?.Name ?? Ear.Title : Ear.Title : QuizSet.Title(lib, Quiz);
    public string Detail => Six != null ? $"{SixthSetup.NameOf(Six.Level)}, {Six.Seconds:0} seconds{(Six.Free ? "" : ", stationary")}{(Guns.Say(Six.Kit) is { Length: > 0 } k ? ", " + k : "")}" : Aim != null ? $"Aim, {Aim.Level.ToString().ToLowerInvariant()}{(Aim.Variant == "short" ? ", short" : "")}{(Guns.Say(Aim.Kit) is { Length: > 0 } g ? ", " + g : "")}" : Ear != null ? $"Listening, {(Ear.Bench ? "benchmark" : AudioDrills.LevelName(Ear.Level).ToLowerInvariant())}{(Guns.Say(Ear.Kit) is { Length: > 0 } h ? ", " + h : "")}" : $"{N} questions";
    /// <summary>The length without waiting for it: nothing when it still has to be worked out.</summary>
    public double? Known => Six != null ? Seconds : Ear != null ? Routines.Known(Ear) : Seconds; /// <summary>Good enough for a time limit, and always at once.</summary>
    public double Guess => Known ?? (Ear!.Trials > 0 ? Ear.Trials : Ear.Scene?.Rounds ?? Ear.Def?.Trials ?? 12) * 14;
    public double Seconds => Six != null ? Six.Seconds + 3 : Aim != null ? Playlists.Seconds(Aim.Def, Aim.Variant, Aim.Level) : Ear != null ? Routines.Seconds(Ear) : N * 20;
    /// <summary>Why this cannot be played here, or nothing. Also the gate for whatever a host sends.</summary>
    public string? Problem(SiegeLibrary lib)
    {
        try
        {
            if ((Aim != null ? 1 : 0) + (Ear != null ? 1 : 0) + (Six != null ? 1 : 0) + (Quiz != "" ? 1 : 0) != 1) return "The drill is not valid."; if ((Aim?.Drill ?? Ear?.Drill) is { } place && SiegeDrills.Strange(place)) return "This place on the map is not known here."; if (Aim != null) { ScoreCheck.Safe(Aim); return null; }
            if (Six != null) { ScoreCheck.Safe(Six); return null; }
            if (Ear != null) { if (Ear.Source != null || Ear.Assisted || Ear.Adaptive || Ear.Weights != null || Ear.Answer is not ("aim" or "choice")) return "The listening drill is not set up for a match."; Ear.Validate(); if (Ear.Scene == null && !Ear.Bench && !AudioDrills.Levels.Any(l => l.Id == Ear.Level)) return "The listening drill has an unknown level."; if (Ear.Preset != "" && AudioGames.Preset(Ear.Preset) == null) return "The game preset is not installed here."; return null; }
            if (N is < 3 or > 30) return "The number of questions is not valid."; var q = QuizSet.Make(lib, this); return q.Count == 0 ? "These questions are not installed here." : QuizSet.Sum(q) != Sum ? "The Siege notes on this computer differ from the host's." : null;
        }
        catch (InvalidDataException e) { return e.Message; } catch (Exception e) when (e is NullReferenceException or ArgumentException or KeyNotFoundException or InvalidOperationException) { return "The drill is not valid."; }
    }
}

/// <summary>Question sets that come out the same on every computer for the same seed.</summary>
public static class QuizSet
{
    public static List<Question> Make(SiegeLibrary lib, PlayItem i)
    {
        var p = i.Quiz.Split('/'); var r = new Rng(i.Seed); var l = new List<Question>(); switch (p[0])
        {
            case "quiz" when p.Length == 2 && lib.Site(p[1]) is { } s: l = Quiz.Site(s.Map, s.Site).ToList(); break; case "sense" when p.Length == 2 && lib.Site(p[1]) is { } s: l = Quiz.Sense(s.Map, s.Site).ToList(); break; case "callouts" when p.Length == 2 && lib.Map(p[1]) is { } m: l = Quiz.Callouts(m, null, r.Next()); break;
            case "sense" when p.Length == 3 && p[1] == "topic": { var pool = Situations.All.Where(d => p[2] == "mixed" || d.Topic == p[2]).ToList(); while (pool.Count > 0 && l.Count < i.N) { r.Shuffle(pool); foreach (var d in pool.Take(i.N - l.Count)) l.Add(Situations.Make(d, r.Next())); } break; }
        }
        r.Shuffle(l); return Quiz.Mixed(l.Take(i.N).ToList(), r.Next());
    }
    public static string Sum(List<Question> l) { var b = new StringBuilder(); foreach (var q in l) { b.Append(q.State).Append('\n').Append(q.Ask).Append('\n'); foreach (var o in q.Options) b.Append(o.Text).Append('\t').Append(o.Mark).Append('\n'); } return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(b.ToString())))[..16]; }
    public static string Title(SiegeLibrary lib, string link) { var p = link.Split('/'); return p[0] switch { "quiz" when p.Length > 1 && lib.Site(p[1]) is { } s => $"{s.Map.Name}, {s.Site.Name} check", "sense" when p.Length > 2 => (Situations.Topics.FirstOrDefault(t => t.Id == p[2]).Name ?? "Mixed decisions"), "sense" when p.Length > 1 && lib.Site(p[1]) is { } s => $"{s.Map.Name}, {s.Site.Name} decisions", "callouts" when p.Length > 1 && lib.Map(p[1]) is { } m => $"{m.Name} callouts", "op" when p.Length > 1 => lib.OpName(p[1]) + " questions", _ => "Questions" }; }
}

public sealed class RoomSetup
{
    public const int MaxItems = 12; /// <summary>Whether the list is too long to send, which only large drills of your own can cause.</summary>
    public bool TooBig => Json.Write(this).Length > Wire.MaxText / 4 * 3;
    /// <summary>race, last, teams, coop or walk.</summary>
    public string Mode { get; set; } = "race"; public List<PlayItem> Items { get; set; } = new(); /// <summary>The average everybody has to reach together, in points.</summary>
    public double Goal { get; set; } = 70; /// <summary>The map to walk through together.</summary>
    public string Map { get; set; } = "";
    public static readonly (string Id, string Name, string About)[] Modes = { ("race", "Race", "Everybody plays the same layouts. The most points win."), ("last", "Last one standing", "The lowest score of each round is out, until one player is left."), ("teams", "Teams", "Two teams. Each round adds the average of a team's scores."), ("coop", "Together", "One shared goal for everybody's average."), ("walk", "Walk a map", "Explore a map together. You see each other and can point at places.") };
    public static string Name(string mode) => Modes.FirstOrDefault(m => m.Id == mode).Name ?? mode;
    public string? Problem(SiegeLibrary lib)
    {
        if (!Modes.Any(m => m.Id == Mode)) return "This version does not know the chosen mode."; if (Mode == "walk") return EnvLibrary.Find(Map) is { Map: not null } ? null : "The map to walk through is not installed here."; if (Items.Count > MaxItems || !double.IsFinite(Goal) || Goal is < 5 or > 100) return "The match settings are not valid."; foreach (var i in Items) if (i.Problem(lib) is { } w) return $"{i.Title(lib)}: {w}"; return null;
    }
}
/// <summary>One player in a room.</summary>
public sealed class Seat
{
    public int N { get; set; } public string Who { get; set; } = ""; public string Name { get; set; } = ""; public int Team { get; set; } public bool Ready { get; set; } public bool Here { get; set; } = true; public bool Host { get; set; } /// <summary>What is missing on this player's computer.</summary>
    public string Need { get; set; } = ""; /// <summary>Whether this player is in the running match.</summary>
    public bool In { get; set; } /// <summary>The round after which this player was out, or -1.</summary>
    public int Out { get; set; } = -1; public int Ping { get; set; } = -1;
    /// <summary>Live in this round: rounds of the drill done, how many there are, and the average so far out of 100.</summary>
    public int Done { get; set; } public int Of { get; set; } public double Live { get; set; } public bool Finished { get; set; } public bool Waiting { get; set; } /// <summary>Whether the last round was played with a controller.</summary>
    public bool Pad { get; set; }
    /// <summary>Points of every round so far, the normal score where there is one, and how far it was checked.</summary>
    public List<double> Points { get; set; } = new(); public List<double> Scores { get; set; } = new(); public List<Seen> Checks { get; set; } = new(); public List<string> Why { get; set; } = new();
    [JsonIgnore] public double Total => Math.Round(Points.Sum(), 1); [JsonIgnore] public bool Playing => In && Out < 0;
}
public enum Stage { Lobby, Round, Table, Over }
public sealed class RoomState
{
    public Stage Stage { get; set; } public int Round { get; set; } = -1; public int Rounds { get; set; } public RoomSetup Setup { get; set; } = new(); public PlayItem? Now { get; set; } public List<Seat> Seats { get; set; } = new(); /// <summary>Seconds until the round or the break ends, or nothing when no clock runs.</summary>
    public double? Left { get; set; } public string Outcome { get; set; } = ""; /// <summary>Names of the things played, by round.</summary>
    public List<string> Played { get; set; } = new();
    public Seat? Seat(int n) => Seats.Find(s => s.N == n);
    /// <summary>For a state that came from another computer: refuses numbers that make no sense and cleans the texts. Nobody else can say that this computer checked a score.</summary>
    public void Tidy()
    {
        if (Seats.Count > 60 || Played.Count > 200 || !Enum.IsDefined(Stage) || Round is < -1 or > 200 || Rounds is < 0 or > 200 || Left is { } l && !double.IsFinite(l)) throw new InvalidDataException(); if (Seats.Select(s => s.N).Distinct().Count() != Seats.Count) throw new InvalidDataException();
        foreach (var x in Seats)
        {
            int n = x.Points.Count; if (x.N <= 0 || x.Team is not (0 or 1) || x.Out is < -1 or > 200 || n > 201 || x.Scores.Count != n || x.Checks.Count != n || x.Why.Count != n || !double.IsFinite(x.Live) || x.Points.Any(v => !double.IsFinite(v)) || x.Scores.Any(v => !double.IsFinite(v)) || x.Checks.Any(c => !Enum.IsDefined(c))) throw new InvalidDataException();
            x.Name = FriendStore.CleanName(x.Name); x.Need = FriendStore.Clean(x.Need, 160); for (int i = 0; i < n; i++) { x.Why[i] = FriendStore.Clean(x.Why[i], 120); if (x.Checks[i] == Seen.Here) x.Checks[i] = Seen.ByHost; }
        }
        Outcome = FriendStore.Clean(Outcome, 200); Played = Played.Select(x => FriendStore.Clean(x, 90)).ToList();
    }
    /// <summary>Players of the match in order of rank, with their places. Players who lasted longer come first, then those with more points.</summary>
    public List<(Seat Seat, int Place)> Standing()
    {
        int Last(Seat s) => Setup.Mode == "last" ? s.Out < 0 ? int.MaxValue : s.Out : 0; double Side(Seat s) => Setup.Mode == "teams" ? Team(s.Team) : 0; var l = Seats.Where(s => s.In).OrderByDescending(Last).ThenByDescending(Side).ThenByDescending(s => s.Total).ThenBy(s => s.N).ToList(); var o = new List<(Seat, int)>(); for (int i = 0; i < l.Count; i++) o.Add((l[i], i > 0 && Last(l[i]) == Last(l[i - 1]) && Side(l[i]) == Side(l[i - 1]) && (Setup.Mode == "teams" || l[i].Total == l[i - 1].Total) ? o[i - 1].Item2 : i + 1)); return o;
    }
    /// <summary>What a team has so far: the average of its players, added up over the rounds.</summary>
    public double Team(int t) { double sum = 0; var l = Seats.Where(s => s.In && s.Team == t).ToList(); for (int r = 0; r <= Round; r++) { var p = l.Where(s => s.Points.Count > r).Select(s => s.Points[r]).ToList(); if (p.Count > 0) sum += p.Average(); } return Math.Round(sum, 1); }
    /// <summary>Average of everybody over all rounds, for the shared goal.</summary>
    public double Shared { get { var p = Seats.Where(s => s.In).SelectMany(s => s.Points).ToList(); return p.Count == 0 ? 0 : Math.Round(p.Average(), 1); } }
}

/// <summary>
/// The rules of a room, without any networking. The host's computer runs this and everybody else is told the result, so there is one truth.
/// Times are seconds on the host's clock.
/// </summary>
public sealed class MatchRoom
{
    public const int MaxPlayers = 8; public const double Break = 12, Grace = 45, CheckWait = 20; public readonly RoomState S = new(); readonly SiegeLibrary lib; readonly Func<ulong> seed; int next = 1; double ends = double.PositiveInfinity, checks = double.PositiveInfinity; public bool Dirty = true; /// <summary>Raised when a round begins.</summary>
    public Action<PlayItem, int>? Began; double secs;
    public MatchRoom(SiegeLibrary l, Func<ulong> s) { lib = l; seed = s; }
    public bool Running => S.Stage is Stage.Round or Stage.Table;
    /// <summary>Gives a player a seat. Somebody who lost the connection gets the old one back.</summary>
    public (Seat? Seat, string Why) Join(string who, string name, bool host = false)
    {
        if (S.Seats.Find(s => s.Who == who) is { } old) { if (old.Here) return (null, "You are already in this room from another window or computer."); old.Here = true; old.Name = Unique(name, old); old.Ready = false; if (S.Stage == Stage.Round && old.Playing && !old.Finished) { Pad(old, S.Round); Zero(old, "Left"); old.Finished = true; } Dirty = true; return (old, ""); }
        if (S.Seats.Count(s => s.Here) >= MaxPlayers) return (null, $"The room is full. It holds {MaxPlayers} players."); if (!Running) S.Seats.RemoveAll(s => !s.Here && (S.Stage == Stage.Lobby || !s.In)); if (S.Seats.Count >= 40) return (null, "Too many players have come and gone in this match. Try again when it is over."); int a = S.Seats.Count(s => s.Here && s.Team == 0), b = S.Seats.Count(s => s.Here && s.Team == 1); var x = new Seat { N = next++, Who = who, Host = host, Team = a <= b ? 0 : 1 }; x.Name = Unique(name, x); S.Seats.Add(x); Dirty = true; return (x, "");
    }
    string Unique(string name, Seat me) { name = FriendStore.CleanName(name); string n = name; for (int i = 2; S.Seats.Any(s => s != me && s.Name.Equals(n, StringComparison.OrdinalIgnoreCase)); i++) n = $"{(name.Length > 20 ? name[..20].TrimEnd() : name)} {i}"; return n; }
    public void Drop(int n) { if (S.Seat(n) is not { } s) return; s.Here = false; s.Ready = false; s.Ping = -1; if (S.Stage == Stage.Lobby || S.Stage == Stage.Over && !s.In) S.Seats.Remove(s); else if (S.Stage == Stage.Round && s.Playing && !s.Finished) { Pad(s, S.Round); Zero(s, "Left"); s.Finished = true; } Dirty = true; }
    static void Zero(Seat s, string why) { s.Points.Add(0); s.Scores.Add(0); s.Checks.Add(Seen.No); s.Why.Add(why); s.Waiting = false; }
    public void Ready(int n, bool on) { if (S.Seat(n) is { } s && s.Ready != on) { s.Ready = on; Dirty = true; } }
    public void Need(int n, string why) { why = FriendStore.Clean(why, 160); if (S.Seat(n) is { } s && s.Need != why) { s.Need = why; if (why != "") s.Ready = false; Dirty = true; } }
    public void Team(int n, int t) { if (!Running && t is 0 or 1 && S.Seat(n) is { } s && s.Team != t) { s.Team = t; Dirty = true; } }
    public void Ping(int n, int ms) { if (S.Seat(n) is { } s && Math.Abs(s.Ping - ms) > 3) { s.Ping = ms; Dirty = true; } }
    /// <summary>A new setup asks everybody to say again that they are ready.</summary>
    public void Set(RoomSetup s) { if (Running) return; if (S.Stage == Stage.Over) Clear(); S.Setup = s; foreach (var x in S.Seats) if (!x.Host) x.Ready = false; Dirty = true; }
    void Clear() { S.Stage = Stage.Lobby; S.Round = -1; S.Rounds = 0; S.Now = null; S.Left = null; S.Outcome = ""; S.Played.Clear(); S.Seats.RemoveAll(x => !x.Here); foreach (var x in S.Seats) { x.In = false; x.Out = -1; x.Points.Clear(); x.Scores.Clear(); x.Checks.Clear(); x.Why.Clear(); x.Ready = false; Fresh(x); } }
    static void Fresh(Seat x) { x.Done = 0; x.Of = 0; x.Live = 0; x.Finished = false; x.Waiting = false; }
    /// <summary>Why the match cannot start yet, or nothing.</summary>
    public string? Blocked()
    {
        var l = S.Seats.Where(s => s.Here).ToList(); if (Running) return "A match is running."; if (S.Setup.Mode == "walk") return S.Setup.Problem(lib); if (S.Setup.Items.Count == 0) return "Add at least one drill."; if (l.Count < 2) return "Waiting for a friend to join."; if (l.Find(s => s.Need != "") is { } n) return $"{n.Name} cannot play this yet. {n.Need}"; if (l.Find(s => !s.Ready && !s.Host) is { } w) return $"Waiting for {w.Name} to be ready."; if (S.Setup.Mode == "teams" && l.Select(s => s.Team).Distinct().Count() < 2) return "Both teams need a player."; return S.Setup.Problem(lib);
    }
    public string? Start(double now)
    {
        if (Blocked() is { } why) return why; if (S.Setup.Mode == "walk") return null; var keep = S.Setup; Clear(); S.Setup = keep; foreach (var s in S.Seats) s.In = true; S.Rounds = S.Setup.Mode == "last" ? S.Seats.Count - 1 : S.Setup.Items.Count; Next(now); return null;
    }
    void Next(double now)
    {
        S.Round++; var l = S.Setup.Items; S.Now = l[S.Round % l.Count].With(lib, seed()); S.Played.Add(S.Now.Title(lib)); S.Stage = Stage.Round; foreach (var s in S.Seats) Fresh(s); secs = S.Now.Guess; ends = now + secs * 2 + 60 + Grace; checks = double.PositiveInfinity; S.Left = null; Dirty = true; Began?.Invoke(S.Now, S.Round);
    }
    public void Progress(int n, int round, int done, int of, double live) { if (S.Stage != Stage.Round || round != S.Round || S.Seat(n) is not { Playing: true, Finished: false } s || !double.IsFinite(live)) return; s.Done = Math.Clamp(done, 0, 999); s.Of = Math.Clamp(of, 0, 999); s.Live = Math.Round(Math.Clamp(live, 0, 100), 1); Dirty = true; }
    /// <summary>A player's result for the round. With a replay to check, the round waits for the check before anything is decided.</summary>
    public bool Result(int n, int round, double points, double score, bool check, string why = "")
    {
        if (S.Stage != Stage.Round || round != S.Round || S.Seat(n) is not { Playing: true, Finished: false } s) return false; Pad(s, round); s.Points.Add(double.IsFinite(points) ? Math.Round(Math.Clamp(points, 0, 100), 1) : 0); s.Scores.Add(double.IsFinite(score) ? Math.Clamp(score, 0, S.Now?.Six != null ? 1e6 : 1000) : 0); s.Checks.Add(Seen.No); s.Why.Add(FriendStore.Clean(why, 120)); s.Finished = true; s.Waiting = check; Dirty = true; return true;
    }
    static void Pad(Seat s, int round) { while (s.Points.Count < round) Zero(s, "Not there"); }
    /// <summary>What the check of a replay found. A score that was worked out again replaces the one that was sent. Once the round is decided nothing changes any more, so a score that turns out wrong then stays without the mark and says why.</summary>
    public void Checked(int n, int round, Verdict v) { if (S.Seat(n) is not { } s || s.Points.Count <= round || round < 0) return; if (round == S.Round) s.Waiting = false; bool live = S.Stage == Stage.Round && round == S.Round; if (v.Ok && live) { s.Points[round] = v.Points; s.Scores[round] = v.Score; } if (v.Ok && (live || Math.Abs(s.Points[round] - v.Points) < .11 && Math.Abs(s.Scores[round] - v.Score) < .51)) s.Checks[round] = Seen.ByHost; else if (v.Ok) s.Why[round] = $"The replay gives {v.Points:0.0} points"; else s.Why[round] = FriendStore.Clean(v.Why, 120); Dirty = true; }
    public void Tick(double now)
    {
        if (S.Stage == Stage.Round)
        {
            var l = S.Seats.Where(s => s.Playing).ToList(); bool all = l.All(s => s.Finished || !s.Here); if ((all || now >= ends) && l.Any(s => s.Waiting)) { if (double.IsInfinity(checks)) checks = now + CheckWait; if (now < checks) return; } if (l.Any(s => s.Finished) && !all && ends > now + Limit) ends = now + Limit; double left = ends - now; if (!all && l.Any(s => s.Finished) && (S.Left == null || Math.Abs(S.Left.Value - left) >= 1)) { S.Left = Math.Max(0, Math.Round(left)); Dirty = true; } if (all || now >= ends) Close(now);
        }
        else if (S.Stage == Stage.Table) { double left = ends - now; if (S.Left == null || S.Left.Value - left >= 1) { S.Left = Math.Max(0, Math.Ceiling(left)); Dirty = true; } if (now >= ends) Next(now); }
    }
    /// <summary>How long the others have left once the first player is done.</summary>
    double Limit => secs + Grace;
    void Close(double now)
    {
        int r = S.Round; foreach (var s in S.Seats.Where(s => s.Playing)) if (!s.Finished) { Pad(s, r); Zero(s, s.Here ? "Did not finish" : "Left"); }
        if (S.Setup.Mode == "last") { var l = S.Seats.Where(s => s.Playing).ToList(); double low = l.Min(s => s.Points[r]); var out_ = l.Where(s => s.Points[r] == low).ToList(); if (out_.Count > 1) { double sum = out_.Min(s => s.Total); var least = out_.Where(s => s.Total == sum).ToList(); if (least.Count == 1) out_ = least; } if (out_.Count < l.Count && (out_.Count == 1 || low == 0)) foreach (var s in out_) s.Out = r; foreach (var s in S.Seats.Where(s => s.Playing && !s.Here)) s.Out = r; }
        int left = S.Seats.Count(s => s.Playing), here = S.Seats.Count(s => s.Playing && s.Here); bool over = S.Setup.Mode == "last" ? left <= 1 || r + 1 >= 20 : r + 1 >= S.Rounds; if (here == 0) over = true; if (S.Setup.Mode == "last") S.Rounds = Math.Max(S.Rounds, r + (over ? 1 : left)); S.Left = null; if (over) { S.Stage = Stage.Over; S.Outcome = Outcome(); foreach (var s in S.Seats) s.Ready = false; } else { S.Stage = Stage.Table; ends = now + Break; } Dirty = true;
    }
    string Outcome()
    {
        if (S.Setup.Mode == "teams") { double a = S.Team(0), b = S.Team(1); return a == b ? "The teams are level" : $"{(a > b ? "Blue" : "Gold")} team wins"; } if (S.Setup.Mode == "coop") return S.Shared >= S.Setup.Goal ? $"Goal reached, {S.Shared:0.0} of {S.Setup.Goal:0}" : $"Goal missed, {S.Shared:0.0} of {S.Setup.Goal:0}"; var top = S.Standing().Where(x => x.Place == 1).Select(x => x.Seat.Name).ToList(); return top.Count == 1 ? $"{top[0]} wins" : string.Join(" and ", top) + " share first place";
    }
    /// <summary>Starts the next round before the break is over, or closes a round without the players who are not done. Replays that are still being checked are waited for.</summary>
    public void Skip(double now) { if (S.Stage == Stage.Table) Next(now); else if (S.Stage == Stage.Round && S.Seats.Any(s => s.Playing && s.Finished)) { ends = Math.Min(ends, now); Tick(now); } }
    /// <summary>Back to the lobby. A match that is running ends without a winner.</summary>
    public void Stop() { Clear(); ends = double.PositiveInfinity; Dirty = true; }
}
