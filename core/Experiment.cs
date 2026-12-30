namespace Arcminute.Core;

public enum TestKind { Quick, Full, Scope, Retest }
public enum Verdict { Pending, Try, Keep, MoreData }

public sealed class Candidate
{
    public int Id { get; set; } public double Ratio { get; set; } = 1; public double GainH { get; set; } public double GainV { get; set; }
    /// <summary>For a scope test, the sight ratio under test. Hipfire stays fixed.</summary>
    public double SightRatio { get; set; } public double? Value { get; set; } public double? ValueV { get; set; } public bool Baseline { get; set; } public string Stage { get; set; } = "search";
}
public sealed class BlockPlan
{
    public int Index { get; set; } public string Phase { get; set; } = "search"; public int Cand { get; set; } public string Skill { get; set; } = ""; public string Drill { get; set; } = ""; public ulong Seed { get; set; } public bool Mirror { get; set; }
    /// <summary>Blocks that share a Set used matched layouts and are compared with each other.</summary>
    public int Set { get; set; } public int Order { get; set; } public bool Settle { get; set; } public int Attempt { get; set; }
}
public sealed class BlockResult
{
    public BlockPlan Plan { get; set; } = new(); public double Score { get; set; } public double Speed { get; set; } = double.NaN; public double Accuracy { get; set; } = double.NaN; public int Trials { get; set; } public string? Invalid { get; set; } public RunSummary? Summary { get; set; } public string? ReplayId { get; set; }
}
public sealed class Rules
{
    /// <summary>Tuned with "arcminute-tool tune" and checked on separate seeds with "arcminute-tool study". See docs/ALGORITHM.md for the measured error rates.</summary>
    public int Version { get; set; } = 2; public double MinEffect { get; set; } = 3.0; public double NoiseShare { get; set; } = 0.3; public double AccuracyGuard { get; set; } = 0.05; public double KTry { get; set; } = 2.45; /// <summary>Added per extra pair, because looking again and again raises the chance of a lucky result.</summary>
    public double KLook { get; set; } = 0.07; public double KKeep { get; set; } = 0.9; public double KQuick { get; set; } = 2.8; public double PriorSd { get; set; } = 5.0; public double PriorWeight { get; set; } = 3;
    public double PairShare { get; set; } = 0.7; public double InvalidShare { get; set; } = 0.25; public int StartPairs { get; set; } = 4; public int MaxPairs { get; set; } = 10; public int PairStep { get; set; } = 2;
}
public sealed class SkillChange { public string Skill { get; set; } = ""; public double Weight { get; set; } public double Before { get; set; } public double After { get; set; } public double SpeedBefore { get; set; } public double SpeedAfter { get; set; } public double AccBefore { get; set; } public double AccAfter { get; set; } }
public sealed class Decision
{
    public Verdict Verdict { get; set; } public int Winner { get; set; } = -1; public int Rival { get; set; } = -1; public bool Preliminary { get; set; } public double Change { get; set; } public double Low { get; set; } public double High { get; set; } public double Needed { get; set; }
    public int Pairs { get; set; } public int PairsBetter { get; set; } public int BlocksUsed { get; set; } public int BlocksDropped { get; set; } public string Strength { get; set; } = ""; public string Reason { get; set; } = ""; public List<string> Notes { get; set; } = new(); public List<SkillChange> Skills { get; set; } = new();
    /// <summary>Tested candidates whose results were within the smallest useful difference of the best one.</summary>
    public List<int> Comparable { get; set; } = new(); public bool EdgeOfRange { get; set; } public bool AccuracyTrade { get; set; } public string? NextStep { get; set; }
}
public sealed class TestSession
{
    public int V { get; set; } = 1; public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12]; public TestKind Kind { get; set; } public ulong Seed { get; set; } public string Started { get; set; } = ""; public string ProfileId { get; set; } = ""; public string ProfileName { get; set; } = ""; public string GameId { get; set; } = ""; public string? SightId { get; set; } public double Dpi { get; set; } public Level Level { get; set; } = Level.Standard;
    public Dictionary<string, double> Weights { get; set; } = new(); public Dictionary<string, string> Drills { get; set; } = new(); public List<Candidate> Cands { get; set; } = new(); public List<BlockResult> Done { get; set; } = new(); public Rules Rules { get; set; } = new();
    public int Finalist { get; set; } = -1; public int TargetPairs { get; set; } public bool Extended { get; set; } public bool WantsExtension { get; set; } public string? BlindPreference { get; set; } public Decision? Decision { get; set; } public string? SourceSession { get; set; } public bool Vertical { get; set; } public double MinRatio { get; set; } = 0.5; public double MaxRatio { get; set; } = 2;
    public Candidate Base => Cands.First(c => c.Baseline);
}

