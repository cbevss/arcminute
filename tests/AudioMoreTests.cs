using Arcminute.Core.Audio;
/// <summary>Settings, presets and measurements do what their text says.</summary>
public class AudioMoreTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "arcminute-more-" + Guid.NewGuid().ToString("N")); public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
    static readonly AimSettings Aim = new() { GainH = .02, GainV = .02 }; public static IEnumerable<object[]> Drills => AudioDrills.All.Select(d => new object[] { d.Id });
    static AudioSpec Spec(string d, double k, ulong seed, string env = "") { var s = AudioSpec.For(d, "custom", seed); s.D = k; s.Env = env; return s; } static AudioSpec Set(AudioSpec s, params (string K, double V)[] v) { s.Tune ??= new(); foreach (var (k, x) in v) s.Tune.Set[k] = x; return s; }
    static IEnumerable<Trial> Many(Func<ulong, AudioSpec> f, int seeds = 10, int each = 12) { for (int s = 0; s < seeds; s++) { var p = f((ulong)(s * 17 + 1)); for (int i = 0; i < each; i++) yield return Gen.Make(p, i, p.D, null); } }
    static double AzOf(Trial t) => Ang.Wrap(Ang.YawOf(t.Emits.First(e => e.Main).Path.P[0] - t.Eye) - t.Yaw); static double Part<T>(IEnumerable<T> l, Func<T, bool> f) { var a = l.ToList(); Assert.NotEmpty(a); return a.Count(f) / (double)a.Count; }

    // ---- Settings of a drill ----
    [Theory, InlineData("blindturn"), InlineData("sight")] public void TheRearAndSideSharesAreKept(string d)
    {
        Assert.InRange(Part(Many(s => Set(Spec(d, .4, s), ("rear", .8))), t => Math.Abs(AzOf(t)) > 100), .74, .97); Assert.True(Part(Many(s => Set(Spec(d, .4, s), ("rear", 1))), t => Math.Abs(AzOf(t)) > 95) > .98); double R(double lean) => Part(Many(s => Set(Spec(d, .4, s), ("lean", lean))).Where(t => Math.Abs(AzOf(t)) is > 25 and < 155), t => AzOf(t) > 0); Assert.True(R(.6) > .72, R(.6).ToString()); Assert.True(R(-.6) < .28, R(-.6).ToString()); Assert.InRange(R(0), .35, .65);
    }
    [Fact] public void TheStairShareIsKept() { double P(double v) => Part(Many(s => Set(Spec("whichfloor", .6, s, "townhouse"), ("stairs", v))), t => t.Tag.Contains("stairs", StringComparison.OrdinalIgnoreCase)); Assert.True(P(1) > .95, P(1).ToString()); Assert.Equal(0, P(0)); }
    [Fact] public void StraightApproachesChangeDistanceMoreThanDirection()
    {
        double Side(double v) => Many(s => Set(Spec("follow", .4, s, "yard"), ("approach", v)), 8, 6).Average(t => { var p = t.Emits.First(e => e.Main).Path; double turn = 0, go = 0; for (int i = 1; i < p.P.Length; i++) { var a = p.P[i - 1] - t.Foot; var b = p.P[i] - t.Foot; turn += Math.Abs(Ang.Wrap(Ang.YawOf(b) - Ang.YawOf(a))) * Math.PI / 180 * a.Length; go += Math.Abs(b.Length - a.Length); } return go / (go + turn); }); double on = Side(1), off = Side(0); Assert.True(on > off + .15, $"{on:0.00} {off:0.00}");
    }
    [Theory, InlineData("slide", "sprint", 3.5), InlineData("jump", "run", 2.8), InlineData("vault", "run", 1.9)] public void MovesHaveARunUpAndTheirOwnPace(string move, string runUp, double least)
    {
        var l = Many(s => { var p = Spec("follow", .4, s, "yard"); p.Tune = new() { Moves = { move } }; p.Tune.Set["silence"] = 0; return p; }, 6, 4).ToList(); var ids = l.SelectMany(t => t.Hears).Where(h => h.Sound.StartsWith("step.")).Select(h => h.Sound.Split('.')[2]).ToList(); Assert.Contains(move, ids); Assert.Contains(runUp, ids); if (move == "jump") Assert.InRange(ids.Count(x => x == "land"), ids.Count(x => x == "jump") * .6, ids.Count(x => x == "jump")); Assert.True(ids.Count(x => x == runUp) >= ids.Count(x => x == move));
        double pace = l.Average(t => { var p = t.Emits.First(e => e.Main).Path; double m = 0, s = 0; for (int i = 1; i < p.P.Length; i++) { double d = (p.P[i] - p.P[i - 1]).Length; if (d > .05) { m += d; s += p.T[i] - p.T[i - 1]; } } return m / s; }); Assert.True(pace > least, $"{move} {pace:0.00} m/s"); if (move == "slide") Assert.Contains(l.SelectMany(t => t.Hears), h => h.Sound.EndsWith(".slide") && h.Path != null);
    }
    [Fact] public void EveryNewDistanceSoundIsHeardAtFiveMetresFirst()
    {
        foreach (var bench in new[] { false, true }) for (ulong s = 1; s < 9; s++) for (int i = 0; i < 20; i++) { var p = bench ? AudioSpec.Benchmark("nearfar", s) : Spec("nearfar", .6, s, "yard"); var t = Gen.Make(p, i, p.D, null); var r = t.Hears.Where(h => h.Emit == 1).ToList(); Assert.Equal(i % 5 == 0, r.Count > 0); if (r.Count > 0) { Assert.All(r, h => Assert.InRange((h.At - t.Eye).Length, 4.4, 5.6)); Assert.True(r.Max(h => h.T) < t.Hears.Where(h => h.Emit == 0).Min(h => h.T)); Assert.Equal(r[0].Sound, t.Hears.First(h => h.Emit == 0).Sound); } }
        var w = Many(s => { var p = Spec("nearfar", .5, s, "yard"); p.Tune = new() { Sounds = { "step" }, Moves = { "walk", "run" } }; return p; }).ToList(); Assert.All(w, t => { Assert.True(t.Hears.Where(h => h.Emit == 0).All(h => h.Sound.StartsWith("step."))); Assert.True(t.Asks[0].Truth <= 28.5); }); Assert.True(w.Select(t => t.Hears.Last().Sound).Distinct().Count() >= 4); Assert.All(w, t => Assert.All(t.Hears.Where(h => h.Emit == 0), h => Assert.InRange((h.At - t.Eye).Length / t.Asks[0].Truth, .85, 1.15)));
    }
    [Theory, InlineData("partition"), InlineData("whichfloor"), InlineData("follow"), InlineData("exit"), InlineData("blocked"), InlineData("routes")] public void AFightInTheDistanceIsHeardButIsNotTheTask(string d)
    {
        AudioSpec F(ulong s) { var p = Spec(d, .4, s); p.Tune = new() { Distract = { "fight.far", "env.fall" } }; p.Tune.Set["distract"] = 4; return p; } foreach (var t in Many(F, 6, 6)) { var b = t.Emits.Where(e => e.Back).ToList(); Assert.True(b.Count >= 4); Assert.All(b, e => { Assert.False(e.Main); Assert.InRange((e.Path.P[0] - t.Eye).Length, 15, 60); Assert.Contains(t.Hears, h => h.Emit == e.I); }); Assert.True(t.Emits.Select(e => e.I).Distinct().Count() == t.Emits.Count); }
        AudioBot.Play(F(3), Aim, new AudioBot(1, 0, .22), 240, out var good); Assert.True(good.Score > 80, $"{good.Score}"); if (d == "follow") Assert.All(good.Rounds.SelectMany(r => r.Obs), o => Assert.Null(o.Wrong));
    }
    [Fact] public void OtherPeopleWalkAcrossTheOneToFollow()
    {
        int near = 0, n = 0; foreach (var t in Many(s => Spec("routes", .7, s, "yard"), 8, 6)) { n++; var m = t.Emits.First(e => e.Main).Path; if (t.Emits.Any(e => !e.Main && !e.Back && Enumerable.Range(0, 200).Any(k => { double q = Math.Max(m.T[0], e.Path.T[0]) + k * .1; return q < Math.Min(m.End, e.Path.End) && (m.At(q) - e.Path.At(q)).Length < 2; }))) near++; } Assert.True(near > n * .4, $"{near} of {n}"); int up = 0; foreach (var t in Many(s => Spec("routes", .7, s, "carpark"), 8, 6)) { var p = t.Emits.First(e => e.Main).Path.P; if (p.Max(v => v.Y) - p.Min(v => v.Y) > 1) up++; } Assert.True(up > 3, $"{up} changed floor");
    }
    [Fact] public void HarderAdaptiveRoundsUseMoreComplexPlaces() { int Rooms(double d, ulong s) { var p = Spec("partition", d, s); p.Adaptive = true; return Enumerable.Range(0, 12).Sum(i => { var e = Gen.Make(p, i, d, null).Env.D; return e.Rooms.Count + e.Doors.Count; }); } double a = Enumerable.Range(1, 20).Average(s => Rooms(.05, (ulong)s)), b = Enumerable.Range(1, 20).Average(s => Rooms(.95, (ulong)s)); Assert.True(b > a * 1.15, $"{a} {b}"); }
    [Fact] public void AdaptiveRunsStartWithTheWeakSidesFromEarlierRuns() { var s = Spec("blindturn", .4, 5); s.Adaptive = true; s.Weights = new() { ["az4"] = .9 }; Assert.Equal(.9, new AudioSim(s, Aim).Weak["az4"], 6); s.Adaptive = false; Assert.Empty(new AudioSim(s, Aim).Weak); }

    // ---- Rooms and sources ----
    [Fact] public void ThickerWallsStopMoreAndSoftRoomsRingLess()
    {
        double Loud(double thick) { var e = EnvInst.Get("office", new() { Thick = thick }); var h = Enumerable.Range(0, e.Nodes.Count).Where(i => !e.Sees(e.Nodes[0] + Vec3.Up * 1.6, e.Nodes[i] + Vec3.Up)).Select(i => new Acoustics(e).Heard(e.Nodes[i] + Vec3.Up, e.Nodes[0] + Vec3.Up * 1.6)).ToList(); Assert.NotEmpty(h); return h.Average(x => x.DirectDb); } Assert.True(Loud(.5) > Loud(1) + 1); Assert.True(Loud(1) > Loud(3) + 1);
        Assert.NotEmpty(EnvTweak.Check(new() { Thick = 40 })); Assert.NotEmpty(EnvTweak.Check(new() { Soft = double.NaN })); Assert.NotEmpty(EnvTweak.Check(new() { Tall = 9 })); Assert.NotEmpty(AudioTune.Check(new() { Room = new() { Wall = "..\\x" } })); Assert.Empty(EnvTweak.Check(new()));
    }
    [Fact] public void TheRoomOfAnOwnDifficultyIsUsed() { var s = Spec("partition", .4, 3); s.Tune = new() { Room = new() { Tall = 1.5, Floor = "metal", Thick = 2 } }; var a = Gen.Make(s, 1, .4, null); var b = Gen.Make(Spec("partition", .4, 3), 1, .4, null); Assert.Equal(b.Env.Rooms[0].Hi.Y * 1.5, a.Env.Rooms[0].Hi.Y, 6); Assert.Equal(2, a.Env.Tweak.Thick); Assert.Contains(a.Hears, h => h.Sound.StartsWith("step.metal")); }
    [Fact] public void ASourceThatPointsAwayIsQuieterAndDuller()
    {
        double[] Go(Vec3 face) { var e = new Engine(new SoundConfig { Reverb = 0, Reflections = false }); var o = new float[Engine.Block * 2]; for (int i = 0; i < 60; i++) e.Render(o); var r = new Rng(3); var data = Enumerable.Range(0, 24000).Select(_ => (float)r.Range(-.5, .5)).ToArray(); e.Play(new() { Tag = 1, Data = data, Gain = .4f, Rate = 1, At = new(0, 0, 4), Face = face, Bus = 3 }); var x = new List<float>(); for (int b = 0; b < 150; b++) { e.Render(o); for (int i = 0; i < Engine.Block; i++) x.Add(o[2 * i]); } double B(double f) { var q = Biquad.Band(f, 3, Engine.Rate); double s = 0; foreach (var v in x) { double y = q.Run(v); s += y * y; } return 10 * Math.Log10(s + 1e-20); } return new[] { B(150), B(8000) }; }
        var to = Go(new(0, 0, -1)); var away = Go(new(0, 0, 1)); var none = Go(default); Assert.Equal(none[0], to[0], 1); Assert.Equal(none[1], to[1], 1); Assert.InRange(to[0] - away[0], 1, 5); Assert.InRange(to[1] - away[1], 10, 18); Assert.Equal((1f, 1f, 1f), Engine.Behind(-1));
    }
    [Fact] public void EveryVolumeSliderChangesOnlyItsOwnSounds()
    {
        var names = new[] { "steps", "equip", "env", "train", "feedback", "bed", "ui" }; double Run(SoundConfig c, string bus) { c.Reverb = 0; c.Reflections = false; var e = new Engine(c); var o = new float[Engine.Block * 2]; for (int i = 0; i < 60; i++) e.Render(o); e.Play(new() { Tag = 1, Data = Sounds.Get("tone.burst", 0), Gain = .3f, Rate = 1, At = new(0, 0, 3), Bus = Engine.Bus(bus), Flat = bus is "ui" or "feedback" }); double s = 0; for (int b = 0; b < 80; b++) { e.Render(o); foreach (var v in o) s += v * v; } return s; }
        foreach (var own in names) foreach (var bus in names) { var a = new SoundConfig(); var q = new SoundConfig(); switch (own) { case "steps": q.Steps = 0; break; case "equip": q.Equip = 0; break; case "env": q.Env = 0; break; case "train": q.Train = 0; break; case "feedback": q.Feedback = 0; break; case "bed": q.Bed = 0; break; default: q.Ui = 0; break; } double full = Run(a, bus), cut = Run(q, bus); Assert.True(full > 1e-6, bus); bool all = own == "train" && bus is "steps" or "equip" or "env"; if (own == bus) Assert.True(cut < full * 1e-6, own); else if (!all) Assert.Equal(full, cut, 9); }
    }
    [Fact] public void WhenTooMuchPlaysBackgroundGivesWayToFootsteps()
    {
        var e = new Engine(new SoundConfig()); var o = new float[Engine.Block * 2]; var data = new float[96000]; for (int i = 0; i < data.Length; i++) data[i] = .01f; for (int i = 0; i < Engine.MaxVoices; i++) e.Play(new() { Tag = 100 + i, Emitter = i, Data = data, Gain = .1f, Rate = 1, At = new(i % 7 - 3, 0, 5), Bus = Engine.Bus(i % 2 == 0 ? "env" : "steps") }); e.Render(o); while (e.TryBegun(out _)) { } for (int i = 0; i < 10; i++) e.Play(new() { Tag = 500 + i, Emitter = 60 + i, Data = data, Gain = .1f, Rate = 1, At = new(0, 0, 3), Bus = Engine.Bus("steps") }); e.Render(o); int got = 0; while (e.TryBegun(out var b)) if (b.Tag >= 500) got++; Assert.Equal(10, got);
    }
    [Fact] public void AddedObjectsAreCheckedAndCanLetSoundThrough() { var s = new AudioScene(); s.Room.Extra = new() { new() { At = new[] { 0, 1, 2.0 }, S = new[] { 3, 2, .3 }, Mat = "concrete", Stop = 9 } }; Assert.NotEmpty(AudioScene.Check(s)); }

    // ---- Measurements ----
    [Fact] public void TrackingMeasuresTheTimeOnTheSource()
    {
        var s = Set(Spec("follow", .4, 9, "yard"), ("silence", 0)); AudioBot.Play(s, Aim, new AudioBot(1, 0, .2), 240, out var good); AudioBot.Play(s, Aim, new AudioBot(1, 60, .2), 240, out var off); var a = good.Rounds.SelectMany(r => r.Obs).ToList(); var b = off.Rounds.SelectMany(r => r.Obs).ToList(); Assert.All(a, o => { Assert.InRange(o.On!.Value, .85, 1.0001); Assert.InRange(o.Mean!.Value, 0, 8); Assert.InRange(o.Rough!.Value, 0, 60); Assert.InRange(o.Lost!.Value, 0, 3); }); Assert.True(b.Average(o => o.On!.Value) < .6); Assert.True(b.Average(o => o.Lost!.Value) > a.Average(o => o.Lost!.Value) + 1); var re = a.Where(o => o.React != null).Select(o => o.React!.Value).ToList(); Assert.NotEmpty(re); Assert.All(re, x => Assert.InRange(x, 0, 1.5));
    }
    [Fact] public void ATargetSplitsListeningFromMouseControl()
    {
        AudioBot.Play(Spec("sight", .4, 9), Aim, new AudioBot(1, 0, .22), 240, out var sim); var o = sim.Rounds.SelectMany(r => r.Obs).Where(x => x.Hit != null).ToList(); Assert.NotEmpty(o); Assert.All(o, x => { Assert.NotNull(x.Acq); Assert.True(x.Acq <= x.Hit + 1e-6); Assert.NotNull(x.Sight); if (x.Vis != null) Assert.InRange(x.Vis.Value, 0, x.Hit!.Value + .001); }); Assert.Equal(1.5, sim.Cur.Zoom, 6);
    }
    static List<(AudioRecord, Obs)> L(string drill, params Obs[] o) { var r = new AudioRecord { Drill = drill, Kind = "practice", Rounds = o.Length, Obs = o.ToList(), When = "2026-05-01T09:00:00Z" }; return o.Select(x => (r, x)).ToList(); } static AudioStats.Kpi K(List<(AudioRecord, Obs)> l, string id) => AudioStats.Detail(l).Single(k => k.Id == id);
    [Fact] public void DrillNumbersAddUp()
    {
        Assert.Empty(AudioStats.Detail(new List<(AudioRecord, Obs)>()));
        var d = L("nearfar", new Obs { K = "distance", M = 10, Said = 20 }, new Obs { K = "distance", M = 10, Said = 10 }, new Obs { K = "distance", M = 20, Said = 10 }, new Obs { K = "distance", M = 10, Said = 6 }); Assert.Equal((10 + 0 + 10 + 4) / 4.0, K(d, "dm").Value!.Value, 6); Assert.Equal(25, K(d, "dover").Value!.Value, 6); Assert.Equal(50, K(d, "dunder").Value!.Value, 6);
        var r = L("tone", new Obs { K = "react", Want = "Shoot", Got = "Shoot", Ok = true, Rt = .2 }, new Obs { K = "react", Want = "Shoot", Got = "Shoot", Ok = true, Rt = .3 }, new Obs { K = "react", Want = "Shoot", Got = "Wait" }, new Obs { K = "react", Want = "Wait", Got = "Shoot" }, new Obs { K = "react", Want = "Shoot", Got = "Too early" }); Assert.Equal(250, K(r, "ravg").Value!.Value, 6); Assert.Equal(200, K(r, "rmin").Value!.Value, 6); Assert.Equal(300, K(r, "rmax").Value!.Value, 6); Assert.Equal(20, K(r, "early").Value!.Value, 6); Assert.Equal(100, K(r, "nogo").Value!.Value, 6); Assert.Equal(25, K(r, "rmiss").Value!.Value, 6); Assert.DoesNotContain(AudioStats.Detail(r), k => k.Id == "rsd");
        var t = L("blindturn", new Obs { K = "direction", Got = "x", Az = 0, H = 170, Err = 170 }, new Obs { K = "direction", Got = "x", Az = 180, H = 5, Err = 5 }, new Obs { K = "direction", Got = "x", Az = 90, H = -30, Err = 30 }, new Obs { K = "direction", Got = "x", Az = -90, H = -30, Err = 30 }); Assert.Equal(50, K(t, "flip").Value!.Value, 6); Assert.Equal(50, K(t, "under").Value!.Value, 6);
        var e = L("echo", new Obs { I = 0, K = "order", Ok = true, Got = "1" }, new Obs { I = 0, K = "order", Ok = true, Got = "2" }, new Obs { I = 1, K = "order", Ok = true, Got = "1" }, new Obs { I = 1, K = "order", Ok = false, Got = "3" }); Assert.Equal(50, K(e, "whole").Value!.Value, 6); Assert.Equal(2, K(e, "long").Value!.Value, 6); Assert.Equal(75, K(e, "place").Value!.Value, 6);
        var x = L("exit", new Obs { K = "shoot", Want = "Door", Ok = true, Pre = 4, Hit = .5, Acq = .3, Vis = .2, Shots = 1, Sight = true }, new Obs { K = "shoot", Want = "Door", Ok = false, Pre = 40, Hit = .9, Acq = .7, Shots = 3, Sight = false }); Assert.Equal(50, K(x, "door").Value!.Value, 6); Assert.Equal(200, K(x, "fire").Value!.Value, 6); Assert.Equal(500, K(x, "ads").Value!.Value, 6); Assert.Equal(900, K(x, "hip").Value!.Value, 6); Assert.Equal(50, K(x, "first").Value!.Value, 6);
    }
    [Theory, MemberData(nameof(Drills))] public void EveryDrillHasItsOwnNumbersAfterARun(string drill) { var a = AudioBot.Play(Spec(drill, .5, 12), Aim, new AudioBot(3, 10, .3, .15), 240, out var sim); var rec = AudioRecord.From(sim, a.Length, new SoundConfig(), "Test", "p", "shared", "mouse"); var k = AudioStats.Detail(rec.Obs.Select(o => (rec, o)).ToList()); Assert.True(k.Count >= 3, $"{k.Count}: " + string.Join(", ", k.Select(q => q.Name))); Assert.All(k, q => { Assert.True(double.IsFinite(q.Value!.Value)); Assert.True(q.N > 0 && q.How != "" && q.Name != ""); if (q.Unit == "%" && q.Id is not ("dsd" or "memsd")) Assert.InRange(q.Value.Value, 0, 100.0001); }); }
    [Fact] public void ABenchmarkLayoutCanOnlyBeStartedOnce() { var a = new AudioStore(new Store(dir)); var s = AudioSpec.Benchmark("tone", 5); Assert.False(a.Started(s)); Assert.True(a.Claim(s)); Assert.True(a.Started(s)); Assert.False(a.Claim(s)); var again = new AudioStore(new Store(dir)); Assert.True(again.Started(s)); Assert.False(again.Claim(s)); Assert.True(again.Claim(AudioSpec.Benchmark("tone", 6))); Assert.True(again.Claim(AudioSpec.Benchmark("echo", 5))); }

    // ---- What the text promises ----
    [Fact] public void PresetsDoWhatTheirTextSays()
    {
        IEnumerable<Trial> P(string id, int seeds = 8) => Many(s => AudioGames.Preset(id)!.Spec(s), seeds); Assert.True(Part(P("r6siege/stairs"), t => t.Tag.Contains("stairs", StringComparison.OrdinalIgnoreCase)) > .9); Assert.All(P("r6siege/nearfar"), t => Assert.All(t.Hears, h => Assert.StartsWith("step.", h.Sound))); Assert.All(P("r6siege/noise", 3), t => Assert.Contains(t.Emits, e => e.Back)); Assert.All(P("r6siege/pair", 4), t => Assert.All(t.Hears.Where(h => h.Sound.StartsWith("step.")), h => Assert.StartsWith("step.concrete", h.Sound)));
        foreach (var (id, least) in new[] { ("tf2/spy", .8), ("bo7/spin", .95), ("doometernal/behind", .95), ("marvelrivals/flank", .55) }) Assert.True(Part(P(id), t => Math.Abs(AzOf(t)) > 95) > least, id); Assert.True(P("arenabreakout/range").Max(t => t.Asks[0].Truth) > 30);
    }
    /// <summary>With the sound off, the place you see does not tell you where the sound will come from.</summary>
    [Theory, MemberData(nameof(Drills))] public void WhatYouSeeDoesNotSayWhereTheSoundIs(string drill)
    {
        var l = Enumerable.Range(0, 100).AsParallel().AsOrdered().SelectMany(s => Enumerable.Range(0, 10).Select(i => { var t = Gen.Make(Spec(drill, .5, (ulong)s + 40), i, .5, null); var a = t.Asks[0]; int ans = a.K switch { AskKind.Metres => (int)Math.Clamp(Math.Log2(Math.Max(1, a.Truth)) * 1.5, 0, 9), AskKind.React => a.Right, _ when t.Emits.Any(e => e.Main) => (int)Math.Floor((AzOf(t) + 202.5) / 45) % 8, _ => -1 }; return (A: ans, Seen: new[] { "place " + t.EnvId, "walls " + t.Env.Tweak.Wall + t.Env.Tweak.Thick, "floor " + t.Env.Tweak.Floor }); })).ToList();
        double common = l.GroupBy(x => x.A).Max(g => g.Count()) / (double)l.Count; for (int f = 0; f < 3; f++) { double best = l.GroupBy(x => x.Seen[f]).Sum(g => g.GroupBy(x => x.A).Max(q => q.Count())) / (double)l.Count; Assert.True(best < common + .12, $"{l[0].Seen[f]}: {best:P0} by looking, {common:P0} always saying the same"); }
    }
}
