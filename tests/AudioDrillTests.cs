using Arcminute.Core.Audio;
public class AudioDrillTests
{
    static readonly AimSettings Aim = new() { GainH = .02, GainV = .02 }; public static IEnumerable<object[]> Drills => AudioDrills.All.Select(d => new object[] { d.Id }); static readonly double[] Ds = { 0, .15, .4, .65, .9, 1 };
    static AudioSpec Spec(string d, double k, ulong seed, string ans = "aim", string env = "") { var s = AudioSpec.For(d, "custom", seed); s.D = k; s.Answer = ans; s.Env = env; return s; }
    static IEnumerable<Trial> Many(string drill, int seeds = 6, int each = 10) { foreach (var env in AudioDrills.Find(drill)!.Envs) foreach (var d in Ds) for (int s = 0; s < seeds; s++) for (int i = 0; i < each; i++) yield return Gen.Make(Spec(drill, d, (ulong)(s * 71 + 3), "aim", env), i, d, null); }

    [Fact] public void ThereAreTwelveDrillsWithEverythingFilledIn() { Assert.Equal(12, AudioDrills.All.Length); Assert.Equal(12, AudioDrills.All.Select(d => d.Id).Distinct().Count()); foreach (var d in AudioDrills.All) { Assert.InRange(d.Steps.Length, 3, 4); Assert.All(d.Envs, e => Assert.NotNull(EnvLibrary.Find(e))); Assert.All(d.Num.Keys, n => Assert.NotNull(AudioDrills.Num(n))); foreach (var (n, (lo, hi)) in d.Num) { var x = AudioDrills.Num(n)!; Assert.InRange(lo, x.Min, x.Max); Assert.InRange(hi, x.Min, x.Max); } Assert.All(d.Sounds.Where(s => s != "step"), s => Assert.True(Sounds.Known(s), s)); Assert.Contains(AudioDrills.Skills, k => k.Id == d.Skill); } }

