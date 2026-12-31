using Arcminute.Core;
using Arcminute.Core.Friends;
using Xunit;

namespace Arcminute.Tests;

public class GunTests
{
    static readonly AimSettings Aim = new() { GainH = 0.02, GainV = 0.02 }; static DrillDef D(string id) => Catalogue.Find(id)!.Value.Drill; static IEnumerable<GunDef> All => Guns.Lists.SelectMany(l => l.Guns); static Kit R4 => new() { Gun = "r4c", Sight = "2.5", Zoom = 2.6 };
    static DrillDef Wall() { var d = Json.Clone(D("shared.flick_field")); d.Id = "t.wall"; d.Waves = new() { new() { Window = 20, T = new() { new() { S = new[] { .1, .1 }, Path = new() { At = new[] { 60, 1.6, 60.0 } } } } } }; d.Task = new() { Count = 1, Short = 1, Delay = .2 }; return d; }
    /// <summary>Holds fire for a number of shots without moving the mouse and gives the simulation at the last one.</summary>
    static Sim Spray(string gun, int shots, ulong seed = 1, string barrel = "", string grip = "", double after = 0) { var s = new Sim(Scenario.Build(Guns.Fit(Wall(), new Kit { Gun = gun, Barrel = barrel, Grip = grip }), Level.Standard, seed), Aim); double step = 60 / Guns.Find(gun)!.Rpm, t = 1, end = t + step * (shots - .5); s.Push(InEvent.Down(t, Btn.Fire)); s.Push(InEvent.Up(end, Btn.Fire)); s.Advance(end + after); Assert.Equal(shots, s.Shots.Count); return s; }

