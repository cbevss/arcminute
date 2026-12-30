public class SimTests
{
    static readonly AimSettings Aim = new() { GainH = 0.03, GainV = 0.03 };
    static DrillDef D(string id) => Catalogue.Find(id)!.Value.Drill;
    static DrillDef Still(params TargetDef[] t) => new() { Id = "t", Name = "t", Task = new() { Count = 1, Short = 1, Delay = 0.1, Gap = 0.1 }, Waves = new() { new() { Window = 2, T = t.ToList() } } };
    static Sim Run(Sim s, params InEvent[] e) { foreach (var x in e.OrderBy(x => x.T)) s.Push(x); s.Advance(20); return s; }
    static InEvent Aimed(double t, double yaw, double pitch) => InEvent.Move(t, Math.Round(yaw / 0.03), Math.Round(-pitch / 0.03));
    static InEvent[] Click(double t) => new[] { InEvent.Down(t, Btn.Fire), InEvent.Up(t + 0.03, Btn.Fire) };

    /// <summary>The same trace played through frame clocks of different rates, as the game does it.</summary>
    static Sim Framed(Scenario sc, List<InEvent> trace, double fps, double length, int dropEvery = 0)
    {
        var s = new Sim(sc, Aim); int i = 0; double sim = 0, n = 0; var r = new Rng(3); while (sim < length) { n++; double dt = 1 / fps; if (dropEvery > 0 && n % dropEvery == 0) dt *= 3; sim += dt; var batch = new List<InEvent>(); while (i < trace.Count && trace[i].T <= sim) batch.Add(trace[i++]); foreach (var e in batch) s.Push(e); s.Advance(sim); s.Push(InEvent.Frame(sim + 0.0004, sim)); s.Fx.Clear(); if (s.Finished) break; } return s;
    }
    [Theory, InlineData("shared.flick_field"), InlineData("r6siege.slit_hold"), InlineData("r6siege.alternate_lean"), InlineData("shared.pair_switch")]
    public void RenderRateDoesNotChangeTheRun(string id)
    {
        var sc = Scenario.Build(D(id), Level.Standard, 42); var trace = new List<InEvent>(); var played = Bot.Run(sc, Aim, 5, log: trace); double end = played.T + 1; trace.RemoveAll(e => e.T > played.T - 0.01); var free = new Sim(sc, Aim); foreach (var e in trace) free.Push(e); free.Advance(end); Assert.Equal(played.Results.Select(r => r.Score), free.Results.Select(r => r.Score)); var runs = new[] { 60.0, 144, 240, 500 }.ToDictionary(f => f, f => Framed(sc, trace, f, end)); runs[1000] = Framed(sc, trace, 144, end, 20);
        foreach (var (f, s) in runs)
        {
            Assert.True(Math.Abs(free.Yaw - s.Yaw) < 1e-9, $"{f} FPS: {free.Yaw} against {s.Yaw}, end {free.T} / {s.T}, shots {free.Shots.Count}/{s.Shots.Count}"); Assert.Equal(free.Pitch, s.Pitch, 9);
            // Shots may only differ when the target moved across the crosshair edge within one frame.
            double tol = f == 1000 ? 3 / 144.0 : 1 / f; int n = Math.Min(free.Shots.Count, s.Shots.Count), diff = 0; for (int i = 0; i < n; i++) if (free.Shots[i].Valid != s.Shots[i].Valid) { diff++; var o = sc.Opps[free.Shots[i].Opp]; double sp = o.Targets.Max(t => t.Path.Turns.Length + (t.Path.T.Length > 1 ? t.Path.Velocity(0.3).Length + 5 : 0)); Assert.True(sp > 0, "a still target must score the same at every frame rate"); }
            Assert.True(diff <= Math.Max(1, n * tol * 3), $"{diff} of {n} shots changed at {f} FPS"); Assert.InRange(Math.Abs(s.Results.Sum(r => r.Score) - free.Results.Sum(r => r.Score)) / free.Results.Count, 0, 0.02);
        }
    }
    [Fact] public void ShotUsesTheFrameThePlayerSaw()
    {
        // A plate moving at 10 m/s, 10 m away. At the click it has already left the crosshair, but the last frame showed it there.
        var d = Still(new TargetDef { S = new[] { 0.3, 0.3 }, Path = new() { K = "line", At = new[] { -5.0, 1.6, 10 }, To = new[] { 5.0, 1.6, 10 }, Speed = 10 } }); var sc = Scenario.Build(d, Level.Standard, 1);
        double centre = sc.Opps[0].Delay + 0.5; double clickAt = centre + 0.03; var a = new Sim(sc, Aim); foreach (var e in Click(clickAt)) a.Push(e); a.Advance(clickAt + 0.05); Assert.False(a.Shots[0].Valid);
        var b = new Sim(sc, Aim); b.Advance(centre); b.Push(InEvent.Frame(centre + 0.001, centre)); foreach (var e in Click(clickAt)) b.Push(e); b.Advance(clickAt + 0.05); Assert.True(b.Shots[0].Valid); Assert.Equal(centre, b.Shots[0].PoseT, 6);
        // A frame submitted after the click must not be used.
        var c = new Sim(sc, Aim); c.Advance(centre); foreach (var e in Click(clickAt)) c.Push(e); c.Push(InEvent.Frame(clickAt + 0.001, centre)); c.Advance(clickAt + 0.05); Assert.False(c.Shots[0].Valid);
    }
    [Fact] public void EachDeltaIsAppliedOnce() { var s = new Sim(Scenario.Build(D("shared.flick_field"), Level.Standard, 1), Aim); for (int i = 0; i < 1000; i++) s.Push(InEvent.Move(i * 0.000125, 3, -2)); s.Advance(1); Assert.Equal(90, s.Yaw, 9); Assert.Equal(60, s.Pitch, 9); }
    [Fact] public void InversionAndSeparateAxes() { var a = new AimSettings { GainH = 0.02, GainV = 0.05, InvertX = true, InvertY = true }; var s = new Sim(Scenario.Build(D("shared.flick_field"), Level.Standard, 1), a); s.Push(InEvent.Move(0.01, 100, 100)); s.Advance(0.1); Assert.Equal(-2, s.Yaw, 9); Assert.Equal(5, s.Pitch, 9); }
    [Fact] public void ProjectionDoesNotChangeTurning() { var y = new List<double>(); foreach (var (h, v) in new[] { (90.0, 60.0), (120, 80), (75, 60), (131, 73) }) { var s = new Sim(Scenario.Build(D("shared.flick_field"), Level.Standard, 1), new() { GainH = 0.03, GainV = 0.03, HFov = h, VFov = v }); s.Push(InEvent.Move(0.01, 777, 0)); s.Advance(0.1); y.Add(s.Yaw); } Assert.All(y, v => Assert.Equal(y[0], v, 12)); }
    [Fact] public void RunsAreDeterministic() { foreach (var id in new[] { "r6siege.corner_slices", "shared.crossing_rail" }) { var sc = Scenario.Build(D(id), Level.Advanced, 9); var a = Bot.Run(sc, Aim, 3); var b = Bot.Run(Scenario.Build(D(id), Level.Advanced, 9), Aim, 3); Assert.Equal(a.Yaw, b.Yaw); Assert.Equal(a.Results.Select(r => r.Score), b.Results.Select(r => r.Score)); } }

    [Fact] public void WallsBlockShots() { var d = Still(new TargetDef { Path = new() { At = new[] { 0, 1.6, 10.0 } } }); d.Arena.Add(new() { P = "box", At = new[] { 0, 0, 5.0 }, S = new[] { 2.0, 3, 0.2 } }); var s = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), Click(0.5)); Assert.Equal(0, s.Results[0].Hits); Assert.Equal(1, s.Results[0].Blocked); Assert.Equal(0, s.Results[0].Score); Assert.True(s.Results[0].TimedOut); }
    [Fact] public void RepeatedClicksCannotInflateHits() { var d = Still(new TargetDef { Path = new() { At = new[] { 0, 1.6, 10.0 } } }, new TargetDef { Path = new() { At = new[] { 8, 1.6, 10.0 } } }); var ev = Enumerable.Range(0, 20).SelectMany(i => Click(0.2 + i * 0.08)).ToArray(); var s = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), ev); Assert.Equal(1, s.Results[0].Hits); Assert.True(s.Results[0].Misses > 5); Assert.True(s.Results[0].Score < 0.1); }
    [Fact] public void TwoShotsInOneFrameBothResolve() { var d = Still(new TargetDef { Hp = 2, Path = new() { At = new[] { 0, 1.6, 10.0 } } }); d.Weapons[0].Rpm = 3000; var s = new Sim(Scenario.Build(d, Level.Standard, 1), Aim); s.Advance(0.5); foreach (var e in new[] { InEvent.Down(0.501, Btn.Fire), InEvent.Up(0.51, Btn.Fire), InEvent.Down(0.525, Btn.Fire), InEvent.Up(0.53, Btn.Fire) }) s.Push(e); s.Advance(0.6); Assert.Equal(2, s.Results[0].Hits); Assert.True(s.Results[0].Success); }
    [Fact] public void ProtectedTargetsScoreSeparately()
    {
        var d = Still(new TargetDef { Role = "protected", Path = new() { At = new[] { 0, 1.6, 10.0 } } }); var held = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim)); Assert.True(held.Results[0].NoShoot); Assert.True(held.Results[0].Success); Assert.Equal(1, held.Results[0].Score); var shot = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), Click(0.5)); Assert.Equal(1, shot.Results[0].NoShootHits); Assert.Equal(0, shot.Results[0].Score); var sum = Scoring.Summarise(shot.Results, d); Assert.Equal(0, sum.HoldRate); Assert.True(double.IsNaN(sum.HitRate));
    }
    [Fact] public void EarlyShotsAreCounted() { var d = Still(new TargetDef { Path = new() { At = new[] { 0, 1.6, 10.0 } } }); d.Task.Delay = 1; var s = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), Click(0.5).Concat(Click(1.3)).ToArray()); Assert.Equal(1, s.Results[0].Early); Assert.True(s.Results[0].Success); Assert.False(s.Results[0].FirstShotHit); }
    [Fact] public void TrackingCountsVisibleTimeOnly() { var d = Still(new TargetDef { S = new[] { 0.6, 0.6 }, Path = new() { K = "line", At = new[] { -4.0, 1.6, 10 }, To = new[] { 4.0, 1.6, 10 }, Speed = 4 } }); d.Task.Mode = "track"; d.Arena.Add(new() { At = new[] { 0, 0, 8.0 }, S = new[] { 2.0, 3, 0.1 } }); var s = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim)); var r = s.Results[0]; Assert.InRange(r.VisibleTime, 1.2, 1.65); Assert.Equal(2, r.Window, 6); Assert.InRange(r.End - r.Start, 1.99, 2.01); }
    [Fact] public void InterruptedOpportunitiesAreKeptWithAReason() { var s = new Sim(Scenario.Build(D("shared.flick_field"), Level.Standard, 1, "short"), Aim); s.Advance(1.2); s.Push(new(1.21, InKind.Interrupt, 0, 0)); s.Advance(60); Assert.Contains(s.Results, r => r.Invalid == "Window lost focus"); Assert.Equal(s.Results.Count - 1, Scoring.Summarise(s.Results, D("shared.flick_field")).Trials); }
    [Fact] public void ProjectilesTravelAndDrop() { var d = Still(new TargetDef { S = new[] { 0.3, 0.3 }, Path = new() { At = new[] { 0, 1.6, 40.0 } } }); d.Weapons[0].Speed = 80; d.Weapons[0].Drop = 9.8; var flat = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), Click(0.3)); Assert.Equal(0, flat.Results[0].Hits); double up = Math.Asin(9.8 * 40 / 6400) / 2 * 180 / Math.PI; var hit = Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), new[] { Aimed(0.05, 0, up) }.Concat(Click(0.3)).ToArray()); Assert.Equal(1, hit.Results[0].Hits); Assert.InRange(hit.Results[0].FirstHit, 0.6, 0.75); }
    [Theory, InlineData("r6siege.two_heights"), InlineData("shared.pair_switch"), InlineData("r6siege.slit_hold"), InlineData("shared.crossing_rail")]
    public void ControlledPlayBeatsSpamAndIdling(string id) { var sc = Scenario.Build(D(id), Level.Standard, 4); double play = Bot.Play(sc, Aim, 1).Score, spam = Bot.Play(sc, Aim, 1, b => b.Spam = true).Score, none = Bot.Play(sc, Aim, 1, b => b.Pacifist = true).Score; Assert.True(play > spam + 100 || id == "shared.crossing_rail"); if (id != "shared.crossing_rail") Assert.True(play > none + 200); }
    [Fact] public void MirroredRunsAreEquivalent() { var d = D("r6siege.two_heights"); var a = Bot.Play(Scenario.Build(d, Level.Standard, 8), Aim, 2, b => b.Perfect = true); var m = Bot.Play(Scenario.Build(d, Level.Standard, 8, mirror: true), Aim, 2, b => b.Perfect = true); Assert.InRange(Math.Abs(a.Score - m.Score), 0, 15); }
    [Fact] public void SchedulesAreBalanced() { var sc = Scenario.Build(D("r6siege.two_heights"), Level.Standard, 77); Assert.Equal(24, sc.Opps.Length); Assert.All(sc.Opps.GroupBy(o => o.Wave), g => Assert.Equal(4, g.Count())); foreach (var id in Games.All.SelectMany(g => g.TestDrills.Values).Distinct()) for (ulong seed = 1; seed <= 40; seed++)
            {
                var d = D(id); var s = Scenario.Build(d, Level.Standard, seed, "short"); var w = d.Waves.Where(x => x.Lv <= 1).ToList(); int once = w.Sum(x => x.W); if (d.Task.Mode == "track" && d.Task.Short == 1) continue;
                Assert.True(s.Opps.Length % once == 0, id + ": the short form does not hold every wave equally often"); int k = s.Opps.Length / once; Assert.All(s.Opps.GroupBy(o => o.Wave), g => Assert.Equal(d.Waves[g.Key].W * k, g.Count()));
                foreach (var v in new[] { "test", "quick" }) { var b = Scenario.Build(d, Level.Standard, seed, v); var per = w.Select(x => b.Opps.Count(o => o.Wave == d.Waves.IndexOf(x)) / (double)x.W).ToList(); Assert.True(per.Max() - per.Min() <= 1, $"{id} {v} seed {seed}: uneven waves"); if (w.All(x => x.Mirror)) Assert.True(Math.Abs(b.Opps.Count(o => o.Mirrored) * 2 - b.Opps.Length) <= 2, $"{id} {v} seed {seed}: leans to one side"); }
                if (w.All(x => x.Mirror)) { int lean = s.Opps.Count(o => o.Mirrored) * 2 - s.Opps.Length; Assert.True(Math.Abs(lean) <= 1, $"{id} seed {seed}: {string.Join(" ", s.Opps.Select(o => o.Wave + (o.Mirrored ? "m" : "")))}"); }
            }
    }
    static OppResult FlickWith(TargetDef target, params InEvent[] e) { var d = Still(target); d.Task.Delay = 0.2; return Run(new Sim(Scenario.Build(d, Level.Standard, 1), Aim), e).Results[0]; }
    static IEnumerable<InEvent> Sweep(double from, double secs, double deg) { int n = (int)(secs / 0.004); double sent = 0; for (int i = 1; i <= n; i++) { double u = i / (double)n, want = Math.Round(deg / Aim.GainH * u * u * (3 - 2 * u)); yield return InEvent.Move(from + i * 0.004, (float)(want - sent), 0); sent = want; } }
    [Fact] public void TremorIsNotTheFirstMovement()
    {
        // Quick shaking on the spot, then one clean movement onto a target 10 degrees away.
        double x = 10 * Math.Tan(10 * Math.PI / 180); var ev = new List<InEvent>(); for (int i = 0; i < 40; i++) ev.Add(InEvent.Move(0.21 + i * 0.004, i % 6 < 3 ? 3 : -3, 0)); ev.AddRange(Sweep(0.42, 0.12, 10)); ev.AddRange(Click(0.75));
        var r = FlickWith(new TargetDef { Path = new() { At = new[] { x, 1.6, 10.0 } } }, ev.ToArray()); Assert.InRange(r.FlickRatio, 0.95, 1.05); Assert.InRange(r.React, 0.2, 0.3); Assert.Equal(0, r.Corrections);
    }
    [Fact] public void HoldingForATargetIsNotStoppingShort()
    {
        // The target walks into a crosshair that waits for it.
        var r = FlickWith(new TargetDef { Path = new() { K = "line", At = new[] { -1.2, 1.6, 10.0 }, To = new[] { 3, 1.6, 10.0 }, Speed = 2 } }, Sweep(0.45, 0.06, -1).Concat(Click(0.76)).ToArray()); Assert.True(double.IsNaN(r.FlickRatio)); Assert.True(r.Hits > 0);
    }
    [Fact] public void FirstMovementIsJudgedAgainstTheMovingTarget()
    {
        // The target runs right at 4 m/s. The hand goes straight to where the target will be, so nothing was overshot.
        double at(double t) => Math.Atan2(1 + 4 * (t - 0.2), 10) * 180 / Math.PI; var ev = Sweep(0.42, 0.14, at(0.56)).Concat(Click(0.9)).ToArray();
        var r = FlickWith(new TargetDef { Path = new() { K = "line", At = new[] { 1, 1.6, 10.0 }, To = new[] { 6, 1.6, 10.0 }, Speed = 4 } }, ev); Assert.InRange(r.FlickRatio, 0.93, 1.07); Assert.True(r.EndErr < 1);
    }
    [Fact] public void StickLookIsRenderRateIndependent() { double Y(double step) { var s = new Sim(Scenario.Build(D("shared.flick_field"), Level.Standard, 1), Aim); s.Push(new(0.01, InKind.StickLook, 0.7f, 0)); for (double t = 0; t < 1; t += step) s.Advance(t); s.Advance(1); return s.Yaw; } Assert.Equal(Y(1 / 60.0), Y(1 / 480.0), 9); Assert.InRange(Y(0.01), 40, 200); }
    // Rounded times once made a scheduled moment fall between two steps, so a weapon change or cue silently never happened.
    [Fact] public void EveryTimedEventHappensExactlyOnce()
    {
        int swaps = 0, cues = 0, appears = 0; foreach (var d in Catalogue.Packs.SelectMany(p => p.Drills).Where(d => d.Waves.Any(w => w.Swap != null || w.Cue != null || w.Shove != null)))
            foreach (ulong seed in new ulong[] { 1, 2, 3 })
            {
                var s = new Sim(Scenario.Build(d, Level.Standard, seed), new AimSettings()); double t = 0; var seen = new Dictionary<(FxKind, int, int), int>(); s.OnTick = x => { foreach (var f in x.Fx) if (f.K is FxKind.Swap or FxKind.Cue or FxKind.Appear) { var k = (f.K, x.Opp, f.K == FxKind.Appear ? f.Target : 0); seen[k] = seen.GetValueOrDefault(k) + 1; } x.Fx.Clear(); };
                while (!s.Finished && t < 900) { t += 0.05; s.Advance(t); }
                for (int i = 0; i < s.S.Opps.Length; i++)
                {
                    var o = s.S.Opps[i]; if (o.Swap is { } w && w[0] < o.Window - 0.01) { Assert.True(seen.GetValueOrDefault((FxKind.Swap, i, 0)) == 1, $"{d.Id} seed {seed} round {i}: weapon change at {w[0]}"); swaps++; }
                    if (o.Cue != null && o.CueAt < o.Window - 0.01) { Assert.True(seen.GetValueOrDefault((FxKind.Cue, i, 0)) == 1, $"{d.Id} seed {seed} round {i}: cue at {o.CueAt}"); cues++; }
                    for (int j = 0; j < o.Targets.Length; j++) if (o.Targets[j].On == Trigger.Time && o.Targets[j].At < o.Window - 0.01) { Assert.True(seen.GetValueOrDefault((FxKind.Appear, i, j)) == 1, $"{d.Id} seed {seed} round {i}: target {j} at {o.Targets[j].At}"); appears++; }
                }
            }
        Assert.True(swaps > 50 && cues > 200 && appears > 500, $"{swaps} {cues} {appears}");
    }
    [Fact] public void TheWeaponIsReadyWhenARoundStarts()
    {
        var d = Catalogue.Find("quakechampions.far_window")!.Value.Drill; var s = new Sim(Scenario.Build(d, Level.Advanced, 7919), new AimSettings()); double t = 0; int opp = -1; bool down = false;
        // Fire as late as possible in every round, then again at the start of the next one.
        while (!s.Finished && t < 300 && s.Opp < 8) { t += 0.004; if (down) { s.Push(InEvent.Up(t, Btn.Fire)); down = false; } else if (s.Phase == Phase.Live && (s.Opp != opp || s.T - s.T0 > s.O!.Window - 0.05)) { int n = s.Shots.Count; s.Push(InEvent.Down(t, Btn.Fire)); down = true; bool first = s.Opp != opp; opp = s.Opp; s.Advance(t); if (first) Assert.True(s.Shots.Count == n + 1, $"round {s.Opp}: the first shot was refused"); } s.Advance(t); }
        Assert.True(opp >= 6);
    }
    [Fact] public void ShotsAlreadyOnTheirWayAreNotWrong()
    {
        // A more urgent target appears 1 s into the round. Hits on the first one count until a person could have reacted, then they are wrong.
        var d = new DrillDef { Id = "t.order", Name = "t", Skill = "burst", Task = new() { Mode = "burst", Order = "prio", Count = 1, Delay = 0.3 }, Weapons = { new() { Mode = "semi", Rpm = 600 } }, Waves = { new() { Window = 5, T = { new() { Hp = 20, Prio = 1, Path = new() { At = new[] { 0, 1.6, 10.0 } } }, new() { Hp = 1, Prio = 0, At = 1, Path = new() { At = new[] { 4, 1.6, 10.0 } } } } } } };
        OppResult Fire(double at) { var s = new Sim(Scenario.Build(d, Level.Standard, 1), Aim); double t = 0; bool fired = false; while (!s.Finished && t < 20) { t += 0.004; if (!fired && s.Phase == Phase.Live && s.T - s.T0 > at) { s.Push(InEvent.Down(t, Btn.Fire)); fired = true; } s.Advance(t); } return s.Results[0]; }
        Assert.Equal((1, 0), (Fire(0.5).Hits, Fire(0.5).Wrong)); Assert.Equal((1, 0), (Fire(1.2).Hits, Fire(1.2).Wrong)); Assert.Equal((0, 1), (Fire(1.5).Hits, Fire(1.5).Wrong));
    }
}