    /// <summary>Every round of every drill, in every environment and difficulty, is complete, possible and correct.</summary>
    [Theory, MemberData(nameof(Drills))] public void EveryRoundIsSound(string drill)
    {
        int n = 0; var bad = new List<string>(); foreach (var t in Many(drill))
        {
            n++; void T(bool ok, string why) { if (!ok) bad.Add($"{t.EnvId} d{t.D} #{t.I} {t.Tag}: {why}"); } var a0 = t.Asks.FirstOrDefault(); T(a0 != null, "no question"); if (a0 == null) continue; T(t.Emits.Count(e => e.Main) == 1 || a0.K == AskKind.React && a0.Right < 0, "not one main source"); T(t.Lead is >= .59 and < 13, "lead " + t.Lead);
            foreach (var h in t.Hears) { T(Sounds.Known(h.Sound), h.Sound); T(h.At.Finite && double.IsFinite(h.T) && h.T is > -1 and < 60, $"bad sound at {h.T}"); T(h.Gain is > 0 and < 8, "gain " + h.Gain); T((h.At - t.Eye).Length > .35, $"sound {(h.At - t.Eye).Length:0.00} m from the ear"); T(t.Emits.Any(e => e.I == h.Emit), "sound with no source"); } foreach (var a in t.Asks) { T(a.Window > .25, "window " + a.Window); T(a.K is not AskKind.Pick || a.Right >= 0 && a.Right < a.Options.Length, "answer not offered"); T(a.K != AskKind.Metres || a.Truth is > .2 and < 130, "distance " + a.Truth); T(a.Text != "", "no text"); } T(t.End < 75, "too long: " + t.End);
            if (t.Pop is { } p) { bool seen = false; for (double q = p.At; q < p.At + p.Stay; q += .05) { var c = p.Pos(q); if (t.Env.Sees(t.Eye, c) || t.Env.Sees(t.Eye, c + Vec3.Up * p.Half)) { seen = true; break; } } T(seen, "target never visible from the player's place"); T(t.Emits.First(e => e.Main).Path.P.All(q => (q + Vec3.Up - t.Eye).Length > 1), "walks into the player"); }
        }
        Assert.True(bad.Count == 0, $"{bad.Count} problems in {n} rounds: " + string.Join("; ", bad.Take(12)));
    }
    [Theory, MemberData(nameof(Drills))] public void RoundsDependOnlyOnTheSeed(string drill) { for (int i = 0; i < 6; i++) { var a = Gen.Make(Spec(drill, .5, 9), i, .5, null); var b = Gen.Make(Spec(drill, .5, 9), i, .5, null); Assert.Equal(Sig(a), Sig(b)); } Assert.NotEqual(Sig(Gen.Make(Spec(drill, .5, 9), 1, .5, null)), Sig(Gen.Make(Spec(drill, .5, 10), 1, .5, null))); }
    static string Sig(Trial t) => $"{t.EnvId}{t.Foot}{t.Yaw:0.000}{t.Lead:0.0000}|" + string.Join(",", t.Hears.Select(h => $"{h.T:0.00000}{h.Sound}{h.Take}{h.At}{h.Gain:0.0000}")) + string.Join(",", t.Asks.Select(a => $"{a.K}{a.Right}{a.Lo}{a.Open:0.0000}"));
    [Theory, MemberData(nameof(Drills))] public void AMirroredRoundIsTheSameTheOtherWayRound(string drill)
    {
        for (int i = 0; i < 12; i++) { var a = Gen.Make(Spec(drill, .6, 5), i, .6, null); var s = Spec(drill, .6, 5); s.Mirror = true; var b = Gen.Make(s, i, .6, null); Assert.Equal(a.Hears.Count, b.Hears.Count); for (int k = 0; k < a.Hears.Count; k++) Assert.True((a.Hears[k].At.MirrorX - b.Hears[k].At).Length < 1e-9); if (a.Hears.Count == 0) continue; var x = new Acoustics(a.Env).Heard(a.Hears[0].At, a.Eye); var y = new Acoustics(b.Env).Heard(b.Hears[0].At, b.Eye); Assert.Equal(x.Way, y.Way); Assert.Equal(x.DirectDb, y.DirectDb, 3); }
    }

