public class ExperimentTests
{
    const ulong Validation = 700_000_001; static readonly PlayerProfile P = new() { MeasuredGain = 0.025, PadCm = 60 };
    static TestSession New(TestKind k, PlayerProfile? p = null, ulong seed = 11) => Experiment.Create(k, p ?? P, new() { ["flick"] = 1, ["tracking"] = 1, ["precision"] = 1 }, new() { ["flick"] = "shared.flick_field", ["tracking"] = "shared.crossing_rail", ["precision"] = "shared.fine_marks" }, seed);
    static BlockResult R(BlockPlan b, double score, double acc = 0.7) => new() { Plan = b, Score = score, Accuracy = acc, Trials = 6 };

    [Fact] public void SchedulesAreReproducibleAndCounterbalanced()
    {
        var a = New(TestKind.Full); var b = New(TestKind.Full); var pa = Experiment.Schedule(a); Assert.Equal(pa.Select(x => (x.Cand, x.Skill, x.Seed, x.Mirror)), Experiment.Schedule(b).Select(x => (x.Cand, x.Skill, x.Seed, x.Mirror))); Assert.Equal(30, pa.Count); var one = pa.Where(x => x.Set == 0 && x.Skill == "flick").Select(x => x.Cand).ToList(); var two = pa.Where(x => x.Set == 1 && x.Skill == "flick").Select(x => x.Cand).Reverse().ToList(); Assert.Equal(one, two);
        // Within a pass every candidate sees the same layouts, and each candidate settles once after the change.
        foreach (var g in pa.GroupBy(x => (x.Set, x.Skill))) Assert.Single(g.Select(x => x.Seed).Distinct()); Assert.All(pa.GroupBy(x => (x.Set, x.Cand)), g => Assert.Equal(1, g.Count(x => x.Settle)));
    }
    [Fact] public void QuickCheckMatchesTheDesign() { var s = New(TestKind.Quick); Assert.Equal(new[] { 1, 0.85, 1.15 }, s.Cands.Select(c => Math.Round(c.Ratio, 6))); Assert.Equal(18, Experiment.Schedule(s).Count); }
    [Fact] public void TestsFitTheirPromisedLength()
    {
        foreach (var g in Games.All) { var d = g.TestDrills.Values.Select(id => Catalogue.Find(id)!.Value.Drill).ToList(); double quick = Experiment.ExpectedPasses(New(TestKind.Quick)) * Experiment.PassSeconds(d, TestKind.Quick) / 60, full = Experiment.ExpectedPasses(New(TestKind.Full)) * Experiment.PassSeconds(d, TestKind.Full) / 60; Assert.True(quick is > 2 and < 3.8, $"{g.Id}: quick {quick:0.0} min"); Assert.True(full is > 10 and <= 15, $"{g.Id}: full {full:0.0} min"); }
        var scope = new[] { "shared.scope_marks", "shared.scope_track", "shared.scope_entry" }.Select(id => Catalogue.Find(id)!.Value.Drill).ToList(); double sm = Experiment.ExpectedPasses(New(TestKind.Scope)) * Experiment.PassSeconds(scope, TestKind.Scope) / 60; Assert.True(sm <= 16, $"scope {sm:0.0} min");
    }
    [Fact] public void ShownDurationsMatchOrdinaryPlay()
    {
        var off = Catalogue.Packs.SelectMany(p => p.Drills).AsParallel().Select(d => { double act = 0, est = 0; for (ulong i = 50; i < 53; i++) { var s = Scenario.Build(d, Level.Standard, i); est += s.EstimatedSeconds; act += Bot.Run(s, new AimSettings { GainH = 0.03, GainV = 0.03 }, i).T; } return (d.Id, R: est / act); }).Where(x => x.R is < 0.9 or > 1.25).ToList(); Assert.True(off.Count == 0, "Run arcminute-tool pace. " + string.Join(", ", off.Select(x => $"{x.Id} {x.R:0.00}")));
    }
    [Fact] public void CandidatesAreLegalAndDistinct()
    {
        var p = new PlayerProfile { GameId = "r6siege", Value = 5, ValueV = 5, Fov = 60, FovKind = "Vertical", PadCm = 100 }; var s = New(TestKind.Full, p); Assert.All(s.Cands, c => Assert.Equal(Math.Round(c.Value!.Value), c.Value.Value, 9)); Assert.Equal(s.Cands.Count, s.Cands.Select(c => c.Value).Distinct().Count()); Assert.True(s.Cands.Count < 5, "neighbouring ratios round to the same slider step"); var one = New(TestKind.Full, new() { GameId = "r6siege", Value = 1, ValueV = 1, Fov = 60, FovKind = "Vertical", PadCm = 100 }); var d = Experiment.Decide(one); Assert.Equal(one.Cands.Count < 2 ? Verdict.Keep : Verdict.MoreData, d.Verdict);
    }
    [Fact] public void ComfortAndPadLimitsAreRespected() { var p = new PlayerProfile { MeasuredGain = 0.025, Dpi = 800, PadCm = 20, MinCm = 38 }; var s = New(TestKind.Full, p); Assert.All(s.Cands, c => { double cm = Sens.Cm360(c.GainH, 800); Assert.True(cm >= 37.9 || c.Baseline); Assert.True(cm / 2 <= Math.Max(20, p.Cm360 / 2) + 0.3); }); }
    [Fact] public void ValidationUsesFreshLayoutsAndAlternatesOrder()
    {
        var s = Study.RunOne(new() { Best = 1.25, Curve = 260 }, 5, TestKind.Full); var search = s.Done.Where(d => d.Plan.Phase != "validate").Select(d => d.Plan.Seed).ToHashSet(); var val = s.Done.Where(d => d.Plan.Phase == "validate").ToList(); Assert.Equal(24, val.Count(d => d.Invalid == null)); Assert.All(val, d => Assert.DoesNotContain(d.Plan.Seed, search)); var firsts = val.GroupBy(d => d.Plan.Set).Select(g => g.First().Plan.Cand).ToList(); Assert.Equal(2, firsts.Count(f => f == 0)); Assert.All(val.GroupBy(d => d.Plan.Set), g => Assert.Equal(3, g.Select(d => d.Plan.Skill).Distinct().Count()));
    }
    [Fact] public void InvalidBlocksAreReplacedAndKept() { var s = New(TestKind.Quick); var b = Experiment.Next(s)!; s.Done.Add(new() { Plan = b, Invalid = "Window lost focus" }); var again = Experiment.Next(s)!; Assert.Equal(b.Index, again.Index); Assert.NotEqual(b.Seed, again.Seed); s.Done.Add(R(again, 3)); Assert.NotEqual(b.Index, Experiment.Next(s)!.Index); Assert.Equal(2, s.Done.Count); }
    [Fact] public void InterruptedSessionResumesAtTheSameBlock() { var s = New(TestKind.Full); for (int i = 0; i < 7; i++) s.Done.Add(R(Experiment.Next(s)!, 50 + i)); var t = System.Text.Json.JsonSerializer.Deserialize<TestSession>(System.Text.Json.JsonSerializer.Serialize(s, Json.Data), Json.Data)!; var a = Experiment.Next(s)!; var b = Experiment.Next(t)!; Assert.Equal((a.Index, a.Seed, a.Cand), (b.Index, b.Seed, b.Cand)); }