public static class Experiment
{
    /// <summary>Blocks of a quick check hold fewer rounds. Its answer is labelled as preliminary for that reason.</summary>
    public static string Variant(TestKind k) => k == TestKind.Quick ? "quick" : "test";
    /// <summary>Test blocks wait less before each target, and tracking rounds end sooner. Every setting in a test gets the same pace, so comparisons stay fair.</summary>
    public static LevelDef Pace(DrillDef d, string variant) => new() { Delay = 0.45, Window = d.Task.Mode != "track" ? 1 : variant switch { "warm" => 0.5, "quick" => 0.6, _ => 0.72 } };
    /// <summary>Seconds for one block as it is played in a test, with the short pause before it.</summary>
    public static double BlockSeconds(DrillDef d, string variant) => Scenario.Build(d, Level.Standard, 1, variant, false, Pace(d, variant)).EstimatedSeconds + (variant == "warm" ? 1 : LeadIn);
    /// <summary>Time for one setting: a settling run, every scored block, and a few seconds to start.</summary>
    public static double PassSeconds(IReadOnlyCollection<DrillDef> drills, TestKind k) => drills.Sum(d => BlockSeconds(d, Variant(k))) + drills.Average(d => BlockSeconds(d, "warm")) + BreakGuess;
    public const double LeadIn = 1.0, BreakGuess = 3;
    /// <summary>Blocks in the plan so far plus the usual size of phases that depend on earlier results.</summary>
    public static int ExpectedPasses(TestSession s) => s.Kind switch { TestKind.Quick => s.Cands.Count * 2, TestKind.Retest => s.TargetPairs * 2, _ => s.Cands.Count(c => c.Stage == "search") * 2 + (s.Cands.Any(c => c.Stage == "extend") ? 4 : 0) + (s.Cands.Any(c => c.Stage == "refine") ? s.Cands.Count(c => c.Stage == "refine") + 1 : s.Finalist >= 0 ? 0 : 3) + s.TargetPairs * 2 };
    public static readonly double[] FullRatios = { 0.75, 0.87, 1.0, 1.15, 1.33 }, QuickRatios = { 0.85, 1.0, 1.15 };

    /// <summary>Turns a gain ratio into something the game accepts, or null when it cannot be set. The identity is used for measured setups.</summary>
    public delegate (double H, double V, double? Value, double? ValueV)? Legaliser(double ratio);

    public static Legaliser LegalFor(PlayerProfile p)
    {
        double gh = p.GainH, gv = p.GainV; if (p.MeasuredGain != null || p.Game is not { } g || g.Hip.Model == "unknown" || p.Value is not double v0) return r => (gh * r, gv * r, null, null);
        return r =>
        {
            var a = p.Native(gh * r); if (a == null || a.Clamped) return null;
            if (Math.Abs(r - 1) < 1e-9) return (gh, gv, v0, p.ValueV);
            // Keep the player's own horizontal to vertical ratio when the game has separate sliders.
            if (g.Hip.VerticalSetting != null && p.ValueV is double) { var b = p.Native(gv * r, true); return b == null || b.Clamped ? null : (a.Gain, b.Gain, a.Value, b.Value); }
            return (a.Gain, gv * a.Gain / gh, a.Value, null);
        };
    }