    // ---- Playing ----
    [Theory, MemberData(nameof(Drills))] public void APerfectListenerScoresHighAndAPoorOneLow(string drill)
    {
        AudioBot.Play(Spec(drill, .4, 21), Aim, new AudioBot(1, 0, .22), 240, out var good); AudioBot.Play(Spec(drill, .4, 21), Aim, new AudioBot(2, 70, 1.4, .8), 240, out var poor); Assert.True(good.Finished && poor.Finished); Assert.Equal(good.Want, good.Done); Assert.True(good.Score > 84, $"good {good.Score}: " + string.Join(" ", good.Rounds.Select(r => $"{r.Score:0}({r.Tag})"))); Assert.True(poor.Score < good.Score - 18, $"good {good.Score} poor {poor.Score}"); Assert.All(good.Rounds, r => Assert.InRange(r.Score, 0, 100)); Assert.All(good.Rounds, r => Assert.NotEmpty(r.Obs));
    }
    /// <summary>Same inputs at the same times give the same run, whatever the frame rate.</summary>
    [Theory, MemberData(nameof(Drills))] public void FrameRateChangesNothing(string drill)
    {
        var s = Spec(drill, .6, 33); s.Trials = 3; string? first = null; foreach (var fps in new[] { 60, 120, 144, 165, 240, 360, 500 }) { AudioBot.Play(s, Aim, new AudioBot(4, 6, .3, .2), fps, out var sim); var sig = Json.Write(sim.Rounds); first ??= sig; Assert.True(first == sig, $"{fps} FPS differs"); }
    }
    [Theory, MemberData(nameof(Drills))] public void ReplaysAreExact(string drill)
    {
        var s = Spec(drill, .5, 44); s.Adaptive = true; s.Trials = 5; var r = AudioBot.Play(s, Aim, new AudioBot(6, 12, .35, .2), 240, out var sim); var back = AudioReplay.FromBytes(r.ToBytes()); var p = new AudioPlayback(back); Assert.True(p.Matches, p.Problem); Assert.Equal(Json.Write(sim.Rounds), Json.Write(p.Rounds)); Assert.Equal(sim.Rounds.Count, p.Parts.Count(q => q.R.Dur > 0 || !q.R.Valid || true)); foreach (var q in p.Parts) Assert.True(q.T0 >= q.Start && q.End >= q.T0 - .01);
    }
    [Fact] public void DamagedReplaysAreRefused() { var b = AudioBot.Play(Spec("blindturn", .3, 1), Aim, new AudioBot(1), 240, out _).ToBytes(); foreach (var cut in new[] { 0, 3, 19, b.Length / 2, b.Length - 1 }) Assert.Throws<InvalidDataException>(() => AudioReplay.FromBytes(b[..cut])); var c = (byte[])b.Clone(); c[b.Length / 2] ^= 8; Assert.Throws<InvalidDataException>(() => AudioReplay.FromBytes(c)); Assert.Throws<InvalidDataException>(() => Replay.FromBytes(b)); }
    [Fact] public void PausingVoidsTheRoundAndAddsAnother()
    {
        var s = Spec("blindturn", .3, 8); s.Trials = 3; var sim = new AudioSim(s, Aim); var bot = new AudioBot(3); bool cut = false; for (double t = 0; !sim.Finished && t < 200; t += .01) { sim.Advance(t); if (!cut && sim.Phase == AudioPhase.Listen && sim.Index == 1) { cut = true; sim.Push(new(t, InKind.Interrupt, 1, 0)); continue; } bot.Act(sim, t, e => sim.Push(e)); } Assert.True(sim.Finished); Assert.Equal(4, sim.Rounds.Count); Assert.Equal(3, sim.Done); Assert.Equal("Paused", sim.Rounds[1].Why); Assert.Empty(sim.Rounds[1].Obs);
    }
    [Fact] public void LateSoundsVoidTheRoundAndSmallDelaysMoveTheClock()
    {
        AudioSim Run(float late) { var s = Spec("tone", 0, 8); s.Trials = 1; var sim = new AudioSim(s, Aim); bool sent = false, shot = false; for (double t = 0; !sim.Finished && t < 60; t += .002) { sim.Advance(t); if (sim.Phase == AudioPhase.Listen && !sent && sim.Index == 0) { sent = true; sim.Push(new(t, InKind.Heard, 0, late)); } if (sim.Phase == AudioPhase.Listen && !shot && t > sim.T0 + .3 && sim.Index == 0) { shot = true; sim.Push(InEvent.Down(t, Btn.Fire)); } } return sim; }
        var a = Run(0); var b = Run(.02f); Assert.True(a.Rounds[0].Valid && b.Rounds[0].Valid); Assert.Equal(a.Rounds[0].Obs[0].Rt!.Value - .02, b.Rounds[0].Obs[0].Rt!.Value, 3); var c = Run(.09f); Assert.False(c.Rounds[0].Valid); Assert.Contains("late", c.Rounds[0].Why);
    }
    [Fact] public void PressingEarlyCountsAsAnAnticipation() { var s = Spec("tone", 0, 8); s.Trials = 1; var sim = new AudioSim(s, Aim); sim.Advance(.4); sim.Push(InEvent.Down(.41, Btn.Fire)); for (double t = .42; !sim.Finished && t < 20; t += .01) sim.Advance(t); Assert.True(sim.Cut); Assert.Equal("Too early", sim.Rounds[0].Obs[0].Got); Assert.Equal(0, sim.Rounds[0].Score); }

