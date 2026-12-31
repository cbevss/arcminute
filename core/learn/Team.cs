namespace Arcminute.Core.Learn;

/// <summary>What a player told us about themselves. Everything is optional.</summary>
public sealed class Seat
{
    public string Name { get; set; } = ""; public List<string> Likes { get; set; } = new(); public List<string> Roles { get; set; } = new(); /// <summary>Operators this player owns. Empty means all.</summary>
    public List<string> Owns { get; set; } = new(); public List<string> Lacks { get; set; } = new(); /// <summary>1 to 3. How much they want to rely on aim.</summary>
    public int Aim { get; set; } = 2; /// <summary>1 to 3. How much they talk.</summary>
    public int Talk { get; set; } = 2; /// <summary>steady, aggressive or information.</summary>
    public string Style { get; set; } = "steady"; public string? Lock { get; set; }
}
public sealed class TeamAsk { public string Site { get; set; } = ""; public bool Attack { get; set; } = true; public string? Strategy { get; set; } public List<Seat> Seats { get; set; } = new(); public List<string> Bans { get; set; } = new(); public List<string> Enemy { get; set; } = new(); }
public sealed record Need(string Job, string Name, double Weight, string From);
public sealed record Pick(int Seat, string Op, string Role, List<string> Why);
public sealed class TeamPlan
{
    public List<Pick> Picks = new(); public double Score; public List<(Need Need, int Have, List<string> By)> Cover = new(); public List<string> Missing = new(), Overlap = new(), Weak = new(), Works = new(); public IEnumerable<string> Ops => Picks.Select(p => p.Op);
}

/// <summary>
/// Builds a five that works together. Nothing here is learned or random: each team is scored from the jobs a site needs, the jobs
/// each operator can do, the pairs our guides describe and what the players asked for, and the same question always gives the same answer.
/// </summary>
public sealed class TeamBuilder
{
    readonly SiegeLibrary lib; public TeamBuilder(SiegeLibrary l) => lib = l;
    /// <summary>What nearly every round needs, before the site has its say.</summary>
    static readonly Dictionary<string, double> attack = new() { ["wall"] = 2.6, ["clear"] = 1.9, ["scout"] = 1.6, ["flank"] = 1.5, ["entry"] = 1.5, ["plant"] = 1.1, ["soft"] = 0.9, ["cover"] = 0.8, ["hold"] = 0.7, ["emp"] = 0.6, ["hatch"] = 0.6 }, defence = new() { ["deny"] = 1.9, ["watch"] = 1.8, ["anchor"] = 1.7, ["slow"] = 1.4, ["stall"] = 1.3, ["catch"] = 1.1, ["drone"] = 1.1, ["roam"] = 1.1, ["block"] = 0.8, ["trap"] = 0.7, ["heal"] = 0.4 };
    static readonly HashSet<string> vital = new() { "wall", "scout", "clear", "flank", "deny", "watch", "anchor" };
    public string JobName(string j) => lib.Jobs.Jobs.FirstOrDefault(x => x.Id == j)?.Short ?? j;