    [Fact] public void EveryGunIsPlausible()
    {
        Assert.Equal(97, All.Count()); Assert.Equal(97, All.Select(g => g.Id).Distinct().Count()); foreach (var l in Guns.Lists) { Assert.NotNull(Games.Find(l.Game)); Assert.All(l.Sources, s => Assert.StartsWith("https://", s.Url)); }
        foreach (var g in All) { Assert.Matches("^[a-z0-9-]{2,30}$", g.Id); Assert.InRange(g.Name.Length, 2, 30); Assert.InRange(g.Rpm, 50, 1400); Assert.InRange(g.Mag, 1, 151); Assert.InRange(g.Reload, .5, 10); Assert.InRange(g.Ads, .1, 1); Assert.InRange(g.First, .1, 25); if (g.Back > 0) { Assert.False(g.Auto); Assert.InRange(g.Back, .05, 2); } else { Assert.InRange(g.Climb, .1, 12); Assert.InRange(g.Over, 3, 200); } var r = Guns.Of(g); Assert.True(r.Step >= 0 && double.IsFinite(r.Jitter + r.Side), g.Id); }
        var r4 = Guns.Find("r4c")!; Assert.Equal(860, r4.Rpm); Assert.True(r4.Auto);
    }
    [Fact] public void FireRateIsTheGuns() { foreach (var id in new[] { "r4c", "416", "smg-11" }.Where(x => Guns.Find(x) != null)) { var g = Guns.Find(id)!; var s = Spray(id, 10); Assert.Equal(9 * 60 / g.Rpm, s.Shots[9].T - s.Shots[0].T, 6); } }
    [Fact] public void SprayClimbsAsPublished()
    {
        foreach (var g in All.Where(g => g.Auto)) { int full = (int)Math.Floor(30 / g.Climb), n = Math.Min(Math.Min(full, g.Over - 1), g.Mag); if (n < 3) continue; var s = Spray(g.Id, n); Assert.InRange(s.PunchP, g.Climb * n - .6, g.Climb * n + .6); }
        var one = Spray("r4c", 1); Assert.Equal(Guns.Find("r4c")!.First, one.PunchP, 6); Assert.Equal(0, one.Pitch, 9); var far = All.First(g => g.Auto && g.Climb * (g.Mag - 2) > 32); Assert.Equal(30, Spray(far.Id, far.Mag - 1).PunchP, 6);
    }
    [Fact] public void SidewaysPullMatchesOnAverage()
    {
        var g = All.Where(x => x.Auto && x.Over <= x.Mag + 1).MaxBy(x => Math.Abs(x.Side))!; var l = Enumerable.Range(1, 300).Select(i => { var r = Guns.Of(g); var k = new Kick(); var q = new Rng((ulong)i); for (int j = 0; j < g.Over - 1; j++) k.Shot(r, j * 60 / g.Rpm, 0, q); return k.Yaw; }).ToList();
        Assert.InRange(l.Average(), g.Side - .7, g.Side + .7); double inside = l.Count(x => Math.Abs(x - g.Side) <= g.Spread) / 300.0; Assert.InRange(inside, .9, 1);
    }
    [Fact] public void AttachmentsReduceTheRightPart()
    {
        var a = Guns.Of(Guns.Find("r4c")!); var f = Guns.Of(Guns.Find("r4c")!, "flash", "vertical"); Assert.Equal(a.Step * .85 * .8, f.Step, 9); Assert.Equal(a.Side, f.Side, 9); var c = Guns.Of(Guns.Find("r4c")!, "comp"); Assert.Equal(a.Step, c.Step, 9); Assert.Equal(a.Jitter * .65, c.Jitter, 9); var b = Guns.Of(Guns.Find("r4c")!, "brake"); Assert.Equal(a.First * .5, b.First, 9); Assert.Equal(a.Step, b.Step, 9);
    }
    [Fact] public void PullingDownUsesTheRecoilUp()
    {
        var s = Spray("r4c", 8); double up = s.PunchP, view = s.ViewAt(s.T).Pitch; double t = s.T; s.Push(InEvent.Move(t + .001, 0, (float)Math.Round(up / 2 / Aim.GainV))); s.Advance(t + .008); Assert.InRange(s.PunchP, up / 2 - .05, up / 2 + .05); Assert.Equal(0, s.Pitch, 2); Assert.InRange(s.ViewAt(s.T).Pitch, view - up / 2 - .05, view - up / 2 + .05);
        // Pulled all the way, nothing comes back and the view stays where the player put it.
        s = Spray("r4c", 8); up = s.PunchP; t = s.T; s.Push(InEvent.Move(t + .001, 0, (float)Math.Ceiling(up / Aim.GainV))); s.Advance(t + 2); Assert.InRange(s.ViewAt(s.T).Pitch, -.03, .001);
        Assert.InRange(Spray("r4c", 8, after: 2).PunchP, 0, .01);
    }
    [Fact] public void KitKeepsTheDrillAndMarksItsOrigin()
    {
        var d = D("r6siege.two_heights"); Assert.Same(d, Guns.Fit(d, null)); Assert.Same(d, Guns.Fit(d, new Kit())); var f = Guns.Fit(d, R4); Assert.Same(d, f.Base); Assert.Same(d, Guns.Fit(f, R4).Base); Assert.Equal((d.Id, d.V, d.Task.Count), (f.Id, f.V, f.Task.Count)); Assert.True(f.Task.NeedAds); Assert.Equal(2.6, f.Weapons[0].Zoom); Assert.Equal("auto", f.Weapons[0].Mode); Assert.False(d.Task.NeedAds); Assert.Null(d.Weapons[0].Recoil);
        var two = Guns.Fit(D("r6siege.scope_change"), new Kit { Sight = "3.5", Zoom = 3.4 }); Assert.Equal(new[] { 1, 3.4 }, two.Weapons.Select(w => w.Zoom).Order()); Assert.All(two.Weapons, w => Assert.True(w.Ads)); Assert.False(Guns.Takes(D("destiny2.charged_moment"))); Assert.NotNull(Guns.Problem(R4, D("destiny2.charged_moment")));
        foreach (var bad in new[] { new Kit { Gun = "none" }, new Kit { Gun = "r4c", Barrel = "x" }, new Kit { Sight = "2.5", Zoom = double.NaN }, new Kit { Sight = "2.5", Zoom = 400 }, new Kit { Gun = null! } }) Assert.NotNull(Guns.Problem(bad, d));
    }
    [Fact] public void EverySightOfEveryGameFits() { foreach (var g in Games.All) foreach (var s in g.Sights) foreach (var v in new[] { 40.0, 60, 74, 90 }) { double z = Math.Max(1, Adapter.ZoomOf(s, v)); Assert.Null(Guns.Problem(new Kit { Sight = s.Id, Zoom = z }, D("shared.flick_field"))); } }
    [Fact] public void ReplaysKeepTheGun()
    {
        var spec = new RunSpec { Drill = "r6siege.two_heights", DrillV = D("r6siege.two_heights").V, Seed = 5, Variant = "short", Kit = new() { Gun = "r4c", Barrel = "flash", Sight = "2.5", Zoom = 2.6 } }; var rec = new Replay.Recorder(); var sim = new Sim(spec.Build(), Aim); var b = new Bot(sim, 3) { Sink = e => sim.Push(rec.Add(e)) }; double t = 0; var snaps = new List<double[]>(); while (!sim.Finished && t < 300) { t += .004; b.Step(t); sim.Advance(t); if (t - (snaps.Count > 0 ? snaps[^1][0] : 0) >= 1) snaps.Add(Replay.Snap(sim, t)); }
        var r = new Replay { Spec = spec, Aim = Aim, Events = rec.Events, Snaps = snaps, Length = t }; var back = Replay.FromBytes(r.ToBytes()); Assert.Equal("r4c", back.Spec.Kit!.Gun); var p = new Playback(back); Assert.True(p.Matches, p.Problem); Assert.True(p.Shots.Count > 2, $"{p.Shots.Count} shots, {p.Results.Count} rounds, {p.Problem}"); Assert.Equal(sim.TotalHits, p.Results.Sum(x => x.Hits)); Assert.Equal("r4c", p.RetrySpec(1).Kit!.Gun); Assert.NotNull(new Playback(new Replay { Spec = p.RetrySpec(1), Aim = Aim, Length = 1 }).S.Def.Weapons[0].Recoil);
        var other = spec.With(null); Assert.NotNull(spec.Kit); Assert.Null(other.Kit); Assert.Null(other.Build().Def.Weapons[0].Recoil);
        var key = BoardKey.Of(spec, "mouse")!; Assert.Equal("short r4c", key.Way); Assert.Equal(key, BoardKey.Parse(key.ToString())); Assert.Equal(("short", "r4c"), (key.Variant, key.Gun)); Assert.True(ScoreCheck.Board(r.ToBytes(), key).Ok); Assert.False(ScoreCheck.Board(r.ToBytes(), BoardKey.Of(other, "mouse")!).Ok); Assert.Null(BoardKey.Parse(key.ToString().Replace("r4c", "nogun"))); Assert.True(ScoreCheck.Round(r.ToBytes(), PlayItem.Of(spec)).Ok); Assert.False(ScoreCheck.Round(r.ToBytes(), PlayItem.Of(other)).Ok);
        spec.Kit!.Zoom = 90; Assert.False(ScoreCheck.Board(r.ToBytes(), key).Ok); Assert.NotNull(PlayItem.Of(spec).Problem(Arcminute.Core.Learn.SiegeLibrary.Built));
    }
    [Fact] public void RunsWithOtherGunsAreNotCompared()
    {
        var a = new RunRecord { Drill = "x" }; var b = new RunRecord { Drill = "x", Kit = new() { Gun = "r4c" } }; var c = new RunRecord { Drill = "x", Kit = new() { Gun = "r4c", Grip = "vertical" } }; Assert.Equal(3, new[] { a, b, c }.Select(r => r.LikeKey).Distinct().Count()); Assert.Equal("x|1|Beginner|full|mouse||False".Replace("Beginner", a.Level.ToString()), a.LikeKey); Assert.Equal("R4-C, 2.5x sight, flash hider, vertical grip", Guns.Say(new() { Gun = "r4c", Sight = "2.5", Zoom = 2.5, Barrel = "flash", Grip = "vertical" }));
        var back = System.Text.Json.JsonSerializer.Deserialize<RunRecord>(System.Text.Json.JsonSerializer.Serialize(c, Json.Data), Json.Data)!; Assert.Equal(c.LikeKey, back.LikeKey);
    }
    /// <summary>Every drill can be played with a Siege gun and a sight, by a player who does not know the gun.</summary>
    [Fact] public void ListeningRoundsThatEndWithAShotTakeAGun()
    {
        var all = Arcminute.Core.Audio.AudioDrills.All.Concat(AudioDrillsWithMaps()).DistinctBy(d => d.Id).ToList(); foreach (var d in all) { var s = Arcminute.Core.Audio.AudioSpec.For(d.Id, "intermediate", 5); Assert.Equal(Arcminute.Core.Audio.Gen.Make(s, 0, s.D, null).Asks.Any(a => a.K == Arcminute.Core.Audio.AskKind.Shoot), s.Shoots); }
        var shoot = all.Where(d => Arcminute.Core.Audio.AudioSpec.For(d.Id, "beginner", 5).Shoots).ToList(); Assert.True(shoot.Count >= 2); int more = 0;
        foreach (var d in shoot.Take(5)) foreach (var kit in new[] { new Kit { Gun = "r4c" }, new Kit { Gun = "r4c", Sight = "2.5", Zoom = 2.6 }, new Kit { Sight = "1.0", Zoom = 1.15 } })
        {
            var s = Arcminute.Core.Audio.AudioSpec.For(d.Id, "beginner", 5); s.Kit = kit; s.Trials = 6; var o = Arcminute.Core.Audio.AudioBot.Play(s, Aim, new(3), 120, out var sim); Assert.True(sim.Score > 40, $"{d.Id} {Guns.Say(kit)}: {sim.Score:0}"); if (kit.Sight != "") Assert.Equal(kit.Zoom, sim.Cur.Zoom);
            var back = new Arcminute.Core.Audio.AudioPlayback(Arcminute.Core.Audio.AudioReplay.FromBytes(o.ToBytes())); Assert.True(back.Matches, back.Problem); Assert.InRange(back.Rounds.Average(r => r.Score), sim.Score - .01, sim.Score + .01); more++;
        }
        Assert.True(more > 0); var plain = Arcminute.Core.Audio.AudioSpec.For(all.First(d => !shoot.Contains(d)).Id, "beginner", 5); plain.Kit = new() { Gun = "r4c" }; Assert.Throws<InvalidDataException>(plain.Validate); var bench = Arcminute.Core.Audio.AudioSpec.Benchmark(shoot[0].Id, 5); bench.Kit = new() { Gun = "r4c" }; Assert.Throws<InvalidDataException>(bench.Validate);
        var key = Arcminute.Core.Friends.BoardKey.Of(new Arcminute.Core.Audio.AudioSpec { Drill = shoot[0].Id, V = shoot[0].V, Kit = new() { Gun = "r4c" } }, "mouse")!; Assert.Equal("r4c", key.Gun); Assert.Equal(key, Arcminute.Core.Friends.BoardKey.Parse(key.ToString()));
    }
    /// <summary>Holding the button fires at the gun's own rate, and the view climbs.</summary>
    [Fact] public void ListeningRoundsFireAtTheGunsRate()
    {
        var d = Arcminute.Core.Audio.AudioDrills.All.First(x => Arcminute.Core.Audio.AudioSpec.For(x.Id, "beginner", 5).Shoots); var s = Arcminute.Core.Audio.AudioSpec.For(d.Id, "beginner", 5); s.Kit = new() { Gun = "r4c" }; var sim = new Arcminute.Core.Audio.AudioSim(s, Aim); double p = sim.T0 + .01; sim.Push(InEvent.Down(p, Btn.Fire)); sim.Advance(p + 1);
        int shots = sim.Fx.Count(f => f.K == FxKind.Shot); Assert.InRange(shots, 14, 15); Assert.True(sim.Pitch > 15, $"{sim.Pitch}"); sim.Push(InEvent.Up(p + 1, Btn.Fire)); sim.Advance(p + 1.05); int n = sim.Fx.Count(f => f.K == FxKind.Shot); sim.Advance(p + 1.6); Assert.Equal(n, sim.Fx.Count(f => f.K == FxKind.Shot));
    }
    static IEnumerable<Arcminute.Core.Audio.AudioDrill> AudioDrillsWithMaps() => Arcminute.Core.Audio.AudioGames.All.SelectMany(g => g.Presets).Select(p => Arcminute.Core.Audio.AudioDrills.Find(p.Drill)!).Where(d => d != null).Concat(Arcminute.Core.Maps.MapSounds.All.DistinctBy(d => (d.Kind, d.Both)));

    [Fact] public void EveryDrillWorksWithAGunAndASight()
    {
        var low = new System.Collections.Concurrent.ConcurrentBag<string>(); var all = Catalogue.Packs.Concat(Catalogue.MapPacks).SelectMany(p => p.Drills).ToList(); Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, d =>
        {
            bool gun = Guns.Takes(d); double Play(Kit? k, bool best = false) { var r = Bot.Play(Scenario.Build(Guns.Fit(d, k), Level.Standard, 3, "short"), Aim, 1, b => { b.Late = k != null; b.Perfect = best; }); return r.Trials == 0 ? -1 : r.Score; } double own = Play(null);
            foreach (var (sight, zoom) in new[] { ("", 0), ("1.0", 1.15), ("2.5", 2.6) }) { if (!gun && sight == "") continue; var k = new Kit { Gun = gun ? "r4c" : "", Barrel = gun ? "flash" : "", Grip = gun ? "vertical" : "", Sight = sight, Zoom = zoom }; double s = Play(k); if (s < 150 && s < own * .4 && Play(k, true) < 400) low.Add($"{d.Id} {sight} {s:0} instead of {own:0}"); }
        }); Assert.True(low.IsEmpty, string.Join("\n", low.Order()));
    }
}