    // ---- Scoring maths ----
    [Theory, InlineData(170, 0, -170, 20), InlineData(-179, 0, 179, 2), InlineData(10, 0, 350, 20), InlineData(0, 0, 180, 180)] public void AnglesWrapAroundTheBack(double yaw, double pitch, double az, double want) { var (e, h, _) = AudioSim.Near(yaw, pitch, Ang.Dir(az, 0) * 5, Ang.Dir(az, 0) * 5); Assert.Equal(want, e, 6); Assert.InRange(h, -180.0001, 180.0001); }
    [Fact] public void ErrorsAreSignedTowardsWhereThePlayerAimed() { var p = Ang.Dir(20, 10) * 6; var (_, h, v) = AudioSim.Near(30, 4, p, p); Assert.Equal(10, h, 6); Assert.Equal(-6, v, 6); var up = Ang.Dir(20, 85) * 6; Assert.True(double.IsNaN(AudioSim.Near(200, 85, up, up).H)); Assert.Equal(10, AudioSim.Near(200, 85, up, up).Err, 3); }
    [Fact] public void AimingAnywhereAtThePersonIsNoError() { var foot = new Vec3(0, 0, 6); foreach (var y in new[] { .1, .9, 1.6 }) { var d = foot + Vec3.Up * y - new Vec3(0, 1.65, 0); Assert.True(AudioSim.Near(Ang.YawOf(d), Ang.PitchOf(d), foot - Vec3.Up * 1.65, foot + Vec3.Up * .05).Err < .4); } }
    [Fact] public void IdenticalPointsGiveExactlyZero() { var p = Ang.Dir(33.3, -12.7) * 4; Assert.True(AudioSim.Near(33.3, -12.7, p, p).Err < 1e-6); }

