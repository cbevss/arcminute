using System.Collections.Concurrent;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
using Xunit;

namespace Arcminute.Tests;

public class LiveTests
{
    static readonly AimSettings aim = new() { GainH = .02, GainV = .02 };
    /// <summary>Looks at the score at every step like the display does, and checks what it says on the way.</summary>
    static string? Aim(DrillDef d, ulong seed, Action<Bot>? tune = null)
    {
        LiveScore? l = null; double points = 0, high = 0, jump = 0, was = 0; int done = 0, good = 0, bad = 0, ups = 0; bool track = d.Task.Mode == "track", holds = false, closed = false; Sim? sim = null; var sc = Scenario.Build(d, Level.Standard, seed); holds = sc.Opps.Any(o => o.NoShoot);
        void Look(Sim s) { sim = s; l ??= new AimLive(s) { Best = 400 }; l.Step(); if (!(l.Score >= -1e-9 && l.Score <= l.Max + 1e-9)) high = l.Score; if (track && l.Open && closed && !holds) jump = Math.Max(jump, Math.Abs(l.Score - was)); closed = l.Open; was = l.Score; foreach (var e in l.Events) { if (e.K == ScoreKind.Points) points += e.A; if (e.K == ScoreKind.Completed) done++; if (e.K == ScoreKind.Correct) good++; if (e.K == ScoreKind.StreakUp) ups++; if (e.K == ScoreKind.PersonalBest) bad++; } l.Events.Clear(); }
        var s = Bot.Run(sc, aim, seed, tune, Look); Look(s); var sum = Scoring.Summarise(s.Results, d); if (!s.Finished) return d.Id + " never ended"; if (Math.Abs(l!.Score - sum.Score) > 1e-6) return $"{d.Id}: shown {l.Score}, saved {sum.Score}"; if (Math.Abs(points - sum.Score) > 1e-6) return $"{d.Id}: points add up to {points}, saved {sum.Score}"; if (done != 1) return $"{d.Id}: ended {done} times"; if (high != 0) return $"{d.Id}: out of range {high}"; if (jump > 1000.0 / Math.Max(1, sc.Opps.Count(o => !o.NoShoot)) * .25) return $"{d.Id}: jumped by {jump}";
        if (good != s.Results.Count(r => r.Invalid == null && r.Success) || ups != good || l.Right != good) return $"{d.Id}: {good} good rounds"; if (!track && !double.IsNaN(sum.Accuracy) && Math.Abs(l.Rate - sum.Accuracy) > 1e-9) return $"{d.Id}: accuracy {l.Rate}, saved {sum.Accuracy}"; if (track && !double.IsNaN(sum.OnTarget) && Math.Abs(l.Rate - sum.OnTarget) > 1e-9) return $"{d.Id}: on target {l.Rate}, saved {sum.OnTarget}"; if (!holds && bad != (sum.Score > 400 ? 1 : 0)) return $"{d.Id}: best said {bad} times at {sum.Score}"; if (track && Math.Abs(l.Left) > 1e-6) return $"{d.Id}: {l.Left} s left"; return null;
    }
    static string? Ear(AudioSpec q, double err)
    {
        LiveScore? l = null; double points = 0, last = 0; int done = 0; string? bad = null; void Look(AudioSim s) { l ??= new AudioLive(s); l.Step(); if (!l.Open && l.Score < last - .011 && !s.Finished && bad == null) bad = $"{q.Title}: fell from {last} to {l.Score}"; if (!l.Open) last = l.Score; if (!(l.Score >= 0 && l.Score <= 100)) bad = $"{q.Title}: {l.Score}"; if (q.Bench && l.Open) bad = q.Title + ": a benchmark gave a round away"; foreach (var e in l.Events) { if (e.K == ScoreKind.Points) points += e.A; if (e.K == ScoreKind.Completed) done++; } l.Events.Clear(); }
        var a = new AudioBot(3, err, .3, .1); var s = new AudioSim(q, aim) { OnTick = Look }; double next = 0; while (!s.Finished && next < 4000) { s.Advance(next); a.Act(s, next, e => s.Push(e)); next += .01; } Look(s); if (bad != null) return bad; if (Math.Abs(l!.Score - s.Score) > 1e-9) return $"{q.Title}: shown {l.Score}, saved {s.Score}"; if (s.Voids == 0 && Math.Abs(points - s.Score) > .006) return $"{q.Title}: points {points}, saved {s.Score}"; if (done != 1) return $"{q.Title}: ended {done} times"; return l.Done == s.Done ? null : $"{q.Title}: {l.Done} rounds"; }

