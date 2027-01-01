namespace Arcminute.Core.Audio;

public enum AudioPhase : byte { Lead, Listen, Reveal, Gap, Done }

/// <summary>One answer and what was true. This is the evidence every statistic, rating and piece of advice is built from.</summary>
public sealed class Obs
{
    public int I { get; set; } public string K { get; set; } = ""; public double S { get; set; } public bool Ok { get; set; } /// <summary>Where the sound was against the view when it began: degrees right, degrees up, metres.</summary>
    public double Az { get; set; } public double El { get; set; } public double M { get; set; } /// <summary>Error of the answer: total, to the right and upwards, in degrees.</summary>
    public double? Err { get; set; } public double? H { get; set; } public double? Vt { get; set; } public double? Rt { get; set; } public string? Want { get; set; } public string? Got { get; set; } /// <summary>Distance answered, and for tracking the shares and average distance.</summary>
    public double? Said { get; set; } public double? On { get; set; } public double? Mean { get; set; } public double? Quiet { get; set; } public double? Lock { get; set; } public double? Turn { get; set; } public double? Wrong { get; set; } public double? Lag { get; set; } /// <summary>Crosshair distance from the target when it appeared, time to the first hit, shots used, turns too far.</summary>
    public double? Pre { get; set; } public double? Hit { get; set; } public int? Shots { get; set; } public double? Over { get; set; } public double? Move1 { get; set; } /// <summary>Turns back and forth before the answer. With a target: from it showing to the first movement towards it, and to the crosshair being on it. Whether the hit was made with sights up.</summary>
    public int? Fix { get; set; } public double? Vis { get; set; } public double? Acq { get; set; } public bool? Sight { get; set; } /// <summary>Tracking: unevenness of the turning in degrees a second, time to start turning after the source does, how far the view carried on past it, seconds outside the circle, changes to someone else.</summary>
    public double? Rough { get; set; } public double? React { get; set; } public double? Past { get; set; } public double? Lost { get; set; } public int? Swaps { get; set; }
    public string Snd { get; set; } = ""; public string Mv { get; set; } = ""; public string Sf { get; set; } = ""; public string Way { get; set; } = ""; public string Tag { get; set; } = ""; public double D { get; set; } public string Zone { get; set; } = ""; public bool Bal { get; set; } public double Noise { get; set; }
}
/// <summary>The outcome of one round.</summary>
public sealed class Round { public int I { get; set; } public double Score { get; set; } public bool Valid { get; set; } = true; public string Why { get; set; } = ""; public string Tag { get; set; } = ""; public double D { get; set; } public double At { get; set; } public double Dur { get; set; } public Dictionary<string, double>? W { get; set; } public List<Obs> Obs { get; set; } = new(); public double Late { get; set; } }

/// <summary>What the player answered in the round, kept for the reveal and for replays.</summary>
public sealed class Given { public Ask A = null!; public double T, Yaw, Pitch, Err; public int Pick = -1; public double Value = double.NaN; public bool Ok, Out; public double S; }

/// <summary>
/// One audio run. It moves in fixed 2 ms steps and only sees timed events, so frame rate changes nothing and a recording replays exactly.
/// Rounds are built when they start, from the difficulty reached at that point.
/// </summary>
public sealed class AudioSim
{
    public const double Dt = 0.002; public const int Version = 1; public readonly AudioSpec S; public readonly AimSettings A; public readonly int Want; public readonly List<Round> Rounds = new(); public Trial Cur = null!; public AudioPhase Phase = AudioPhase.Lead; public int Index = -1; public double T; long tick;
    /// <summary>Run time at which this round's sounds begin, and when the current phase began.</summary>
    public double T0, PhaseAt, StartAt; public double Yaw, Pitch, Ads; bool ads; double stickX, stickY; public int AskAt; public readonly List<Given> Givens = new(); public double D; public Dictionary<string, double> Weak = new(); public Action<AudioSim>? OnTick; public readonly List<Fx> Fx = new(); public readonly double[] Heard = new double[4096]; public double WorstLate; readonly Queue<InEvent> queue = new(); public int Voids; string? voided;
    public bool Reveal; double revealFor; public double RevealLen => revealFor; public bool SkipReveal;
    // Measured during the round.
    double az0, el0, m0, moved = double.NaN; int popShots, early; double popHit = double.NaN, popPre = double.NaN, popVis = double.NaN, popAcq = double.NaN, seenYaw, seenPitch; bool still, sight; int nearMark = -1; readonly List<(double T, double Yaw, double Pitch)> trail = new();
    // Tracking sums.
    int swaps, other = -1; double otherT; double onT, hearT, errSum, wrongT, hushOn, hushT, lockT; readonly List<float> trErr = new(); readonly List<float> trYaw = new(), trAz = new();
    public static bool Practice(AudioSpec s) => !s.Bench;

