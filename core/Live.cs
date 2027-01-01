namespace Arcminute.Core;

/// <summary>Everything a run can tell the score display. Every exercise uses the same list, so one display fits them all.</summary>
public enum ScoreKind : byte { Points, Correct, Incorrect, Miss, Timeout, Penalty, StreakUp, StreakReset, Multiplier, PersonalBest, Completed }

/// <summary>One scoring event. A is the points, the seconds of a penalty or the multiplier, N the streak.</summary>
public readonly record struct ScoreEvent(ScoreKind K, double T, double A = 0, int N = 0);

/// <summary>
/// The running score of one exercise. Every kind of exercise has its own way of counting, and all of them end on exactly the result that is saved.
/// A run tells it about new rounds only, so nothing is counted twice and nothing is gone through again while playing.
/// </summary>
public abstract class LiveScore
{
    /// <summary>Best comparable score before this run, or NaN when there is none.</summary>
    public double Best = double.NaN; bool passed; double score; public double Score { get => score; protected set => score = value; } /// <summary>The highest score the exercise can give, or NaN when there is no ceiling.</summary>
    public virtual double Max => double.NaN; /// <summary>Number of decimals the same score has on the results page.</summary>
    public virtual int Decimals => 0; public int Right { get; protected set; } public int Wrong { get; protected set; } public int Streak { get; protected set; } public int Top { get; protected set; } public double Times { get; protected set; } = 1;
    /// <summary>True when this exercise multiplies points by a streak.</summary>
    public virtual bool Multiplies => false; public virtual string RightName => "Correct"; public virtual string WrongName => "Incorrect"; public virtual string RateName => "Accuracy"; /// <summary>Share from 0 to 1, or NaN before there is anything to say.</summary>
    public abstract double Rate { get; } public abstract int Done { get; } public abstract int Of { get; } /// <summary>Seconds of play left, or NaN when the exercise has no clock.</summary>
    public virtual double Left => double.NaN; public virtual double Through => Of > 0 ? Num.Clamp01(Done / (double)Of) : 0; public abstract bool Finished { get; } /// <summary>True while part of the shown score can still change because a round is not over.</summary>
    public bool Open { get; protected set; } /// <summary>What happened since the last look. The display empties it.</summary>
    public readonly List<ScoreEvent> Events = new(32);
    protected void Say(ScoreKind k, double t, double a = 0, int n = 0) => Events.Add(new(k, t, a, n));
    protected void Good(double t) { Right++; Streak++; if (Streak > Top) Top = Streak; Say(ScoreKind.Correct, t); Say(ScoreKind.StreakUp, t, 0, Streak); } protected void Bad(double t) { Wrong++; if (Streak > 0) { Streak = 0; Say(ScoreKind.StreakReset, t); } }
    /// <summary>Takes in everything that happened up to now.</summary>
    public void Step() { bool was = over; Count(); if (!passed && !double.IsNaN(Best) && Score > Best + 1e-9 && (!Open || Finished)) { passed = true; Say(ScoreKind.PersonalBest, Now, Score); } if (Finished && !was) { over = true; Say(ScoreKind.Completed, Now, Score); } } bool over; protected abstract void Count(); protected abstract double Now { get; }
}

/// <summary>The running score of a recording, looked at twenty times a second while it is played through once, so a replay can show the score at any moment.</summary>
public sealed class ScoreTrack
{
    public readonly record struct At(double T, double Score, double Rate, int Right, int Wrong, int Streak); readonly List<At> l = new(); double next = double.NegativeInfinity; public LiveScore? Live { get; private set; } public int Count => l.Count;
    public void Look(LiveScore live, double t, bool end = false) { Live = live; if (t < next && !end) return; next = t + .05; live.Step(); live.Events.Clear(); var a = new At(t, live.Score, live.Rate, live.Right, live.Wrong, live.Streak); if (l.Count == 0 || l[^1] with { T = t } != a) l.Add(a); }
    public At Get(double t) { int lo = 0, hi = l.Count - 1; if (hi < 0 || t < l[0].T) return new(t, 0, double.NaN, 0, 0, 0); while (lo < hi) { int m = (lo + hi + 1) / 2; if (l[m].T <= t) lo = m; else hi = m - 1; } return l[lo]; }
}