    /// <summary>What this site asks for. The site's own plans and operator list raise the jobs they rely on.</summary>
    public List<Need> Needs(string site, bool atk, string? strategy = null)
    {
        var w = new Dictionary<string, double>(atk ? attack : defence); var from = w.Keys.ToDictionary(k => k, _ => "most rounds");
        if (lib.Site(site) is { } s)
        {
            var l = s.Site.Ops.Side(atk).Select(o => o.Op).ToList(); foreach (var k in w.Keys.ToList()) { double here = Share(l, k), all = Share(lib.Side(atk).Select(o => o.Id).ToList(), k); if (here > all * 1.25 && here > 0.2) { w[k] += Math.Min(1, (here - all) * 1.6); from[k] = $"the operators we suggest for {s.Site.Name}"; } }
            if (strategy != null && lib.Plan(strategy) is { } p && p.S.Attack == atk) foreach (var k in w.Keys.ToList()) { int have = p.S.Team.Sum(t => lib.JobsOf(t.Op).GetValueOrDefault(k)); if (have >= 3) { w[k] += 0.9; from[k] = $"the plan {p.S.Name}"; } else if (have == 0) w[k] *= 0.5; }
        }
        return w.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => new Need(x.Key, JobName(x.Key), Math.Round(x.Value, 2), from[x.Key])).ToList();
    }
    double Share(List<string> ops, string job) => ops.Count == 0 ? 0 : ops.Count(o => lib.JobsOf(o).GetValueOrDefault(job) >= 2) / (double)ops.Count;

    static double Filled(int have) => have >= 5 ? 1.15 : have >= 3 ? 1 : have == 2 ? 0.72 : have == 1 ? 0.38 : 0;
    double OpWorth(string op, string site, bool atk, IReadOnlyList<string> enemy, List<string>? why = null)
    {
        double v = 0; if (lib.Site(site) is { } s) { if (s.Site.Ops.Side(atk).FirstOrDefault(o => o.Op == op) is { } o) { v += 1.1; why?.Add(o.Why); } int plans = s.Site.Side(atk).Count(p => p.Team.Any(t => t.Op == op)); if (plans > 0) { v += 0.25 * plans; why?.Add($"Used in {plans} of our {s.Site.Side(atk).Count()} plans for this side of the site."); } int seen = lib.RoundsFor(s.Map, s.Site).Count(r => (r.Win == "attack") == atk && r.Seen.Any(x => x.Op == op)); if (seen > 0) { v += Math.Min(0.4, 0.15 * seen); why?.Add($"Did something that mattered in {seen} of the professional rounds we recorded here."); } }
        if (lib.Guide(op) is { } g) foreach (var e in enemy) { if (g.Beats.FirstOrDefault(b => b.Op == e) is { } b) { v += 0.7; why?.Add($"Good into {lib.OpName(e)}. {b.Why}"); } if (g.LosesTo.FirstOrDefault(b => b.Op == e) is { } l) { v -= 0.6; why?.Add($"Struggles against {lib.OpName(e)}. {l.Why}"); } } return v;
    }
    double Pair(string a, string b) { double v = 0; if (lib.Guide(a)?.Pairs.Any(p => p.Op == b) == true) v += 0.35; if (lib.Guide(b)?.Pairs.Any(p => p.Op == a) == true) v += 0.35; return v; }
    bool Allowed(Seat s, string op) => !s.Lacks.Contains(op) && (s.Owns.Count == 0 || s.Owns.Contains(op)) && (s.Lock == null || s.Lock == op);
    double SeatFit(Seat s, string op, bool atk, List<string>? why = null)
    {
        double v = 0; if (s.Lock == op) { v += 3; why?.Add($"{Who(s)} locked this pick."); } int i = s.Likes.IndexOf(op); if (i >= 0) { v += 1.7 - Math.Min(0.8, i * 0.2); if (s.Lock != op) why?.Add($"{Who(s)} likes playing {lib.OpName(op)}."); }
        var roles = Roles(op, atk); if (s.Roles.Any(roles.Contains)) { v += 0.9; why?.Add($"Fits the {RoleKind.Get(s.Roles.First(roles.Contains), atk)?.Name.ToLowerInvariant()} role {Who(s)} asked for."); } else if (s.Roles.Count > 0) v -= 0.4;
        if (lib.Guide(op) is { } g) { if (g.Aim - s.Aim > 0) { v -= 0.45 * (g.Aim - s.Aim); why?.Add("Asks for more aim than this player wanted."); } if (g.Team - s.Talk > 0) { v -= 0.45 * (g.Team - s.Talk); why?.Add("Needs more talking than this player prefers."); } }
        var j = lib.JobsOf(op); if (s.Style == "aggressive" && (j.GetValueOrDefault("entry") >= 2 || j.GetValueOrDefault("roam") >= 2)) v += 0.5; if (s.Style == "information" && (j.GetValueOrDefault("scout") >= 2 || j.GetValueOrDefault("watch") >= 2)) v += 0.5; return v;
    }
    static string Who(Seat s) => s.Name.Trim() == "" ? "This player" : s.Name.Trim();

    static readonly (string Role, string Job)[] atkRoles = { ("breach", "wall"), ("entry", "entry"), ("second", "entry"), ("intel", "scout"), ("flank", "flank"), ("clear", "clear"), ("clear", "emp"), ("vertical", "soft"), ("support", "cover"), ("support", "plant"), ("flex", "hold"), ("breach", "hatch") }, defRoles = { ("deny", "deny"), ("anchor", "anchor"), ("intel", "watch"), ("projectile", "catch"), ("area", "slow"), ("roam", "roam"), ("shallow", "roam"), ("anchor2", "stall"), ("area", "trap"), ("support", "block"), ("support", "heal"), ("flex", "drone") };
    /// <summary>Roles an operator can fill, best first.</summary>
    public List<string> Roles(string op, bool atk) { var j = lib.JobsOf(op); return (atk ? atkRoles : defRoles).Where(r => j.GetValueOrDefault(r.Job) >= 2).OrderByDescending(r => j[r.Job]).Select(r => r.Role).Distinct().ToList(); }

    public List<string> Problems(TeamAsk a)
    {
        var e = new List<string>(); if (a.Seats.Count is < 1 or > 5) e.Add("A team has one to five players."); var locks = a.Seats.Where(s => s.Lock != null).Select(s => s.Lock!).ToList(); foreach (var g in locks.GroupBy(x => x)) if (g.Count() > 1) e.Add($"{lib.OpName(g.Key)} is locked by {g.Count()} players. Only one can play them.");
        foreach (var s in a.Seats) if (s.Lock is { } l) { if (lib.Op(l) is not { } o) e.Add($"{Who(s)} locked an operator that does not exist."); else if (o.Attack != a.Attack) e.Add($"{o.Name} plays the other side."); else if (a.Bans.Contains(l)) e.Add($"{o.Name} is banned, so {Who(s)} needs another pick."); else if (s.Lacks.Contains(l) || s.Owns.Count > 0 && !s.Owns.Contains(l)) e.Add($"{Who(s)} does not have {o.Name}."); } return e;
    }
    /// <summary>The best teams for a request, the first being the recommendation. Each later one differs by at least two operators.</summary>
    public List<TeamPlan> Build(TeamAsk a, int want = 3)
    {
        if (Problems(a).Count > 0) return new(); var seats = a.Seats.ToList(); int n = seats.Count; var ops = lib.Side(a.Attack).Select(o => o.Id).Where(o => !a.Bans.Contains(o) && seats.Any(s => Allowed(s, o))).ToArray(); if (ops.Length < n) return new();
        var needs = Needs(a.Site, a.Attack, a.Strategy); int m = needs.Count, c = ops.Length; var job = new int[c, m]; for (int i = 0; i < c; i++) for (int k = 0; k < m; k++) job[i, k] = lib.JobsOf(ops[i]).GetValueOrDefault(needs[k].Job); var team = a.Strategy != null && lib.Plan(a.Strategy) is { } sp ? sp.S.Team.Select(t => t.Op).ToHashSet() : new HashSet<string>();
        var own = ops.Select(o => OpWorth(o, a.Site, a.Attack, a.Enemy) + (team.Contains(o) ? 1.4 : 0) + seats.Where(s => Allowed(s, o)).Max(s => SeatFit(s, o, a.Attack)) * 0.8).ToArray(); var pair = new double[c, c]; for (int i = 0; i < c; i++) for (int j = 0; j < c; j++) if (i != j) pair[i, j] = Pair(ops[i], ops[j]);
        var must = seats.Where(s => s.Lock != null).Select(s => Array.IndexOf(ops, s.Lock)).ToHashSet(); if (must.Contains(-1)) return new(); int free = n - must.Count; var pool = Enumerable.Range(0, c).Where(i => !must.Contains(i)).ToArray(); var heap = new PriorityQueue<int[], double>(); const int Keep = 400; var pick = new int[n]; must.CopyTo(pick, 0); var sum = new int[n + 1, m]; for (int k = 0; k < m; k++) sum[must.Count, k] = must.Sum(i => job[i, k]);
        void Go(int d, int from, double val)
        {
            if (d == n) { double v = val; for (int k = 0; k < m; k++) v += needs[k].Weight * Filled(sum[n, k]) * 1.6; if (heap.Count < Keep) heap.Enqueue((int[])pick.Clone(), v); else if (heap.TryPeek(out _, out var lo) && v > lo) { heap.Dequeue(); heap.Enqueue((int[])pick.Clone(), v); } return; }
            for (int q = from; q <= pool.Length - (n - d); q++) { int i = pool[q]; pick[d] = i; double v = val + own[i]; for (int j = 0; j < d; j++) v += pair[i, pick[j]]; for (int k = 0; k < m; k++) sum[d + 1, k] = sum[d, k] + job[i, k]; Go(d + 1, q + 1, v); }
        }
        double start = must.Sum(i => own[i]); Go(must.Count, 0, start); var found = new List<TeamPlan>(); while (heap.TryDequeue(out var t, out _)) { var p = Seatings(t.Select(i => ops[i]).ToArray(), a, needs); if (p != null) found.Add(p); }
        var best = new List<TeamPlan>(); foreach (var p in found.OrderByDescending(p => p.Score).ThenBy(p => string.Join(",", p.Ops.OrderBy(x => x, StringComparer.Ordinal)), StringComparer.Ordinal)) { if (best.All(b => p.Ops.Except(b.Ops).Count() >= Math.Min(2, Math.Max(1, free)))) best.Add(Explain(p, a, needs)); if (best.Count >= want) break; } return best;
    }
    TeamPlan? Seatings(string[] ops, TeamAsk a, List<Need> needs)
    {
        int n = ops.Length; double top = double.NegativeInfinity; int[]? best = null; var fit = new double[n, n]; for (int s = 0; s < n; s++) for (int o = 0; o < n; o++) fit[s, o] = Allowed(a.Seats[s], ops[o]) && !a.Seats.Where((x, i) => i != s).Any(x => x.Lock == ops[o]) ? SeatFit(a.Seats[s], ops[o], a.Attack) : -1e6; var perm = new int[n]; var used = new bool[n];
        void Go(int s, double v) { if (v < -1e5) return; if (s == n) { if (v > top + 1e-9) { top = v; best = (int[])perm.Clone(); } return; } for (int o = 0; o < n; o++) if (!used[o]) { used[o] = true; perm[s] = o; Go(s + 1, v + fit[s, o]); used[o] = false; } } Go(0, 0); if (best == null) return null;
        var p = new TeamPlan { Score = Math.Round(Rate(ops, a, needs) + top, 4) }; for (int s = 0; s < n; s++) p.Picks.Add(new(s, ops[best[s]], "", new())); return p;
    }
    double Rate(IReadOnlyList<string> ops, TeamAsk a, List<Need> needs) { double v = 0; foreach (var k in needs) v += k.Weight * Filled(ops.Sum(o => lib.JobsOf(o).GetValueOrDefault(k.Job))) * 1.6; for (int i = 0; i < ops.Count; i++) { v += OpWorth(ops[i], a.Site, a.Attack, a.Enemy); for (int j = 0; j < i; j++) v += Pair(ops[i], ops[j]); } return v; }

    /// <summary>Checks a five the player put together themselves, in the same words as a generated one.</summary>
    public TeamPlan Review(TeamAsk a, IReadOnlyList<string> ops) { var needs = Needs(a.Site, a.Attack, a.Strategy); var p = new TeamPlan { Score = Math.Round(Rate(ops, a, needs), 4) }; for (int i = 0; i < ops.Count; i++) p.Picks.Add(new(i, ops[i], "", new())); return Explain(p, a, needs); }
    TeamPlan Explain(TeamPlan p, TeamAsk a, List<Need> needs)
    {
        var ops = p.Ops.ToList(); foreach (var k in needs) { var by = ops.Where(o => lib.JobsOf(o).GetValueOrDefault(k.Job) > 0).OrderByDescending(o => lib.JobsOf(o)[k.Job]).ToList(); p.Cover.Add((k, by.Sum(o => lib.JobsOf(o)[k.Job]), by)); }
        var taken = new HashSet<string>(); foreach (int i in Enumerable.Range(0, p.Picks.Count).OrderBy(i => Roles(p.Picks[i].Op, a.Attack).Count)) { var roles = Roles(p.Picks[i].Op, a.Attack); var s = i < a.Seats.Count ? a.Seats[p.Picks[i].Seat] : new Seat(); var r = roles.FirstOrDefault(x => s.Roles.Contains(x) && !taken.Contains(x)) ?? roles.FirstOrDefault(x => !taken.Contains(x)) ?? (taken.Contains("flex") ? "support" : "flex"); taken.Add(r); p.Picks[i] = p.Picks[i] with { Role = r }; }
        foreach (var q in p.Picks) { var mine = p.Cover.Where(c => c.By.Contains(q.Op)).OrderByDescending(c => lib.JobsOf(q.Op)[c.Need.Job] * c.Need.Weight).ToList(); if (mine.Count > 0) q.Why.Add($"Brings {Join(mine.Take(3).Select(c => c.Need.Name))}."); foreach (var c in mine.Where(c => c.By.Count == 1 && c.Need.Weight >= 1.4)) q.Why.Add($"The only one here who covers {c.Need.Name}, so staying alive matters."); OpWorth(q.Op, a.Site, a.Attack, a.Enemy, q.Why); if (q.Seat < a.Seats.Count) SeatFit(a.Seats[q.Seat], q.Op, a.Attack, q.Why); foreach (var o in ops) if (lib.Guide(q.Op)?.Pairs.FirstOrDefault(x => x.Op == o) is { } w) { q.Why.Add($"With {lib.OpName(o)}: {w.Why}"); p.Works.Add($"{lib.OpName(q.Op)} and {lib.OpName(o)}. {w.Why}"); } }
        foreach (var c in p.Cover) { if (c.Have < (vital.Contains(c.Need.Job) ? 2 : 1) && c.Need.Weight >= 1.3) p.Missing.Add(c.Have == 0 ? $"Your team has no {c.Need.Name}." : $"Your team has no reliable {c.Need.Name}. {lib.OpName(c.By[0])} can only help a little."); }
        foreach (var c in p.Cover) { var strong = c.By.Where(o => lib.JobsOf(o)[c.Need.Job] == 3).ToList(); if (strong.Count >= 2 && p.Missing.Count > 0) { var gap = p.Cover.Where(x => x.Have < 2 && x.Need.Weight >= 1.3).Select(x => x.Need.Name).FirstOrDefault(); if (gap != null) p.Overlap.Add($"{Join(strong.Select(lib.OpName))} cover the same job, {c.Need.Name}, while {gap} is thin."); } else if (strong.Count >= 3) p.Overlap.Add($"{Join(strong.Select(lib.OpName))} all bring {c.Need.Name}. One of them could cover something else."); }
        foreach (var o in ops) { var lone = p.Cover.Where(c => c.Need.Weight >= 1.5 && c.By.Count(b => lib.JobsOf(b)[c.Need.Job] >= 2) == 1 && lib.JobsOf(o).GetValueOrDefault(c.Need.Job) >= 2).Select(c => c.Need.Name).ToList(); if (lone.Count > 0) p.Weak.Add($"If {lib.OpName(o)} falls early, you lose {Join(lone)}."); } foreach (var g in ops.SelectMany(o => lib.Guide(o)?.LosesTo.Select(l => (o, l.Op)) ?? Enumerable.Empty<(string o, string Op)>()).GroupBy(x => x.Op).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).Take(2)) p.Weak.Add($"{lib.OpName(g.Key)} is awkward for {Join(g.Select(x => lib.OpName(x.o)))}."); return p;
    }
    static string Join(IEnumerable<string> l) { var a = l.ToList(); return a.Count switch { 0 => "", 1 => a[0], _ => string.Join(", ", a.Take(a.Count - 1)) + " and " + a[^1] }; }
    /// <summary>What one swap would change, in both directions.</summary>
    public string Swap(string from, string to)
    {
        var x = lib.JobsOf(from); var y = lib.JobsOf(to); var up = y.Where(k => k.Value > x.GetValueOrDefault(k.Key)).OrderByDescending(k => k.Value - x.GetValueOrDefault(k.Key)).Select(k => JobName(k.Key)).Take(2).ToList(); var down = x.Where(k => k.Value > y.GetValueOrDefault(k.Key)).OrderByDescending(k => k.Value - y.GetValueOrDefault(k.Key)).Select(k => JobName(k.Key)).Take(2).ToList();
        var s = $"Taking {lib.OpName(to)} instead of {lib.OpName(from)}" + (up.Count > 0 && down.Count > 0 ? $" would improve {Join(up)} but reduce {Join(down)}." : up.Count > 0 ? $" would add {Join(up)}." : down.Count > 0 ? $" would cost you {Join(down)}." : " changes little on paper."); return lib.Guide(from)?.Alts.FirstOrDefault(q => q.Op == to) is { } g ? s + " " + g.Change : s;
    }
    /// <summary>The best few replacements for one seat, keeping the other four.</summary>
    public List<(string Op, double Gain, string Why)> Swaps(TeamPlan p, TeamAsk a, int pick, int want = 4)
    {
        var needs = Needs(a.Site, a.Attack, a.Strategy); var ops = p.Ops.ToList(); double now = Rate(ops, a, needs); var seat = pick < a.Seats.Count ? a.Seats[p.Picks[pick].Seat] : new Seat(); return lib.Side(a.Attack).Select(o => o.Id).Where(o => !ops.Contains(o) && !a.Bans.Contains(o) && !seat.Lacks.Contains(o) && (seat.Owns.Count == 0 || seat.Owns.Contains(o))).Select(o => { var l = ops.ToList(); l[pick] = o; return (o, Math.Round(Rate(l, a, needs) - now + (SeatFit(seat, o, a.Attack) - SeatFit(seat, ops[pick], a.Attack)) * 0.5, 3), Swap(ops[pick], o)); }).OrderByDescending(x => x.Item2).ThenBy(x => x.o, StringComparer.Ordinal).Take(want).ToList();
    }

    // ---- One pick at a time ----
    public sealed class PickAsk { public string Site { get; set; } = ""; public bool Attack { get; set; } = true; public List<string> Team { get; set; } = new(); public List<string> Bans { get; set; } = new(); /// <summary>Operators you can play. Empty means all.</summary>
        public List<string> Owns { get; set; } = new(); public List<string> Enemy { get; set; } = new(); public string Style { get; set; } = "steady"; public int Size { get; set; } = 5; public string? Role { get; set; } public int Skill { get; set; } = 2; public int Talk { get; set; } = 2; }
    public sealed record Advice(string Op, double Points, List<(double Points, string Why)> Parts, string Cost);
    public List<Advice> Recommend(PickAsk a)
    {
        var needs = Needs(a.Site, a.Attack); var l = new List<Advice>(); foreach (var o in lib.Side(a.Attack)) { if (a.Team.Contains(o.Id) || a.Bans.Contains(o.Id) || a.Owns.Count > 0 && !a.Owns.Contains(o.Id)) continue; l.Add(Judge(o.Id, a, needs)); } return l.OrderByDescending(x => x.Points).ThenBy(x => x.Op, StringComparer.Ordinal).ToList();
    }
    Advice Judge(string op, PickAsk a, List<Need> needs)
    {
        var parts = new List<(double, string)>(); void P(double v, string s) { if (Math.Abs(v) > 0.01) parts.Add((Math.Round(v, 2), s)); } var j = lib.JobsOf(op); double gain = 0; var fills = new List<(string Name, double V)>(); foreach (var k in needs) { int have = a.Team.Sum(t => lib.JobsOf(t).GetValueOrDefault(k.Job)), mine = j.GetValueOrDefault(k.Job); double v = k.Weight * (Filled(have + mine) - Filled(have)); if (v > 0.05) fills.Add((k.Name, v)); gain += v; }
        fills = fills.OrderByDescending(f => f.V).ToList(); P(gain, fills.Count > 0 ? (a.Team.Count > 0 ? "Adds what the team still lacks: " : "Brings what this site needs: ") + Join(fills.Take(3).Select(f => f.Name)) + "." : "Adds little the team does not already have."); var same = needs.Where(k => j.GetValueOrDefault(k.Job) == 3 && a.Team.Sum(t => lib.JobsOf(t).GetValueOrDefault(k.Job)) >= 3).Select(k => k.Name).ToList(); if (same.Count > 0) P(-0.6, $"The team already has {Join(same)}.");
        if (lib.Site(a.Site) is { } s) { if (s.Site.Ops.Side(a.Attack).FirstOrDefault(x => x.Op == op) is { } o) P(1.1, o.Why); int seen = lib.RoundsFor(s.Map, s.Site).Count(r => (r.Win == "attack") == a.Attack && r.Seen.Any(x => x.Op == op)); if (seen > 0) P(Math.Min(0.4, 0.15 * seen), $"Mattered in {seen} of the professional rounds we recorded on this site."); }
        var g = lib.Guide(op); if (g != null) { foreach (var t in a.Team) if (g.Pairs.FirstOrDefault(x => x.Op == t) is { } w) P(0.5, $"Works with {lib.OpName(t)}. {w.Why}"); foreach (var e in a.Enemy) { if (g.Beats.FirstOrDefault(x => x.Op == e) is { } b) P(0.8, $"Good into {lib.OpName(e)}. {b.Why}"); if (g.LosesTo.FirstOrDefault(x => x.Op == e) is { } c) P(-0.8, $"Struggles against {lib.OpName(e)}. {c.Why}"); } if (g.Aim > a.Skill) P(-0.5 * (g.Aim - a.Skill), "Asks for more aim than you said you are comfortable with."); if (g.Team > a.Talk) P(-0.5 * (g.Team - a.Talk), "Depends on teammates who talk."); if (a.Size <= 2) P((g.Solo - 2) * 0.6, g.Solo >= 3 ? "Does not depend on the rest of the team." : "Hard to use well without a team."); else if (a.Size == 5) P((g.Five - 2) * 0.4, g.Five >= 3 ? "Gets better with a full team." : "Offers a full team less than others."); }
        if (a.Role != null) { var r = Roles(op, a.Attack); if (r.Contains(a.Role)) P(1.2, $"Fits the {RoleKind.Get(a.Role, a.Attack)?.Name.ToLowerInvariant()} role."); else P(-1, "Does not fit the role you asked for."); } if (a.Style == "aggressive" && Math.Max(j.GetValueOrDefault("entry"), j.GetValueOrDefault("roam")) >= 2) P(0.8, "Suits an aggressive style."); if (a.Style == "information" && Math.Max(j.GetValueOrDefault("scout"), j.GetValueOrDefault("watch")) >= 2) P(0.8, "Suits playing for information."); return new(op, Math.Round(parts.Sum(p => p.Item1), 2), parts, g?.Weak.FirstOrDefault() ?? "");
    }
    /// <summary>The best pick of each kind for the same question. There is no single best operator, so each comes with what it costs.</summary>
    public List<(string Kind, Advice Pick)> Kinds(PickAsk a)
    {
        var all = Recommend(a); var r = new List<(string, Advice)>(); int J(string op, params string[] k) => k.Max(x => lib.JobsOf(op).GetValueOrDefault(x)); void Best(string name, Func<string, bool> f, Func<Advice, double>? by = null) { var l = all.Where(x => f(x.Op)).OrderByDescending(x => x.Points + (by?.Invoke(x) ?? 0)).ToList(); if (l.Count > 0) r.Add((name, l[0])); }
        Best("Best overall here", _ => true); Best("Best support", o => J(o, "plant", "cover", "emp", "clear", "catch", "heal", "block", "deny") >= 2 && J(o, "entry", "roam") <= 1); Best("Best aggressive pick", o => J(o, "entry", "roam") >= 2, x => J(x.Op, "entry", "roam") * 0.4); Best("Best for information", o => J(o, "scout", "watch") >= 3); if (all.Count > 1) r.Add(("Best alternative", all[1])); Best("Best while learning", o => lib.Guide(o) is { } g && g.Aim <= 2 && g.Team == 1, x => 0.5); if (r.All(x => x.Item1 != "Best while learning")) Best("Best while learning", o => lib.Guide(o) is { } g && g.Aim + g.Team <= 4); Best("Best for a team that talks", o => lib.Guide(o)?.Five == 3, x => (lib.Guide(x.Op)?.Team ?? 0) * 0.3); Best("Best alone", o => lib.Guide(o)?.Solo == 3); return r;
    }
}