    public AudioSim(AudioSpec s, AimSettings a) { s.Validate(); S = s; A = a; Want = s.Trials > 0 ? s.Trials : s.Scene?.Rounds ?? s.Def!.Trials; D = s.D; Reveal = !s.Bench; if (s.Kit is { } k) { arm = Guns.Find(k.Gun); if (arm != null) recoil = Guns.Of(arm, k.Barrel, k.Grip); mustAim = k.Sight != ""; } if (s.Adaptive && s.Weights != null) Weak = new(s.Weights); Next(); }
    public Ask? Ask => Phase == AudioPhase.Listen && AskAt < Cur.Asks.Count ? Cur.Asks[AskAt] : null; public bool AskOpen => Ask is { } a && T >= T0 + a.Open - 1e-9; public int Done => Rounds.Count(r => r.Valid); public bool Finished => Phase == AudioPhase.Done;
    public double Tr => T - T0; public Vec3 Dir => Ang.Dir(Yaw, Pitch); public IReadOnlyList<(double T, double Yaw, double Pitch)> Trail => trail;
    public bool PopLive => Cur.Pop is { } p && Phase == AudioPhase.Listen && Tr >= p.At && Tr < p.At + p.Stay && double.IsNaN(popHit);

    // The chosen gun. Recoil moves the view itself, and the kick remembers how much of that has not been pulled back.
    readonly GunDef? arm; readonly Recoil? recoil; readonly bool mustAim; readonly Kick kick = new(); Rng kickRng = new(1); bool trigger; int ammo; double nextShot; bool Shooting => Phase == AudioPhase.Listen && Ask is { K: AskKind.Shoot };
    void Shots(double t)
    {
        do { double due = nextShot; Fire(t); double y = kick.Yaw, p = kick.Pitch; kick.Shot(recoil!, t, Pitch, kickRng); Yaw += kick.Yaw - y; Pitch = Math.Clamp(Pitch + kick.Pitch - p, -89, 89); nextShot = Math.Max(due, t - Dt) + 60 / arm!.Rpm; if (--ammo <= 0) { ammo = arm.Mag; nextShot = t + arm.Reload; } } while (arm.Auto && trigger && Shooting && nextShot <= t);
    }

    void Next()
    {
        trigger = false; kick.Clear(); nextShot = 0; ammo = arm?.Mag ?? 0; kickRng = new(Rng.Hash(S.Seed, (ulong)(Index + 1) * 31 + 0x52)); Index++; Givens.Clear(); AskAt = 0; voided = null; Cut = false; Array.Fill(Heard, double.NaN); trail.Clear(); var w = S.Adaptive && !S.Bench ? new Dictionary<string, double>(Weak) : S.Weights; Cur = Gen.Make(S, Index, Math.Clamp(D, 0, 1.1), w); usedW = w; Yaw = Cur.Yaw; Pitch = 0; StartAt = PhaseAt = T; T0 = Math.Ceiling((T + Cur.Lead) / Dt - 1e-9) * Dt; Phase = AudioPhase.Lead; SkipReveal = false; WorstLate = 0;
        moved = double.NaN; popShots = early = 0; popHit = popPre = popVis = popAcq = double.NaN; sight = still = false; swaps = 0; other = -1; otherT = 0; onT = hearT = errSum = wrongT = hushOn = hushT = 0; lockT = double.NaN; trErr.Clear(); trYaw.Clear(); trAz.Clear(); nearMark = -1;
    }
    Dictionary<string, double>? usedW;

    public void Push(in InEvent e) => queue.Enqueue(e);
    public void Advance(double to)
    {
        while (Phase != AudioPhase.Done) { double next = (tick + 1) * Dt; bool whole = next <= to + 1e-12; double lim = whole ? next : to; while (queue.Count > 0 && queue.Peek().T <= lim) { Apply(queue.Dequeue()); if (Phase == AudioPhase.Done) return; } if (!whole) break; Tick(next); }
    }
    void Apply(in InEvent e)
    {
        double t = Math.Max(e.T, T); switch (e.K)
        {
            case InKind.Move: { var (h, v) = Gains(); Turn((A.InvertX ? -e.A : e.A) * h, (A.InvertY ? e.B : -e.B) * v, t); break; }
            case InKind.StickLook: stickX = e.A; stickY = e.B; break;
            case InKind.Down: { var b = (Btn)(int)e.A; if (b == Btn.Ads) ads = true; if (b == Btn.Fire) { if (arm == null || !Shooting) Fire(t); else { trigger = true; if (t >= nextShot) Shots(t); } } else if (b == Btn.Ads && Phase != AudioPhase.Done && Cur.Asks.Count > 0 && Cur.Asks[0].K == AskKind.React) React(t, 1); break; }
            case InKind.Up: if ((Btn)(int)e.A == Btn.Ads) ads = false; else if ((Btn)(int)e.A == Btn.Fire) trigger = false; break;
            case InKind.Pick: if (Ask is { K: AskKind.Pick } a && T0 + a.Open <= t && e.A >= 0 && e.A < a.Options.Length) Answer(new() { A = a, T = t, Yaw = Yaw, Pitch = Pitch, Pick = (int)e.A }); break;
            case InKind.Value: if (Ask is { K: AskKind.Metres } m && T0 + m.Open <= t && float.IsFinite(e.A) && e.A > 0) Answer(new() { A = m, T = t, Yaw = Yaw, Pitch = Pitch, Value = e.A }); break;
            case InKind.Heard: { int id = (int)e.A; if (Phase <= AudioPhase.Listen && id >= 0 && id < Heard.Length && id < Cur.Hears.Count) { Heard[id] = Cur.Hears[id].T + e.B; if (e.B > WorstLate) WorstLate = e.B; if (e.B > 0.04 && Cur.Hears[id].Emit == 0) voided ??= "The sound started late"; } break; }
            case InKind.Interrupt: Array.Fill(Heard, double.NaN); ads = trigger = false; stickX = stickY = 0; if (Phase is AudioPhase.Lead or AudioPhase.Listen) { voided = e.A > 0 ? "Paused" : "Window lost focus"; Finish(t); Phase = AudioPhase.Gap; PhaseAt = t; } break;
            case InKind.Stall: if (Phase == AudioPhase.Listen) voided ??= e.A > 1 ? "Sound clock jumped" : e.A > 0 ? "Sound dropped out" : "Frame stall"; break;
        }
    }
    (double H, double V) Gains() { if (Ads <= 0) return (A.GainH, A.GainV); var (rh, rv) = A.SightRatio(Math.Max(1.001, Cur.Zoom)); return (A.GainH * Num.Lerp(1, rh, Ads), A.GainV * Num.Lerp(1, rv, Ads)); }
    void Turn(double dy, double dp, double t) { if (Cur.Lock && Phase <= AudioPhase.Listen) return; if (recoil != null) { Kick.Pull(ref kick.Yaw, dy); Kick.Pull(ref kick.Pitch, dp); } Yaw += dy; Pitch = Math.Clamp(Pitch + dp, -89, 89); if (Phase == AudioPhase.Listen && double.IsNaN(moved) && Math.Abs(Ang.Wrap(Yaw - sYaw)) + Math.Abs(Pitch - sPitch) > 3) moved = t - T0; }
    double sYaw, sPitch;

