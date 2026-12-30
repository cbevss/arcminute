public class ContentTests
{
    public static IEnumerable<object[]> Ids() => Catalogue.Packs.Select(p => new object[] { p.Id });
    [Theory, MemberData(nameof(Ids))] public void PackIsValidAndPlayable(string id)
    {
        var p = Catalogue.Packs.First(x => x.Id == id); Assert.Empty(DrillCheck.Validate(p)); var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); Parallel.ForEach(p.Drills.SelectMany(d => Enum.GetValues<Level>().Select(l => (d, l))), j => { var r = ContentCheck.Play(j.d, j.l, 31337, true); foreach (var x in r.Problems) bad.Add($"{j.d.Id} {j.l}: {x}"); }); Assert.True(bad.IsEmpty, string.Join("\n", bad)); if (id != "shared") Assert.Equal(6, p.Drills.Count);
    }
    [Fact] public void NoTwoDrillsAreTheSame() => Assert.Empty(ContentCheck.Duplicates(Catalogue.Packs.SelectMany(p => p.Drills).ToList()));
    [Fact] public void DrillTextIsWrittenForEachDrill() { var all = Catalogue.Packs.SelectMany(p => p.Drills).ToList(); Assert.Equal(all.Count, all.Select(d => d.Name).Distinct().Count()); Assert.Equal(all.Count, all.Select(d => d.Trains).Distinct().Count()); Assert.Equal(all.Count, all.Select(d => d.Why).Distinct().Count()); }
    [Fact] public void EveryGameHasTestDrills() { foreach (var g in Games.All) { Assert.True(g.TestDrills.Count >= 3, g.Id); foreach (var d in g.TestDrills.Values) Assert.NotNull(Catalogue.Find(d)); } }
    [Fact] public void PlaylistsFillTheirTime() { foreach (var p in Catalogue.Packs.Where(p => p.Id != "shared")) foreach (var m in new[] { 5, 10, 20 }) { var l = Playlists.Build(p, m, false, Array.Empty<RunRecord>(), Array.Empty<string>(), 1); double s = l.Sum(i => Playlists.Seconds(p.Drills.First(d => d.Id == i.Drill), i.Variant)); Assert.InRange(s, m * 60 * 0.7, m * 60 * 1.05); } }
    [Fact] public void DailyIsTheSameForEveryone() { var d = new DateOnly(2027, 1, 5); Assert.Equal(Daily.For(d).Drill.Id, Daily.For(d).Drill.Id); Assert.Equal(Daily.For(d).Seed, Daily.For(d).Seed); }
    [Fact] public void CoachNeedsEnoughEvidence()
    {
        var d = Catalogue.Find("r6siege.two_heights")!.Value.Drill; OppResult O(int i, double ratio, double side = 0, double score = 0.7) => new() { Index = i, FlickRatio = ratio, SideX = side, Score = score, InitH = 5, InitV = 0, Hits = 1, Success = true, Fired = true, FirstShotHit = true }; Assert.Empty(Coach.Diagnose(Enumerable.Range(0, 5).Select(i => O(i, 1.4)).ToList(), d)); var a = Coach.Diagnose(Enumerable.Range(0, 12).Select(i => O(i, i < 8 ? 1.3 : 1)).ToList(), d); Assert.Equal("overshoot", a[0].Kind); Assert.Equal(8, a[0].Matching); Assert.Equal(12, a[0].Sample); var s = Coach.Diagnose(Enumerable.Range(0, 24).Select(i => O(i, 1, i % 2 == 0 ? -8 : 8, i % 2 == 0 ? 0.35 : 0.8)).ToList(), d); Assert.Contains(s, x => x.Kind == "side" && x.Side == "left"); var sd = Coach.SideDrill(d, "left"); var sc = Scenario.Build(sd, Level.Standard, 1); int l = sc.Opps.Count(o => o.Tag.StartsWith("left")), r = sc.Opps.Count(o => o.Tag.StartsWith("right")); Assert.True(l > 2 * r && r > 0); Assert.Empty(DrillCheck.Validate(sd));
    }
    /// <summary>"Practise this miss" changes the side, height and timing. Every one of those repeats has to be possible.</summary>
    [Fact] public void EveryPracticeRepeatCanBeCompleted()
    {
        var aim = new AimSettings { GainH = 0.03, GainV = 0.03 }; var bad = Catalogue.Packs.SelectMany(p => p.Drills).AsParallel().SelectMany(d => { var src = Scenario.Build(d, Level.Standard, 9); return src.Opps.GroupBy(o => o.Wave).SelectMany(g => { var o = g.First(); var at = o.Gate ?? (src.StartYaw, 0, 0); var sc = Scenario.Retry(src, o.Index, (at.Yaw, at.Pitch, src.StartPos.X, src.StartPos.Z)); return Bot.Run(sc, aim, 3, b => b.Perfect = true).Results.Where(r => !r.Success && !r.NoShoot).Select(r => $"{d.Id} {o.Tag}, {sc.Opps[r.Index].Tag}"); }).ToList(); }).ToList(); Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
