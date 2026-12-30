namespace Arcminute.Core;

/// <summary>Turns one opportunity into a score from 0 to 1, then a run into a score out of 1000. Rules are described in docs/SCORING.md.</summary>
public static class Scoring
{
    public const int Version = 1;
    /// <summary>A tracking opportunity is judged over at least this share of its window, so hiding from the target cannot help.</summary>
    public const double MinExposure = 0.3;
    public const double NoShootPenalty = 0.25, WrongPenalty = 0.6, BumpPenalty = 0.8, TrackShotPenalty = 0.7;

    public static void Finish(OppResult r, TaskDef k)
    {
        double s;
        if (r.NoShoot) s = r.NoShootHits + r.Wrong > 0 ? 0 : Math.Pow(k.Miss, r.Shots);
        else if (k.Mode == "track")
        {
            double seen = Math.Max(r.VisibleTime, MinExposure * r.Window), on = Num.Clamp01(r.OnTime / Math.Max(1e-6, seen)); double close = double.IsNaN(r.ErrRadii) ? 0 : Num.Clamp01(1 - (r.ErrRadii - 0.5) / 4.5) * Num.Clamp01(r.VisibleTime / Math.Max(1e-6, seen));
            s = 0.7 * on + 0.3 * close; if (k.HoldFire) s *= Math.Pow(TrackShotPenalty, r.Shots);
        }
        else
        {
            double done = r.Need > 0 ? Math.Min(1, r.Hits / (double)r.Need) : 0;
            double used = r.Success ? Num.Clamp01(r.ClearTime / r.Window) : 1, speed = 1 - k.SpeedShare * used;
            // Sustained fire is judged on the share of shots that land. Deliberate shots lose a fixed factor per wasted shot.
            double care = k.Mode == "burst" ? (r.Shots > 0 ? Num.Clamp01(0.25 + 0.75 * Math.Min(1, r.Hits / (double)Math.Max(1, r.Shots))) : 0) : Math.Pow(k.Miss, r.Misses + r.Early);
            if (k.Mode == "burst") care *= Math.Pow(k.Miss, r.Early);
            s = (r.Success ? 1 : 0.5 * done) * speed * care; if (r.Hits == 0) s = 0;
        }
        if (!r.NoShoot) s *= Math.Pow(NoShootPenalty, r.NoShootHits) * Math.Pow(WrongPenalty, r.Wrong - r.NoShootHits); s *= Math.Pow(BumpPenalty, r.Bumps); r.Score = Num.Clamp01(s);
    }

    public static RunSummary Summarise(IReadOnlyList<OppResult> all, DrillDef d)
    {
        var v = all.Where(r => r.Invalid == null).ToList(); var act = v.Where(r => !r.NoShoot).ToList(); var hold = v.Where(r => r.NoShoot).ToList(); double M(Func<OppResult, double> f) => Num.Median(act.Select(f).Where(double.IsFinite)); double Avg(IEnumerable<double> e) { var a = e.Where(double.IsFinite).ToList(); return a.Count == 0 ? double.NaN : Num.Mean(a); }
        // Protected passes are a gate on the whole score, so refusing to shoot or shooting everything both lose.
        double act_ = act.Count > 0 ? act.Average(r => r.Score) : 0, hold_ = hold.Count > 0 ? hold.Average(r => r.Score) : 1; int shots = act.Sum(r => r.Shots), vis = act.Count(r => r.Shots > 0);
        return new()
        {
            Score = 1000 * (hold.Count == 0 ? act_ : act.Count == 0 ? hold_ : act_ * (0.4 + 0.6 * hold_)), Trials = v.Count, Dropped = all.Count - v.Count, HoldTrials = hold.Count, HoldRate = hold.Count > 0 ? hold.Count(r => r.Success) / (double)hold.Count : double.NaN,
            HitRate = d.Task.Mode == "track" ? double.NaN : act.Count > 0 ? act.Count(r => r.Success) / (double)act.Count : double.NaN, FirstShot = d.Task.Mode == "track" || vis == 0 ? double.NaN : act.Count(r => r.FirstShotHit) / (double)act.Count, Accuracy = d.Task.Mode == "track" || shots == 0 ? double.NaN : act.Sum(r => r.Hits) / (double)Math.Max(shots, act.Sum(r => r.Hits)),
            FirstHit = M(r => r.FirstHit), React = M(r => r.React), EndErr = M(r => r.EndErr), FlickRatio = M(r => r.FlickRatio), InitErr = M(r => Math.Sqrt(r.InitH * r.InitH + r.InitV * r.InitV)), InitV = M(r => r.InitV),
            OnTarget = act.Sum(r => r.VisibleTime) > 0 ? act.Sum(r => r.OnTime) / act.Sum(r => r.VisibleTime) : double.NaN, ErrRadii = Avg(act.Select(r => r.ErrRadii)), ErrDeg = Avg(act.Select(r => r.ErrDeg)), TurnErr = Avg(act.Select(r => r.TurnErrRadii)), Reacquire = Num.Median(act.SelectMany(r => r.Reacquire)), Switch = Num.Median(act.SelectMany(r => r.Switches)),
            Timeouts = act.Count(r => r.TimedOut), Misses = act.Sum(r => r.Misses), Early = v.Sum(r => r.Early), Wrong = v.Sum(r => r.Wrong), NoShootHits = v.Sum(r => r.NoShootHits), Corrections = Avg(act.Select(r => (double)r.Corrections)), Spread = act.Count > 1 ? Num.Sd(act.Select(r => r.Score).ToList()) : double.NaN,
        };
    }
}

public sealed class RunSummary
{
    /// <summary>0 to 1000.</summary>
    public double Score { get; set; } public int Trials { get; set; } public int Dropped { get; set; } public int HoldTrials { get; set; }
    /// <summary>Shares from 0 to 1. FirstShot counts opportunities cleared by the very first shot over all shootable opportunities.</summary>
    public double HoldRate { get; set; } public double HitRate { get; set; } public double FirstShot { get; set; } public double Accuracy { get; set; } public double OnTarget { get; set; }
    /// <summary>Medians in seconds.</summary>
    public double FirstHit { get; set; } public double React { get; set; } public double Reacquire { get; set; } public double Switch { get; set; }
    /// <summary>Degrees, or target radii where named so.</summary>
    public double EndErr { get; set; } public double FlickRatio { get; set; } public double InitErr { get; set; } public double InitV { get; set; } public double ErrRadii { get; set; } public double ErrDeg { get; set; } public double TurnErr { get; set; }
    public int Timeouts { get; set; } public int Misses { get; set; } public int Early { get; set; } public int Wrong { get; set; } public int NoShootHits { get; set; } public double Corrections { get; set; } public double Spread { get; set; }
}
