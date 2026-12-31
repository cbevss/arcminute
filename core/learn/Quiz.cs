namespace Arcminute.Core.Learn;

/// <summary>One thing to answer. Mark is 0 to 3 per option, so several answers can be reasonable.</summary>
public sealed record Choice(string Text, int Mark, string Good = "", string Bad = "");
public sealed class Question
{
    public string Id = "", Kind = "quiz", Map = "", Site = "", Side = "", Op = "", Strategy = "", Role = "", Topic = "", Room = "", State = "", Ask = "", Why = "", More = "", Flip = ""; public List<Choice> Options = new(); /// <summary>Accepted typed answers, when the question can be typed.</summary>
    public List<string> Typed = new(); /// <summary>What a voice would say, for listening practice.</summary>
    public string? Say; public int Best => Options.Count == 0 ? 0 : Options.Max(o => o.Mark); public double MarkOf(int i) => i < 0 || i >= Options.Count ? 0 : Options[i].Mark / (double)Math.Max(1, Best);
    public void Shuffle(Rng r) { r.Shuffle(Options); }
}
public static class Quiz
{
    public static IEnumerable<Question> Site(SiegeMap m, SiegeSite s) => s.Quiz.Select((q, i) => new Question { Id = $"{s.Id}/q{i}", Kind = "quiz", Map = m.Id, Site = s.Id, Topic = "site", Ask = q.Q, Why = q.Why, Options = q.Options.Select((o, k) => new Choice(o, k == q.Right ? 3 : 0)).ToList() });
    public static IEnumerable<Question> Sense(SiegeMap m, SiegeSite s) => s.Sense.Select((q, i) => new Question { Id = $"{s.Id}/s{i}", Kind = "sense", Map = m.Id, Site = s.Id, Side = q.Side, Topic = q.Topic ?? (q.Side == "attack" ? "attacking" : "defending"), State = q.State, Ask = q.Ask, More = q.More, Flip = q.Flip, Options = q.Options.Select(o => new Choice(o.Do, o.Mark, o.Good, o.Bad)).ToList() });