    // ---- Fairness ----
    [Fact] public void DirectionsAreBalanced() { var c = new int[8]; for (int s = 0; s < 10; s++) for (int i = 0; i < 24; i++) { var t = Gen.Make(AudioSpec.Benchmark("blindturn", (ulong)s), i, .5, null); c[Array.IndexOf(Gen.Sectors, t.Zone)]++; } Assert.All(c, x => Assert.InRange(x, 26, 34)); }
    [Fact] public void DrillsThatNeedARearSoundHaveOne() { foreach (var d in AudioDrills.All.Where(d => d.Rear && d.Id is "partition" or "blindturn" or "sight")) { int n = 0; for (int i = 0; i < 32; i++) if (Gen.Make(Spec(d.Id, .4, 12), i, .4, null).Zone.Contains("rear")) n++; Assert.InRange(n, 6, 20); } }
    [Fact] public void EveryFloorComesUpAndSurfacesDoNotGiveItAway() { int[] c = new int[3]; var by = new Dictionary<string, HashSet<int>>(); for (int s = 0; s < 12; s++) for (int i = 0; i < 12; i++) { var t = Gen.Make(Spec("whichfloor", .9, (ulong)s, "aim", "townhouse"), i, .9, null); int r = t.Asks[0].Right; c[r]++; var f = t.Emits[0].Surface; if (!by.TryGetValue(f, out var h)) by[f] = h = new(); h.Add(r); } Assert.All(c, x => Assert.InRange(x, 30, 66)); Assert.True(by.Values.Count(h => h.Count == 3) >= 2, "each surface should be heard on every floor"); }
    /// <summary>A player with the sound off, who has learnt what every visible thing usually means, must do little better than always giving the commonest answer.</summary>
    [Theory, InlineData("blocked"), InlineData("whichfloor")] public void WhatCanBeSeenDoesNotGiveTheAnswer(string drill)
    {
        var l = Enumerable.Range(0, 60).AsParallel().AsOrdered().SelectMany(s => Enumerable.Range(0, 12).Select(i => { var t = Gen.Make(Spec(drill, .5, (ulong)s), i, .5, null); int here = t.Env.RoomAt(t.Eye); var mine = t.Env.Portals.Where(p => p.A == here || p.B == here).ToList(); return (A: t.Asks[0].Right, Seen: new[] { $"open {mine.Count(p => p.Open > .9)}", $"shut {mine.Count(p => p.Open < .5)}", "wall " + t.Env.Tweak.Wall, "floor " + t.Env.Tweak.Floor, "place " + t.EnvId + t.Stand }); })).ToList();
        double common = l.GroupBy(x => x.A).Max(g => g.Count()) / (double)l.Count; for (int f = 0; f < 5; f++) { double best = l.GroupBy(x => x.Seen[f]).Sum(g => g.GroupBy(x => x.A).Max(q => q.Count())) / (double)l.Count; Assert.True(best < common + .12, $"{l[0].Seen[f]}...: {best:P0} right by looking, {common:P0} by always saying the same. " + string.Join(", ", l.GroupBy(x => x.Seen[f]).Select(g => $"{g.Key}: {string.Join("/", Enumerable.Range(0, 3).Select(k => g.Count(x => x.A == k)))}"))); }
    }
    [Fact] public void BlockedDrillLabelsMatchTheSoundEngine() { int[] c = new int[3]; for (int s = 0; s < 8; s++) for (int i = 0; i < 12; i++) { var t = Gen.Make(Spec("blocked", .5, (ulong)s), i, .5, null); var h = new Acoustics(t.Env).Heard(t.Hears[0].At, t.Eye); Assert.Equal((int)h.Way, t.Asks[0].Right); if (t.Asks[0].Right == 0) Assert.True(t.Env.Sees(t.Eye, t.Hears[0].At)); c[t.Asks[0].Right]++; } Assert.All(c, x => Assert.InRange(x, 20, 45)); }
    [Fact] public void SequencesHoldAnEvenSpreadOfReactionWaits() { var l = new List<double>(); for (int i = 0; i < 300; i++) l.Add(Gen.Make(Spec("tone", .5, (ulong)i), i % 20, .5, null).Lead); Assert.True(l.Max() - l.Min() > 1.5); Assert.True(Num.Sd(l) > .3); }
    [Fact] public void AdaptingChangesPracticeButNeverABenchmark()
    {
        var s = Spec("blindturn", .4, 5); s.Adaptive = true; AudioBot.Play(s, Aim, new AudioBot(1, 0, .2), 240, out var up); Assert.True(up.D > .5, up.D.ToString()); AudioBot.Play(s, Aim, new AudioBot(1, 90, 1.5), 240, out var down); Assert.True(down.D < .3); var b = AudioSpec.Benchmark("blindturn", 5); b.Adaptive = true; AudioBot.Play(b, Aim, new AudioBot(1, 0, .2), 240, out var bench); Assert.Equal(.5, bench.D); Assert.All(bench.Rounds, r => Assert.Equal(.5, r.D)); Assert.Empty(bench.Weak);
        int k = up.Rounds.Count; Assert.True(up.Rounds.SelectMany(r => r.Obs).Count(o => o.Bal) >= k / 4);
    }
    [Fact] public void RepeatsOfOneSoundStartExactAndThenVary()
    {
        foreach (var d in new[] { "partition", "blindturn", "whichfloor", "follow", "nearfar", "signal", "blocked", "exit", "sight", "echo", "routes" }) { var src = Spec(d, .5, 77); var o = Gen.Make(src, 2, .5, null); var s = new AudioSpec { Drill = d, Seed = 3, Source = src, SourceTrial = 2, SourceD = .5, Trials = 12, Level = "custom", D = .5 }; s.Validate(); for (int i = 0; i < 3; i++) Assert.Equal(Sig(o), Sig(Gen.Make(s, i, .5, null))); var diff = new HashSet<string>(); for (int i = 3; i < 12; i++) { var v = Gen.Make(s, i, .5, null); diff.Add(Sig(v)); Assert.Contains(v.Tag, Gen.Changes); } Assert.True(diff.Count >= 7, $"{d}: {diff.Count}"); }
    }
    [Fact] public void TunesAreCheckedAndTakeEffect()
    {
        Assert.NotEmpty(AudioTune.Check(new() { Set = { ["nonsense"] = 1 } })); Assert.NotEmpty(AudioTune.Check(new() { Set = { ["far"] = 5000 } })); Assert.NotEmpty(AudioTune.Check(new() { Sounds = { "..\\evil.wav" } })); var s = Spec("blindturn", .4, 5, "aim", "ring"); s.Tune = new() { Set = { ["far"] = 60, ["near"] = 40 } }; for (int i = 0; i < 8; i++) { var t = Gen.Make(s, i, .4, null); if (t.Tag.StartsWith("Level")) Assert.InRange((t.Hears.First(h => h.Emit == 0).At - t.Eye).Length, 35, 62); } var bad = Spec("blindturn", .4, 5); bad.Tune = new() { Envs = { "nowhere" } }; Assert.Throws<InvalidDataException>(() => new AudioSim(bad, Aim));
    }