    public static TestSession Create(TestKind kind, PlayerProfile p, Dictionary<string, double> weights, Dictionary<string, string> drills, ulong seed, Legaliser? legal = null, SightDef? sight = null, double? retestRatio = null, Rules? rules = null)
    {
        var s = new TestSession { Kind = kind, Seed = seed, ProfileId = p.Id, ProfileName = p.Name, GameId = p.GameId, Dpi = p.Dpi, Started = DateTime.UtcNow.ToString("o"), SightId = sight?.Id, Drills = drills, Rules = rules ?? new() };
        double sum = drills.Keys.Sum(k => Math.Max(0, weights.GetValueOrDefault(k, 1))); foreach (var k in drills.Keys) s.Weights[k] = sum > 0 ? Math.Max(0, weights.GetValueOrDefault(k, 1)) / sum : 1.0 / drills.Count;
        if (p.MinCm > 0) s.MaxRatio = Math.Min(s.MaxRatio, p.Cm360 / p.MinCm); if (p.MaxCm > 0) s.MinRatio = Math.Max(s.MinRatio, p.Cm360 / p.MaxCm);
        // A half turn has to fit on the pad, or the setting could never be used.
        if (sight == null && p.PadCm > 0) s.MinRatio = Math.Max(s.MinRatio, Math.Min(1, p.Cm360 / (2 * p.PadCm))); s.MaxRatio = Math.Max(1, s.MaxRatio);
        if (sight != null) { double baseR = p.SightRatioFor(sight); if (!double.IsFinite(baseR)) baseR = 1 / Adapter.ZoomOf(sight, p.VFov); legal = r => { if (sight.Model == "unknown") return (baseR * r, baseR * r, null, null); var n = Adapter.NearestSight(sight, baseR * r, p.VFov); if (Math.Abs(r - 1) < 1e-9) return (baseR, baseR, p.SightValues.GetValueOrDefault(sight.Id, sight.Default), null); return n == null || n.Clamped ? null : (n.Gain, n.Gain, n.Value, null); }; }
        legal ??= LegalFor(p); var ratios = kind switch { TestKind.Quick => QuickRatios, TestKind.Retest => new[] { 1.0, retestRatio ?? 1.0 }, _ => FullRatios };
        foreach (var r in ratios.OrderBy(r => r == 1 ? 0 : 1).ThenBy(r => r)) AddCand(s, r, "search", legal, p); s.TargetPairs = kind == TestKind.Quick ? 0 : s.Rules.StartPairs; if (kind == TestKind.Retest && s.Cands.Count > 1) s.Finalist = 1; return s;
    }
    /// <summary>Adds a candidate unless it is out of range or lands on a setting already in the test.</summary>
    public static Candidate? AddCand(TestSession s, double ratio, string stage, Legaliser legal, PlayerProfile p)
    {
        bool isBase = s.Cands.Count == 0; if (!isBase && (ratio < s.MinRatio - 1e-9 || ratio > s.MaxRatio + 1e-9)) return null; if (legal(ratio) is not { } l) { if (isBase) l = (p.GainH, p.GainV, p.Value, p.ValueV); else return null; }
        if (!double.IsFinite(l.H) || l.H <= 0) return null; double real = isBase ? 1 : l.H / (s.SightId != null ? s.Base.SightRatio : s.Base.GainH); if (s.Cands.Any(c => Math.Abs(c.Ratio / real - 1) < 0.015)) return null;
        var n = new Candidate { Id = s.Cands.Count, Ratio = real, GainH = s.SightId != null ? p.GainH : l.H, GainV = s.SightId != null ? p.GainV : l.V, SightRatio = s.SightId != null ? l.H : 0, Value = l.Value, ValueV = l.ValueV, Baseline = isBase, Stage = stage }; s.Cands.Add(n); return n;
    }