    /// <summary>The same questions with the answers in a new order, so nobody learns a position instead of an answer.</summary>
    public static List<Question> Mixed(List<Question> l, ulong seed) { var r = new Rng(seed); foreach (var q in l) q.Shuffle(r); return l; }
    /// <summary>What a room can be called when typing: its name, its other names, with small words left out.</summary>
    static List<string> Names(RoomName r) => r.Alt.Prepend(r.Name).ToList(); static string Norm(string s) => string.Concat(SearchIndex.Split(s)); public static bool Same(string typed, IEnumerable<string> names) { var t = Norm(typed); return t.Length > 0 && names.Any(n => { var k = Norm(n); return k == t || k.Length > 5 && Dist(k, t) <= 1; }); }
    static int Dist(string a, string b) { if (Math.Abs(a.Length - b.Length) > 2) return 9; var d = new int[a.Length + 1, b.Length + 1]; for (int i = 0; i <= a.Length; i++) d[i, 0] = i; for (int j = 0; j <= b.Length; j++) d[0, j] = j; for (int i = 1; i <= a.Length; i++) for (int j = 1; j <= b.Length; j++) d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); return d[a.Length, b.Length]; }

    /// <summary>Every callout question a map can support, from its own room list. Floor limits it to one floor, or null for all.</summary>
    public static List<Question> Callouts(SiegeMap m, string? floor, ulong seed)
    {
        var r = new Rng(seed); var l = new List<Question>(); var rooms = m.Rooms.Where(x => floor == null || x.Floor.Id == floor).ToList(); var all = m.Rooms.ToList(); Question Q(string id, string topic, string ask, string why) => new() { Id = $"{m.Id}/{id}", Kind = "callout", Map = m.Id, Topic = topic, Ask = ask, Why = why };
        var names = m.Rooms.Select(r => (r.Room.Name, Names: r.Room.Alt.Where(a => a.Length > 2).Prepend(r.Room.Name).ToList())).ToList(); foreach (var (f, x) in rooms)
        {
            int first = l.Count;
            if (m.Floors.Count > 1 && all.Count(a => a.Room.Name == x.Name) == 1 && !System.Text.RegularExpressions.Regex.IsMatch(x.Name, @"\b(\dF|Basement|Roof|First|Second|Third|Ground|Floor)\b")) { var q = Q($"{x.Name}/floor", "floors", $"Which floor is {x.Name} on?", $"{x.Name} is on the {f.Name.ToLowerInvariant()}." + (x.Note == null ? "" : " " + x.Note)); q.Options = m.Floors.Select(o => new Choice(o.Name, o.Id == f.Id ? 3 : 0)).ToList(); q.Typed = new() { f.Name, f.Id }; l.Add(q); }
            var other = all.Where(a => a.Floor.Id != f.Id).ToList(); r.Shuffle(other); if (other.Count >= 3) { var q = Q($"{x.Name}/on", "rooms", $"Which of these is on the {f.Name.ToLowerInvariant()}?", $"{x.Name} is. The others: {string.Join(", ", other.Take(3).Select(o => $"{o.Room.Name} is on the {o.Floor.Name.ToLowerInvariant()}"))}."); q.Options = other.Take(3).Select(o => new Choice(o.Room.Name, 0)).Append(new(x.Name, 3)).ToList(); q.Shuffle(r); l.Add(q); }
            foreach (var alt in x.Alt.Where(a => !a.Equals(x.Name, StringComparison.OrdinalIgnoreCase)).Take(3)) { var wrong = all.Where(a => a.Room != x && !a.Room.Alt.Contains(alt)).ToList(); r.Shuffle(wrong); if (wrong.Count < 3) continue; var q = Q($"{x.Name}/alt/{alt}", Short(alt) ? "short" : "callouts", $"A teammate says \"{alt}\". Which room do they mean?", $"\"{alt}\" is what players call {x.Name}, on the {f.Name.ToLowerInvariant()}."); q.Say = alt; q.Typed = new() { x.Name }; q.Options = wrong.Take(3).Select(o => new Choice(o.Room.Name, 0)).Append(new(x.Name, 3)).ToList(); q.Shuffle(r); l.Add(q); }
            // A description that names two neighbours or more fits one room only.
            if (x.Note is { Length: > 20 } note && !note.Contains(x.Name) && Board.Mentioned(note, names) is { Count: >= 2 } near) { var wrong = all.Where(a => a.Floor.Id == f.Id && a.Room != x && !near.Contains(a.Room.Name)).ToList(); r.Shuffle(wrong); if (wrong.Count >= 3) { var q = Q($"{x.Name}/landmark", "landmarks", $"Which room is this? {note}", $"{x.Name}, on the {f.Name.ToLowerInvariant()}."); q.Typed = x.Alt.Prepend(x.Name).ToList(); q.Options = wrong.Take(3).Select(o => new Choice(o.Room.Name, 0)).Append(new(x.Name, 3)).ToList(); q.Shuffle(r); l.Add(q); } }
            var calls = x.Alt.Where(a => !a.Equals(x.Name, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (calls.Count >= 2) { var other2 = all.Where(a => a.Room != x).SelectMany(a => a.Room.Alt.Select(n => (n, a.Room.Name))).Where(a => !calls.Contains(a.n, StringComparer.OrdinalIgnoreCase) && !a.n.Equals(x.Name, StringComparison.OrdinalIgnoreCase) && !a.n.Equals(a.Name, StringComparison.OrdinalIgnoreCase)).ToList(); if (other2.Count > 0) { var (odd, of) = other2[r.Int(other2.Count)]; var q = Q($"{x.Name}/variants", "variants", $"Players use different names for {x.Name}. Which of these means another room?", $"\"{odd}\" is {of}. For {x.Name} people say {string.Join(" or ", calls.Take(4))}."); q.Options = calls.Take(3).Select(c => new Choice(c, 0)).Append(new(odd, 3)).ToList(); q.Shuffle(r); l.Add(q); } }
            for (int i = first; i < l.Count; i++) l[i].Room = x.Name;
        }
        foreach (var k in m.Links) { string Goal(FloorLink z) => z.Kind == "above" ? z.To : z.From; string Base(FloorLink z) => z.Kind == "above" ? z.From : z.To; string goal = Goal(k), here = Base(k); var a = all.First(x => x.Room.Name == goal); var b = all.First(x => x.Room.Name == here); if (floor != null && a.Floor.Id != floor && b.Floor.Id != floor) continue; string ask = k.Kind switch { "above" => $"What is directly above {b.Room.Name}?", "hatch" => $"Which room is joined to {b.Room.Name} by a hatch?", _ => $"Which room do stairs join to {b.Room.Name}?" }; var right = m.Links.Where(z => z.Kind == k.Kind && Base(z) == here).Select(Goal).ToHashSet(); var wrong = all.Where(x => x.Room.Name != b.Room.Name && !right.Contains(x.Room.Name) && !m.Links.Any(z => z.From == here && z.To == x.Room.Name || z.To == here && z.From == x.Room.Name) && x.Floor.Id == a.Floor.Id).ToList(); r.Shuffle(wrong); if (wrong.Count < 2) continue; var q = Q($"{k.From}/{k.Kind}/{k.To}", "vertical", ask, (k.Kind switch { "above" => $"{k.To} is above {k.From}.", "hatch" => $"A hatch joins {k.From} and {k.To}.", _ => $"Stairs join {k.From} and {k.To}." }) + (k.Note == null ? "" : " " + k.Note)); q.Room = here; q.Typed = right.Concat(k.Kind == "above" ? m.Links.Where(z => z.Kind == "hatch" && z.From == here).Select(z => z.To) : m.Links.Where(z => z.Kind == k.Kind && (z.From == here || z.To == here)).Select(z => z.From == here ? z.To : z.From)).Distinct().ToList(); q.Options = wrong.Take(3).Select(o => new Choice(o.Room.Name, 0)).Append(new(goal, 3)).ToList(); q.Shuffle(r); l.Add(q); }
        foreach (var s in m.Sites) { if (floor != null && s.Floor != floor) continue; var wrong = all.Where(x => !m.Sites.Any(z => z.Rooms.Contains(s.Rooms[0]) && z.Rooms.Contains(x.Room.Name)) && x.Room.Name != s.Rooms[0]).OrderBy(x => x.Floor.Id == s.Floor ? 0 : 1).Take(8).ToList(); r.Shuffle(wrong); if (wrong.Count < 3) continue; var q = Q($"{s.Id}/pair", "sites", $"One bomb is in {s.Rooms[0]}. Where can the other one be?", $"{s.Rooms[0]} pairs with {s.Rooms[1]}."); q.Site = s.Id; q.Room = s.Rooms[0]; q.Typed = m.Sites.Where(z => z.Rooms.Contains(s.Rooms[0])).Select(z => z.Rooms[0] == s.Rooms[0] ? z.Rooms[1] : z.Rooms[0]).ToList(); q.Options = wrong.Take(3).Select(o => new Choice(o.Room.Name, 0)).Append(new(s.Rooms[1], 3)).ToList(); q.Shuffle(r); l.Add(q); }
        r.Shuffle(l); return l;
    }
    /// <summary>Whether a callout is an abbreviation, such as CCTV or 90.</summary>
    public static bool Short(string s) => s.Length is >= 2 and <= 5 && s.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '.') && s.Any(char.IsAsciiLetterUpper);
    /// <summary>The rooms that matter for one site: the bomb rooms, what they connect to and every room its guide names.</summary>
    public static HashSet<string> Around(SiegeMap m, SiegeSite s)
    {
        var o = s.Rooms.ToHashSet(); foreach (var k in m.Links) if (s.Rooms.Contains(k.From) || s.Rooms.Contains(k.To)) { o.Add(k.From); o.Add(k.To); }
        o.UnionWith(Board.Mentioned(string.Join(" . ", s.Key.Prepend(s.Overview).Concat(s.Attack.Parts.Select(p => p.Text)).Concat(s.Defend.Parts.Select(p => p.Text))), m.Rooms.Select(r => (r.Room.Name, r.Room.Alt.Where(a => a.Length > 2).Prepend(r.Room.Name).ToList())).ToList())); return o;
    }
    /// <summary>Pairs for the matching exercise: a room and something true only of it.</summary>
    public static List<(string Left, string Right)> Pairs(SiegeMap m, string? floor, ulong seed, int n = 6) { var r = new Rng(seed); var used = new HashSet<string>(); var l = m.Rooms.Where(x => floor == null || x.Floor.Id == floor).SelectMany(x => x.Room.Alt.Where(a => !a.Equals(x.Room.Name, StringComparison.OrdinalIgnoreCase)).Select(a => (x.Room.Name, a))).Concat(m.Links.Where(k => k.Kind == "above").Select(k => (k.From, $"Below {k.To}"))).ToList(); r.Shuffle(l); var o = new List<(string, string)>(); foreach (var (a, b) in l) if (used.Add(a) && used.Add(b)) { o.Add((a, b)); if (o.Count == n) break; } return o; }

    /// <summary>Questions about what operators do and carry, from the current loadouts and guides.</summary>
    public static List<Question> Operators(SiegeLibrary lib, string? only, ulong seed)
    {
        var r = new Rng(seed); var l = new List<Question>(); foreach (var o in lib.Loadouts.Operators)
        {
            if (only != null && o.Id != only || lib.Guide(o.Id) is not { } g) continue; var peers = lib.Side(o.Attack).Where(x => x.Id != o.Id).ToList(); r.Shuffle(peers); Question Q(string id, string topic, string ask, string why) => new() { Id = $"op/{o.Id}/{id}", Kind = "quiz", Op = o.Id, Side = o.Attack ? "attack" : "defend", Topic = topic, Ask = ask, Why = why };
            { var q = Q("does", "operators", "Which operator is this? " + Hide(g.Does, o.Name), $"This is {o.Name}, {g.Role.ToLowerInvariant()}."); q.Typed = new() { o.Name }; q.Options = peers.Take(3).Select(p => new Choice(p.Name, 0)).Append(new(o.Name, 3)).ToList(); q.Shuffle(r); l.Add(q); }
            var not = LearnCheck.Gadgets.Where(x => !o.Gadgets.Contains(x) && peers.Any(p => p.Gadgets.Contains(x))).ToList(); r.Shuffle(not); if (not.Count >= 3 && o.Gadgets.Count > 0 && o.Gadgets.Count <= 4) { var have = o.Gadgets[r.Int(o.Gadgets.Count)]; var q = Q("gear", "operators", $"Which of these can {o.Name} carry?", $"{o.Name} can bring {string.Join(", ", o.Gadgets)}."); q.Options = not.Take(3).Select(x => new Choice(x, 0)).Append(new(have, 3)).ToList(); q.Shuffle(r); l.Add(q); }
            if (g.LosesTo.Count > 0) { var c = g.LosesTo[r.Int(g.LosesTo.Count)]; var wrong = lib.Side(!o.Attack).Where(x => g.LosesTo.All(z => z.Op != x.Id) && lib.Guide(x.Id)?.Beats.All(z => z.Op != o.Id) == true).ToList(); r.Shuffle(wrong); if (wrong.Count >= 3) { var q = Q("counter", "counters", $"Who on the other side gives {o.Name} the most trouble here?", $"{lib.OpName(c.Op)}. {c.Why}"); q.Options = wrong.Take(3).Select(x => new Choice(x.Name, 0)).Append(new(lib.OpName(c.Op), 3)).ToList(); q.Shuffle(r); l.Add(q); } }
            if (g.Alts.Count > 0) { var c = g.Alts[0]; var wrong = peers.Where(x => g.Alts.All(z => z.Op != x.Id) && !lib.JobsOf(x.Id).Any(j => j.Value >= 2 && lib.JobsOf(o.Id).GetValueOrDefault(j.Key) >= 2)).ToList(); if (wrong.Count >= 3) { var q = Q("swap", "replacements", $"{o.Name} is banned. Who covers the job best?", $"{lib.OpName(c.Op)}. {c.Change}"); q.Options = wrong.Take(3).Select(x => new Choice(x.Name, 0)).Append(new(lib.OpName(c.Op), 3)).ToList(); q.Shuffle(r); l.Add(q); } }
        }
        r.Shuffle(l); return l;
    }
    /// <summary>What one player of a strategy has to do, phase by phase. Wrong answers are the jobs of the other four, so it checks who does what.</summary>
    public static List<Question> Duties(SiegeLibrary lib, SiegeMap m, SiegeSite s, Strategy p, int seat, ulong seed)
    {
        var r = new Rng(seed); var l = new List<Question>(); if (seat < 0 || seat >= p.Team.Count) return l; var t = p.Team[seat]; string op = lib.OpName(t.Op), role = RoleKind.Get(t.Role, p.Attack)?.Name.ToLowerInvariant() ?? "player"; var others = p.Team.Where(x => x != t).ToList();
        void Q(string id, string ask, string right, IEnumerable<string> wrong, string why) { var w = wrong.Where(x => x != "" && x != right).Distinct().ToList(); if (right == "" || w.Count < 2) return; r.Shuffle(w); var q = new Question { Id = $"{p.Id}/{seat + 1}/{id}", Kind = "duty", Map = m.Id, Site = s.Id, Side = p.Side, Op = t.Op, Strategy = p.Id, Role = t.Role, Topic = "responsibility", State = $"{p.Name} on {s.Name}. You play {op}, {role}.", Ask = ask, Why = why, Options = w.Take(3).Select(x => new Choice(x, 0)).Append(new(right, 3)).ToList() }; q.Shuffle(r); l.Add(q); }
        for (int i = 0; i < 4; i++) { int k = i; Q("phase" + i, i switch { 0 => "What is your job in preparation?", 1 => "What do you do early in the round?", 2 => "What do you do in the middle of the round?", _ => "What do you do late in the round?" }, t.Phase(i), others.Select(x => x.Phase(k)), $"The plan for this phase: {p.Phase(i)}"); }
        Q("say", "Which call is yours to make?", t.Say, others.Select(x => x.Say), t.Job); if (p.Turns.Count >= 3) { var c = p.Turns[r.Int(p.Turns.Count)]; Q("turn", $"{Board.If(c.If)}, what does the plan say?", c.Do, p.Turns.Where(x => x != c).Select(x => x.Do), "This is one of the changes the plan prepares for. The others belong to different situations."); }
        if (t.Alt != "") Q("swap", $"{op} is banned. Which operator takes over your part?", lib.OpName(t.Alt), lib.Side(p.Attack).Where(x => p.Team.All(y => y.Op != x.Id) && lib.Guide(t.Op)?.Alts.All(y => y.Op != x.Id) != false && x.Id != t.Alt).OrderBy(_ => r.Unit()).Take(3).Select(x => x.Name), t.Swap); return l;
    }
    /// <summary>What someone should be able to do after learning a strategy, taken from the plan itself.</summary>
    public static List<string> Goals(SiegeLibrary lib, Strategy p)
    {
        var l = new List<string> { "Do your own part in all four phases without looking at the sheet.", $"Say which of the five carries each job: {string.Join(", ", p.Team.Select(t => $"{lib.OpName(t.Op)} {RoleKind.Get(t.Role, p.Attack)?.Name.ToLowerInvariant()}"))}." };
        if (p.Turns.Count > 0) l.Add($"Know at once what changes in this case: {Low(lib, p.Turns[0].If.TrimEnd('.'))}."); if (p.Team.FirstOrDefault(t => t.Alt != "") is { } a) l.Add($"Play it without {lib.OpName(a.Op)}, with {lib.OpName(a.Alt)} instead."); l.Add($"Explain how the other side beats it: {Low(lib, p.Beat)}"); return l;
    }
    /// <summary>The start of a sentence in small letters, unless it is a name.</summary>
    static string Low(SiegeLibrary lib, string s) { string w = new(s.TakeWhile(char.IsLetter).ToArray()); return s.Length < 2 || char.IsUpper(s[1]) || lib.Loadouts.Operators.Any(o => o.Name.StartsWith(w, StringComparison.Ordinal)) || lib.Maps.Any(m => m.Rooms.Any(r => r.Room.Name.StartsWith(w, StringComparison.Ordinal))) ? s : char.ToLowerInvariant(s[0]) + s[1..]; }
    static string Hide(string s, string name) => s.Replace(name + "'s", "Their").Replace(name, "This operator");

    /// <summary>Puts questions the player gets wrong first, then ones they have not seen, then the rest. A right answer moves it back.</summary>
    public static List<Question> Order(List<Question> all, IReadOnlyList<LearnRecord> log, int n, ulong seed)
    {
        var r = new Rng(seed); var last = new Dictionary<string, (double Mark, int Ago, int Tries)>(); for (int i = log.Count - 1, ago = 0; i >= 0; i--, ago++) if (log[i].Item != "" && !log[i].Typed) { if (last.TryGetValue(log[i].Item, out var x)) last[log[i].Item] = (x.Mark, x.Ago, x.Tries + 1); else last[log[i].Item] = (log[i].Mark, ago, 1); }
        var l = all.Select(q => (q, w: last.TryGetValue(q.Id, out var x) ? x.Mark < 0.6 ? 3 - Math.Min(0.5, 1.0 / (1 + x.Ago)) * 4 : 0.2 + Math.Min(0.9, x.Ago / 150.0) : 1.5)).Select(x => (x.q, w: x.w + r.Unit() * 0.9)).OrderByDescending(x => x.w).Select(x => x.q).ToList(); var o = new List<Question>(); var seen = new HashSet<string>(); foreach (var q in l) if (seen.Add(q.Id)) { o.Add(q); if (o.Count == n) break; } return Mixed(o, r.Next());
    }
}

