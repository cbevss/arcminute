using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
using Xunit;

namespace Arcminute.Tests;

public class SixthTests
{
    static readonly string[] siege = { "industrial", "rural", "mountain", "resort", "financial", "customs" };
    static readonly AimSettings aim = new() { GainH = .0264, GainV = .0264 };
    static SixthSpec Spec(string env = "industrial", string level = "intermediate", double secs = 60, ulong seed = 11, string move = "free", SixthSetup? own = null) { var s = new SixthSpec { Level = own == null ? level : "custom", Own = own, Seconds = secs, Move = move, Seed = seed, Env = env, Game = "r6siege" }; var p = Formation.Spots(env, s.Set)[0]; s.At = p.At; s.R = p.R; return s; }
    static void Press(SixthSim s, double t) { s.Push(InEvent.Down(t, Btn.Fire)); s.Push(InEvent.Up(t + .0005, Btn.Fire)); }
    /// <summary>Turns the view onto a point by whole counts small enough not to matter.</summary>
    static void Aim(SixthSim s, Vec3 at, double t) { var d = at - s.Eye; var g = s.A.GainH; s.Push(InEvent.Move(t, Ang.Wrap(Ang.YawOf(d) - s.Yaw) / g, -(Ang.PitchOf(d) - s.Pitch) / s.A.GainV)); }
    static SixthSim Started(SixthSpec s) { var q = new SixthSim(s, new AimSettings { GainH = .0001, GainV = .0001 }); q.Advance(SixthSim.Ready + .01); return q; }
    static void ToCue(SixthSim s) { while (s.Phase != SixthPhase.Open) s.Advance(s.T + .002); }