    // ---- Schedule. Pure function of the session, so an interrupted test resumes exactly. ----
    static ulong SeedFor(TestSession s, string phase, int set, string skill, int attempt) => Rng.Hash(Rng.Hash(phase + ":" + skill, s.Seed), (ulong)(set * 64 + attempt));
    static IEnumerable<BlockPlan> PassPlan(TestSession s, string phase, int set, IReadOnlyList<int> order, int firstIndex)
    {
        var skills = s.Drills.Keys.ToList(); int n = firstIndex, rot = set % skills.Count; for (int i = 0; i < order.Count; i++) for (int k = 0; k < skills.Count; k++) { var sk = skills[(k + rot) % skills.Count]; yield return new() { Index = n++, Phase = phase, Cand = order[i], Skill = sk, Drill = s.Drills[sk], Seed = SeedFor(s, phase, set, sk, 0), Mirror = (i + set) % 2 == 1, Set = set, Order = i, Settle = k == 0 }; }
    }
    static List<int> Order(TestSession s, IEnumerable<int> ids, int set, string phase)
    {
        // Odd passes run the previous order backwards, which cancels steady learning or fatigue across a pair of passes.
        var l = ids.ToList(); new Rng(Rng.Hash(phase, s.Seed + (ulong)(set / 2))).Shuffle(l); if (set % 2 == 1) l.Reverse(); return l;
    }
    public static List<BlockPlan> Schedule(TestSession s, Legaliser? legal = null, PlayerProfile? p = null)
    {
        var all = new List<BlockPlan>(); var valid = s.Done.Where(d => d.Invalid == null).ToList(); bool Has(BlockPlan b) => valid.Any(d => d.Plan.Index == b.Index);
        if (s.Kind != TestKind.Retest)
        {
            var ids = s.Cands.Where(c => c.Stage == "search").Select(c => c.Id).ToList(); for (int q = 0; q < 2; q++) all.AddRange(PassPlan(s, "search", q, Order(s, ids, q, "search"), all.Count)); if (s.Kind == TestKind.Quick || !all.All(Has)) return all;
            if (s.Cands.Any(c => c.Stage == "extend")) { var ex = new List<int> { Leader(s, new[] { "search" }), s.Cands.First(c => c.Stage == "extend").Id }.Distinct().ToList(); for (int q = 0; q < 2; q++) all.AddRange(PassPlan(s, "extend", q, Order(s, ex, q, "extend"), all.Count)); if (!all.All(Has)) return all; }
            if (!s.Cands.Any(c => c.Stage == "refine") && legal != null && p != null && s.Finalist < 0) { int lead = Leader(s, new[] { "search", "extend" }); double c0 = s.Cands[lead].Ratio; bool a = AddCand(s, c0 * 0.94, "refine", legal, p) != null, b = AddCand(s, c0 * 1.065, "refine", legal, p) != null; if (!a && !b) s.Finalist = lead; }
            var near = s.Cands.Where(c => c.Stage == "refine").Select(c => c.Id).ToList(); if (near.Count > 0) { int lead = Leader(s, new[] { "search", "extend" }); var r = near.Append(lead).Distinct().ToList(); all.AddRange(PassPlan(s, "refine", 0, Order(s, r, 0, "refine"), all.Count)); if (!all.All(Has)) return all; }
            if (s.Finalist < 0) s.Finalist = Leader(s, new[] { "search", "extend", "refine" });
        }
        if (s.Finalist > 0) for (int q = 0; q < s.TargetPairs; q++) { bool baseFirst = (q % 2 == 0) == (s.Seed % 2 == 0); all.AddRange(PassPlan(s, "validate", q, baseFirst ? new[] { 0, s.Finalist } : new[] { s.Finalist, 0 }, all.Count)); }
        return all;
    }
    /// <summary>The next block to play, or null when the test can be decided. An invalid block is replayed on a fresh layout.</summary>
    public static BlockPlan? Next(TestSession s, Legaliser? legal = null, PlayerProfile? p = null)
    {
        foreach (var b in Schedule(s, legal, p)) { var tries = s.Done.Where(d => d.Plan.Index == b.Index).ToList(); if (tries.Any(d => d.Invalid == null)) continue; if (tries.Count > 0) { b.Attempt = tries.Count; b.Seed = SeedFor(s, b.Phase, b.Set, b.Skill, b.Attempt); b.Settle = true; } return b; }
        return null;
    }

