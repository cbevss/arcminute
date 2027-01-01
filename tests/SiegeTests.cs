using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
using Xunit;

namespace Arcminute.Tests;

/// <summary>Siege exercises take place on Siege maps and nowhere else. Every way of starting one in the app itself is checked by the development build, see docs/SIEGE_COVERAGE.md.</summary>
public class SiegeTests
{
    static readonly string[] maps = { "customs", "financial", "industrial", "mountain", "resort", "rural" };
    static readonly AimSettings aim = new() { GainH = .02, GainV = .02 };

    [Fact] public void EverySiegeExerciseHasCheckedPlacesOnEveryMap()
    {
        Assert.Equal(maps, SiegeDrills.Maps.Select(e => e.Id).Where(maps.Contains).Order()); Assert.Equal(6, Catalogue.Packs.First(p => p.Id == SiegeDrills.Game).Drills.Count); var none = new List<string>();
        foreach (var d in Catalogue.Packs.First(p => p.Id == SiegeDrills.Game).Drills) { Assert.Equal("aim:" + d.Id, SiegeDrills.KeyOf(d.Id)); Assert.True(SiegeDrills.Owned(d.Id)); } foreach (var p in AudioGames.Find(SiegeDrills.Game)!.Presets) { Assert.Equal("ear:" + p.Full, SiegeDrills.KeyOf(p.Full)); Assert.True(SiegeDrills.Owned(p.Full)); }
        foreach (var m in maps) { var d = SiegeDrills.Doc(m); Assert.NotNull(d); Assert.Equal(SiegeDrills.SumOf(m), d!.Sum); foreach (var k in SiegeDrills.Keys) foreach (var l in k == "sixth" ? SixthSetup.Levels.Select(x => x.Id) : new[] { "intermediate" }) { Assert.True(SiegeDrills.Ready(k, m, l)); if (SiegeDrills.Areas(k, m, l).Count == 0) none.Add($"{m} {k} {l}"); } }
        Assert.Empty(none);
    }
    [Fact] public void EveryPlaceIsInsideItsSiegeMap()
    {
        int n = 0; foreach (var m in maps) foreach (var k in SiegeDrills.Keys) foreach (var a in SiegeDrills.Areas(k, m))
                {
                    n++; Assert.Equal(m, a.Env); Assert.True(SiegeDrills.IsSiege(a.Env)); Assert.NotEqual("", a.Name); if (k == "sixth") continue; Assert.Equal(k, SiegeDrills.KeyOfBuilt(a.Id)); Assert.Equal(k[4..], SiegeDrills.Root(a.Id));
                    if (k.StartsWith("aim:")) { var d = SiegeDrills.Find(a.Id)!.Value.Drill; Assert.Equal(m, d.Env); Assert.Same(d, Catalogue.Find(a.Id)!.Value.Drill); Assert.NotEqual(Catalogue.Find(k[4..])!.Value.Drill.Env, d.Env); } else { var d = AudioDrills.Find(a.Id)!; Assert.Equal(m, d.Map); Assert.Equal(new[] { m }, d.Envs); }
                }
        Assert.True(n > 1500, n.ToString());
    }
    [Fact] public void AChoiceNeverLeavesTheSiegeMaps()
    {
        foreach (var k in SiegeDrills.Keys) for (ulong s = 1; s < 5; s++) foreach (var w in new MapWant[] { new() { Mode = "random" }, new() { Mode = "last" }, new() { Mode = "favourite" }, new() { Mode = "map", Env = "resort" }, new() { Mode = "map", Env = "resort", Floor = "Nowhere", Place = "Nothing" } })
                    foreach (var last in new[] { "", "rural", "office", "gone" }) { var (a, why) = SiegeDrills.Choose(k, w, last, last, s); Assert.NotNull(a); Assert.True(SiegeDrills.IsSiege(a!.Env)); if (w.Mode == "map") Assert.Equal("resort", a.Env); if (w.Mode != "map" && w.Mode != "random" && last == "rural") Assert.Equal("rural", a.Env); if (w.Place != "") Assert.NotEqual("", why); }
        // A map that is not installed, or was made for another game, gives a reason and no place.
        foreach (var env in new[] { "gone", "office", "ring" }) { var (a, why) = SiegeDrills.Choose("aim:r6siege.slit_hold", new() { Mode = "map", Env = env }, "", "", 1); Assert.Null(a); Assert.NotEqual("", why); }
        // Random really changes the map and does not repeat the last one.
        var seen = Enumerable.Range(1, 60).Select(s => SiegeDrills.Choose("aim:r6siege.two_heights", new() { Mode = "random" }, "", "", (ulong)s, avoid: "rural").Area!.Env).ToList(); Assert.DoesNotContain("rural", seen); Assert.Equal(5, seen.Distinct().Count());
    }
    [Fact] public void AChosenPlaceIsUsedAndABenchmarkIsTheSameForEverybody()
    {
        var all = SiegeDrills.Areas("aim:r6siege.slit_hold", "customs"); foreach (var x in all) Assert.Equal(x, SiegeDrills.Choose("aim:r6siege.slit_hold", new() { Mode = "map", Env = "customs", Place = x.Name }, "", "", 3).Area); foreach (var f in all.Select(x => x.Floor).Distinct()) Assert.Equal(f, SiegeDrills.Choose("aim:r6siege.slit_hold", new() { Mode = "map", Env = "customs", Floor = f }, "", "", 3).Area!.Floor);
        foreach (var k in SiegeDrills.Keys) { var a = SiegeDrills.Fixed(k); Assert.Equal(a, SiegeDrills.Fixed(k)); Assert.True(SiegeDrills.IsSiege(a.Env)); }
    }
    [Fact] public void TheSameExerciseIsOnePlaceForProgressButNotForRecords()
    {
        var k = "aim:r6siege.two_heights"; var a = SiegeDrills.Areas(k, "customs")[0]; var b = SiegeDrills.Areas(k, "rural")[0]; var s = new RunSpec { Drill = "r6siege.two_heights", DrillV = 1, Seed = 4 }; var x = SiegeDrills.Into(s, a); var y = SiegeDrills.Into(s, b); Assert.NotEqual(x.Drill, y.Drill); Assert.Equal(4ul, x.Seed); Assert.Equal(SiegeDrills.Root(x.Drill), SiegeDrills.Root(y.Drill)); Assert.Equal("r6siege.two_heights", SiegeDrills.Root("r6siege.two_heights"));
        var e = AudioGames.Preset("r6siege/overhead")!; var r = new AudioRecord { Drill = SiegeDrills.Areas("ear:r6siege/overhead", "customs")[0].Id }; Assert.Equal("r6siege/overhead", r.Root); Assert.Equal(e.Drill, r.Plain); Assert.Equal("blindturn", new AudioRecord { Drill = SiegeDrills.Areas("ear:blindturn", "customs")[0].Id }.Plain); Assert.Equal("partition", new AudioRecord { Drill = "partition" }.Plain);
    }
    [Fact] public void ResultsAndReplaysFromBeforeTheMoveStillOpen()
    {
        Parallel.ForEach(Catalogue.Packs.First(p => p.Id == SiegeDrills.Game).Drills, new ParallelOptions { MaxDegreeOfParallelism = 3 }, d =>
        {
            var spec = new RunSpec { Drill = d.Id, DrillV = d.V, Seed = 9, Variant = "short" }; Assert.Null(d.Env); var raw = new List<InEvent>(); Bot.Run(spec.Build(), aim, 3, log: raw); var rec = new Replay.Recorder(); var s = new Sim(spec.Build(), aim); var r = new Replay { Spec = spec, Aim = aim }; int i = 0; for (double t = 0; !s.Finished && t < 400;) { t += 1 / 144.0; while (i < raw.Count && raw[i].T <= t) s.Push(rec.Add(raw[i++])); s.Advance(t); s.Push(rec.Add(InEvent.Frame(t + .0005, t))); r.Length = t; }
            r.Events = rec.Events; r.Score = Scoring.Summarise(s.Results, s.S.Def).Score; var p = new Playback(Replay.FromBytes(r.ToBytes())); Assert.True(p.Matches, p.Problem); Assert.Equal(r.Score, Scoring.Summarise(p.Results, p.S.Def).Score, 6); Assert.Equal(d.Id, p.S.Def.Id);
        });
        var q = AudioGames.Preset("r6siege/overhead")!.Spec(5); var rep = AudioBot.Play(q, aim, new(2), 144, out var live); var p = new AudioPlayback(AudioReplay.FromBytes(rep.ToBytes())); Assert.True(p.Matches, p.Problem); Assert.Equal(live.Done, p.Rounds.Count(x => x.Valid));
    }
    [Fact] public void ListeningOnAMapIsTheExerciseItWasBefore()
    {
        foreach (var p in AudioGames.Find(SiegeDrills.Game)!.Presets) { var k = SiegeDrills.KeyOf(p.Full)!; var a = SiegeDrills.Areas(k, "financial")[0]; var old = p.Spec(7); var now = SiegeDrills.Into(old, a); now.Validate(); Assert.Equal(p.Name, now.Title); Assert.Equal(old.Level, now.Level); Assert.Equal(AudioDrills.Find(p.Drill)!.Skill, now.Def!.Skill); var t = Gen.Make(now, 0, now.D, null); Assert.Equal("financial", t.EnvId); }
    }
    [Fact] public void AdviceForSiegeLeadsToSiegeMapsOnly()
    {
        var lib = SiegeLibrary.Built; var bad = new List<string>(); foreach (var g in Improve.Goals) for (ulong s = 1; s <= 12; s++) foreach (var t in Improve.Plan(new() { Goal = g.Id, Minutes = 60, Game = SiegeDrills.Game, Map = lib.Maps[0].Id, Site = lib.Maps[0].Sites[0].Id, Op = "ace", Seed = s }, Array.Empty<RunRecord>(), Array.Empty<AudioRecord>(), Array.Empty<LearnRecord>(), lib))
                { var p = t.Link.Split('/', 2); bool ok = p[0] switch { "siege" => SiegeDrills.KeyOf(p[1]) is { } k && SiegeDrills.Areas(k, "customs").Count > 0, "drill" or "preset" => SiegeDrills.Owned(p[1]) || p[1].StartsWith("map."), "audio" => p[1].StartsWith("map.") && SiegeDrills.IsSiege(AudioDrills.Find(p[1])!.Map), _ => true }; if (!ok) bad.Add(t.Link); }
        Assert.Empty(bad.Distinct()); Assert.Equal("audio/blindturn", Exercise.Link("blindturn")); Assert.Equal("audio/blindturn", Exercise.Link("blindturn", "cs2")); Assert.Equal("siege/blindturn", Exercise.Link("blindturn", SiegeDrills.Game));
    }
    [Fact] public void NoBuiltInPlaceHasToBeSearchedForSixthSense()
    {
        foreach (var e in EnvLibrary.All) { var d = SiegeDrills.Doc(e.Id); Assert.True(d != null, e.Id); Assert.Equal(SiegeDrills.SumOf(e.Id), d!.Sum); foreach (var l in SixthSetup.Levels) Assert.True(SiegeDrills.Ready("sixth", e.Id, l.Id), e.Id); } foreach (var k in new[] { "sixth", "ear:tone", "aim:shared.pair_switch" }) for (ulong s = 0; s < 40; s++) Assert.True(SiegeDrills.IsSiege(SiegeDrills.Fixed(k, s).Env));
        foreach (var id in new[] { "ring", "office", "street" }) Assert.Equal(Json.Write(SiegeDrills.Doc(id)!.Sixth["expert"]), Json.Write(SiegeDrills.Spots(id, SixthSetup.Of("expert")!)));
    }
    [Fact] public void AnInventedPlaceIsRefusedWithoutBuildingIt()
    {
        var real = SiegeDrills.Areas("aim:r6siege.two_heights", "customs")[0]; var ear = SiegeDrills.Areas("ear:blindturn", "customs")[0]; var clock = System.Diagnostics.Stopwatch.StartNew(); Assert.Equal(real, SiegeDrills.Spot(real.Id)); Assert.Equal(ear, SiegeDrills.Spot(ear.Id)); Assert.False(SiegeDrills.Strange("r6siege.two_heights"));
        for (int i = 0; i < 200; i++) Assert.True(SiegeDrills.Strange($"map.customs.in-two_heights@{i * 7}_0_{i * 3}_0")); Assert.True(SiegeDrills.Strange("map.nowhere.in-two_heights@1_2_3_4")); Assert.True(SiegeDrills.Strange("map.customs.in-ear-any.blindturn@nowhere")); Assert.True(clock.ElapsedMilliseconds < 3000);
        var s = new RunSpec { Drill = "map.customs.in-two_heights@7_0_3_0", DrillV = 1, Seed = 1 }; Assert.Contains("not known", Arcminute.Core.Friends.PlayItem.Of(s).Problem(Arcminute.Core.Learn.SiegeLibrary.Built)); foreach (var k in SiegeDrills.Keys.Where(k => k != "sixth")) Assert.False(SiegeDrills.Strange(SiegeDrills.Fixed(k, 3).Id));
    }
    [Fact] public async Task PlacesFoundOnAnOldVersionOfAMapAreNotKept()
    {
        var e = Json.Clone(EnvLibrary.Find("rural")!); e.Id = OwnMap.NewId(); int kept = 0; var was = SiegeDrills.Keep; EnvLibrary.Add(e); SiegeDrills.Keep = d => { if (d.Env == e.Id) kept++; };
        try
        {
            var look = Task.Run(() => SiegeDrills.Areas("aim:shared.pair_switch", e.Id)); await Task.Delay(40); Assert.False(look.IsCompleted); var n = Json.Clone(e); n.Name = "Changed"; n.Noise += 1; EnvLibrary.Add(n); SiegeDrills.Forget(e.Id); await look; Assert.Equal(0, kept); Assert.False(SiegeDrills.Ready("aim:shared.pair_switch", e.Id));
            // Custom rules of Sixth Sense are known only after they were looked for with exactly those rules.
            var own = new SixthSetup { Count = 5 }; Assert.True(SiegeDrills.Ready("sixth", "rural")); Assert.False(SiegeDrills.Ready("sixth", "rural", "intermediate", own)); SiegeDrills.Areas("sixth", "rural", "intermediate", own); Assert.True(SiegeDrills.Ready("sixth", "rural", "intermediate", own)); own.Count = 4; Assert.False(SiegeDrills.Ready("sixth", "rural", "intermediate", own));
        }
        finally { SiegeDrills.Keep = was; EnvLibrary.Remove(e.Id); SiegeDrills.Forget(e.Id); MapSounds.Forget(e.Id); EnvLibrary.Forget(e.Id); }
    }
    [Fact] public void AMapOfThePlayerHoldsSiegeDrillsAndIsSearchedOnce()
    {
        // The same building under another name stands for a map that somebody imported.
        var e = Json.Clone(EnvLibrary.Find("rural")!); e.Id = OwnMap.NewId(); e.Name = "My house"; PlaceDoc? kept = null; var was = SiegeDrills.Keep; EnvLibrary.Add(e); SiegeDrills.Keep = d => kept = d;
        try
        {
            Assert.Contains(SiegeDrills.Maps, m => m.Id == e.Id); var w = new MapWant { Mode = "map", Env = e.Id }; var first = new Dictionary<string, string>();
            foreach (var k in new[] { "aim:shared.pair_switch", "ear:tone", "sixth" }) { Assert.Equal(k == "sixth", k == "sixth" || SiegeDrills.Ready(k, e.Id)); var (a, why) = SiegeDrills.Choose(k, w, "", "", 1); Assert.True(a != null, why); Assert.Equal(e.Id, a!.Env); first[k] = a.Id + a.Name; }
            Assert.NotNull(kept); Assert.Single(kept!.Aim); Assert.Single(kept.Audio); var d = SiegeDrills.Find(SiegeDrills.Areas("aim:shared.pair_switch", e.Id)[0].Id)!.Value.Drill; Assert.Equal(e.Id, d.Env); Assert.Equal("", SiegeDrills.Played(d, 1));
            // The next start of the app reads what was found instead of searching again.
            SiegeDrills.Forget(e.Id); Assert.False(SiegeDrills.Ready("ear:tone", e.Id)); var back = Json.Parse<PlaceDoc>(Json.Write(kept)); Assert.True(SiegeDrills.Remember(back)); Assert.True(SiegeDrills.Ready("ear:tone", e.Id)); foreach (var (k, v) in first) { var a = SiegeDrills.Choose(k, w, "", "", 1).Area!; Assert.Equal(v, a.Id + a.Name); }
            // Places of an older version of the map, or of no map at all, are not used.
            back.Sum = "old"; Assert.False(SiegeDrills.Remember(back)); back = Json.Clone(kept); back.Audio["tone"] = new() { "nowhere" }; Assert.False(SiegeDrills.Remember(back)); back = Json.Clone(kept); back.Aim["made.up"] = new() { new[] { 1.0, 2, 3, 4 } }; Assert.False(SiegeDrills.Remember(back));
        }
        finally { SiegeDrills.Keep = was; EnvLibrary.Remove(e.Id); SiegeDrills.Forget(e.Id); MapSounds.Forget(e.Id); EnvLibrary.Forget(e.Id); }
    }
}
