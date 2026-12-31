using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
/// <summary>The training maps are real places: solid, connected, measured in metres, and different from each other.</summary>
public class MapTests
{
    static readonly (string Game, int Envs, int Aim, int Audio, int Both)[] want = { ("r6siege", 6, 48, 36, 24), ("cs2", 3, 18, 12, 9), ("valorant", 3, 18, 12, 9), ("apex", 2, 12, 8, 6), ("cod", 3, 18, 12, 9), ("fortnite", 1, 4, 3, 2), ("overwatch2", 1, 4, 3, 2), ("hunt", 1, 4, 3, 2), ("tarkov", 1, 4, 3, 2) };
    public static IEnumerable<object[]> MapIds => EnvLibrary.Maps.Select(e => new object[] { e.Id });
    static string GameOf(string env) => EnvLibrary.Find(env)!.Map!.Games[0];
    [Fact] public void ScalingAMapTakesExercisesAlongAndKeepsPeopleTheirSize()
    {
        var d = new DrillDef { Rig = new() { At = new[] { 2.0, 1, 0 } }, Task = new() { Gate = new[] { 2.0, 2.6, 6, 4 } }, Waves = { new() { T = { new() { Shape = "pill", S = new[] { .24, 1.7 }, Path = new() { At = new[] { 4.0, 1.85, 8 }, To = new[] { 5.0, 1.85, 8 } } } } } } }; Arcminute.Core.Maps.OwnMap.Rescale(d, 2);
        Assert.Equal(new[] { 4.0, 2, 0 }, d.Rig.At); Assert.Equal(new[] { 4.0, 3.6, 6, 4 }, d.Task.Gate); Assert.Equal(new[] { 8.0, 2.85, 16 }, d.Waves[0].T[0].Path.At); Assert.Equal(10, d.Waves[0].T[0].Path.To![0], 6);
        var s = new Arcminute.Core.Audio.AudioScene { Stand = new[] { 1.0, 0, 2 }, Items = { new() { Points = { new[] { 3.0, 1, 4 } } } } }; Arcminute.Core.Maps.OwnMap.Rescale(s, 2); Assert.Equal(new[] { 2.0, 0, 4 }, s.Stand); Assert.Equal(new[] { 6.0, 2, 8 }, s.Items[0].Points[0]);
    }
    [Fact] public void AMapCountsAsChangedOnlyWhileItDiffersFromTheSavedOne()
    {
        var m = new Arcminute.Core.Maps.MapDoc(Arcminute.Core.Audio.EnvLibrary.Maps.First()); Assert.False(m.Dirty); m.D.Name = "A"; m.Commit(); Assert.True(m.Dirty); m.Undo(); Assert.False(m.Dirty); m.Redo(); m.Saved(); Assert.False(m.Dirty); m.Undo(); Assert.True(m.Dirty);
    }
    [Fact] public void ScalingAMapMovesWhatWasPlacedInIt()
    {
        var m = new Arcminute.Core.Maps.OwnMap { Env = Json.Clone(Arcminute.Core.Audio.EnvLibrary.Maps.First()) }; m.Env.Marks = new() { new() { At = new[] { 2.0, 0, 4 }, To = new[] { 3.0, 0, 4 } } }; m.Rescale(1.1); Assert.Equal(2.2, m.Env.Marks[0].At[0], 6); Assert.Equal(4.4, m.Env.Marks[0].To![2], 6);
    }
    [Fact] public void EveryGameHasItsPlacesAndExercises()
    {
        var aim = Catalogue.MapPacks.SelectMany(p => p.Drills).ToList(); Assert.Equal(21, EnvLibrary.Maps.Count()); foreach (var w in want) { Assert.Equal(w.Envs, EnvLibrary.Maps.Count(e => e.Map!.Games[0] == w.Game)); Assert.Equal(w.Aim, aim.Count(d => GameOf(d.Env!) == w.Game)); Assert.Equal(w.Audio, MapSounds.All.Count(d => !d.Both && d.Game == w.Game)); Assert.Equal(w.Both, MapSounds.All.Count(d => d.Both && d.Game == w.Game)); }
        Assert.Equal(130, aim.Count); Assert.Equal(92, MapSounds.All.Count(d => !d.Both)); Assert.Equal(65, MapSounds.All.Count(d => d.Both)); Assert.Equal(192, Catalogue.Packs.Where(p => p.Id != "shared").Sum(p => p.Drills.Count)); Assert.Equal(12, AudioDrills.All.Count());
    }
    [Fact] public void ExercisesAreNotRenamedCopies()
    {
        var aim = Catalogue.MapPacks.SelectMany(p => p.Drills).ToList(); Assert.Equal(aim.Count, aim.Select(d => d.Id).Distinct().Count()); Assert.Equal(aim.Count, aim.Select(d => d.Name).Distinct().Count()); Assert.Equal(aim.Count, aim.Select(d => d.Trains).Distinct().Count()); Assert.Empty(ContentCheck.Duplicates(aim));
        var s = MapSounds.All; Assert.Equal(s.Count, s.Select(d => d.Id).Distinct().Count()); Assert.Equal(s.Count, s.Select(d => d.Name).Distinct().Count()); Assert.Equal(s.Count, s.Select(d => (d.Map, d.Kind, d.Stand)).Distinct().Count());
    }
    [Fact] public void EveryMapPassesItsGeometryReport() { var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); Parallel.ForEach(EnvLibrary.Maps, e => { var r = Verify.Run(e.Id); foreach (var f in r.Findings.Where(f => f.G == Grade.Error)) bad.Add($"{e.Id}: {f.Check} {f.What}"); }); Assert.Empty(bad); }
    [Fact] public void MapsSayTheyAreOriginalAndDesignedInMetres() => Assert.All(EnvLibrary.Maps, e => { Assert.Equal("original", e.Map!.Scale.Status); Assert.Equal("Designed in metres", ScaleRule.Name(ScaleRule.Status(e.Map.Scale))); Assert.NotEqual("", e.Map.Licence); Assert.NotEmpty(EnvQuiz.Make(e, 3)); });
    [Fact] public void NoMapIsAnotherMapWithANewName()
    {
        double[] F(EnvDef d) => d.Rooms.Select(r => Math.Round((r.Box[3] - r.Box[0]) * (r.Box[5] - r.Box[2]), 1)).OrderBy(x => x).ToArray(); var l = EnvLibrary.Maps.Select(e => (e.Id, S: F(e))).ToList();
        for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) { int same = l[i].S.Intersect(l[j].S).Count(); Assert.True(same < Math.Min(l[i].S.Length, l[j].S.Length) * .7, $"{l[i].Id} and {l[j].Id} share {same} room sizes"); }
    }
    [Fact] public void EveryRoomCanBeWalkedToFromEveryStartingPlace()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); Parallel.ForEach(EnvLibrary.Maps, d => { var e = EnvInst.Get(d.Id); var n = Nav.Of(d.Id); int a = n.Near(Vec3.Of(d.Stands[0].At)); if (a < 0) { bad.Add(d.Id + " start"); return; } foreach (var s in d.Stands.Skip(1)) if (n.Path(Vec3.Of(d.Stands[0].At), Vec3.Of(s.At)) == null) bad.Add($"{d.Id} no way to {s.Id}"); }); Assert.Empty(bad);
    }
    [Theory, MemberData(nameof(MapIds))] public void NobodyWalksThroughAWallOrOffTheMap(string id)
    {
        var e = EnvInst.Get(id); var r = new Rng(5); foreach (var s in e.D.Stands.Take(3)) { var b = new Body(e, Vec3.Of(s.At), Gait.For(GameOf(id))); double yaw = s.Yaw; for (int i = 0; i < 3000; i++) { if (i % 60 == 0) yaw = r.Unit() * 360; var was = b.Foot; b.Step(1 / 120.0, new Wish { Forward = 1, Yaw = yaw, Sprint = i % 400 > 200 }); Assert.True((b.Foot - was).Length < .5, $"{id} jumped"); Assert.True(b.Climbing || !b.Ground || b.Fits(b.Foot, 1.0), $"{id} {s.Id} is inside something at {b.Foot}"); Assert.True(b.Foot.Y > e.D.Rooms.Min(q => q.Box[1]) - .6, $"{id} {s.Id} fell out at {b.Foot} from {was}, step {i}, yaw {yaw:0}"); } }
    }
    [Fact] public void MapAimExercisesArePlayableAndCompletable() { var all = Catalogue.MapPacks.SelectMany(p => p.Drills).ToList(); foreach (var p in Catalogue.MapPacks) Assert.Empty(DrillCheck.Validate(p)); Assert.Equal(0, DrillTool.Play(all, false)); }
    /// <summary>The same seed gives the same exercise, and another seed gives another layout.</summary>
    [Fact] public void MapExercisesRepeatFromTheirSeed() { foreach (var d in Catalogue.MapPacks.Select(p => p.Drills[0])) { string K(ulong s) => string.Join(";", Scenario.Build(d, Level.Standard, s).Opps.SelectMany(o => o.Targets.Select(t => t.Path.At(.3).ToString()))); Assert.Equal(K(4), K(4)); Assert.NotEqual(K(4), K(5)); } }
    [Fact] public void CombinedRoundsNameThePartThatFailed()
    {
        Obs O(double pre, double? hit, int shots, double? acq = .2) => new() { K = "shoot", Pre = pre, Hit = hit, Shots = shots, Acq = acq }; Assert.Equal("listen", HearParts.Cause(O(70, null, 0))); Assert.Equal("place", HearParts.Cause(O(16, .5, 1))); Assert.Equal("reach", HearParts.Cause(O(5, .9, 1, .7))); Assert.Equal("shot", HearParts.Cause(O(3, null, 4))); Assert.Equal("", HearParts.Cause(O(3, .3, 1))); Assert.Equal("listen", HearParts.Cause(new() { K = "shoot", Pre = 3, Hit = .3, Shots = 1, Want = "Left door", Got = "Right door" }));
        var l = HearParts.Of(new[] { O(3, null, 3), O(4, null, 2), O(2, .4, 1), O(80, null, 0) }); Assert.Equal(75, l.Single(x => x.Id == "listen").Score); Assert.Equal(3, l.Single(x => x.Id == "shot").N); Assert.Equal("shot", HearParts.Weakest(l)!.Id); Assert.Empty(HearParts.Of(new[] { new Obs { K = "direction", Err = 4 } })); Assert.Null(HearParts.Weakest(HearParts.Of(new[] { O(1, .25, 1, .15) })));
    }
    [Fact] public void TheDrawnSoundPathGoesThroughOpenings()
    {
        var e = EnvInst.Get("rural"); var ac = new Acoustics(e); var ear = Vec3.Of(e.D.Stands[0].At) + Vec3.Up * 1.6; int n = 0; foreach (var r in e.D.Rooms.Take(12)) { var src = new Vec3((r.Box[0] + r.Box[3]) / 2, r.Box[1] + .1, (r.Box[2] + r.Box[5]) / 2); var p = ac.Track(src, ear); if (p.Count == 0) continue; n++; Assert.Equal(src, p[0]); Assert.Equal(ear, p[^1]); Assert.True(p.Count > 2); foreach (var q in p.Skip(1).SkipLast(1)) Assert.True(e.Portals.Min(o => (o.C - q).Length) < 3.5); } Assert.True(n > 5);
    }
}
/// <summary>The listening exercises in the maps, played by a perfect and a poor listener.</summary>
public class MapSoundTests
{
    [Fact] public void EveryMapListeningExerciseRewardsListening() { var was = Console.Out; var w = new StringWriter(); Console.SetOut(w); int r; try { r = DrillTool.Sounds("", false, 1); } finally { Console.SetOut(was); } Assert.True(r == 0, w.ToString()); }
}