    [Fact] public void EveryAimDrillEndsOnItsSavedScore()
    {
        var bad = new ConcurrentBag<string>(); int n = 0; Parallel.ForEach(Catalogue.Packs.SelectMany(p => p.Drills), new ParallelOptions { MaxDegreeOfParallelism = 6 }, d => { Interlocked.Increment(ref n); try { if (Aim(d, 3) is { } e) bad.Add(e); } catch (Exception x) { bad.Add(d.Id + ": " + x.Message); } }); Assert.True(bad.IsEmpty, string.Join("\n", bad.Take(12))); Assert.True(n > 150, n.ToString());
    }
    [Fact] public void BadPlayEndsOnItsSavedScoreToo() { foreach (var id in new[] { "shared.flick_field", "r6siege.two_heights", "r6siege.door_transfer" }) { Assert.Null(Aim(Catalogue.Find(id)!.Value.Drill, 5, b => b.Spam = true)); Assert.Null(Aim(Catalogue.Find(id)!.Value.Drill, 5, b => b.Pacifist = true)); } foreach (var d in Catalogue.Packs.SelectMany(p => p.Drills).Where(d => d.Task.Mode == "track").Take(4)) Assert.Null(Aim(d, 6, b => b.Pacifist = true)); }
    [Fact] public void EveryAudioDrillEndsOnItsSavedScore()
    {
        var all = new List<AudioSpec>(); foreach (var d in AudioDrills.All) foreach (bool bench in new[] { false, true }) { var s = bench ? AudioSpec.Benchmark(d.Id, 9) : AudioSpec.For(d.Id, "intermediate", 9); s.Adaptive = !bench; s.Trials = bench ? 4 : 5; all.Add(s); } foreach (var g in AudioGames.All) foreach (var p in g.Presets) all.Add(AudioGames.Preset(g.Game + "/" + p.Id)!.Spec(4, "intermediate"));
        var bad = new ConcurrentBag<string>(); Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 6 }, s => { try { if (Ear(s, 25) is { } e) bad.Add(e); } catch (Exception x) { bad.Add(s.Title + ": " + x.Message); } }); Assert.True(bad.IsEmpty, string.Join("\n", bad.Take(12)));
    }
    [Fact] public void EveryMapExerciseEndsOnItsSavedScore()
    {
        // The aim exercises of every map, each Siege drill once on every Siege map, and every listening and combined exercise.
        var aims = Catalogue.MapPacks.SelectMany(p => p.Drills).Concat(SiegeDrills.Maps.SelectMany(e => SiegeDrills.Finished(e.Id).Values.GroupBy(d => d.Id[..d.Id.IndexOf('@')]).Select(g => g.First()))).ToList(); var bad = new ConcurrentBag<string>(); var jobs = aims.Select(d => (d.Id, (Func<string?>)(() => Aim(d, 3)))).Concat(MapSounds.All.Select(m => (m.Id, (Func<string?>)(() => { var q = AudioSpec.For(m.Id, "intermediate", 9); q.Trials = 3; return Ear(q, 25); })))).ToList();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 6 }, j => { try { if (j.Item2() is { } e) bad.Add(e); } catch (Exception x) { bad.Add(j.Id + ": " + x.Message); } }); Assert.True(bad.IsEmpty, string.Join("\n", bad.Take(12))); Assert.True(jobs.Count > 280, jobs.Count.ToString());
    }
    [Theory][InlineData(new[] { 1.0, 1, .6, 0, 1 }, 72, 1, 2)][InlineData(new[] { 0.0, 0, 0 }, 0, 0, 0)][InlineData(new[] { 1.0, 1, 1, 1 }, 100, 4, 4)]
    public void QuestionsEndOnTheSavedShare(double[] marks, double score, int streak, int top)
    {
        var l = new MarkLive(marks.Length) { Best = 50 }; double points = 0; int ended = 0, best = 0, n = 0; foreach (var m in marks) { l.Add(m, ++n); l.Step(); foreach (var e in l.Events) { if (e.K == ScoreKind.Points) points += e.A; if (e.K == ScoreKind.Completed) ended++; if (e.K == ScoreKind.PersonalBest) best++; } l.Events.Clear(); }
        Assert.Equal(score, l.Score, 9); Assert.Equal(marks.Average() * 100, l.Score, 9); Assert.Equal(score, points, 9); Assert.Equal((streak, top, 1, score > 50 ? 1 : 0), (l.Streak, l.Top, ended, best)); l.Add(1, 99); l.Step(); Assert.Equal(score, l.Score, 9);
    }
    [Fact] public void AVoidedRoundNeverReachesTheScore()
    {
        var s = Scenario.Build(Catalogue.Find("shared.flick_field")!.Value.Drill, Level.Standard, 2); var sim = new Sim(s, aim); var b = new Bot(sim, 2); var l = new AimLive(sim); double t = 0; bool cut = false; while (!sim.Finished && t < 400) { t += .004; if (!cut && sim.Results.Count == 4 && sim.Phase == Phase.Live) { cut = true; sim.Push(new(t, InKind.Interrupt, 1, 0)); } b.Step(t); sim.Advance(t); l.Step(); } Assert.True(cut); Assert.Contains(sim.Results, r => r.Invalid != null); Assert.Equal(Scoring.Summarise(sim.Results, s.Def).Score, l.Score, 6); Assert.Equal(sim.Results.Count - 1, l.Right + l.Wrong);
    }
    [Fact] public void LookingCostsNothing()
    {
        // The display asks for every picture, up to 500 times a second, so a look may not leave anything behind to clean up.
        var s = Scenario.Build(Catalogue.Packs.SelectMany(p => p.Drills).First(d => d.Task.Mode == "track"), Level.Standard, 2); var sim = new Sim(s, aim); var b = new Bot(sim, 2); var l = new AimLive(sim); double t = 0; while (sim.Phase != Phase.Live || sim.T - sim.T0 < 1) { t += .004; b.Step(t); sim.Advance(t); l.Step(); } l.Step(); long a = GC.GetAllocatedBytesForCurrentThread(); double x = 0; for (int i = 0; i < 100000; i++) { l.Step(); x += l.Score + l.Rate + l.Left; } long used = GC.GetAllocatedBytesForCurrentThread() - a; Assert.True(used < 2000, $"{used} bytes"); Assert.True(x > 0);
        var q = new SixthSpec { Env = "ring", Seconds = 60 }; var p = Formation.Spots("ring", q.Set)[0]; q.At = p.At; q.R = p.R; new SixthBot().Play(q, aim, 144, out var six); var v = new SixthLive(six); v.Step(); Assert.Equal(six.Score, v.Score); Assert.Equal(six.Best, v.Top); a = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 100000; i++) v.Step(); Assert.True(GC.GetAllocatedBytesForCurrentThread() - a < 2000);
    }
    [Fact] public void AReplayShowsTheScoreOfEveryMoment()
    {
        var q = AudioSpec.For("blindturn", "intermediate", 6); var rep = AudioBot.Play(q, aim, new(2, 20), 144, out var live); var p = new AudioPlayback(rep); Assert.Equal(live.Score, p.Score.Get(p.Length).Score, 6); Assert.Equal(0, p.Score.Get(0).Score); double was = 0; for (double t = 0; t < p.Length; t += .5) { var a = p.Score.Get(t); Assert.True(a.Score >= was - 1e-9); was = a.Score; Assert.InRange(p.Rounds.Count(r => r.Valid && r.At + r.Dur <= t - .1), 0, a.Right + a.Wrong); }
        var d = Catalogue.Find("shared.pair_switch")!.Value.Drill; var spec = new RunSpec { Drill = d.Id, DrillV = d.V, Seed = 4, Variant = "short" }; var raw = new List<InEvent>(); var s = Bot.Run(spec.Build(), aim, 4, log: raw); var b = new Playback(new Replay { Spec = spec, Aim = aim, Events = raw, Length = s.T }); Assert.Equal(Scoring.Summarise(b.Results, d).Score, b.Score.Get(b.Length).Score, 6); Assert.True(b.Score.Count > 5);
    }
}