/// <summary>Aim drills: out of 1000. Each finished round adds its share, and a target that is followed fills its share while it is followed.</summary>
public sealed class AimLive : LiveScore
{
    readonly Sim s; readonly bool track; readonly OppResult now = new(); readonly double[] after; int seen, acts, holds, heldN, shots, hits, misses, wrong, opp = -1; double actSum, holdSum, on, vis;
    public AimLive(Sim sim) { s = sim; track = s.S.Def.Task.Mode == "track"; foreach (var o in s.S.Opps) if (o.NoShoot) holds++; else acts++; heldN = holds; after = new double[s.S.Opps.Length + 1]; for (int i = s.S.Opps.Length - 1; i >= 0; i--) after[i] = after[i + 1] + s.S.Opps[i].Window; }
    public override double Max => 1000; public override int Done => s.Results.Count; public override int Of => s.S.Opps.Length; public override bool Finished => s.Finished; protected override double Now => s.T;
    public override string RightName => track ? "Kept on target" : "Cleared"; public override string WrongName => track ? "Lost" : "Not cleared"; public override string RateName => track ? "On target" : "Shots on target";
    public override double Rate { get { var c = s.Cur; bool live = c != null && seen == s.Results.Count && s.Phase == Phase.Live; if (track) { double v = vis + (live ? c!.VisibleTime : 0); return v > .2 ? Math.Min(1, (on + (live ? c!.OnTime : 0)) / v) : double.NaN; } int n = shots + (live && !c!.NoShoot ? c.Shots : 0), h = hits + (live && !c!.NoShoot ? c.Hits : 0); return n == 0 && h == 0 ? double.NaN : h / (double)Math.Max(n, h); } }
    /// <summary>Only following has a fixed length. Other drills end when their targets are cleared.</summary>
    public override double Left => !track ? double.NaN : s.Finished ? 0 : after[Math.Min(s.Results.Count, after.Length - 1)] - (s.Phase == Phase.Live ? Math.Min(s.T - s.T0, s.O!.Window) : 0);
    public override double Through => !track || after[0] <= 0 ? base.Through : Num.Clamp01(1 - Left / after[0]);
    double Sum(double part, int a, int h) => a == 0 ? h == 0 ? 0 : 1000 * holdSum / h : 1000 * ((actSum + part) / a) * (holds == 0 ? 1 : .4 + .6 * Num.Clamp01((holdSum + heldN) / Math.Max(1, h)));
    protected override void Count()
    {
        for (; seen < s.Results.Count; seen++)
        {
            var r = s.Results[seen]; double was = Sum(0, acts, holds); Fresh(r, r.End); opp = -1; misses = wrong = 0; if (r.NoShoot) heldN--; if (r.Invalid != null) { if (r.NoShoot) holds--; else acts--; Score = Sum(0, acts, holds); continue; }
            if (r.NoShoot) { holdSum += r.Score; if (r.Success) Good(r.End); else Bad(r.End); } else { actSum += r.Score; shots += r.Shots; hits += r.Hits; on += r.OnTime; vis += r.VisibleTime; if (r.Success) Good(r.End); else { if (r.TimedOut) Say(ScoreKind.Timeout, r.End); Bad(r.End); } } Score = Sum(0, acts, holds); double add = Score - was; if (Math.Abs(add) > 1e-9) Say(ScoreKind.Points, r.End, add);
        }
        Open = false; if (s.Cur is not { } c || s.Phase != Phase.Live || s.Finished || c.Invalid != null) return; if (opp != s.Opp) { opp = s.Opp; misses = wrong = 0; } Fresh(c, s.T); if (!track || c.NoShoot) return;
        // The share of a round that is still open is what it would be worth if it ended now, times how much of it has gone by.
        now.Window = c.Window; now.VisibleTime = c.VisibleTime; now.OnTime = c.OnTime; now.ErrRadii = s.ErrNow; now.Shots = c.Shots; now.Wrong = c.Wrong; now.NoShootHits = c.NoShootHits; now.Bumps = c.Bumps; Scoring.Finish(now, s.S.Def.Task); Score = Sum(now.Score * Num.Clamp01((s.T - s.T0) / c.Window), acts, holds); Open = true;
    }
    /// <summary>Misses and wrong targets are told when they happen, not when the round ends.</summary>
    void Fresh(OppResult r, double t) { if (r.Invalid != null) return; if (r.Wrong > wrong) { wrong = r.Wrong; Say(ScoreKind.Incorrect, t); } if (r.Misses > misses) { misses = r.Misses; Say(ScoreKind.Miss, t); } }
}