    void Tick(double next)
    {
        tick++; T = next; if (stickX != 0 || stickY != 0) { double m = Math.Sqrt(stickX * stickX + stickY * stickY), k = m <= A.StickDead ? 0 : Math.Pow(Num.Clamp01((m - A.StickDead) / (A.StickOuter - A.StickDead)), A.StickCurve) / Math.Max(m, 1e-9); var (rh, rv) = Ads > 0 ? A.SightRatio(Math.Max(1.001, Cur.Zoom)) : (1, 1); Turn((A.InvertX ? -1 : 1) * stickX * k * A.StickYaw * Num.Lerp(1, rh, Ads) * Dt, (A.InvertY ? -1 : 1) * stickY * k * A.StickPitch * Num.Lerp(1, rv, Ads) * Dt, T); }
        if (Cur.Zoom > 1) Ads = Num.Clamp01(Ads + (ads ? Dt : -Dt) / (arm?.Ads ?? 0.2)); else Ads = 0;
        if (arm != null) { if (trigger && arm.Auto && Shooting && T >= nextShot) Shots(T); double y = kick.Yaw, p = kick.Pitch; kick.Settle(recoil!, T, Dt); Yaw += kick.Yaw - y; Pitch = Math.Clamp(Pitch + kick.Pitch - p, -89, 89); }
        switch (Phase)
        {
            case AudioPhase.Lead: if (T >= T0 - 1e-9) { Phase = AudioPhase.Listen; PhaseAt = T; Begin(); } break;
            case AudioPhase.Listen: Live(); break;
            case AudioPhase.Reveal: if (T - PhaseAt >= revealFor) { Phase = AudioPhase.Gap; PhaseAt = T; } break;
            case AudioPhase.Gap: if (T - PhaseAt >= 0.35) { if (Done >= Want || Index + 1 >= Want + 12) { Phase = AudioPhase.Done; break; } Adapt(); Next(); } break;
        }
        OnTick?.Invoke(this);
    }
    void Begin()
    {
        sYaw = Yaw; sPitch = Pitch; var a = Cur.Asks[0]; var at = a.K == AskKind.Track ? Cur.Emits.First(e => e.Main).Path.At(0) + Vec3.Up * .9 : (a.Lo + a.Hi) * .5; var d = at - Cur.Eye; az0 = Ang.Wrap(Ang.YawOf(d) - Yaw); el0 = Ang.PitchOf(d); m0 = d.Length;
    }
    int every; void Live()
    {
        double t = Tr; if (++every % 10 == 0) trail.Add((t, Yaw, Pitch)); if (AskAt < Cur.Asks.Count)
        {
            var a = Cur.Asks[AskAt]; if (a.K == AskKind.Track && t >= a.Open) Track(a, t); if (Cur.Pop is { } p) { if (double.IsNaN(popPre) && t >= p.At - 1e-9) { popPre = Ang.Between(Dir, p.Pos(p.At + p.Settle) - Cur.Eye); if (Cur.Marks.Count > 0 && p.Entrance >= 0) { double b = 1e9; for (int i = 0; i < Cur.Marks.Count; i++) { double q = Ang.Between(Dir, Cur.Marks[i].At - Cur.Eye); if (q < b) { b = q; nearMark = i; } } } } }
            if (Cur.Pop is { } see && a.K == AskKind.Shoot && t >= see.At - 1e-9 && double.IsNaN(popAcq)) Watch(see, t);
            double open = Math.Max(a.Open, askOpen0); if (t >= open + a.Window) { if (a.K == AskKind.Track) { Givens.Add(new() { A = a, T = T, Yaw = Yaw, Pitch = Pitch }); AskAt++; } else if (a.K == AskKind.Shoot) { Givens.Add(new() { A = a, T = T, Yaw = Yaw, Pitch = Pitch, Out = double.IsNaN(popHit) }); AskAt++; } else Answer(new() { A = a, T = T, Yaw = Yaw, Pitch = Pitch, Out = true }); }
        }
        if (AskAt >= Cur.Asks.Count && Phase == AudioPhase.Listen) { Finish(T); Phase = Reveal ? AudioPhase.Reveal : AudioPhase.Gap; PhaseAt = T; revealFor = Cur.Asks[0].K == AskKind.React ? .7 : Cur.Asks[0].K == AskKind.Track ? 4 : 3.2; }
    }
    /// <summary>After a target shows: when the view first moves for it, and when the crosshair first lies on it. The first only means something when the view was at rest and not on the target yet.</summary>
    void Watch(Pop p, double t)
    {
        if (seenAt != Index) { seenAt = Index; seenYaw = Yaw; seenPitch = Pitch; double was = trail.Count > 5 ? Math.Abs(Ang.Wrap(Yaw - trail[^5].Yaw)) + Math.Abs(Pitch - trail[^5].Pitch) : 0; still = was < 1; if (On()) { popAcq = 0; still = false; return; } }
        if (still && double.IsNaN(popVis) && Math.Abs(Ang.Wrap(Yaw - seenYaw)) + Math.Abs(Pitch - seenPitch) > .5) popVis = t - p.At; if (On()) popAcq = t - p.At;
        bool On() => Ray.Capsule(Cur.Eye, Dir, p.Pos(t), p.Half, p.R) is var d && double.IsFinite(d) && d > 0;
    }
    int seenAt = -1; double askOpen0 => AskAt == 0 || Givens.Count == 0 ? 0 : Givens[^1].T - T0;

