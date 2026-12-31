public class SensitivityTests
{
    [Fact] public void SyntheticFixture() { Assert.Equal(45.72, Sens.Cm360(0.025, 800), 10); Assert.Equal(22.86, Sens.Cm360(0.05, 800), 10); Assert.Equal(22.86, Sens.Cm360(0.025, 1600), 10); Assert.Equal(0.025, Sens.GainFrom(45.72, 800), 12); }
    [Theory, InlineData(0, 800), InlineData(-1, 800), InlineData(double.NaN, 800), InlineData(double.PositiveInfinity, 800), InlineData(0.02, 0), InlineData(0.02, double.NaN), InlineData(5, 800)]
    public void RejectsImpossible(double g, double d) => Assert.Throws<ArgumentOutOfRangeException>(() => Sens.Cm360(g, d));
    [Fact] public void MeasuredTurn() { Assert.Equal(0.025, Sens.GainMeasured(90, 11.43, 800), 10); var ok = Sens.Measured(new[] { (180.0, 22.86, true), (180.0, 22.9, false) }, 800); Assert.True(ok.Ok); var bad = Sens.Measured(new[] { (180.0, 22.86, true), (180.0, 25.0, false) }, 800); Assert.False(bad.Ok); Assert.True(bad.LeftRightGap > 0.05); Assert.False(Sens.Measured(new[] { (180.0, 22.86, true) }, 800).Ok); }

    // Known projection values worked out by hand: 103 horizontal at 16:9 is 70.53 vertical; 90 at 4:3 is 106.26 at 16:9.
    [Fact] public void ProjectionConventions()
    {
        Assert.Equal(70.53, Fov.Vertical(103, FovKind.Horizontal, 16 / 9.0), 2); Assert.Equal(106.26, Fov.Horizontal(90, FovKind.Hor43, 16 / 9.0), 2); Assert.Equal(73.74, Fov.Vertical(90, FovKind.Hor43, 21 / 9.0), 2); Assert.Equal(90, Fov.Horizontal(90, FovKind.Hor43, 4 / 3.0), 9);
        foreach (var (_, a) in Aspect.Common) foreach (var k in Enum.GetValues<FovKind>()) foreach (var f in new[] { 40.0, 60, 75, 90, 110 }) Assert.Equal(f, Fov.FromVertical(Fov.Vertical(f, k, a), k, a), 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => Fov.Vertical(180, FovKind.Vertical, 1.7)); Assert.Throws<ArgumentOutOfRangeException>(() => Fov.Vertical(0, FovKind.Vertical, 1.7));
    }
    [Fact] public void ExtremeFovStaysFinite() { foreach (var f in new[] { 1.0, 10, 150, 178 }) { double v = Fov.Vertical(f, FovKind.Horizontal, 32 / 9.0); Assert.InRange(v, 0.1, 179); Assert.True(double.IsFinite(Fov.MatchRatio(v, Fov.Zoomed(v, 12), 1.78))); } }
    [Fact] public void MatchRatioIsFocalAtCentre() { Assert.Equal(1 / 2.5, Fov.MatchRatio(70, Fov.Zoomed(70, 2.5), 0), 9); Assert.InRange(Fov.MatchRatio(70, Fov.Zoomed(70, 2.5), 1.0), 1 / 2.5, 40 / 70.0 + 0.1); }

    // CS zoom ratio that gives a centre match for a 40 degree zoom from 90 is 0.818933. This is a published third-party figure.
    [Fact] public void PublishedZoomRatioMatchesCentre() { var cs = Games.Find("cs2")!; var awp = cs.Sights.First(s => s.Id == "awp1"); double v = Fov.Vertical(90, FovKind.Hor43, 16 / 9.0); Assert.Equal(1 / Adapter.ZoomOf(awp, v), Adapter.SightRatio(awp, 0.818933, v), 5); }
    // Overwatch players use 37.89 for a centre match on the 30 degree scope from 103.
    [Fact] public void PublishedOverwatchScopeMatch() { var s = Games.Find("overwatch2")!.Sights.First(x => x.Id == "scope"); Assert.Equal(1 / s.Zoom, Adapter.SightRatio(s, 37.89, 70.53), 3); }
    // Siege: slider 50 with the default factor is a centre match at any view setting.
    [Fact] public void SiegeOptics()
    {
        var g = Games.Find("r6siege")!; foreach (var s in g.Sights.Where(s => s.Model == "fovmult")) foreach (var v in new[] { 60.0, 75, 90 }) { Assert.Equal(1, Adapter.SightRatio(s, 50, v) * Adapter.ZoomOf(s, v), 9); Assert.Equal(Math.Tan(s.FovMult * v / 2 * Math.PI / 180) / Math.Tan(v / 2 * Math.PI / 180), Adapter.SightRatio(s, 50, v), 9); }
        Assert.Equal(new[] { "1.0", "2.5", "3.5", "8.0" }, g.Sights.Select(s => s.Id)); Assert.All(g.Sights, s => Assert.Equal("practice", s.Claim)); Assert.All(g.Sights, s => Assert.NotNull(s.Note)); Assert.InRange(Sens.Cm360(Adapter.Forward(g.Hip, 10, null, g.Options, 60), 800), 19.94, 19.96); Assert.Equal(2 * Adapter.Forward(g.Hip, 10, null, g.Options, 60), Adapter.Forward(g.Hip, 10, new Dictionary<string, double> { ["unit"] = 0.04 }, g.Options, 60), 12);
    }
    [Fact] public void ScopeAnswersStaySeparate() { var p = new PlayerProfile { GameId = "r6siege", Value = 10, ValueV = 10, Fov = 60, FovKind = "Vertical" }; var a = p.SightRatioFor(p.Game!.Sights[1]); p.SightValues["1.0"] = 80; Assert.Equal(a, p.SightRatioFor(p.Game.Sights[1])); Assert.NotEqual(p.SightRatioFor(p.Game.Sights[0]), a); }

    /// <summary>The values of a real menu: each magnification has its own, one value for all replaces them, and changing one splits them again.</summary>
    [Fact] public void EverySiegeSightHasItsOwnValue()
    {
        var p = new PlayerProfile { GameId = "r6siege", Dpi = 800, Value = 12, ValueV = 12, Fov = 90, FovKind = "Vertical", SightValues = { ["1.0"] = 62, ["2.5"] = 64, ["5.0"] = 99 } }; var g = p.Game!; double R(string id) { var s = g.Sights.First(x => x.Id == id); return p.Aim().SightRatio(Adapter.ZoomOf(s, p.VFov)).H * Adapter.ZoomOf(s, p.VFov); }
        Assert.Equal(1.24, R("1.0"), 9); Assert.Equal(1.28, R("2.5"), 9); Assert.Equal(1, R("3.5"), 9); Assert.Equal(1, R("8.0"), 9); Assert.Equal(4, p.Aim().Sights.Count); p.SightAll = 80; foreach (var s in g.Sights) Assert.Equal(1.6, R(s.Id), 9);
        p.SetSight(g.Sights[1], 30); Assert.Null(p.SightAll); Assert.Equal(.6, R("2.5"), 9); Assert.Equal(1.6, R("8.0"), 9);
    }

    public static IEnumerable<object[]> AllGames() => Games.All.Select(g => new object[] { g.Id });
    [Theory, MemberData(nameof(AllGames))] public void ForwardAndInverseAgreeAcrossTheSlider(string id)
    {
        var g = Games.Find(id)!; var h = g.Hip; Assert.True(h.Max > h.Min && h.Step > 0); double last = 0;
        for (int i = 0; i <= 60; i++) { double v = Adapter.Quantise(h.Min + (h.Max - h.Min) * i / 60, h.Min, h.Max, h.Step), f = Adapter.Forward(h, v, null, g.Options, g.Fov.Default); Assert.True(double.IsFinite(f) && f > 0); Assert.True(f >= last); last = f; if (f is < Sens.MinGain or > Sens.MaxGain) continue; Assert.Equal(v, Adapter.Inverse(h, f, null, g.Options, g.Fov.Default), 6); var n = Adapter.Nearest(g, f, null, g.Fov.Default)!; Assert.Equal(v, n.Value, 8); Assert.True(Math.Abs(n.ErrorPct) < 1e-6); }
    }
    [Fact] public void NearestReportsRoundingAndClamping() { var g = Games.Find("r6siege")!; var n = Adapter.Nearest(g, Adapter.Forward(g.Hip, 10.4, null, g.Options, 60), null, 60)!; Assert.Equal(10, n.Value); Assert.Equal(-3.846, n.ErrorPct, 2); Assert.False(n.Clamped); Assert.True(Adapter.Nearest(g, 1.9, null, 60)!.Clamped); }
    [Fact] public void OffsetAndExponentialModelsAreNotProportional() { var b = Games.Find("bf2042")!; double a = Adapter.Forward(b.Hip, 10, null, b.Options, 55), c = Adapter.Forward(b.Hip, 20, null, b.Options, 55); Assert.InRange(c / a, 1.5, 1.9); var p = Games.Find("pubg")!; Assert.Equal(0.02804, Adapter.Forward(p.Hip, 40, null, p.Options, 90), 4); Assert.Equal(10, Adapter.Forward(p.Hip, 90, null, p.Options, 90) / Adapter.Forward(p.Hip, 40, null, p.Options, 90), 6); }

    [Fact] public void MissingEvidenceCannotBeVerified()
    {
        foreach (var g in Games.All) { var r = Coverage.Hip(g); if (g.References.Select(x => x.Value).Distinct().Count() < 2) { Assert.NotEqual(Cover.Verified, r.State); Assert.NotEmpty(r.Reasons); } }
        var t = Json.Clone(Games.Find("cs2")!); t.Hip.Claim = "verified"; Assert.NotEqual(Cover.Verified, Coverage.Hip(t).State); t.References = new() { new() { Value = 1, Dpi = 800, Cm360 = 51.95, Url = "x" }, new() { Value = 2, Dpi = 800, Cm360 = 25.98, Url = "x" } }; Assert.Equal(Cover.Verified, Coverage.Hip(t).State); t.References[1].Cm360 = 30; Assert.NotEqual(Cover.Verified, Coverage.Hip(t).State); t.References[1].Cm360 = 25.98; t.Evidence.Clear(); Assert.NotEqual(Cover.Verified, Coverage.Hip(t).State);
    }
    [Fact] public void RulerCheckCalibrates()
    {
        var p = new PlayerProfile { GameId = "cs2", Value = 1.25, Dpi = 800, Fov = 90, FovKind = "Hor43" }; Assert.Equal(Cover.PracticeOnly, Coverage.Hip(p.Game!, p).State); double cm = p.Cm360 / 2; p.Checks.Add(new() { Value = 1.25, Degrees = 180, Cm = cm * 1.01, Dpi = 800, Right = true }); Assert.Equal(Cover.PracticeOnly, Coverage.Hip(p.Game!, p).State); p.Checks.Add(new() { Value = 1.25, Degrees = 180, Cm = cm * 0.99, Dpi = 800, Right = false }); Assert.Equal(Cover.Calibrated, Coverage.Hip(p.Game!, p).State);
        foreach (var c in p.Checks) c.Cm *= 1.2; Assert.Equal(Cover.PracticeOnly, Coverage.Hip(p.Game!, p).State); p.Scale = p.CheckState()!.Value.Correction; Assert.Equal(Cover.Calibrated, Coverage.Hip(p.Game!, p).State); var n = p.Native(p.GainH)!; Assert.Equal(1.25, n.Value, 6);
    }
    [Fact] public void StaleProfilesAreFlagged() { var g = Games.All[0]; Assert.False(Coverage.Stale(g, DateOnly.Parse(g.Checked).AddDays(30))); Assert.True(Coverage.Stale(g, DateOnly.Parse(g.Checked).AddDays(400))); }
    [Fact] public void ConverterMethods()
    {
        var p = new PlayerProfile { GameId = "cs2", Value = 1, Dpi = 800, Fov = 90, FovKind = "Hor43" }; var v = Games.Find("valorant")!; var c = Converter.Convert(p, v, 800, 103, 16 / 9.0, null, "distance"); Assert.Equal(0.314, c.Native!.Value, 3); Assert.InRange(Math.Abs(c.ResultCm / c.SourceCm - 1), 0, 0.002); Assert.Equal(c.SourceCm, Converter.Convert(p, v, 1600, 103, 16 / 9.0, null, "distance").ResultCm, 0); var m = Converter.Convert(p, v, 800, 103, 16 / 9.0, null, "centre"); Assert.True(m.WantedGain < c.WantedGain); Assert.Equal(Cover.PracticeOnly, c.Weakest);
    }
    [Fact] public void AxisRatioSurvives() { var p = new PlayerProfile { GameId = "r6siege", Value = 10, ValueV = 20, Fov = 60, FovKind = "Vertical" }; var legal = Experiment.LegalFor(p); var l = legal(1.5)!.Value; Assert.Equal(15, l.Value!.Value, 6); Assert.Equal(30, l.ValueV!.Value, 6); var q = new PlayerProfile { MeasuredGain = 0.02, MeasuredGainV = 0.03 }; var k = Experiment.LegalFor(q)(1.15)!.Value; Assert.Equal(1.5, k.V / k.H, 9); }
}