    // ---- Analysis ----
    static double Composite(TestSession s, IEnumerable<BlockResult> set, Func<BlockResult, double> f)
    {
        double sum = 0, w = 0; foreach (var b in set) { double v = f(b); if (!double.IsFinite(v)) continue; double k = s.Weights.GetValueOrDefault(b.Plan.Skill); sum += k * v; w += k; } return w > 0 ? sum / w : double.NaN;
    }
    /// <summary>Weighted score of every candidate in every matched pass, expressed against the average of that pass.</summary>
    public static Dictionary<int, List<double>> PassScores(TestSession s, string[] phases)
    {
        var o = new Dictionary<int, List<double>>(); var baseShift = new Dictionary<string, double>();
        foreach (var g in s.Done.Where(d => d.Invalid == null && phases.Contains(d.Plan.Phase)).GroupBy(d => (d.Plan.Phase, d.Plan.Set)))
        {
            var per = g.GroupBy(d => d.Plan.Cand).Where(c => c.Count() >= s.Drills.Count).ToDictionary(c => c.Key, c => Composite(s, c, b => b.Score)); if (per.Count == 0) continue;
            // Later passes only hold some candidates, so line passes up using candidates already measured.
            double shift; var known = per.Where(k => o.ContainsKey(k.Key) && g.Key.Phase != "search").ToList(); shift = known.Count > 0 ? known.Average(k => k.Value - o[k.Key].Average()) : per.Values.Average(); foreach (var k in per) { if (!o.TryGetValue(k.Key, out var l)) o[k.Key] = l = new(); l.Add(k.Value - shift); }
        }
        return o;
    }
    /// <summary>Best alternative to the baseline. Each mean is blended with a smooth curve through all candidates to damp lucky blocks.</summary>
    public static int Leader(TestSession s, string[] phases) { var e = Estimates(s, phases); var alt = e.Where(k => k.Key != 0).ToList(); return alt.Count == 0 ? 0 : alt.MaxBy(k => k.Value).Key; }
    public static Dictionary<int, double> Estimates(TestSession s, string[] phases)
    {
        var ps = PassScores(s, phases); var pts = ps.Select(k => (Id: k.Key, X: Math.Log(s.Cands[k.Key].Ratio), Y: k.Value.Average(), W: (double)k.Value.Count)).ToList(); var fit = pts.Count >= 4 ? Quad(pts.Select(p => (p.X, p.Y, p.W)).ToList()) : null;
        return pts.ToDictionary(p => p.Id, p => fit is { } f && f.C < 0 ? 0.4 * p.Y + 0.6 * (f.A + f.B * p.X + f.C * p.X * p.X) : p.Y);
    }
    static (double A, double B, double C)? Quad(List<(double X, double Y, double W)> p)
    {
        double s0 = 0, s1 = 0, s2 = 0, s3 = 0, s4 = 0, y0 = 0, y1 = 0, y2 = 0; foreach (var (x, y, w) in p) { double x2 = x * x; s0 += w; s1 += w * x; s2 += w * x2; s3 += w * x2 * x; s4 += w * x2 * x2; y0 += w * y; y1 += w * x * y; y2 += w * x2 * y; }
        double D(double a, double b, double c, double d, double e, double f, double g, double h, double i) => a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g); double det = D(s0, s1, s2, s1, s2, s3, s2, s3, s4); if (Math.Abs(det) < 1e-12) return null; return (D(y0, s1, s2, y1, s2, s3, y2, s3, s4) / det, D(s0, y0, s2, s1, y1, s3, s2, y2, s4) / det, D(s0, s1, y0, s1, s2, y1, s2, s3, y2) / det);
    }

    static (List<double> Diff, List<double> Acc, List<double> BaseVals) Pairs(TestSession s, string[] phases, int rival)
    {
        var d = new List<double>(); var a = new List<double>(); var bv = new List<double>();
        foreach (var g in s.Done.Where(x => x.Invalid == null && phases.Contains(x.Plan.Phase)).GroupBy(x => (x.Plan.Phase, x.Plan.Set))) { var b = g.Where(x => x.Plan.Cand == 0).ToList(); var r = g.Where(x => x.Plan.Cand == rival).ToList(); if (b.Count < s.Drills.Count || r.Count < s.Drills.Count) continue; double cb = Composite(s, b, x => x.Score); d.Add(Composite(s, r, x => x.Score) - cb); bv.Add(cb); double ca = Composite(s, r, x => x.Accuracy) - Composite(s, b, x => x.Accuracy); if (double.IsFinite(ca)) a.Add(ca); }
        return (d, a, bv);
    }

    /// <summary>
    /// Decide from paired differences. The spread of the differences is pulled towards a prior so that a few similar pairs
    /// cannot look more certain than they are. Low and High are internal limits, never shown as a confidence percentage.
    /// </summary>
    public static Decision Decide(TestSession s)
    {
        var R = s.Rules; bool quick = s.Kind == TestKind.Quick; var phases = quick ? new[] { "search" } : new[] { "validate" }; var o = new Decision { Preliminary = quick, BlocksUsed = s.Done.Count(d => d.Invalid == null), BlocksDropped = s.Done.Count(d => d.Invalid != null) };
        int rival = quick ? Leader(s, phases) : s.Finalist; o.Rival = rival; if (rival <= 0) { o.Verdict = s.Cands.Count < 2 ? Verdict.Keep : Verdict.MoreData; o.Winner = 0; o.Reason = s.Cands.Count < 2 ? "No other legal setting fits inside your limits, so there was nothing to compare." : "The test ended before an alternative could be compared."; return s.Decision = o; }
        var (d, acc, bv) = Pairs(s, phases, rival); int n = d.Count; o.Pairs = n; o.PairsBetter = d.Count(x => x > 0); Fill(s, o, rival, phases);
        if (o.BlocksDropped > R.InvalidShare * Math.Max(1, o.BlocksDropped + o.BlocksUsed)) { o.Verdict = Verdict.MoreData; o.Strength = "Too many interruptions"; o.Reason = $"{o.BlocksDropped} blocks were interrupted, so the comparison is not dependable."; o.NextStep = "Run the comparison again without interruptions."; return s.Decision = o; }
        if (n < (quick ? 2 : 3)) { o.Verdict = Verdict.MoreData; o.Strength = "Not enough data"; o.Reason = "There are too few complete comparisons to decide."; o.NextStep = "Finish the remaining pairs."; return s.Decision = o; }
        double mean = Num.Mean(d), sd = Math.Sqrt(((n - 1) * Math.Pow(Num.Sd(d), 2) + R.PriorWeight * R.PriorSd * R.PriorSd) / (n - 1 + R.PriorWeight)), se = sd / Math.Sqrt(n); double baseSd = bv.Count > 2 ? Num.Sd(bv) : 0, need = Math.Max(R.MinEffect, R.NoiseShare * baseSd); double kt = quick ? R.KQuick : R.KTry + R.KLook * Math.Max(0, n - R.StartPairs);
        o.Change = mean; o.Needed = need; o.Low = mean - kt * se; o.High = mean + R.KKeep * se; double am = acc.Count > 0 ? Num.Mean(acc) : 0; bool accBad = acc.Count > 0 && am < -R.AccuracyGuard && acc.Count(x => x < 0) >= 0.7 * acc.Count; o.AccuracyTrade = accBad; bool steady = o.PairsBetter >= R.PairShare * n;
        var tested = Estimates(s, new[] { "search", "extend", "refine" }); if (tested.Count > 0) { double top = tested.Values.Max(); o.Comparable = tested.Where(k => k.Value >= top - need).Select(k => k.Key).OrderBy(k => s.Cands[k].Ratio).ToList(); }
        double lo = s.Cands.Min(c => c.Ratio), hi = s.Cands.Max(c => c.Ratio); o.EdgeOfRange = s.Cands[rival].Ratio <= lo + 1e-9 || s.Cands[rival].Ratio >= hi - 1e-9;
        if (mean >= need && o.Low > 0 && steady && !accBad) { o.Verdict = Verdict.Try; o.Winner = rival; o.Strength = quick ? "Early sign" : o.Low > need ? "Clear" : "Good"; o.Reason = quick ? $"It scored higher than your current setting in both passes. A quick check cannot confirm that." : $"It beat your current setting in {o.PairsBetter} of {n} fresh comparisons, by more than the smallest difference worth changing for."; if (quick) o.NextStep = "Run the Full Test to confirm it."; if (o.EdgeOfRange && !quick) o.Notes.Add("This is the edge of the range you tested. A setting further out was not tested, so nothing is claimed about it."); }
        else if (mean >= need && o.Low > 0 && steady && accBad) { o.Verdict = Verdict.Keep; o.Winner = 0; o.Strength = "Trade-off"; o.Reason = "The alternative was faster overall but clearly less accurate, so the accuracy guard kept your current setting."; }
        else if (mean <= -need && mean + kt * se < 0) { o.Verdict = Verdict.Keep; o.Winner = 0; o.Strength = "Clear"; o.Reason = $"Your current setting beat the best alternative in {n - o.PairsBetter} of {n} comparisons."; }
        else if (o.High < need) { o.Verdict = Verdict.Keep; o.Winner = 0; o.Strength = quick ? "Early sign" : "Practical tie"; o.Reason = mean < 0 ? "The best alternative did not beat your current setting." : "The difference stayed below the smallest change worth making."; }
        else { o.Verdict = Verdict.MoreData; o.Winner = 0; double spread = Num.Sd(d); o.Strength = spread > 1.6 * R.PriorSd ? "Unstable" : "Undecided"; o.Reason = spread > 1.6 * R.PriorSd ? "The results swung too much from one pair to the next." : "An alternative may be better, but the difference is still too uncertain."; o.NextStep = quick ? "Run the Full Test." : n < R.MaxPairs ? $"Play {R.PairStep} more pairs, about {Math.Ceiling(R.PairStep * 1.4):0} minutes." : "Repeat the comparison on another day."; }
        return s.Decision = o;
    }
    static void Fill(TestSession s, Decision o, int rival, string[] phases)
    {
        foreach (var k in s.Drills.Keys) { var v = s.Done.Where(d => d.Invalid == null && phases.Contains(d.Plan.Phase) && d.Plan.Skill == k).ToList(); double M(int c, Func<BlockResult, double> f) { var a = v.Where(d => d.Plan.Cand == c).Select(f).Where(double.IsFinite).ToList(); return a.Count > 0 ? Num.Mean(a) : double.NaN; } o.Skills.Add(new() { Skill = k, Weight = s.Weights[k], Before = M(0, x => x.Score), After = M(rival, x => x.Score), SpeedBefore = M(0, x => x.Speed), SpeedAfter = M(rival, x => x.Speed), AccBefore = M(0, x => x.Accuracy), AccAfter = M(rival, x => x.Accuracy) }); }
        foreach (var k in o.Skills) { if (o.Skills.Any(j => j != k && j.After - j.Before > s.Rules.MinEffect) && k.After - k.Before < -s.Rules.MinEffect) o.Notes.Add($"{Skills.Label(k.Skill)} got worse on the alternative while another skill improved."); }
    }
    public static bool CanAddPairs(TestSession s) => s.Kind != TestKind.Quick && s.Finalist > 0 && s.TargetPairs < s.Rules.MaxPairs;
    public static void AddPairs(TestSession s) { s.TargetPairs = Math.Min(s.Rules.MaxPairs, s.TargetPairs + s.Rules.PairStep); s.Decision = null; }
    /// <summary>True when the search leader sits at the edge and one step further is still inside the comfort limits.</summary>
    public static double? ExtensionRatio(TestSession s, Legaliser legal)
    {
        if (s.Kind is TestKind.Quick or TestKind.Retest || s.Extended || s.Cands.Any(c => c.Stage != "search")) return null; int l = Leader(s, new[] { "search" }); if (l <= 0) return null; double r = s.Cands[l].Ratio, lo = s.Cands.Min(c => c.Ratio), hi = s.Cands.Max(c => c.Ratio), next = r >= hi - 1e-9 ? r * 1.15 : r <= lo + 1e-9 ? r / 1.15 : 0; return next > 0 && next >= s.MinRatio && next <= s.MaxRatio && legal(next) != null ? next : null;
    }
    public static AimSettings SettingsFor(TestSession s, Candidate c, AimSettings b, double sightZoom = 0)
    {
        var a = Json.Clone(b); a.GainH = c.GainH; a.GainV = c.GainV; if (s.SightId != null && sightZoom > 0) { a.Sights.RemoveAll(x => Math.Abs(x.Zoom - sightZoom) < 0.01); a.Sights.Add(new() { Zoom = sightZoom, RatioH = c.SightRatio, RatioV = c.SightRatio }); } return a;
    }
    /// <summary>Moves a scoped drill further away so that it looks the same size through any sight.</summary>
    public static DrillDef ForZoom(DrillDef d, double zoom)
    {
        double was = d.Weapons[0].Zoom, k = zoom / was; if (Math.Abs(k - 1) < 0.01) return d; var c = Json.Clone(d); c.Id = $"{d.Id}.z{zoom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}"; c.Weapons[0].Zoom = Math.Max(1, zoom); foreach (var a in c.Arena) a.At[2] *= k; if (c.Task.Gate != null) { c.Task.Gate[2] *= k; c.Task.Gate[3] /= k; } foreach (var w in c.Waves) foreach (var t in w.T) { t.Path.At[2] *= k; if (t.Path.To != null) t.Path.To[2] *= k; } return c;
    }
    public static BlockResult FromRun(BlockPlan p, RunSummary r, string? invalid) => new() { Plan = p, Score = r.Score / 10, Trials = r.Trials, Invalid = invalid ?? (r.Trials < 1 || r.Dropped > r.Trials ? "Too few valid trials" : null), Accuracy = double.IsFinite(r.FirstShot) ? r.FirstShot : r.OnTarget, Speed = double.IsFinite(r.FirstHit) ? r.FirstHit : r.Reacquire, Summary = r };
}

public static class Skills
{
    public static readonly string[] All = { "flick", "precision", "tracking", "switching", "burst", "projectile", "discipline", "movement" };
    public static string Label(string s) => s switch { "flick" => "Flicks", "precision" => "Precision", "tracking" => "Tracking", "switching" => "Target switching", "burst" => "Sustained fire", "projectile" => "Projectile lead", "discipline" => "Shot discipline", "movement" => "Aim while moving", "scope" => "Scoped aim", "transition" => "Scope entry", _ => s };
}