    void Fire(double t)
    {
        if (Phase == AudioPhase.Reveal) { if (t - PhaseAt > .35) revealFor = Math.Min(revealFor, t - PhaseAt); return; }
        Fx.Add(new(FxKind.Shot, t, -1, Vec3.Zero)); var first = Cur.Asks.Count > 0 ? Cur.Asks[0] : null; if (first?.K == AskKind.React) { React(t, 0); return; } if (Phase != AudioPhase.Listen || Ask is not { } a) return; if (a.K == AskKind.Shoot) { Pop(t); return; } if (a.K != AskKind.Aim) return; if (t < T0 + a.Open) { Fx.Add(new(FxKind.Blocked, t, -1, Vec3.Zero)); return; }
        Answer(new() { A = a, T = t, Yaw = Yaw, Pitch = Pitch });
    }
    void Pop(double t)
    {
        var p = Cur.Pop!; double q = t - T0; if (q < p.At) { early++; return; } popShots++; if (mustAim && Ads < .98) { Fx.Add(new(FxKind.Blocked, t, -1, Vec3.Zero)); return; } var c = p.Pos(q); double d = Ray.Capsule(Cur.Eye, Dir, c, p.Half, p.R); if (double.IsFinite(d) && d > 0 && Cur.Env.Sees(Cur.Eye, Cur.Eye + Dir * d)) { popHit = q - p.At; sight = Ads > .5; if (double.IsNaN(popAcq)) popAcq = popHit; Fx.Add(new(FxKind.Hit, t, 0, c)); Givens.Add(new() { A = Cur.Asks[AskAt], T = t, Yaw = Yaw, Pitch = Pitch, Ok = true }); AskAt++; }
    }
    void React(double t, int button)
    {
        var a = Cur.Asks[0]; if (Phase == AudioPhase.Lead) { Givens.Add(new() { A = a, T = t, Pick = -2, Yaw = Yaw, Pitch = Pitch }); AskAt = 1; Fx.Add(new(FxKind.WrongHit, t, -1, Vec3.Zero)); Begin(); Phase = AudioPhase.Listen; PhaseAt = t; T0 = t; Cut = true; return; } if (Phase != AudioPhase.Listen || AskAt > 0) return; double open = a.Open; if (t - T0 < open) { Givens.Add(new() { A = a, T = t, Pick = -2, Yaw = Yaw, Pitch = Pitch }); AskAt = 1; Cut = true; return; } Answer(new() { A = a, T = t, Pick = button, Yaw = Yaw, Pitch = Pitch });
    }
    /// <summary>Set when a round ended before its sound was due, so the sound must not play.</summary>
    public bool Cut;
    void Answer(Given g) { Givens.Add(g); AskAt++; Fx.Add(new(FxKind.Cue, g.T, AskAt, Vec3.Zero)); }