    // ---- Player-made drills ----
    static AudioScene Scene(string ask) { var c = new AudioScene { Id = "t", Name = "Test", Env = "yard", Ask = ask, Rounds = 3, Window = 4 }; c.Items.Add(new() { Id = "a", Kind = "sound", Sound = "eq.reload", Points = { new[] { 5.0, 1, 4 } }, Answer = ask != "shoot", Repeat = 3, Every = .6 }); if (ask == "track") c.Items[0] = new() { Id = "a", Kind = "person", Points = { new[] { -4.0, 0, 5 }, new[] { 4.0, 0, 5 }, new[] { 4.0, 0, -4 } }, Answer = true }; if (ask == "order") c.Items.Add(new() { Id = "b", Sound = "tone.beep", At = 2, Points = { new[] { -5.0, 1, 2 } }, Answer = true }); if (ask == "shoot") c.Items.Add(new() { Id = "g", Kind = "target", At = 1, Len = 2, Points = { new[] { 4.0, 0, 5 } } }); c.Items.Add(new() { Id = "n", Kind = "bed", Sound = "env.wind", Len = 5, Points = { new[] { 0.0, 2, 8 } } }); return c; }
    [Fact] public void EveryKindOfPlayerMadeDrillPlaysAndReplays() { foreach (var (ask, _) in AudioScene.Asks) { var c = Scene(ask); Assert.Empty(AudioScene.Check(c)); var s = new AudioSpec { Scene = c, Seed = 5, Level = "custom" }; var r = AudioBot.Play(s, Aim, new AudioBot(2, 1, .3), 240, out var sim); Assert.True(sim.Finished); Assert.True(sim.Score > 70, $"{ask} {sim.Score}"); var p = new AudioPlayback(AudioReplay.FromBytes(r.ToBytes())); Assert.True(p.Matches); Assert.Equal(Json.Write(sim.Rounds), Json.Write(p.Rounds)); } }
    [Fact] public void BadPlayerMadeDrillsAreRefusedWithAReason()
    {
        void No(Action<AudioScene> f, string part) { var c = Scene("direction"); f(c); var e = AudioScene.Check(c); Assert.True(e.Count > 0 && string.Join(" ", e).Contains(part, StringComparison.OrdinalIgnoreCase), part + " / " + string.Join(" ", e)); }
        No(c => c.Schema = "arcminute.audio-drill/9", "version"); No(c => c.Env = "C:\\windows", "environment"); No(c => c.Items[0].Sound = "../x.wav", "not installed"); No(c => c.Items[0].Points[0][0] = double.NaN, "places"); No(c => c.Items[0].Answer = false, "exactly one"); No(c => c.Items.Clear(), "at least one"); No(c => c.Rounds = 100000, "rounds"); No(c => c.Name = "", "name"); No(c => c.Id = "../../a", "id"); No(c => { c.Items[0].Repeat = 40; c.Items[0].Every = 20; }, "90 seconds"); No(c => c.Room.Wall = "cheese", "material"); No(c => { for (int i = 0; i < 80; i++) c.Items.Add(c.Items[1]); }, "60 items");
    }
}