    static Decision Pairs(double[] diffs, double accAfter = 0.7)
    { var s = New(TestKind.Retest, null, 2); Experiment.AddCand(s, 1.15, "search", Experiment.LegalFor(P), P); s.Finalist = 1; s.TargetPairs = diffs.Length; while (Experiment.Next(s) is { } b) s.Done.Add(R(b, 60 + (b.Cand == 1 ? diffs[b.Set] : 0), b.Cand == 1 ? accAfter : 0.7)); return Experiment.Decide(s); }
    [Fact] public void ThreeOutcomes()
    {
        Assert.Equal(Verdict.Try, Pairs(new double[] { 9, 10, 8, 11 }).Verdict); Assert.Equal(Verdict.Keep, Pairs(new double[] { 0.5, -0.4, 0.3, -0.5 }).Verdict); Assert.Equal(Verdict.Keep, Pairs(new double[] { -9, -8, -10, -7 }).Verdict); var u = Pairs(new double[] { 18, -9, 16, -5 }); Assert.Equal(Verdict.MoreData, u.Verdict); Assert.NotNull(u.NextStep); var acc = Pairs(new double[] { 9, 10, 8, 11 }, 0.55); Assert.Equal(Verdict.Keep, acc.Verdict); Assert.True(acc.AccuracyTrade);
        Assert.Equal(Verdict.MoreData, Pairs(new double[] { 9 }).Verdict);
    }
    [Fact] public void NoConfidencePercentageIsShown() { foreach (var d in new[] { new double[] { 9, 10, 8, 11 }, new double[] { 0, 1, 0, -1 }, new double[] { 18, -9, 16, -5 } }) { var r = Pairs(d); Assert.DoesNotContain("%", r.Reason + r.Strength + r.NextStep); } }

