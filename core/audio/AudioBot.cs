namespace Arcminute.Core.Audio;

/// <summary>A scripted player for tests and developer checks. It is told the answers and misses them by a set amount. The game itself never uses it.</summary>
public sealed class AudioBot
{
    readonly Rng r; readonly double miss, react, wrong; int trial = -1, ask = -1; double due, ty, tp; bool sent; double cx, cy; public AudioBot(ulong seed, double missDeg = 0, double reactS = .25, double wrongShare = 0) { r = new(seed); miss = missDeg; react = reactS; wrong = wrongShare; }
    double Gauss() => Math.Sqrt(-2 * Math.Log(1 - r.Unit())) * Math.Cos(6.2831853 * r.Unit());
    /// <summary>Inputs for the moment t, given the state of the run just before it.</summary>
    public void Act(AudioSim s, double t, Action<InEvent> send)
    {
        if (s.Finished) return; if (s.Index != trial) { trial = s.Index; ask = -1; cx = cy = 0; } if (s.Phase != AudioPhase.Listen || s.Ask is not { } a) return; double q = t - s.T0; if (ask != s.AskAt) { ask = s.AskAt; sent = false; due = Math.Max(q, a.Open) + react * r.Range(.9, 1.15); ty = Gauss() * miss; tp = Gauss() * miss * .5; }
        void Turn(Vec3 at, double most) { var d = at - s.Cur.Eye; double dy = Ang.Wrap(Ang.YawOf(d) + ty - s.Yaw), dp = Ang.PitchOf(d) + tp - s.Pitch, l = Math.Sqrt(dy * dy + dp * dp), k = l > most ? most / l : 1; var (gh, gv) = s.Ads > 0 ? s.A.SightRatio(Math.Max(1.001, s.Cur.Zoom)) : (1, 1); cx += dy * k / (s.A.GainH * Num.Lerp(1, gh, s.Ads)); cy += -dp * k / (s.A.GainV * Num.Lerp(1, gv, s.Ads)); int mx = (int)Math.Round(cx), my = (int)Math.Round(cy); cx = cy = 0; if (mx != 0 || my != 0) send(InEvent.Move(t, mx, my)); }
        switch (a.K)
        {
            case AskKind.Aim: if (!s.Cur.Lock) Turn((a.Lo + a.Hi) * .5, 12); if (q >= due && !sent) { sent = true; send(InEvent.Down(t, Btn.Fire)); send(InEvent.Up(t, Btn.Fire)); } break;
            case AskKind.Pick: if (q >= due && !sent) { sent = true; int p = r.Unit() < wrong ? r.Int(a.Options.Length) : a.Right; send(new(t, InKind.Pick, p, 0)); } break;
            case AskKind.Metres: if (q >= due && !sent) { sent = true; send(new(t, InKind.Value, (float)Math.Round(a.Truth * Math.Exp(Gauss() * miss / 40), 1), 0)); } break;
            case AskKind.Track: { var e = s.Cur.Emits[a.Emit]; Turn(e.Path.At(Math.Max(0, q - react * .4)) + (e.Person ? Vec3.Up * .9 : Vec3.Zero), 3); break; }
            case AskKind.React: if (a.Right >= 0 && q >= due && !sent) { sent = true; var b = a.Right == 0 ? Btn.Fire : Btn.Ads; send(InEvent.Down(t, b)); send(InEvent.Up(t, b)); } break;
            case AskKind.Shoot: { var p = s.Cur.Pop!; if (s.S.Kit is { Sight.Length: > 0 } && s.Ads == 0) send(InEvent.Down(t, Btn.Ads)); Turn(p.Pos(Math.Max(q, p.At + (q < p.At ? p.Settle : 0))), 8); if (q > p.At + react && !sent) { var c = p.Pos(q); if (Ray.Capsule(s.Cur.Eye, s.Dir, c, p.Half, p.R) is var d && double.IsFinite(d) && d > 0 || q > p.At + p.Stay - .1) { sent = true; send(InEvent.Down(t, Btn.Fire)); send(InEvent.Up(t, Btn.Fire)); sent = false; due = q + .3; } } break; }
        }
    }
    /// <summary>Plays a whole run at a frame rate, the way the game does, and returns the recording.</summary>
    public static AudioReplay Play(AudioSpec s, AimSettings a, AudioBot b, double fps, out AudioSim sim, double bot = 100)
    {
        sim = new(s, a); var rec = new AudioReplay.Recorder(); var o = new AudioReplay { Spec = s, Aim = a, When = "2026-01-01T00:00:00Z" }; double next = 0, snap = 0; long f = 0; var sm = sim; while (!sim.Finished && f < 4_000_000) { f++; double t = f / fps; while (next <= t) { sim.Advance(next); b.Act(sim, next, e => sm.Push(rec.Add(e, sm.T))); next = Math.Round(next + 1 / bot, 6); } sim.Advance(t); if (t >= snap) { snap = t + 1; } } o.Events = rec.Events; o.Length = sim.T; o.Score = sim.Score; o.Snaps.Add(AudioSim.Snap(sim, sim.T)); return o;
    }
}