/// <summary>Audio drills: out of 100. A round counts when it is over, because showing more would give the answer away.</summary>
public sealed class AudioLive : LiveScore
{
    readonly Audio.AudioSim s; readonly bool smooth; int seen; double sum; int n;
    /// <summary>In practice a sound that is followed fills its share while it is followed. In a benchmark that would say whether the aim is right, so the share appears when the round ends.</summary>
    public AudioLive(Audio.AudioSim sim) { s = sim; smooth = !s.S.Bench; }
    public override double Max => 100; public override int Decimals => 1; public override int Done => n; public override int Of => s.Want; public override bool Finished => s.Finished; protected override double Now => s.T; public override double Rate => n == 0 ? double.NaN : Right / (double)n;
    protected override void Count()
    {
        for (; seen < s.Rounds.Count; seen++) { var r = s.Rounds[seen]; if (!r.Valid) continue; double was = sum / s.Want; sum += r.Score; n++; double t = r.At + r.Dur; bool ok = r.Obs.Count > 0, none = r.Obs.Count > 0; foreach (var o in r.Obs) { if (!o.Ok) ok = false; if (o.Got != "none") none = false; } if (ok) Good(t); else { Say(none ? ScoreKind.Timeout : ScoreKind.Incorrect, t); Bad(t); } double add = sum / s.Want - was; if (add > 1e-9) Say(ScoreKind.Points, t, add); }
        Open = false; Score = s.Finished ? s.Score : Math.Round(sum / s.Want, 2); if (smooth && !s.Finished && s.TrackNow is { } q) { Score = Math.Round((sum + 100 * q.Score * q.Part) / s.Want, 2); Open = true; }
    }
}

/// <summary>Questions and decisions: out of 100, each answer fills in its share.</summary>
public sealed class MarkLive : LiveScore
{
    readonly Queue<(double Mark, double T)> wait = new(); readonly int of; int done; double sum, t; public MarkLive(int questions) { of = questions; }
    public void Add(double mark, double at) => wait.Enqueue((Num.Clamp01(mark), at)); public override double Max => 100; public override int Decimals => 1; public override int Done => done; public override int Of => of; public override bool Finished => of > 0 && done >= of; protected override double Now => t; public override double Rate => done == 0 ? double.NaN : Right / (double)done;
    /// <summary>A mark of almost everything is right. Less still gives its share of the points, because some answers are only reasonable.</summary>
    protected override void Count() { while (done < of && wait.TryDequeue(out var q)) { t = q.T; done++; sum += q.Mark; double was = Score; Score = sum / of * 100; if (Score > was) Say(ScoreKind.Points, t, Score - was); if (q.Mark >= .99) Good(t); else { Say(ScoreKind.Incorrect, t); Bad(t); } } }
}

/// <summary>Sixth Sense: points without a ceiling, as the run itself counts them.</summary>
public sealed class SixthLive : LiveScore
{
    readonly Sixth.SixthSim s; int seen; public SixthLive(Sixth.SixthSim sim) { s = sim; } public override bool Multiplies => true; public override int Done => s.Answered; public override int Of => 0; public override double Left => s.Left; public override double Through => 1 - s.Left / s.S.Seconds; public override bool Finished => s.Finished; protected override double Now => s.T; public override double Rate => s.Accuracy;
    protected override void Count() { for (; seen < s.Events.Count; seen++) { var e = s.Events[seen]; if (e.K != ScoreKind.Completed) Events.Add(e); } Score = s.Score; Right = s.Right; Wrong = s.Wrong + s.Misses + s.Late; Streak = s.Streak; Top = s.Best; Times = s.Times; }
}