    void Track(Ask a, double t)
    {
        var main = Cur.Emits[a.Emit]; Vec3 At(Emit e, double q) => e.Path.At(q) + (e.Person ? Vec3.Up * .9 : Vec3.Zero); var to = At(main, t) - Cur.Eye; double err = Aim(to, main.Person); trErr.Add((float)err); trYaw.Add((float)Yaw); trAz.Add((float)Ang.YawOf(to)); if (double.IsNaN(lockT) && err <= Cur.Tol) lockT = t - a.Open; bool quiet = main.Quiet.Any(q => t >= q.A && t < q.B); if (t - a.Open < 1.5) return;
        if (quiet) { hushT += Dt; if (err <= Cur.Tol) hushOn += Dt; } else { hearT += Dt; errSum += err * Dt; if (err <= Cur.Tol) onT += Dt; if (People > 1) { int on = err <= Cur.Tol ? -1 : -2; double least = err; foreach (var o in Cur.Emits) if (o != main && !o.Back && t >= o.From && Aim(At(o, t) - Cur.Eye, o.Person) is var x && x < least && x < Cur.Tol) { least = x; on = o.I; } if (on >= 0) wrongT += Dt; if (on < 0 || on != other) { otherT = 0; if (on != -2) other = on; } else if (otherT < .3 && (otherT += Dt) >= .3) swaps++; } }
    }
    int People => Cur.Emits.Count(e => !e.Back);
    double Follow(double on, double mean, double wr) { double cl = Num.Clamp01(1 - mean / 60); return People > 1 ? .6 * on + .25 * cl + .15 * Num.Clamp01(1 - wr * 2) * Math.Min(1, on * 3) : .7 * on + .3 * cl; }
    /// <summary>While a sound is being followed: what the round would be worth if it ended now, from 0 to 1, and how much of it has gone by.</summary>
    public (double Score, double Part)? TrackNow => voided == null && Phase == AudioPhase.Listen && Cur.Asks.Count == 1 && Ask is { K: AskKind.Track } a && Tr > a.Open ? (hearT > 0 ? Follow(onT / hearT, errSum / hearT, wrongT / hearT) : 0, Num.Clamp01((Tr - a.Open) / a.Window)) : null;
    /// <summary>Angle to a person, counting any part of the body between feet and head as on target.</summary>
    double Aim(Vec3 to, bool person) => person ? Near(Yaw, Pitch, to - Vec3.Up * .9, to + Vec3.Up * .8).Err : Ang.Between(Dir, to);
    /// <summary>Smallest angle from the view to an upright line given relative to the eye, and its parts to the right and up. A single point is a line with no height.</summary>
    public static (double Err, double H, double V) Near(double yaw, double pitch, Vec3 lo, Vec3 hi)
    {
        var d = Ang.Dir(yaw, pitch); double best = 1e9; Vec3 at = lo; int n = (hi - lo).Length < 1e-6 ? 0 : 24; for (int i = 0; i <= n; i++) { var p = n == 0 ? lo : Vec3.Lerp(lo, hi, i / (double)n); double e = Ang.Between(d, p); if (e < best) { best = e; at = p; } }
        // Signed error of the answer: positive when the player aimed too far right, or too high. Straight above or below, left and right stop meaning anything, so only height is given.
        double el = Ang.PitchOf(at), h = Ang.Wrap(yaw - Ang.YawOf(at)), v = pitch - el; if (Math.Abs(el) > 75) h = double.NaN; return (best, h, v);
    }