    static (double Try, double Keep, double More, double False, double Near) Rates(string name, TestKind k = TestKind.Full, bool more = true) { var r = Table(k, more).First(x => x.Name == name); return (r.Try, r.Keep, r.More, r.False, r.Near); }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<(TestKind, bool), List<Study.Row>> cache = new(); static List<Study.Row> Table(TestKind k, bool m) => cache.GetOrAdd((k, m), _ => Study.Table(200, Validation, k, m));
    [Fact] public void FindsAClearOptimum() { foreach (var n in new[] { "Clear optimum, 25% faster", "Clear optimum, 25% slower" }) { var r = Rates(n); Assert.True(r.Try > 0.88, $"{n}: {r}"); Assert.True(r.Near > 0.9, $"{n}: {r}"); } }
    [Fact] public void RarelyChangesWithoutReason() { foreach (var n in new[] { "Flat performance", "Already at the best", "Learning during the test, flat", "Fatigue during the test, flat", "15% interrupted blocks, flat", "Skills disagree" }) { var r = Rates(n); Assert.True(r.False < 0.06, $"{n}: {r}"); } foreach (var n in new[] { "Noisy tie", "High miss rate", "Outliers, flat" }) { var r = Rates(n); Assert.True(r.False < 0.12, $"{n}: {r}"); } }
    [Fact] public void AccuracyGuardHolds() => Assert.True(Rates("Faster scores better, accuracy falls").Try < 0.05);
    [Fact] public void BoundaryOptimumIsNotOverclaimed() { var s = Study.RunOne(new() { Best = 1.9, Curve = 90 }, Validation, TestKind.Full); Assert.True(s.Cands.Max(c => c.Ratio) <= 1.33 * 1.15 * 1.07); if (s.Decision!.Verdict == Verdict.Try && s.Decision.EdgeOfRange) Assert.Contains(s.Decision.Notes, n => n.Contains("edge")); }
    /// <summary>End to end: real drills, real scoring, and a simulated hand whose settings are far from its best.</summary>
    [Fact] public void FullSimulationFindsABetterSetting()
    {
        int right = 0, wrong = 0; Parallel.For(0, 24, i => { var p = new PlayerProfile { MeasuredGain = 0.03 * 2.4, PadCm = 60 }; var s = New(TestKind.Full, p, Validation + (ulong)i); var legal = Experiment.LegalFor(p); while (s.Decision == null || s.Decision.Verdict == Verdict.Pending) { while (Experiment.Next(s, legal, p) is { } b) { var dr = Catalogue.Find(b.Drill)!.Value.Drill; var sc = Scenario.Build(dr, Level.Standard, b.Seed, "test", b.Mirror, Experiment.Pace(dr, "test")); s.Done.Add(Experiment.FromRun(b, Bot.Play(sc, Experiment.SettingsFor(s, s.Cands[b.Cand], p.Aim()), b.Seed ^ (ulong)i), null)); } var d = Experiment.Decide(s); if (d.Verdict == Verdict.MoreData && Experiment.CanAddPairs(s)) { Experiment.AddPairs(s); continue; } if (d.Verdict == Verdict.Try) { if (s.Cands[d.Winner].Ratio < 1) Interlocked.Increment(ref right); else Interlocked.Increment(ref wrong); } } }); Assert.Equal(0, wrong); Assert.True(right >= 12, $"found {right} of 24");
    }
    [Fact] public void ScopeTestHoldsHipfire() { var p = new PlayerProfile { GameId = "r6siege", Value = 10, ValueV = 10, Fov = 60, FovKind = "Vertical" }; var sight = p.Game!.Sights.First(x => x.Id == "2.5"); var s = Experiment.Create(TestKind.Scope, p, new() { ["scope"] = 1 }, new() { ["scope"] = "shared.scope_marks" }, 3, sight: sight); Assert.All(s.Cands, c => Assert.Equal(p.GainH, c.GainH)); Assert.Equal(50, s.Base.Value); Assert.True(s.Cands.Count == 5); double z = Adapter.ZoomOf(sight, p.VFov); var a = Experiment.SettingsFor(s, s.Cands[2], p.Aim(), z); Assert.Equal(s.Cands[2].SightRatio, a.SightRatio(z).H, 9); var d = Experiment.ForZoom(Catalogue.Find("shared.scope_marks")!.Value.Drill, z * 2); Assert.Equal(z * 2, d.Weapons[0].Zoom, 6); Assert.True(Bot.Play(Scenario.Build(d, Level.Standard, 1), p.Aim(), 1, b => b.Perfect = true).HitRate > 0.95); }
}
