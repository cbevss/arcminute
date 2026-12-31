using Arcminute.Core.Audio;
public class AudioEngineTests
{
    const int Fs = Engine.Rate; static readonly SoundConfig Dry = new() { Reverb = 0, Reflections = false, Master = 0.7071 };
    /// <summary>Plays one sound at a point in open air and returns both ears.</summary>
    static (float[] L, float[] R, Engine E) Hear(Vec3 at, Pose p = default, SoundConfig? c = null, string sound = "tone.burst", double secs = .35, EnvInst? env = null, Route? path = null, long frame = 0, float gain = .4f, float[]? data = null)
    {
        c ??= Dry; var e = new Engine(c); e.Use(env); e.Listen(p); var o = new float[Engine.Block * 2]; for (int i = 0; i < 60; i++) e.Render(o); long f0 = e.Frames; e.Play(new() { Tag = 1, Data = data ?? Sounds.Get(sound, 0), Gain = gain, Rate = 1, At = at, Path = path, Frame = frame > 0 ? f0 + frame : 0, Bus = 3 });
        int n = (int)(secs * Fs / Engine.Block); var l = new float[n * Engine.Block]; var r = new float[l.Length]; for (int b = 0; b < n; b++) { e.Render(o); for (int i = 0; i < Engine.Block; i++) { l[b * Engine.Block + i] = o[2 * i]; r[b * Engine.Block + i] = o[2 * i + 1]; } } return (l, r, e);
    }
    static double Rms(float[] x, int from = 0, int to = -1) { if (to < 0) to = x.Length; double s = 0; for (int i = from; i < to; i++) s += x[i] * x[i]; return Math.Sqrt(s / (to - from)); } static double Db_(double a, double b) => 20 * Math.Log10(a / b);
    static double Band(float[] x, double f, double q = 3) { var b = Biquad.Band(f, q, Fs); double s = 0; foreach (var v in x) { double y = b.Run(v); s += y * y; } return 10 * Math.Log10(s + 1e-20); }
    /// <summary>Samples by which the left ear lags the right, from the peak of the cross-correlation below 1.5 kHz.</summary>
    static double Lag(float[] l, float[] r) { double[] F(float[] x) { var b = Biquad.Low(1500, .7, Fs); return x.Select(v => b.Run(v)).ToArray(); } var a = F(l); var c = F(r); double best = -1e9; int at = 0; for (int k = -60; k <= 60; k++) { double s = 0; for (int i = 100; i < a.Length - 100; i++) s += a[i] * c[i - k]; if (s > best) { best = s; at = k; } } return at; }
    static readonly Vec3 Ahead = new(0, 0, 3), Behind = new(0, 0, -3), Right = new(3, 0, 0), Left = new(-3, 0, 0);