    void Finish(double t)
    {
        var r = new Round { I = Index, Tag = Cur.Tag, D = Math.Round(Cur.D, 4), At = Math.Round(T0, 4), Dur = Math.Round(t - T0, 3), W = usedW, Late = WorstLate }; if (voided != null) { r.Valid = false; r.Why = voided; Voids++; } var main = Cur.Emits.FirstOrDefault(e => e.Main) ?? Cur.Emits.FirstOrDefault();
        Obs O(string k) { var o = new Obs { I = Index, K = k, Az = R1(az0), El = R1(el0), M = R2(m0), D = Math.Round(Cur.D, 3), Zone = Cur.Zone, Tag = Cur.Tag, Bal = Cur.Balanced || !S.Adaptive, Noise = R1(Cur.Noise), Snd = main == null ? "" : main.Person ? "step" : main.Sound, Mv = main?.Move ?? "", Sf = main?.Surface ?? "", Way = Cur.Info.GetValueOrDefault("way", "") }; r.Obs.Add(o); return o; }
        if (Givens.Count > 0 && voided == null) { double full = S.Scene?.Full ?? Rule?.Full ?? (S.Adaptive ? Num.Lerp(7, 3, Cur.D) : 5), none = S.Scene?.None ?? Rule?.None ?? (S.Adaptive ? Num.Lerp(70, 45, Cur.D) : 60), share = S.Scene?.SpeedShare ?? Rule?.Speed ?? .15; double Good(double e) => Num.Clamp01((none - e) / (none - full)); double score = 0;
            // Where a sound starts is taken from what the output reported, not from the plan.
            double heard = Cur.Hears.FindIndex(h => h.Emit == (main?.I ?? 0) && !h.Ref) is var hi && hi >= 0 ? double.IsNaN(Heard[hi]) ? Cur.Hears[hi].T : Heard[hi] : 0; string id = S.Scene != null ? "scene" : S.Source != null ? S.Source.Scene != null ? "scene" : S.Source.Def?.Scores ?? S.Source.Drill : S.Def?.Scores ?? S.Drill; var each = new List<(string K, double S)>(); int place = 0;
            foreach (var g in Givens)
            {
                var a = g.A; var o = O(a.Key); switch (a.K)
                {
                    case AskKind.Aim: { double from = Math.Max(askSeq(g), heard), rt = Math.Max(0, g.T - T0 - from); if (g.Out) { o.S = 0; o.Got = "none"; each.Add((a.Key, 0)); break; } var (e, h, v) = From(g, a.Lo, a.Hi); g.Err = e; o.Err = R1(e); o.H = double.IsNaN(h) ? null : R1(h); o.Vt = R1(v); o.Rt = R3(rt); o.Move1 = double.IsNaN(moved) ? null : R3(moved); double s = Good(e); if (a.Place >= 0) { var ps = Cur.Asks.Where(x => x.Place >= 0).ToList(); int near = 0; double b = 1e9; foreach (var x in ps) { double q = From(g, x.Lo, x.Hi).Err; if (q < b) { b = q; near = x.Place; } } o.Want = (a.Place + 1).ToString(); o.Got = (near + 1).ToString(); o.Ok = near == a.Place; o.M = R2((a.Lo - Cur.Eye).Length); o.Az = R1(Ang.Wrap(Ang.YawOf(a.Lo - Cur.Eye) - sYaw)); o.El = R1(Ang.PitchOf(a.Lo - Cur.Eye)); s = (o.Ok ? .6 : 0) + .4 * s; place++; } else if (id == "signal") { int near = 0; double b = 1e9; foreach (var em in Cur.Emits) { var p = em.Path.At(Math.Clamp(g.T - T0, em.From, em.Till)); double q = From(g, p, p).Err; if (q < b) { b = q; near = em.I; } } var em2 = Cur.Emits.First(x => x.I == near); o.Want = main!.Name; o.Got = em2.Name; o.Ok = em2.Main && b < 45; g.Pick = near; s = o.Ok ? .6 + .4 * s : 0; } else { o.Ok = e <= (S.Scene ?? S.Source?.Scene)?.Tol switch { { } tol => tol, _ => 15 }; if (id is "blindturn" or "scene") { double sh = share; s = s * (1 - sh) + (e < none ? sh * Num.Clamp01(1 - (rt - .4) / Math.Max(.5, a.Window - .4)) : 0); } } o.S = R3(s); g.S = s; g.Ok = o.Ok; each.Add((a.Key, s)); Overshoot(a, o); if (!Cur.Lock && a.Place < 0) o.Fix = Fixes(); break; }
                    case AskKind.Pick: { double rt = Math.Max(0, g.T - T0 - Math.Max(askSeq(g), heard)); bool ok = !g.Out && g.Pick == a.Right; o.Rt = g.Out ? null : R3(rt); o.Want = a.Options[a.Right]; o.Got = g.Out ? "none" : a.Options[g.Pick]; o.Ok = ok; double s = ok ? 1 : 0; if (!g.Out && a.Cuts.Length > 0) { int off = Math.Abs(g.Pick - a.Right); s = off == 0 ? 1 : off == 1 ? .5 : 0; } if (!g.Out && a.Dial) { int off = Math.Abs(g.Pick - a.Right); off = Math.Min(off, 8 - off); s = off == 0 ? 1 : off == 1 ? .5 : 0; o.H = off == 0 ? 0 : R1(Ang.Wrap((g.Pick - a.Right) * 45)); } if (a.Key == "way" && !g.Out) { bool blocked = a.Right > 0, said = g.Pick > 0; s = (blocked == said ? .35 / .6 : 0) + (ok ? .25 / .6 : 0); } o.S = R3(s); g.S = s; g.Ok = ok; each.Add((a.Key, s)); break; }
                    case AskKind.Metres: { if (g.Out) { o.Got = "none"; each.Add((a.Key, 0)); break; } double rt = Math.Max(0, g.T - T0 - Math.Max(askSeq(g), heard)); double q = Math.Abs(Math.Log(g.Value / a.Truth)), s = Num.Clamp01(1 - q / Math.Log(3)); o.Said = R1(g.Value); o.M = R2(a.Truth); o.Rt = R3(rt); o.Ok = q < Math.Log(1.25); o.S = R3(s); o.Want = Gen.Bands[Gen.Band(a.Truth, Gen.BandCuts)]; o.Got = Gen.Bands[Gen.Band(g.Value, Gen.BandCuts)]; g.S = s; g.Ok = o.Ok; each.Add((a.Key, s)); break; }
                    case AskKind.React: { int right = a.Right; o.Want = right < 0 ? "Wait" : a.Options[right]; o.Got = g.Out ? "Wait" : g.Pick == -2 ? "Too early" : a.Options[g.Pick]; double rt = g.T - T0 - Math.Max(0, heard); bool ok = right < 0 ? g.Out : !g.Out && g.Pick == right; if (ok && right >= 0 && rt < 0.08) { ok = false; o.Got = "Too early"; } if (!g.Out && g.Pick >= 0 && right >= 0) o.Rt = R3(rt); double allow = Cur.Info.GetValueOrDefault("kinds", "1") == "1" ? 0 : .08; double s = !ok ? 0 : right < 0 ? 1 : Num.Clamp01((.7 + allow - rt) / .52); o.Ok = ok; o.S = R3(s); g.S = s; g.Ok = ok; each.Add((a.Key, s)); break; }
                    case AskKind.Track: { double on = hearT > 0 ? onT / hearT : 0, mean = hearT > 0 ? errSum / hearT : 180, wr = hearT > 0 ? wrongT / hearT : 0; o.On = R3(on); o.Mean = R1(mean); o.Quiet = hushT > .2 ? R3(hushOn / hushT) : null; o.Lock = double.IsNaN(lockT) ? null : R3(lockT); o.Turn = Turns(main!) is var tn && double.IsNaN(tn) ? null : R3(tn); o.Lag = Lag() is var lg && double.IsNaN(lg) ? null : R3(lg); if (People > 1) { o.Wrong = R3(wr); o.Swaps = swaps; } o.Lost = R2(hearT - onT); Turned(main!, o); double s = Follow(on, mean, wr); o.Ok = on >= .5; o.S = R3(s); g.S = s; g.Ok = o.Ok; g.Err = mean; each.Add((a.Key, s)); break; }
                    case AskKind.Shoot: { var p = Cur.Pop!; bool hit = !double.IsNaN(popHit); o.Pre = double.IsNaN(popPre) ? null : R1(popPre); o.Hit = hit ? R3(popHit) : null; o.Shots = popShots + early; o.Vis = double.IsNaN(popVis) ? null : R3(popVis); o.Acq = double.IsNaN(popAcq) ? null : R3(popAcq); if (hit) o.Sight = sight; o.Fix = Fixes(Cur.Pop!.At); o.Move1 = double.IsNaN(moved) ? null : R3(moved); double fast = hit ? Num.Clamp01(1 - (popHit - .2) / Math.Max(.4, p.Stay - .2)) : 0, close = double.IsNaN(popPre) ? 0 : Num.Clamp01((30 - popPre) / 27), s; if (p.Entrance >= 0 && Cur.Marks.Count > 0) { o.Want = Cur.Marks[p.Entrance].Name; o.Got = nearMark >= 0 ? Cur.Marks[nearMark].Name : "none"; o.Ok = nearMark == p.Entrance; s = (o.Ok ? .5 : 0) + .2 * close + (hit ? .15 + .15 * fast : 0); } else { o.Ok = hit; s = .4 * close + (hit ? .3 + .15 * fast + (popShots + early == 1 ? .15 : 0) : 0); } o.S = R3(s); g.S = s; g.Ok = o.Ok; each.Add((a.Key, s)); break; }
                }
            }
            double Avg(string k) => each.Where(x => x.K == k).Select(x => x.S).DefaultIfEmpty(0).Average(); double All() => each.Average(x => x.S); bool Has(string k) => each.Any(x => x.K == k); score = id switch { "partition" => Has("distance") ? .8 * Avg("direction") + .2 * Avg("distance") : All(), "whichfloor" => Has("direction") ? .7 * Avg("floor") + .3 * Avg("direction") : All(), "blocked" => .6 * Avg("way") + .4 * (Has("opening") ? Avg("opening") : Avg("source")), _ => All() }; r.Score = Math.Round(score * 100, 2); }
        else if (voided == null) r.Score = 0; Rounds.Add(r); Fx.Add(new(FxKind.Done, t, r.Valid ? r.Score >= 60 ? 1 : 0 : -1, Vec3.Zero));
        double askSeq(Given g) { int i = Givens.IndexOf(g); return Math.Max(g.A.Open, i > 0 ? Givens[i - 1].T - T0 : 0); }
    }
    (double Err, double H, double V) From(Given g, Vec3 lo, Vec3 hi) => Near(g.Yaw, g.Pitch, lo - Cur.Eye, hi - Cur.Eye);
    AudioTune? Rule => S.Source?.Tune ?? S.Tune;
    static double R1(double v) => Math.Round(v, 1); static double R2(double v) => Math.Round(v, 2); static double R3(double v) => Math.Round(v, 3);
    /// <summary>How far past the source the view swung before settling, when it went past at all.</summary>
    void Overshoot(Ask a, Obs o) { double want = Ang.Wrap(Ang.YawOf((a.Lo + a.Hi) * .5 - Cur.Eye) - sYaw); if (Math.Abs(want) < 20 || Math.Abs(o.El) > 70) return; double most = 0, acc = 0, last = sYaw; foreach (var q in trail) { acc += Ang.Wrap(q.Yaw - last); last = q.Yaw; if (Math.Sign(acc) == Math.Sign(want)) most = Math.Max(most, Math.Abs(acc) - Math.Abs(want)); } o.Over = R1(Math.Max(0, most)); }
    /// <summary>How often the view changed direction sideways by more than two degrees before the answer.</summary>
    int Fixes(double till = 1e9) { double top = 0, acc = 0, last = sYaw; int dir = 0, n = 0; foreach (var q in trail) { if (q.T > till) break; acc += Ang.Wrap(q.Yaw - last); last = q.Yaw; if (dir == 0) { if (Math.Abs(acc) > 2) { dir = Math.Sign(acc); top = acc; } } else if ((acc - top) * dir > 0) top = acc; else if (Math.Abs(acc - top) > 2) { n++; dir = -dir; top = acc; } } return n; }
    /// <summary>How evenly the view turned, and what it did when the source changed direction.</summary>
    void Turned(Emit e, Obs o)
    {
        const int s = 10; int n = trYaw.Count / s; if (n < 60) return; var v = new double[n - 1]; for (int i = 1; i < n; i++) v[i - 1] = Ang.Wrap(trYaw[i * s] - trYaw[(i - 1) * s]) / (s * Dt); double sum = 0; int c = 0; for (int i = 75; i < v.Length - 7; i++) { double m = 0; for (int k = -7; k <= 7; k++) m += v[i + k]; m /= 15; sum += (v[i] - m) * (v[i] - m); c++; } if (c > 0) o.Rough = R1(Math.Sqrt(sum / c));
        var re = new List<double>(); var pa = new List<double>(); foreach (var t in e.Turns) { int i = (int)((t - Cur.Asks[0].Open) / Dt); if (i < 750 || i + 750 >= trYaw.Count) continue; double before = Ang.Wrap(trAz[i] - trAz[i - 100]), after = Ang.Wrap(trAz[i + 200] - trAz[i]); if (Math.Abs(before) < .5 || Math.Abs(after) < 1 || Math.Sign(before) == Math.Sign(after)) continue; int d = Math.Sign(after); double most = 0; bool found = false; for (int j = i; j < i + 750; j++) { most = Math.Max(most, Ang.Wrap(trYaw[j] - trAz[i]) * -d); if (!found && j >= i + 40 && Ang.Wrap(trYaw[j] - trYaw[j - 40]) / (40 * Dt) * d > 4) { found = true; re.Add((j - i) * Dt); } } pa.Add(most); }
        if (re.Count > 0) o.React = R3(Num.Median(re)); if (pa.Count > 0) o.Past = R1(Num.Median(pa));
    }
    /// <summary>Median time to be back inside the circle after the source changes direction.</summary>
    double Turns(Emit e) { var l = new List<double>(); foreach (var t in e.Turns) { int i = (int)((t - Cur.Asks[0].Open) / Dt); if (i < 750 || i + 600 >= trErr.Count) continue; int j = i + 50; bool left = false; int end = -1; for (; j < Math.Min(trErr.Count, i + 1000); j++) { if (trErr[j] > Cur.Tol * .6) left = true; else if (left) { end = j; break; } } if (left) l.Add(end > 0 ? (end - i) * Dt : 2); } return l.Count == 0 ? double.NaN : Num.Median(l); }
    /// <summary>The delay at which the view best repeats the source's turning, from the match of turning speeds.</summary>
    double Lag() { const int s = 25; int n = trYaw.Count / s; if (n < 60) return double.NaN; var a = new double[n - 1]; var b = new double[n - 1]; for (int i = 1; i < n; i++) { a[i - 1] = Ang.Wrap(trAz[i * s] - trAz[(i - 1) * s]); b[i - 1] = Ang.Wrap(trYaw[i * s] - trYaw[(i - 1) * s]); } double best = .25; double at = double.NaN; for (int k = 0; k <= 24; k++) { double ab = 0, aa = 0, bb = 0; for (int i = 0; i + k < n - 1; i++) { ab += a[i] * b[i + k]; aa += a[i] * a[i]; bb += b[i + k] * b[i + k]; } double c = ab / Math.Sqrt(aa * bb + 1e-12); if (c > best) { best = c; at = k * s * Dt; } } return at; }