// ---- Situations that change ----
public sealed class SpanDef { public string Id { get; set; } = ""; public int Lo { get; set; } public int Hi { get; set; } public int Step { get; set; } = 1; }
public sealed class RuleDef { public string When { get; set; } = ""; public int Mark { get; set; } public string Good { get; set; } = ""; public string Bad { get; set; } = ""; }
public sealed class MoveDef { public string Do { get; set; } = ""; public int Mark { get; set; } public string Good { get; set; } = ""; public string Bad { get; set; } = ""; /// <summary>Changes the mark when the round looks like this. The first match counts.</summary>
    public List<RuleDef> Rules { get; set; } = new(); }
public sealed class SituationDef { public string Id { get; set; } = ""; public string Side { get; set; } = "attack"; public string Topic { get; set; } = ""; public string Name { get; set; } = ""; public List<SpanDef> Vars { get; set; } = new(); public string State { get; set; } = ""; public string Ask { get; set; } = ""; public List<MoveDef> Moves { get; set; } = new(); public string More { get; set; } = ""; public string Assume { get; set; } = ""; /// <summary>What changes the answer, each with its condition, so the explanation can name the ones that would.</summary>
    public List<IfDo> Flips { get; set; } = new(); }
public sealed class SituationDoc { public string Schema { get; set; } = ""; public string Checked { get; set; } = ""; /// <summary>Wording that depends on a number: the first entry is for 0, the second for 1, the last for everything above.</summary>
    public Dictionary<string, List<string>> Words { get; set; } = new(); public List<SituationDef> Situations { get; set; } = new(); }
