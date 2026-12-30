using System.Text;
namespace Arcminute.Core;

/// <summary>Measures how often the decision rules are right, using simulated players whose best setting is known.</summary>
public static class Study
{
    public sealed class SimPlayer
    {
        public double Best = 1, Curve = 60, Noise = 4.5, SkillNoise = 6, Learn, Fatigue, OutlierRate, InvalidRate, MissShare; public double AccDrop; public Dictionary<string, double> Shift = new();
    }
    /// <summary>One block. Curve is the score lost at a log gain ratio of 1. Noise is between-block variation of one skill.</summary>
    /// <summary>Test blocks hold 80% of the rounds of a short run, and quick ones 60%, so each one varies more.</summary>
    public const double TestNoise = 1.12, QuickNoise = 1.3;
    static BlockResult Block(BlockPlan b, TestSession s, SimPlayer p, Rng r, int n)
    {
        double x = Math.Log(s.Cands[b.Cand].Ratio) - Math.Log(p.Best) - p.Shift.GetValueOrDefault(b.Skill), layout = 3 * new Rng(b.Seed).Gauss(), sc = 62 - p.Curve * x * x + layout + p.SkillNoise * (s.Kind == TestKind.Quick ? QuickNoise : TestNoise) * r.Gauss() + p.Learn * (1 - Math.Exp(-n / 25.0)) - p.Fatigue * Math.Max(0, n - 25) / 50.0; if (r.Unit() < p.OutlierRate) sc -= 25 * r.Unit(); if (p.MissShare > 0) sc = sc * (1 - p.MissShare) + (r.Unit() < p.MissShare ? -10 : 0); double gainUp = Math.Log(s.Cands[b.Cand].Ratio); return new() { Plan = b, Score = Math.Clamp(sc, 0, 100), Accuracy = Num.Clamp01(0.7 - p.AccDrop * gainUp + 0.06 * r.Gauss()), Speed = 0.6, Trials = 6, Invalid = r.Unit() < p.InvalidRate ? "simulated interruption" : null };
    }
    public static TestSession RunOne(SimPlayer p, ulong seed, TestKind kind, Rules? rules = null, PlayerProfile? prof = null, bool morePairs = false)
    {
        prof ??= new() { MeasuredGain = 0.025, PadCm = 60 }; var legal = Experiment.LegalFor(prof); var s = Experiment.Create(kind, prof, new() { ["flick"] = 1, ["tracking"] = 1, ["precision"] = 1 }, new() { ["flick"] = "shared.flick_field", ["tracking"] = "shared.crossing_rail", ["precision"] = "shared.fine_marks" }, seed, legal, rules: rules); var r = new Rng(Rng.Hash(seed, 99)); int n = 0;
        while (true) { while (Experiment.Next(s, legal, prof) is { } b) { s.Done.Add(Block(b, s, p, r, n++)); if (n > 600) break; } if (!s.Extended && Experiment.ExtensionRatio(s, legal) is double er) { s.Extended = true; Experiment.AddCand(s, er, "extend", legal, prof); continue; } var d = Experiment.Decide(s); if (!morePairs || d.Verdict != Verdict.MoreData || !Experiment.CanAddPairs(s)) return s; Experiment.AddPairs(s); }
    }
    public static readonly (string Name, SimPlayer P, string Expect)[] Cases =
    {
        ("Clear optimum, 25% faster", new() { Best = 1.25, Curve = 260 }, "try"), ("Clear optimum, 25% slower", new() { Best = 0.8, Curve = 260 }, "try"), ("Modest optimum, 20% faster", new() { Best = 1.2, Curve = 180 }, "any"), ("Clear optimum, uneven player", new() { Best = 1.25, Curve = 260, SkillNoise = 11 }, "any"),
        ("Flat performance", new() { Curve = 0 }, "keep"), ("Noisy tie", new() { Curve = 0, SkillNoise = 12 }, "keep"), ("Already at the best", new() { Best = 1, Curve = 200 }, "keep"), ("High miss rate", new() { Curve = 0, MissShare = 0.5, SkillNoise = 10 }, "keep"), ("Learning during the test, flat", new() { Curve = 0, Learn = 15 }, "keep"), ("Fatigue during the test, flat", new() { Curve = 0, Fatigue = 15 }, "keep"), ("Outliers, flat", new() { Curve = 0, OutlierRate = 0.12 }, "keep"), ("15% interrupted blocks, flat", new() { Curve = 0, InvalidRate = 0.15 }, "keep"),
        ("Faster scores better, accuracy falls", new() { Best = 1.3, Curve = 220, AccDrop = 0.6 }, "guard"), ("Best is beyond the range, faster", new() { Best = 1.9, Curve = 90 }, "try"), ("Skills disagree", new() { Curve = 200, Shift = new() { ["flick"] = 0.25, ["precision"] = -0.25 } }, "keep"),
    };
    public sealed record Row(string Name, string Expect, double Try, double Keep, double More, double False, double Near, double MeanRatio);
    /// <summary>A false change is a recommendation whose true average score is not better than the original setting by at least 1 point.</summary>
    public static List<Row> Table(int n, ulong seedBase, TestKind kind, bool morePairs, Rules? rules = null) => Cases.AsParallel().AsOrdered().Select(c =>
    {
        int t = 0, k = 0, m = 0, f = 0, near = 0; double rs = 0; for (int i = 0; i < n; i++) { var s = RunOne(c.P, seedBase + (ulong)i * 104729, kind, rules, null, morePairs); var v = s.Decision!; if (v.Verdict == Verdict.Try) { t++; double r = s.Cands[v.Winner].Ratio; rs += r; double gain = c.P.Curve == 0 ? 0 : new[] { "flick", "tracking", "precision" }.Average(q => { double b = Math.Log(c.P.Best) + c.P.Shift.GetValueOrDefault(q); return c.P.Curve * (b * b - Math.Pow(Math.Log(r) - b, 2)); }); if (gain < 1) f++; if (Math.Abs(Math.Log(r / c.P.Best)) < 0.16) near++; } else if (v.Verdict == Verdict.Keep) k++; else m++; } return new Row(c.Name, c.Expect, t / (double)n, k / (double)n, m / (double)n, f / (double)n, t > 0 ? near / (double)t : double.NaN, t > 0 ? rs / t : double.NaN);
    }).ToList();
    public static int Run(int n, bool tuning, string outp)
    {
        var sb = new StringBuilder(); ulong sd = tuning ? 1UL : 900_000_001UL; foreach (var (kind, more) in new[] { (TestKind.Full, false), (TestKind.Full, true), (TestKind.Quick, false) }) { sb.AppendLine($"\n### {kind}{(more ? ", taking every offer of more pairs" : "")}\n\n| Simulated player | Try | Keep | More data | False change | Near the true best | Mean ratio |\n| --- | ---: | ---: | ---: | ---: | ---: | ---: |"); foreach (var r in Table(n, sd, kind, more)) sb.AppendLine($"| {r.Name} | {r.Try:P0} | {r.Keep:P0} | {r.More:P0} | {r.False:P1} | {(double.IsNaN(r.Near) ? "" : r.Near.ToString("P0"))} | {(double.IsNaN(r.MeanRatio) ? "" : r.MeanRatio.ToString("0.00"))} |"); } Console.WriteLine(sb); if (outp != "") File.WriteAllText(outp, $"# Decision study\n\n{n} simulated tests per row. {(tuning ? "Tuning" : "Validation")} seeds, kept apart from {(tuning ? "validation" : "tuning")}.\n{sb}"); return 0;
    }
}
public static class PaceTable
{
    /// <summary>Measures how much of each window ordinary play uses, so that shown durations match real ones. People are given 15% more than the simulated player.</summary>
    public static double Measure(DrillDef d, int runs = 4) { double act = 0, fix = 0, open = 0; for (ulong i = 1; i <= (ulong)runs; i++) { var s = Scenario.Build(d, Level.Standard, i * 7919); act += Bot.Run(s, new AimSettings { GainH = 0.03, GainV = 0.03 }, i).T; fix += s.FixedSeconds; open += s.OpenSeconds; } return open < 1 ? 1 : Math.Round(Math.Clamp((act - fix) / open * 1.15, 0.08, 1), 2); }
    public static int Write(string path) { var t = Catalogue.Packs.SelectMany(p => p.Drills).AsParallel().AsOrdered().Select(d => (d.Id, V: Measure(d))).ToList(); File.WriteAllText(path, "{\n" + string.Join(",\n", t.Select(x => $"  \"{x.Id}\": {x.V.ToString(System.Globalization.CultureInfo.InvariantCulture)}")) + "\n}\n"); Console.WriteLine($"{t.Count} drills -> {path}"); return 0; }
}
public static class AimCurve
{
    /// <summary>Plays calibration drills at many gains with the full simulation to confirm that scores respond to sensitivity.</summary>
    public static int Run(int n)
    {
        var gains = new[] { 0.5, 0.65, 0.75, 0.87, 1, 1.15, 1.33, 1.6, 2.2, 3 }; Console.WriteLine("drill                 " + string.Join("", gains.Select(g => $"{g,7:0.00}")));
        foreach (var id in new[] { "shared.flick_field", "shared.crossing_rail", "shared.fine_marks", "shared.pair_switch", "r6siege.two_heights", "r6siege.slit_hold" }) { var d = Catalogue.Find(id)!.Value.Drill; var r = gains.AsParallel().AsOrdered().Select(g => { var v = Enumerable.Range(0, n).Select(i => Bot.Play(Scenario.Build(d, Level.Standard, (ulong)i + 5, "short"), new AimSettings { GainH = 0.03 * g, GainV = 0.03 * g }, (ulong)i).Score / 10).ToList(); return (Num.Mean(v), Num.Sd(v)); }).ToList(); Console.WriteLine($"{id,-22}" + string.Join("", r.Select(x => $"{x.Item1,7:0.0}"))); Console.WriteLine($"{"  block sd",-22}" + string.Join("", r.Select(x => $"{x.Item2,7:0.0}"))); } return 0;
    }
}