    /// <summary>Practice only: a little harder after good rounds and easier after poor ones, and more of what goes wrong.</summary>
    void Adapt()
    {
        if (!S.Adaptive || S.Bench || Rounds.Count == 0) return; var r = Rounds[^1]; if (!r.Valid) return; double s = r.Score / 100; D = Math.Clamp(D + Math.Clamp((s - .68) * .12, -.06, .045), 0, 1); foreach (var o in r.Obs) { if (o.Over > 10) for (int j = 1; j <= 3; j++) { var side = "az" + (o.Az > 0 ? j : 4 + j); Weak[side] = Math.Round(Math.Min(1, Weak.GetValueOrDefault(side) + .12), 4); } string? k = o.K == "floor" ? "fl" + (o.Want == "Above" ? 1 : o.Want == "Below" ? -1 : 0) : o.K is "direction" or "shoot" or "track" ? "az" + Array.IndexOf(Gen.Sectors, Cur.Zone) : null; if (k == null || k == "az-1") continue; double miss = o.K == "floor" ? o.Ok ? 0 : 1 : 1 - o.S; Weak[k] = Math.Round(Weak.TryGetValue(k, out var w) ? w * .65 + miss * .35 : miss * .6, 4); }
    }
    public double Score { get { var v = Rounds.Where(r => r.Valid).ToList(); return v.Count == 0 ? 0 : Math.Round(v.Average(r => r.Score), 2); } }
    public static double[] Snap(AudioSim s, double at) => new[] { at, s.Yaw, s.Pitch, s.Index, (double)s.Phase, s.Rounds.Count * 1e6 + Math.Round(s.Rounds.Sum(r => r.Score), 2) };
}