public static class Situations
{
    public static readonly (string Id, string Name)[] Topics = { ("attacking", "Attacking decisions"), ("defending", "Defending decisions"), ("clutch", "Clutch situations"), ("ahead", "Playing with more players"), ("behind", "Playing with fewer players"), ("time", "Using the clock"), ("utility", "Using gadgets"), ("objective", "Bomb and plant decisions"), ("team", "Working with teammates"), ("information", "Handling information"), ("audio", "Reading sounds") };
    static readonly Lazy<SituationDoc> built = new(() => Json.Parse<SituationDoc>(SiegeLibrary.Text("siege/situations.json"))); public static SituationDoc Doc => put ?? built.Value; static SituationDoc? put; public static List<SituationDef> All => Doc.Situations;
    /// <summary>Reads conditions such as "time&lt;30 &amp;&amp; foes&gt;=2". Only names, whole numbers, comparisons, &amp;&amp; and || are understood.</summary>
    public static bool Holds(string c, IReadOnlyDictionary<string, int> v) => c.Split("||").Any(o => o.Split("&&").All(t => { t = t.Trim(); foreach (var op in new[] { ">=", "<=", "!=", "==", ">", "<" }) { int i = t.IndexOf(op, StringComparison.Ordinal); if (i < 0) continue; int L(string s) { s = s.Trim(); return int.TryParse(s, out var n) ? n : v.TryGetValue(s, out var x) ? x : throw new FormatException($"unknown name '{s}'"); } int a = L(t[..i]), b = L(t[(i + op.Length)..]); return op switch { ">=" => a >= b, "<=" => a <= b, "!=" => a != b, "==" => a == b, ">" => a > b, _ => a < b }; } throw new FormatException($"cannot read '{t}'"); }));
    /// <summary>Takes an installed update into use when it is sound, or goes back to the built-in one.</summary>
    public static List<string> Use(SituationDoc? d) { var old = put; put = d; if (d == null) return new(); List<string> e; try { e = d.Situations.Count == 0 ? new() { "The file has no situations." } : Check(d); } catch (Exception x) when (x is NullReferenceException or ArgumentException or InvalidOperationException or ArithmeticException or FormatException) { e = new() { "Part of the file is empty or not valid." }; } if (e.Count > 0) put = old; return e; }
    static string Fill(string s, IReadOnlyDictionary<string, int> v) { if (!s.Contains('{')) return Cap(s); foreach (var (k, w) in Doc.Words) if (s.Contains("{" + k + "}") && v.TryGetValue(k.Split('|')[0], out var n)) s = s.Replace("{" + k + "}", w[Math.Clamp(n, 0, w.Count - 1)]); foreach (var (k, x) in v) { s = s.Replace("{" + k + "|s}", x == 1 ? "" : "s").Replace("{" + k + "}", x.ToString()).Replace("{" + k + "|word}", x is >= 0 and <= 5 ? new[] { "no", "one", "two", "three", "four", "five" }[x] : x.ToString()); } return Cap(s); }
    static string Cap(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"(^|(?<=[.?!] ))[a-z]", m => m.Value.ToUpperInvariant());
    public static Question Make(SituationDef d, ulong seed)
    {
        for (int t = 0; ; t++)
        {
            var r = new Rng(Rng.Hash(seed, (ulong)t)); var v = d.Vars.ToDictionary(x => x.Id, x => x.Lo + x.Step * r.Int((x.Hi - x.Lo) / x.Step + 1)); var q = new Question { Id = $"sit/{d.Id}", Kind = "sense", Side = d.Side, Topic = d.Topic, State = Fill(d.State, v), Ask = Fill(d.Ask, v), More = Fill(d.More, v), Why = Fill(d.Assume, v), Flip = string.Join(" ", d.Flips.Where(f => !Holds(f.If, v)).Select(f => Fill(f.Do, v)).Take(2)) };
            foreach (var m in d.Moves) { var rule = m.Rules.FirstOrDefault(x => Holds(x.When, v)); q.Options.Add(new(Fill(m.Do, v), rule?.Mark ?? m.Mark, Fill(rule is { Good: not "" } ? rule.Good : m.Good, v), Fill(rule is { Bad: not "" } ? rule.Bad : m.Bad, v))); } if (q.Best < 2 && t < 40) continue; q.Shuffle(r); return q;
        }
    }
    public static List<string> Check(SituationDoc doc)
    {
        var e = new List<string>(); if (doc.Situations.Select(s => s.Id).Distinct().Count() != doc.Situations.Count) e.Add("two situations share an id"); foreach (var d in doc.Situations) { void T(bool ok, string s) { if (!ok) e.Add($"{d.Id}: {s}"); } T(d.Side is "attack" or "defend" && Topics.Any(t => t.Id == d.Topic), "side or topic"); T(d.Moves.Count is >= 3 and <= 5, "needs three to five moves"); T(d.State != "" && d.Ask != "" && d.More != "" && d.Assume != "" && d.Flips.Count >= 1, "explanation is missing"); if (!d.Vars.All(v => v.Hi >= v.Lo && v.Step > 0 && v.Lo > -100000 && v.Hi < 100000)) { T(false, "ranges"); continue; } var marks = new HashSet<string>(); try { for (ulong s = 0; s < 120; s++) { var q = Make(d, s); T(q.Best >= 2, "has no reasonable answer"); T(q.Options.Count(o => o.Mark == 3) <= 2, "too many best answers"); T(!(q.State + q.Ask + q.More + q.Why + q.Flip + string.Concat(q.Options.Select(o => o.Text + o.Good + o.Bad))).Contains('{'), "a value was not filled in"); marks.Add(string.Join(",", q.Options.OrderBy(o => o.Text, StringComparer.Ordinal).Select(o => o.Mark))); } } catch (FormatException x) { e.Add($"{d.Id}: {x.Message}"); } T(marks.Count >= 2, "the best answer never changes"); } return e.Distinct().ToList();
    }
}