    [Fact] public void RightIsLouderAndEarlierInTheRightEar()
    {
        var (l, r, _) = Hear(Right); Assert.True(Db_(Rms(r), Rms(l)) > 6, $"level difference {Db_(Rms(r), Rms(l)):0.0} dB"); double lag = Lag(l, r) / Fs * 1e6; Assert.InRange(lag, 550, 800); var (l2, r2, _) = Hear(Left); Assert.True(Db_(Rms(l2), Rms(r2)) > 6); Assert.Equal(Lag(l, r), -Lag(l2, r2)); for (int i = 0; i < l.Length; i += 37) Assert.Equal(l[i], r2[i], 5);
    }
    [Fact] public void AheadAndBehindAreCentredButColouredDifferently()
    {
        foreach (var at in new[] { Ahead, Behind, new Vec3(0, 3, 0) }) { var (l, r, _) = Hear(at); Assert.True(Math.Abs(Db_(Rms(l), Rms(r))) < .05); Assert.Equal(0, Lag(l, r)); } var (f, _, _) = Hear(Ahead); var (b, _, _) = Hear(Behind); double hi = Band(f, 6000, 1) - Band(f, 700, 1), hib = Band(b, 6000, 1) - Band(b, 700, 1); Assert.True(hi - hib > 4, $"rear is only {hi - hib:0.0} dB duller");
    }
    [Fact] public void HeightMovesTheEarNotch()
    {
        var h = Hrtf.Get("medium"); double Notch(double el) { double best = 1e9, at = 0; for (double f = 5000; f < 12000; f += 50) { double v = h.Response(Ang.Dir(0, el), f, false); if (v < best) { best = v; at = f; } } return at; } double lo = Notch(-40), mid = Notch(0), up = Notch(40); Assert.True(lo + 500 < mid && mid + 700 < up, $"{lo} {mid} {up}"); var (a, _, _) = Hear(new(0, 3, 0)); var (b, _, _) = Hear(new(0, -3, 0)); Assert.True(Band(a, 7600, 2) - Band(a, 1000, 1) - (Band(b, 7600, 2) - Band(b, 1000, 1)) > 5);
    }
    [Theory, InlineData(90), InlineData(-90), InlineData(180), InlineData(37)] public void TurningTheHeadIsTheSameAsMovingTheSourceTheOtherWay(double yaw)
    {
        var (l, r, _) = Hear(Ang.Dir(20, 10) * 3, new() { Yaw = yaw }); var (l2, r2, _) = Hear(Ang.Dir(20 - yaw, 10) * 3); double e = 0; for (int i = 0; i < l.Length; i++) e = Math.Max(e, Math.Max(Math.Abs(l[i] - l2[i]), Math.Abs(r[i] - r2[i]))); Assert.True(e < 2e-4, e.ToString());
    }
    [Fact] public void LookingUpTurnsSoundAheadIntoSoundBelow() { var (l, _, _) = Hear(Ahead, new() { Pitch = 80 }); var (b, _, _) = Hear(Ang.Dir(0, -80) * 3); double e = 0; for (int i = 0; i < l.Length; i++) e = Math.Max(e, Math.Abs(l[i] - b[i])); Assert.True(e < 2e-4, e.ToString()); }
    [Fact] public void MovingTheListenerMovesTheSound() { var (l, r, _) = Hear(new(5, 0, 0), new() { Eye = new(8, 0, 0) }); Assert.True(Rms(l) > Rms(r) * 1.8); }
    [Fact] public void ASourcePassesFromLeftToRightSmoothly()
    {
        var noise = new float[Fs]; var q = new Rng(1); for (int i = 0; i < noise.Length; i++) noise[i] = (float)(q.Unit() - .5) * .3f; var (l, r, _) = Hear(default, default, null, "", 1, null, new Route(new[] { 0.0, 1 }, new[] { new Vec3(-4, 0, 1), new Vec3(4, 0, 1) }), 0, 1, noise); double last = -99; int n = l.Length / 10; for (int k = 0; k < 10; k++) { double d = Db_(Rms(r, k * n, (k + 1) * n), Rms(l, k * n, (k + 1) * n)); Assert.True(d > last - .8, $"step {k}: {d:0.0} after {last:0.0}"); last = d; } double jump = 0; for (int i = 1; i < l.Length; i++) jump = Math.Max(jump, Math.Abs(l[i] - l[i - 1])); Assert.True(jump < 1.0);
    }
    [Theory, InlineData("standard", 4.515), InlineData("free", 6.02), InlineData("gentle", 3.31)] public void LevelFallsWithDistanceAsStated(string f, double perDoubling) { var c = Dry.Copy(); c.Falloff = f; double A(double d) => Rms(Hear(new(0, 0, d), default, c).L); foreach (var d in new[] { 1.0, 5, 20 }) Assert.InRange(Db_(A(d), A(2 * d)), perDoubling - .3, perDoubling + 1.6); }
    [Fact] public void SoundStartsOnTheExactFrame()
    {
        var click = new float[64]; click[0] = 1; int First(float[] x) { for (int i = 0; i < x.Length; i++) if (Math.Abs(x[i]) > .02) return i; return -1; } int a = First(Hear(Ahead, frame: 1000, data: click, gain: 1).L); for (int k = 1; k < 200; k += 13) Assert.Equal(a + k, First(Hear(Ahead, frame: 1000 + k, data: click, gain: 1).L)); var (_, _, e) = Hear(Ahead, frame: 1000); Assert.True(e.TryBegun(out var s)); Assert.Equal(s.Asked, s.Actual); Assert.InRange(a - 1000, 0, 90);
    }
    [Fact] public void LateSoundsSayHowLateTheyWere() { var e = new Engine(Dry); var o = new float[Engine.Block * 2]; for (int i = 0; i < 20; i++) e.Render(o); e.Play(new() { Tag = 9, Data = Sounds.Get("tone.short", 0), Gain = 1, Rate = 1, At = Ahead, Frame = 100 }); e.Render(o); Assert.True(e.TryBegun(out var s)); Assert.Equal(100, s.Asked); Assert.Equal(20 * Engine.Block, s.Actual); Assert.Equal(1, e.Late); }
    [Fact] public void ChannelsCanBeReversed() { var c = Dry.Copy(); c.Swap = true; var (l, r, _) = Hear(Right, default, c); var (l0, r0, _) = Hear(Right); Assert.Equal(l0, r); Assert.Equal(r0, l); }
    [Fact] public void LoudScenesNeverClip()
    {
        var e = new Engine(new() { Master = 1 }); var o = new float[Engine.Block * 2]; float pk = 0; for (int b = 0; b < 600; b++) { if (b % 12 == 0) e.Play(new() { Tag = b, Data = Sounds.Get("fight.close", b), Gain = 12, Rate = 1, At = Ang.Dir(b * 40, 0) * .6 }); e.Render(o); foreach (var v in o) { Assert.True(float.IsFinite(v)); pk = Math.Max(pk, Math.Abs(v)); } } Assert.InRange(pk, .5, .892); Assert.True(e.LimiterLowest < .8);
    }
    [Fact] public void ManySoundsAtOnceAddUp()
    {
        float[] Mix(params Vec3[] at) { var e = new Engine(Dry); var o = new float[Engine.Block * 2]; for (int i = 0; i < 60; i++) e.Render(o); int k = 0; foreach (var p in at) e.Play(new() { Tag = k++, Data = Sounds.Get("tone.burst", k), Gain = .1f, Rate = 1, At = p }); var a = new List<float>(); for (int b = 0; b < 40; b++) { e.Render(o); a.AddRange(o); } return a.ToArray(); } var both = Mix(Left, Right); var e1 = new Engine(Dry); Assert.True(Rms(both) > Rms(Mix(Left)) * 1.2); var full = new Engine(Dry); var q = new float[Engine.Block * 2]; for (int i = 0; i < 70; i++) full.Play(new() { Tag = i, Data = Sounds.Get("tone.long", 0), Gain = .01f, Rate = 1, At = Ahead }); full.Render(q); Assert.Equal(Engine.MaxVoices, full.Active); Assert.Equal(70 - Engine.MaxVoices, full.Dropped);
    }
    [Fact] public void MutedSourcesAreSilentAndComeBack() { var e = new Engine(Dry); var o = new float[Engine.Block * 2]; for (int i = 0; i < 60; i++) e.Render(o); e.Mute(1UL << 3); e.Play(new() { Emitter = 3, Data = Sounds.Get("env.hum", 0), Loop = true, Gain = .5f, Rate = 1, At = Right }); for (int i = 0; i < 80; i++) e.Render(o); Assert.True(Rms(o) < 1e-5); e.Mute(0); for (int i = 0; i < 80; i++) e.Render(o); Assert.True(Rms(o) > 1e-3); }
    [Fact] public void RenderingAllocatesNothing()
    {
        Engine.WarmUp(); var env = EnvInst.Get("townhouse"); var e = new Engine(new()); e.Use(env); e.Bed("indoor", -46); var o = new float[Engine.Block * 2]; for (int t = 0; t < 8; t++) Sounds.Get("step.wood.run", t); for (int i = 0; i < 50; i++) e.Render(o); e.ResetPeaks(); long a = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 400; i++) { if (i % 9 == 0) e.Play(new() { Tag = i, Data = Sounds.Get("step.wood.run", i), Gain = .3f, Rate = 1, At = env.Nodes[i % env.Nodes.Count] }); e.Listen(new() { Eye = Vec3.Of(env.D.Stands[0].At) + Vec3.Up * 1.65, Yaw = i }); e.Render(o); } Assert.True(e.AllocBytes == 0, $"{e.AllocBytes} bytes"); _ = a;
    }
    [Fact] public void SurroundSendsEachDirectionToItsOwnSpeaker()
    {
        var g = new float[8]; foreach (var (az, ch) in new[] { (0.0, 2), (30, 1), (-30, 0), (90, 7), (-90, 6), (150, 5), (-150, 4) }) { Engine.Pan(Ang.Dir(az, 0), g, false, 8); Assert.Equal(ch, Array.IndexOf(g, g.Max())); Assert.InRange(g.Max(), .99, 1.01); Assert.Equal(0, g[3]); } for (double az = -180; az < 180; az += 7) { Engine.Pan(Ang.Dir(az, 20), g, false, 8); Assert.InRange(g.Sum(v => v * v), .99, 1.01); }
        // Only one stage may place the sound: with surround output there must be no head filtering, so the front speaker carries the dry signal.
        var e = new Engine(new() { Mode = OutMode.External, Reverb = 0, Reflections = false }, 8); var o = new float[Engine.Block * 8]; for (int i = 0; i < 60; i++) e.Render(o); var click = new float[64]; click[0] = 1; e.Play(new() { Data = click, Gain = 1, Rate = 1, At = Ahead }); double front = 0, rest = 0; for (int b = 0; b < 8; b++) { e.Render(o); for (int i = 0; i < Engine.Block; i++) for (int c = 0; c < 8; c++) if (c == 2) front += Math.Abs(o[i * 8 + c]); else rest += Math.Abs(o[i * 8 + c]); } Assert.True(front > .2 && rest < 1e-6);
    }
    [Fact] public void ResamplingKeepsPitchAndLevel()
    {
        foreach (int to in new[] { 44100, 96000, 192000 }) { var r = new Resampler(2, 48000, to, 4096); var o = new List<float>(); double ph = 0; for (int b = 0; b < 60; b++) { int n = 256, need = r.Need(n); var x = new float[need * 2]; for (int i = 0; i < need; i++) { x[2 * i] = x[2 * i + 1] = (float)Math.Sin(ph) * .5f; ph += 2 * Math.PI * 1000 / 48000; } var y = new float[n * 2]; r.Run(x, y); for (int i = 0; i < n; i++) o.Add(y[2 * i]); } var t = o.Skip(3000).ToArray(); int cross = 0; for (int i = 1; i < t.Length; i++) if (t[i - 1] < 0 && t[i] >= 0) cross++; Assert.InRange(cross * (double)to / t.Length, 975, 1025); Assert.InRange(Rms(t), .5 / Math.Sqrt(2) * .985, .5 / Math.Sqrt(2) * 1.015); }
    }
    [Fact] public void ReverbRingsAsLongAsTheRoom() { foreach (var want in new[] { .4, 1.2 }) { var v = new Reverb(Fs); v.Set(want, want, want); var x = new float[1024]; x[0] = 1; var e = new List<double>(); for (int b = 0; b < 120; b++) { var l = new float[1024]; var r = new float[1024]; v.Add(x, l, r, 1); e.Add(l.Sum(s => (double)s * s) + r.Sum(s => (double)s * s)); Array.Clear(x); } var tail = e.ToArray(); for (int i = tail.Length - 2; i >= 0; i--) tail[i] += tail[i + 1]; int a = Array.FindIndex(tail, s => s < tail[0] * .1), c = Array.FindIndex(tail, s => s < tail[0] * 1e-3); double t60 = (c - a) * 1024.0 / Fs * 3; Assert.InRange(t60, want * .7, want * 1.35); } }

    /// <summary>Echo must colour a room without burying where a sound is: at one metre every room keeps 11 dB less echo than the usual formula gives for a real room of that size and ring time, within 5 dB. The formula uses one ring time, the rooms have three.</summary>
    [Fact] public void EchoFollowsTheSizeAndRingOfEveryRoom()
    {
        var bad = new List<string>(); var seen = new List<string>(); foreach (var id in new[] { "bungalow", "townhouse", "office", "warehouse", "carpark", "tunnels", "yard", "street", "woods", "calibration" }) { var env = EnvInst.Get(id); foreach (var room in env.Rooms.OrderByDescending(r => r.Volume).Take(3)) { var n = env.Nodes.Where((_, i) => env.NodeRoom[i] == room.I).ToList(); if (n.Count == 0) continue; var eye = n[n.Count / 2] + Vec3.Up * 1.6; var dry = new SoundConfig { Reflections = false, Reverb = 0 }; var wet = new SoundConfig { Reflections = false, Reverb = 1 }; int way = Enumerable.Range(0, 8).First(k => env.Sees(eye, eye + Ang.Dir(k * 45, -10) * 1.4)); var at = eye + Ang.Dir(way * 45, -10); var pose = new Pose { Eye = eye, Yaw = way * 45 }; double secs = Math.Max(2, room.Rt[1] * 1.6); var (l, _, _) = Hear(at, pose, dry, secs: secs, env: env, gain: .1f); var (m, _, _) = Hear(at, pose, wet, secs: secs, env: env, gain: .1f); var d = new float[l.Length]; for (int i = 0; i < d.Length; i++) d[i] = m[i] - l[i]; double ratio = Db_(Rms(l), Math.Max(1e-9, Rms(d))); string t = $"{id}/{room.D.Id} {room.Volume:0} m3 {room.Rt[1]:0.0} s: {ratio:0.0} dB"; seen.Add(t); double real = 10 * Math.Log10(.00325 * room.Volume / room.Rt[1]); if (!room.Open && (Math.Abs(ratio - real - 11) > 5 || ratio < 3)) bad.Add(t + $", a real one {real:0.0} dB"); } }
        Assert.True(bad.Count == 0, "not 11 dB drier than a real room: " + string.Join("; ", bad) + "\nall: " + string.Join("; ", seen));
    }

    [Fact] public void AJumpOfTheOutputClockCountsOnce()
    {
        var w = new ClockWatch(); for (int i = 0; i < ClockWatch.Warm; i++) w.See(12, i); Assert.Equal(0, w.Slips); int n = ClockWatch.Warm; for (int i = 0; i < 500; i++) w.See(.9, n++); Assert.Equal(0, w.Slips); for (double e = 16; e > .1; e *= .95) w.See(e, n++); Assert.Equal(1, w.Slips); w.See(6, n++); Assert.Equal(2, w.Slips);
    }

    // ---- Walls, doorways and rooms ----
    [Fact] public void WallsMakeSoundQuieterAndDuller()
    {
        var env = EnvInst.Get("townhouse"); var ac = new Acoustics(env); var a = new Arrival[8]; var ear = new Vec3(-3, 1.6, -3); ac.Solve(new(-1.5, .1, -3), ear, a, 0, true, false); Assert.True(a[0].M > .8 && a[0].H > .8); ac.Solve(new(6, .1, -3.4), ear, a, 0, true, false); Assert.True(a[0].M < .2); Assert.True(a[0].H < a[0].M && a[0].M < a[0].L); ac.Solve(new(6, .1, -3.4), ear, a, 0, false, false); Assert.Equal(1, a[0].M, 3);
    }
    [Fact] public void ConcreteBlocksMoreThanGlass() { double Loss(string m) { var e = EnvInst.Get("townhouse", new() { Wall = m, NoProps = true }); var a = new Arrival[2]; new Acoustics(e).Solve(new(6, .5, -2), new(-3, 1.6, -2), a, 0, true, false); return Db.Of(a[0].M); } Assert.True(Loss("concrete") < Loss("wood") - 6); Assert.True(Loss("wood") < Loss("glass") - 1); }
    [Fact] public void SoundRoundACornerComesFromTheDoorway()
    {
        var env = EnvInst.Get("bungalow"); var ac = new Acoustics(env); var ear = new Vec3(-6, 1.6, .5); var src = new Vec3(6, .5, -.6); var h = ac.Heard(src, ear); var a = new Arrival[2]; ac.Solve(src, ear, a, 0, true, true); Assert.True(a[1].On); var p = env.Portals[a[1].Portal]; Assert.Equal("hall_living", p.Id); Assert.True(Ang.Between(a[1].At - ear, p.C - ear) < 12); Assert.True(a[1].Dist > (src - ear).Length); Assert.True(h.Way == Via.Opening, $"{h} low {a[0].L:0.000}/{a[1].L:0.000} mid {a[0].M:0.000}/{a[1].M:0.000}");
    }
    [Fact] public void ShuttingADoorMakesTheWayRoundQuieter() { double R(double open) { var e = EnvInst.Get("bungalow", new() { Doors = open }); return new Acoustics(e).Heard(new(6, .5, -.6), new(-6, 1.6, .5)).RoundDb; } Assert.True(R(1) > R(.3) + 3); Assert.True(R(.3) > R(0) + 2); }
    [Fact] public void EveryEnvironmentIsSoundAndWalkable()
    {
        Assert.Equal(12, EnvLibrary.All.Count(d => d.Map == null)); Assert.Equal(21, EnvLibrary.All.Count(d => d.Map != null)); var bad = new List<string>(); foreach (var d in EnvLibrary.All) foreach (var mirror in new[] { false, true }) { Assert.Empty(EnvLibrary.Check(d)); var e = EnvInst.Get(d.Id, null, mirror); foreach (var s in e.D.Stands) { if (!e.Free(Vec3.Of(s.At))) bad.Add($"{d.Id} {s.Id} is blocked"); int n = e.NearestNode(Vec3.Of(s.At)); var cut = Enumerable.Range(0, e.Nodes.Count).Where(i => !double.IsFinite(e.PathLength(n, i))).Select(i => e.Rooms[e.NodeRoom[i]].D.Id).Distinct().ToList(); if (cut.Count > 0) bad.Add($"{d.Id} from {s.Id}: cannot walk to {string.Join(", ", cut)}"); } foreach (var r in e.Rooms) { Assert.Contains(r.I, e.NodeRoom); Assert.All(r.Rt, t => Assert.InRange(t, .05, 3.3)); } } Assert.True(bad.Count == 0, string.Join("; ", bad));
    }
    [Fact] public void MirroringAnEnvironmentMirrorsItsSound() { var a = EnvInst.Get("townhouse"); var b = EnvInst.Get("townhouse", null, true); var x = new Arrival[8]; var y = new Arrival[8]; var r = new Rng(5); for (int k = 0; k < 40; k++) { var s = a.Nodes[r.Int(a.Nodes.Count)] + Vec3.Up * .1; var ear = Vec3.Of(a.D.Stands[k % 5].At) + Vec3.Up * 1.6; new Acoustics(a).Solve(s, ear, x, 6, true, true); new Acoustics(b).Solve(s.MirrorX, ear.MirrorX, y, 6, true, true); Assert.Equal(x[0].M, y[0].M, 4); Assert.Equal(x[1].On, y[1].On); if (x[1].On) Assert.Equal(x[1].Dist, y[1].Dist, 6); } }
    [Fact] public void BadEnvironmentsAreRefused() { var d = Json.Clone(EnvLibrary.All[0]); d.Rooms[0].Floor = "lava"; Assert.NotEmpty(EnvLibrary.Check(d)); d = Json.Clone(EnvLibrary.All[0]); d.Rooms[0].Box[3] = double.NaN; Assert.NotEmpty(EnvLibrary.Check(d)); Assert.ThrowsAny<Exception>(() => Json.Parse<EnvDef>("{\"id\":\"x\",\"script\":\"run\"}")); }

    // ---- Sounds ----
    static void Clean(int part, int of) { int k = 0; foreach (var s in Sounds.All) { if (k++ % of != part) continue; float[]? first = null; for (int t = 0; t < s.Takes; t++) { var x = Sounds.Get(s.Id, t); Assert.True(x.All(float.IsFinite), s.Id); float pk = x.Max(Math.Abs); Assert.InRange(pk, .02, .981); double l = Sounds.Loud(x, s.Loop); Assert.True(l is > .035 and < .103, $"{s.Id} take {t} strength {l:0.000}"); if (!s.Loop) { Assert.True(Math.Abs(x[^1]) < .002, s.Id + " ends in a click"); int on = Array.FindIndex(x, v => Math.Abs(v) > pk * .03); Assert.True(on < 48 * 12, $"{s.Id} starts {on / 48.0:0} ms late"); } else Assert.True(Math.Abs(x[0] - x[^1]) < pk * .8, s.Id + " has a seam"); if (t == 0) first = x; else Assert.False(first!.AsSpan().SequenceEqual(x), s.Id + " repeats a take"); } } }
    [Theory, InlineData(0), InlineData(1), InlineData(2), InlineData(3)] public void EverySoundIsCleanLevelledAndVaried(int part) => Clean(part, 4);
    [Fact] public void SoundsAreTheSameEveryTime() => Assert.Equal(Sounds.Loud(Sounds.Get("step.gravel.walk", 3), false), Sounds.Loud(Sounds.Get("step.gravel.walk", 11), false), 9);
    [Fact] public void SurfacesAreEasyToTellApartByTheirSpectrum() { double[] S(string id) { var a = new double[7]; for (int t = 0; t < 4; t++) { var x = Sounds.Get(id, t); for (int i = 0; i < 7; i++) a[i] += Band(x, 90 * Math.Pow(2.2, i), 1) / 4; } double m = a.Average(); return a.Select(v => v - m).ToArray(); } var all = Sounds.Surfaces.Select(s => (s.Id, V: S($"step.{s.Id}.walk"))).ToList(); int close = 0; for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) { double d = Math.Sqrt(all[i].V.Zip(all[j].V, (p, q) => (p - q) * (p - q)).Average()); if (d < 1) close++; } Assert.True(close <= 6, close + " pairs of surfaces sound nearly alike"); }
}