    [Fact] public void EverySiegeMapHasRoomForTheCircle()
    {
        foreach (var env in siege) foreach (var l in SixthSetup.Levels)
            {
                var spots = Formation.Spots(env, l.S); Assert.True(spots.Count >= 2, $"{env} {l.Id}: {spots.Count}"); var e = EnvInst.Get(env);
                foreach (var p in spots)
                {
                    Assert.Null(Formation.Problem(e, new Vec3(p.At[0], p.At[1], p.At[2]), p.At[3], p.R, l.S)); var s = new SixthSpec { Env = env, At = p.At, R = p.R, Level = l.Id }; s.Validate(); var eye = s.Centre + Vec3.Up * 1.65; var at = Enumerable.Range(0, 6).Select(s.Target).ToArray();
                    for (int i = 0; i < 6; i++) { Assert.Equal(new[] { 30, 90, 150, 210, 270, 330 }[i], (Ang.Wrap(Ang.YawOf(at[i] - eye) - p.At[3]) + 360) % 360, 6); Assert.Equal(p.R, Math.Sqrt(Math.Pow(at[i].X - eye.X, 2) + Math.Pow(at[i].Z - eye.Z, 2)), 9); Assert.Equal(at[0].Y, at[i].Y, 9); Assert.Equal(1.65, at[i].Y - s.Centre.Y, 9); Assert.True(e.Sees(eye, at[i])); Assert.True(Formation.Clear(e, at[i], eye, l.S.Noise) >= 6); foreach (var q in e.Solids) { var c = q.In(at[i]); double x = Math.Clamp(c.X, q.Lo.X, q.Hi.X) - c.X, y = Math.Clamp(c.Y, q.Lo.Y, q.Hi.Y) - c.Y, z = Math.Clamp(c.Z, q.Lo.Z, q.Hi.Z) - c.Z; Assert.True(x * x + y * y + z * z > l.S.Size * l.S.Size, $"{env} {p.Name} target {i} is inside something"); } }
                }
            }
    }
    [Fact] public void TargetsStayWhereTheyAreWhenThePlayerWalks()
    {
        var s = Started(Spec()); var was = s.Targets.ToArray(); s.Push(InEvent.Down(s.T + .001, Btn.Forward)); double far = 0; for (int i = 0; i < 1500; i++) { s.Advance(s.T + .002); far = Math.Max(far, (s.Foot - s.S.Centre).Length); } Assert.True(far > .8, $"walked {far}"); Assert.True(far <= s.S.Reach + .05, $"left the area: {far}"); Assert.Equal(was, s.Targets);
        var t = Started(Spec(move: "still")); t.Push(InEvent.Down(t.T + .001, Btn.Forward)); t.Push(InEvent.Down(t.T + .001, Btn.LeanLeft)); t.Advance(t.T + 2); Assert.Equal(t.S.Centre, t.Foot); Assert.Equal(0, t.Roll);
    }
    [Fact] public void ARightAnswerTurnsGreenForOneSecond()
    {
        var s = Started(Spec()); ToCue(s); int k = s.Cur!.Target; Assert.All(Enumerable.Range(0, 6), i => Assert.Equal(SixthEnd.None, s.Shows(i, s.T))); double t = s.Cur.T + .3; s.Advance(t - .01); Aim(s, s.Targets[k], t - .005); Press(s, t); s.Advance(t + .004); Assert.Equal(1, s.Right); Assert.Equal(SixthEnd.Hit, s.Shows(k, t)); Assert.Equal(SixthEnd.Hit, s.Shows(k, t + .999)); Assert.Equal(SixthEnd.None, s.Shows(k, t + 1.0001)); Assert.All(Enumerable.Range(0, 6).Where(i => i != k), i => Assert.Equal(SixthEnd.None, s.Shows(i, t + .1)));
        var next = s.Cur!; Assert.InRange(next.T - t, 1.05 - .002, 1.302); Assert.NotEqual(k, next.Target); var c = s.Calls[0]; Assert.Equal(.3, c.Total!.Value, 3); Assert.Equal(1, s.Streak); Assert.Equal(c.Points, s.Score); Assert.InRange(c.Points, 480, 485);
    }
    [Fact] public void AWrongAnswerTurnsRedAndCostsASecond()
    {
        var s = Started(Spec()); ToCue(s); int k = (s.Cur!.Target + 2) % 6; double t = s.Cur.T + .4; s.Advance(t - .01); Aim(s, s.Targets[k], t - .005); Press(s, t); s.Advance(t + .004); Assert.Equal(1, s.Wrong); Assert.Equal(0, s.Score); Assert.Equal(SixthEnd.Wrong, s.Shows(k, t + .99)); Assert.Equal(SixthEnd.None, s.Shows(k, t + 1.001)); Assert.Equal(SixthEnd.None, s.Shows(s.Calls[0].Target, t + .01)); Assert.InRange(s.Cur!.T - t, 2.05 - .002, 2.302); Assert.Equal(1, s.Lost); double left = s.Left; s.Advance(s.T + 1); Assert.Equal(left - 1, s.Left, 6);
        // Everything fired while waiting changes nothing.
        double due = s.Cur.T; for (int i = 1; i < 20; i++) Press(s, s.T + i * .04); s.Advance(s.T + .8); Assert.Equal(due, s.Cur!.T); Assert.Equal(1, s.Wrong); Assert.Equal(0, s.Misses); Assert.Equal(1, s.Lost);
    }
    [Fact] public void AMissCostsHalfASecondAndNoAnswerNothing()
    {
        var s = Started(Spec()); ToCue(s); double t = s.Cur!.T + .4; s.Advance(t - .01); Aim(s, s.Eye + Ang.Dir(0, 80), t - .005); Press(s, t); s.Advance(t + .004); Assert.Equal(1, s.Misses); Assert.InRange(s.Cur!.T - t, 1.55 - .002, 1.802); ToCue(s); double c = s.Cur!.T; s.Advance(c + 2.99); Assert.Equal(0, s.Late); s.Advance(c + 3.01); Assert.Equal(1, s.Late); Assert.Equal(0, s.Score); Assert.InRange(s.Cur!.T - c, 3 + 1.048, 3 + 1.306); Assert.Equal(.5, s.Lost);
        Assert.Contains(s.Events, e => e.K == ScoreKind.Timeout); Assert.Contains(s.Events, e => e.K == ScoreKind.Penalty && e.A == .5);
    }
    [Fact] public void HoldingOrSprayingTheTriggerNeverAnswers()
    {
        var s = Started(Spec(secs: 30)); s.Push(InEvent.Down(s.T, Btn.Fire)); s.Advance(20); Assert.Equal(0, s.Right + s.Wrong + s.Misses); Assert.True(s.Late > 3);
        // A second press without letting go is the same press.
        var q = Started(Spec()); ToCue(q); double t = q.Cur!.T + .3; q.Advance(t - .01); Aim(q, q.Targets[q.Cur.Target], t - .005); q.Push(InEvent.Down(t, Btn.Fire)); q.Push(InEvent.Down(t + .0001, Btn.Fire)); q.Push(InEvent.Down(t + .0002, Btn.Fire)); q.Advance(t + .01); Assert.Equal(1, q.Answered);
        // Too soon to have heard anything: no answer, and the real one still counts.
        ToCue(q); double u = q.Cur!.T; q.Push(InEvent.Up(u, Btn.Fire)); Press(q, u + .05); q.Advance(u + .06); Assert.Equal(1, q.Answered); Assert.Equal(1, q.Cur!.Early);
        int sprayed = 0, honest = 0; for (ulong seed = 1; seed < 6; seed++) { new SixthBot { Skip = 1, Spray = true }.Play(Spec(seed: seed), aim, 144, out var a); sprayed += a.Score; new SixthBot().Play(Spec(seed: seed), aim, 144, out var b); honest += b.Score; } Assert.True(sprayed < honest * .12, $"{sprayed} against {honest}");
    }
    [Fact] public void PointsFollowTheTable()
    {
        var r = SixthScoring.Of(1); foreach (var (at, p) in new[] { (.1, 300.0), (.2, 300), (.4, 270), (.6, 240), (.8, 210), (1, 180), (1.5, 120), (2, 60), (3, 0), (9, 0), (.3, 285), (1.25, 150), (2.5, 30) }) Assert.Equal(p, r.SpeedFor(at), 9); foreach (var (at, p) in new[] { (0.0, 100.0), (.1, 90), (.25, 75), (.5, 50), (.75, 25), (1, 0), (.05, 95) }) Assert.Equal(p, r.AimFor(at), 9); foreach (var (n, m) in new[] { (1, 1.0), (4, 1), (5, 1.05), (9, 1.05), (10, 1.1), (15, 1.15), (19, 1.15), (20, 1.2), (400, 1.2) }) Assert.Equal(m, r.Times(n)); Assert.Equal(600, r.Most, 9);
        double last = 400; for (double t = .15; t < 3.2; t += .001) { double p = r.SpeedFor(t); Assert.True(p <= last && last - p < .2 || last == 400); last = p; }
        new SixthBot { Wide = .8, Wrong = .1 }.Play(Spec(secs: 120), aim, 240, out var s); int sum = 0, streak = 0; foreach (var c in s.Calls) { if (c.End == SixthEnd.Hit) { streak++; Assert.Equal(r.Times(streak), c.Times); Assert.InRange(r.SpeedFor(c.Total!.Value) - c.Speed, -.05, .05); Assert.InRange(r.AimFor(c.Off!.Value) - c.Aim, -.05, .05); Assert.InRange(Math.Abs((100 + c.Speed + c.Aim) * c.Times - c.Points), 0, .6); sum += c.Points; } else { Assert.Equal(0, c.Points); if (c.End is not (SixthEnd.Over or SixthEnd.Void)) streak = 0; } } Assert.Equal(sum, s.Score); Assert.Equal(sum, s.Events.Where(e => e.K == ScoreKind.Points).Sum(e => (int)e.A)); Assert.True(s.Top >= 1.05);
    }
    [Fact] public void PrecisionIsTheDistanceFromTheCentre()
    {
        foreach (double share in new[] { 0, .1, .5, .9, 1.1 }) { var s = Started(Spec(move: "still")); ToCue(s); double t = s.Cur!.T + .3; s.Advance(t - .01); var at = s.Targets[s.Cur.Target]; var d = at - s.Eye; var side = Ang.Dir(Ang.YawOf(d) + 90, 0); double a = Math.Asin(share * s.Set.Size / d.Length); Aim(s, s.Eye + Ang.Dir(Ang.YawOf(d) + a * Ang.R2D, Ang.PitchOf(d)) * 5, t - .005); Press(s, t); s.Advance(t + .004); var c = s.Calls[0]; if (share > 1) Assert.NotEqual(SixthEnd.Hit, c.End); else { Assert.Equal(SixthEnd.Hit, c.End); Assert.InRange(c.Off!.Value, share - .003, share + .003); } _ = side; }
    }
    [Fact] public void NothingScoresAfterTheTimeIsUp()
    {
        foreach (double secs in new[] { 15.0, 60 }) { new SixthBot().Play(Spec(secs: secs), aim, 144, out var s); Assert.Equal(SixthSim.Ready + secs, s.T, 2); int was = s.Score; Press(s, s.T + .1); s.Advance(s.T + 5); Assert.Equal(was, s.Score); Assert.All(s.Calls, c => Assert.True(c.ShotT is not { } q || q < SixthSim.Ready + secs)); Assert.Equal(ScoreKind.Completed, s.Events[^1].K); }
        var k = Started(Spec(secs: 15)); while (k.Phase != SixthPhase.Open || k.Over - k.T > 1) { k.Advance(k.T + .002); if (k.Finished) return; } int target = k.Cur!.Target; k.Advance(k.Over - .02); Aim(k, k.Targets[target], k.Over - .01); Press(k, k.Over + .001); k.Advance(k.Over + 1); Assert.Equal(0, k.Score);
    }
    [Fact] public void TheRowOfTargetsIsFairAndCannotBeForeseen()
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3, 99, 12345 }) foreach (double wide in new[] { 0, 1.0 }) { var d = new SixthDraw(seed, 6, wide); var l = Enumerable.Range(0, 1200).Select(_ => d.Next(_ => false)).ToList(); var n = l.GroupBy(x => x).Select(g => g.Count()).ToList(); Assert.Equal(6, n.Count); Assert.True(n.Max() - n.Min() <= 6, $"{n.Min()} to {n.Max()}"); var step = new int[6]; for (int i = 1; i < l.Count; i++) { Assert.NotEqual(l[i], l[i - 1]); step[(l[i] - l[i - 1] + 6) % 6]++; } Assert.True(step.Skip(1).Min() > 90 && step.Max() < 420, string.Join(" ", step)); for (int i = 2; i < l.Count; i++) { int a = (l[i] - l[i - 1] + 6) % 6, b = (l[i - 1] - l[i - 2] + 6) % 6; Assert.False(a == b && a is 1 or 5 && a == b, "goes round"); if (i > 2) Assert.False(l[i] == l[i - 2] && l[i - 1] == l[i - 3], "swings"); } var again = new SixthDraw(seed, 6, wide); Assert.Equal(l, Enumerable.Range(0, 1200).Select(_ => again.Next(_ => false))); }
        // After any target every other one stays possible, so the last one tells little about the next.
        var q = new SixthDraw(7, 6, 0); var m = new int[6, 6]; int last = q.Next(_ => false); for (int i = 0; i < 6000; i++) { int k = q.Next(_ => false); m[last, k]++; last = k; } for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) if (i != j) Assert.InRange(m[i, j], 110, 290);
    }
    [Fact] public void PicturesPerSecondChangeNothing()
    {
        string? first = null; foreach (double fps in new double[] { 60, 120, 144, 165, 240, 360, 500 }) { new SixthBot { Walk = true, Wrong = .1, Miss = .1, Skip = .05, Wide = .5 }.Play(Spec(secs: 30), aim, fps, out var s); var now = s.Score + "|" + string.Join(",", s.Calls.Select(c => $"{c.Target}:{c.End}:{c.Points}:{c.React}:{c.Total}")); first ??= now; Assert.Equal(first, now); Assert.True(s.Right > 8); }
    }
    [Fact] public void ARecordingGivesTheSameRun()
    {
        foreach (var (lv, mv) in new[] { ("beginner", "free"), ("expert", "still"), ("advanced", "free") }) { var sp = Spec("resort", lv, 45, 77, mv); sp.Kit = new() { Gun = Guns.Lists[0].Guns.First(g => g.Auto).Id, Sight = "2.5", Zoom = 2.5 }; var o = new SixthBot { Walk = mv == "free", Wrong = .15, Miss = .1 }.Play(sp, aim, 144, out var s, .012); var file = o.ToBytes(); var back = SixthReplay.FromBytes(file); var p = new SixthPlayback(back); Assert.True(p.Matches, p.Problem); Assert.Equal(s.Score, p.Sim.Score); Assert.Equal(Json.Write(s.Calls), Json.Write(p.Calls.ToList())); Assert.True(p.Samples.Length > 20000); Assert.Equal(s.Score, p.Samples[^1].Score); back.Score += 5; Assert.False(new SixthPlayback(back, false).Matches); file[^9] ^= 4; Assert.Throws<InvalidDataException>(() => SixthReplay.FromBytes(file)); }
    }
    [Fact] public void TimesAreCountedFromHearingTheSound()
    {
        var s = Started(Spec()); ToCue(s); double c = s.Cur!.T; s.Push(new(c + .001, InKind.Heard, 0, .04f)); s.Advance(c + .34); Aim(s, s.Targets[s.Cur.Target], c + .345); Press(s, c + .44); s.Advance(c + .45); var k = s.Calls[0]; Assert.Equal(.04, k.Lag, 4); Assert.Equal(.4, k.Total!.Value, 3); Assert.Equal(270, k.Speed, 0); Assert.InRange(k.React!.Value, .28, .32); Assert.InRange(k.Acquire!.Value, .3, .31); Assert.InRange(k.Confirm!.Value, .09, .1); Assert.False(k.Moving);
        // Someone who is already turning gets no reaction out of that, only out of the change.
        ToCue(s); c = s.Cur!.T; var d = s.Targets[s.Cur.Target] - s.Eye; double way = Math.Sign(Ang.Wrap(Ang.YawOf(d) - s.Yaw)); s = Started(Spec()); while (s.Cur == null || s.Cur.T - s.T > .12) s.Advance(s.T + .002); var to = Ang.Wrap(Ang.YawOf(s.Targets[s.Cur.Target] - s.Eye) - s.Yaw); way = Math.Sign(to); double t0 = s.T, cue = s.Cur.T; for (int i = 1; i < 300; i++) { double t = t0 + i * .002; s.Push(InEvent.Move(t, way * (t < cue + .25 ? .06 : .6) / .0001, 0)); s.Advance(t + .0005); } var z = s.Calls[0]; Assert.True(z.Moving); Assert.InRange(z.React!.Value, .24, .28);
        // A sound the output started far too late is nobody's mistake.
        var v = Started(Spec()); ToCue(v); v.Push(new(v.T + .001, InKind.Heard, 0, .5f)); v.Advance(v.T + .01); Assert.Equal(1, v.Voids); Assert.Equal(0, v.Answered);
    }
    [Fact] public void APauseKeepsTheTimeAndTheRow()
    {
        var a = Started(Spec()); ToCue(a); a.Advance(a.T + 1.5); var first = a.Calls.Select(c => c.Target).ToList(); var b = Started(Spec()); ToCue(b); double left = b.Left; b.Push(new(b.T + .001, InKind.Interrupt, 1, 0)); b.Advance(b.T + 2.9); Assert.Equal(SixthPhase.Countdown, b.Phase); Assert.Equal(left, b.Left, 2); Assert.Equal(1, b.Pauses); Assert.Equal(1, b.Voids); b.Advance(b.T + .2); ToCue(b); Assert.NotEqual(first[0], b.Cur!.Target); Assert.False(SixthRecord.From(b, "", new(), "", "", "mouse").Fair);
    }
    [Fact] public void APauseDoesNotShortenThePenalty()
    {
        SixthSetup own = new() { Wrong = 8 }; var s = Started(Spec(own: own)); ToCue(s); int k = (s.Cur!.Target + 2) % 6; double t = s.Cur.T + .4; s.Advance(t - .01); Aim(s, s.Targets[k], t - .005); Press(s, t); s.Advance(t + .004); Assert.Equal(1, s.Wrong);
        double owed = s.Cur!.T - s.T; Assert.True(owed > 8); s.Push(new(s.T + .001, InKind.Interrupt, 1, 0)); s.Advance(s.T + .01); Assert.Equal(SixthPhase.Countdown, s.Phase); s.Push(new(s.T + .5, InKind.Interrupt, 1, 0)); s.Advance(s.T + .6); s.Advance(s.Begin + .01); Assert.Equal(SixthPhase.Wait, s.Phase); Assert.InRange(s.Cur!.T - s.Begin, owed - .02, owed + .02);
    }
    [Fact] public void OnlyTheNearestTargetIsHitAndWallsStopShots()
    {
        var own = new SixthSetup { Count = 12, Size = .3 }; var s = Started(Spec(own: own, move: "free")); ToCue(s); double t = s.Cur!.T + .3; s.Advance(t - .01); Aim(s, s.Targets[s.Cur.Target], t - .005); Press(s, t); s.Advance(t + .002); Assert.Equal(1, s.Fx.Count(f => f.K is FxKind.Hit or FxKind.WrongHit)); Assert.Equal(1, s.Answered);
    }
    [Fact] public void CustomSettingsAreChecked()
    {
        foreach (var bad in new[] { new SixthSetup { Size = 2 }, new() { Count = 1 }, new() { Gap0 = .1 }, new() { Count = 12, Size = .8, Dist = 3 }, new() { Window = double.NaN }, new() { Bed = "x" }, new() { Idle = "red" } }) Assert.NotNull(bad.Problem()); Assert.Null(new SixthSetup().Problem()); var s = Spec(); s.At = new[] { 0.0, 0, 0, 0 }; s.R = 9; Assert.Throws<InvalidDataException>(s.Validate); s = Spec(); s.Level = "nope"; Assert.Throws<InvalidDataException>(s.Validate); s = Spec(); s.V = 9; Assert.Throws<InvalidDataException>(s.Validate); s = Spec(); s.Own = new(); Assert.Throws<InvalidDataException>(s.Validate); s = Spec(); s.Cue = "custom"; s.Sound = "ui.good"; Assert.Throws<InvalidDataException>(s.Validate);
        var c = Spec(own: new SixthSetup { Count = 8, Dist = 4, Window = 2, Feedback = 2 }); Assert.Equal("custom", c.Kind); Assert.NotEqual(Spec().Like, c.Like); new SixthBot().Play(c, aim, 144, out var q); Assert.True(q.Right > 15); foreach (var (a, b) in q.Calls.Zip(q.Calls.Skip(1))) Assert.True(b.T - (a.ShotT ?? 0) > 2 || a.Target != b.Target);
    }
    [Fact] public void PractisingOneDirectionBringsItUpOften()
    {
        foreach (bool view in new[] { false, true }) { var s = Spec(secs: 180); s.Focus = 3; s.ByView = view; new SixthBot().Play(s, aim, 144, out var q); var by = SixthStats.By(q.Calls, 6, view); Assert.True(by[3].N > q.Answered * .42, $"{by[3].N} of {q.Answered}"); Assert.Equal("focus", s.Kind); }
    }
    [Fact] public void ResultsAreKeptApartAndSurviveDamage()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sixth-" + Guid.NewGuid().ToString("N")[..8]); try
        {
            var st = new SixthStore(new Store(dir)); var a = Spec(secs: 30); var o = new SixthBot().Play(a, aim, 144, out var s); var r = SixthRecord.From(s, "Hall", new(), "x", "me", "mouse"); st.Add(r, o); Assert.True(r.Fair); var b = Spec(secs: 30, move: "still"); Assert.NotEqual(a.Like, b.Like); foreach (var q in new[] { Spec(secs: 60), Spec("rural", secs: 30), Spec(level: "expert", secs: 30) }) Assert.NotEqual(a.Like, q.Like); Assert.Equal(r.Id, st.Best(r.Like)!.Id); Assert.Null(st.Best(r.Like, r.Id)); Assert.Equal(s.Score, new SixthPlayback(st.Replay(r.Id)).Sim.Score);
            File.AppendAllText(Path.Combine(dir, "audio", "sixth.jsonl"), "0000000000000000 {}\n"); var again = new SixthStore(new Store(dir)); Assert.Single(again.History); Assert.Equal(Json.Write(r), Json.Write(again.History[0]));
            var t = SixthStats.Of(r.Calls); Assert.Equal(r.Right, t.Right); Assert.Equal(r.Accuracy, t.Accuracy); Assert.InRange(t.React, .1, .4); Assert.InRange(t.Total, .4, .7); Assert.True(t.Acquire < t.Total); Assert.Equal(r.Answers, SixthStats.By(r.Calls, 6, false).Sum(x => x.N)); Assert.Equal(r.Answers, SixthStats.By(r.Calls, 6, true).Sum(x => x.N));
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact] public void TheSoundComesFromTheTargetWhereverThePlayerLooks()
    {
        // The left and right level at the ears has to follow both the target and the view.
        var s = Spec(move: "still"); var env = s.Place(); double Side(Vec3 at, double yaw) { var e = new Engine(new() { Reverb = 0 }); e.Use(env); e.Listen(new() { Eye = s.Centre + Vec3.Up * 1.65, Yaw = yaw, Pitch = 0 }); e.Play(new() { Tag = 1, Emitter = 1, Data = SixthCue.Data("tone.burst", 0, 0), Gain = 1, Rate = 1, At = at, Frame = 480, Bus = Engine.Bus("train") }); var b = new float[9600 * 2]; e.Render(b); double l = 0, r = 0; for (int i = 0; i < 9600; i++) { l += b[i * 2] * b[i * 2]; r += b[i * 2 + 1] * b[i * 2 + 1]; } return Math.Log10((r + 1e-12) / (l + 1e-12)) * 10; }
        Assert.True(Side(s.Target(1), s.Yaw) > 5); Assert.True(Side(s.Target(4), s.Yaw) < -5); Assert.True(Side(s.Target(1), s.Yaw + 180) < -5); Assert.True(Math.Abs(Side(s.Target(1), s.Yaw + 90)) < 2.5);
    }
}
