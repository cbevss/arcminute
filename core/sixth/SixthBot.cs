namespace Arcminute.Core.Sixth;

/// <summary>A scripted player for tests. It hears what the run has decided, so it says nothing about how hard the game is for a person.</summary>
public sealed class SixthBot
{
    public double React = .22, Turn = .25, Settle = .04, Wrong, Miss, Skip, Wide; public bool Walk, Spray; public ulong Seed = 5;
    /// <summary>Plays a whole run in pictures of a given rate and returns the recording.</summary>
    public SixthReplay Play(SixthSpec spec, AimSettings aim, double fps, out SixthSim sim, double late = 0)
    {
        var s = sim = new SixthSim(spec, aim); var rec = new Audio.AudioReplay.Recorder(); var r = new Rng(Seed); var o = new SixthReplay { Spec = spec.Copy(), Aim = Json.Clone(aim) }; double done = 0, t = 0; int at = -1, aimFor = -1; double go = 0, fromY = 0, fromP = 0, offY = 0, offP = 0; bool shot = true, skip = false, walking = false; double restX = 0, restY = 0, snap = .5; long step = 0;
        void Send(double when, InKind k, float a, float b = 0) => s.Push(rec.Add(new(when, k, a, b), done)); void See(double yaw, double pitch, double when) { double x = (yaw - s.Yaw) / aim.GainH + restX, y = -(pitch - s.Pitch) / aim.GainV + restY; int ix = (int)Math.Round(x), iy = (int)Math.Round(y); restX = restY = 0; if (ix != 0 || iy != 0) Send(when, InKind.Move, ix, iy); }
        while (!s.Finished && t < 4000)
        {
            // Hand movements are decided every 4 ms, whatever the picture rate, and handed over with the next picture.
            double frame = ++step / fps; for (double q = Math.Ceiling((t + 1e-9) / .004) * .004; q <= frame + 1e-9; q += .004)
            {
                s.Advance(q); done = q; if (s.Finished) break; if (Walk && !walking && q > SixthSim.Ready) { walking = true; Send(q + .0001, InKind.Down, (float)Btn.Right); } if (Walk && walking && r.Unit() < .006) { var b = new[] { Btn.Right, Btn.Forward, Btn.Left, Btn.Back }[r.Int(4)]; foreach (var x in new[] { Btn.Right, Btn.Forward, Btn.Left, Btn.Back }) Send(q + .0001, InKind.Up, (float)x); Send(q + .0002, InKind.Down, (float)b); }
                if (Spray && r.Unit() < .05) { Send(q + .0001, InKind.Down, (float)Btn.Fire); Send(q + .001, InKind.Up, (float)Btn.Fire); } var c = s.Cur; if (c == null || s.Phase != SixthPhase.Open) continue;
                if (c.I != at) { at = c.I; if (late > 0) Send(q + .0001, InKind.Heard, c.I, (float)late); go = c.T + late + React * r.Range(.9, 1.1); shot = false; skip = r.Unit() < Skip; aimFor = r.Unit() < Wrong ? (c.Target + 1 + r.Int(spec.Set.Count - 1)) % spec.Set.Count : c.Target; double e = r.Unit() < Miss ? 2.2 : 0; offY = (e + Wide * r.Unit()) * spec.Set.Size / spec.R * Ang.R2D; offP = 0; fromY = double.NaN; }
                if (shot || skip || q < go) continue; if (double.IsNaN(fromY)) { fromY = s.Yaw; fromP = s.Pitch; } var d = s.Targets[aimFor] - s.Eye; double wantY = fromY + Ang.Wrap(Ang.YawOf(d) - fromY) + offY, wantP = Ang.PitchOf(d) + offP, k = Num.Clamp01((q - go) / Turn); k = k * k * (3 - 2 * k); See(fromY + (wantY - fromY) * k, fromP + (wantP - fromP) * k, q + .0001);
                if (q >= go + Turn + Settle) { shot = true; Send(q + .0005, InKind.Down, (float)Btn.Fire); Send(q + .0009, InKind.Up, (float)Btn.Fire); }
            }
            t = frame; s.Advance(t); done = t; if (t >= snap) { o.Snaps.Add(SixthSim.Snap(s, t)); snap = t + .5; }
        }
        o.Events = rec.Events; o.Length = s.T; o.Score = s.Score; return o;
    }
}
