namespace Arcminute.Core;

public sealed class Moment { public int Opp { get; set; } public double At { get; set; } public double Lost { get; set; } public string Kind { get; set; } = ""; public string Text { get; set; } = ""; }
public sealed class Advice
{
    public string Kind { get; set; } = ""; public string Title { get; set; } = ""; public string Finding { get; set; } = ""; public string Cue { get; set; } = ""; public string Skill { get; set; } = ""; public string? Drill { get; set; } public string Retest { get; set; } = "";
    public int Sample { get; set; } public int Matching { get; set; } public List<int> Opps { get; set; } = new(); public string? Side { get; set; } public double Severity { get; set; }
}

/// <summary>Local rules that explain what went wrong. Every rule states its sample and stays silent below MinSample.</summary>
public static class Coach
{
    public const int MinSample = 8;
    static bool F(double v) => double.IsFinite(v);

    /// <summary>The three opportunities that cost the most score, with a plain description of each.</summary>
    public static List<Moment> Moments(IReadOnlyList<OppResult> res, DrillDef d, int n = 3)
    {
        var l = new List<Moment>(); double best = res.Where(r => r.Invalid == null && !r.NoShoot).Select(r => r.Score).DefaultIfEmpty(1).Max();
        foreach (var r in res.Where(r => r.Invalid == null)) { double lost = best - r.Score; if (lost < 0.1 && (r.Success || r.NoShoot && r.Score > 0.9)) continue; var (k, t) = Explain(r, d); l.Add(new() { Opp = r.Index, At = r.Start, Lost = lost, Kind = k, Text = t }); } return l.OrderByDescending(m => m.Lost).ThenBy(m => m.Opp).Take(n).OrderBy(m => m.At).ToList();
    }
    public static (string Kind, string Text) Explain(OppResult r, DrillDef d)
    {
        string Side(double h) => h > 0 ? "right" : "left"; double init = Math.Sqrt(r.InitH * r.InitH + r.InitV * r.InitV);
        if (r.NoShoot) return r.NoShootHits > 0 ? ("falsefire", "You hit a protected shape.") : ("falsefire", "You fired when there was nothing to shoot."); if (r.NoShootHits > 0) return ("falsefire", "You hit a protected shape before the real target."); if (r.Bumps > 0) return ("dodge", "You touched a moving gate.");
        if (r.Wrong > 0) return ("order", "You shot a target out of order."); if (r.Early > 0) return ("early", "You fired before the target appeared.");
        if (d.Task.Mode == "track") { if (r.Reacquire.Count > 0 && Num.Median(r.Reacquire) > 0.35) return ("reacquire", $"It took you {Num.Median(r.Reacquire) * 1000:0} ms to get back on target after cover."); if (F(r.TurnErrRadii) && r.TurnErrRadii > 1.4 * r.ErrRadii) return ("reversal", "You drifted off target after it changed direction."); return ("track", $"You were on target for {r.OnTime / Math.Max(0.01, r.VisibleTime):P0} of the time it was visible."); }
        if (F(r.FlickRatio) && r.FlickRatio > 1.12) return ("overshoot", $"Your first movement went {(r.FlickRatio - 1) * 100:0}% too far to the {Side(r.InitH)}."); if (F(r.FlickRatio) && r.FlickRatio < 0.05 && r.Corrections > 0) return ("undershoot", "Your first movement did not go towards the target."); if (F(r.FlickRatio) && r.FlickRatio < 0.82 && r.Corrections > 0) return ("undershoot", $"Your first movement stopped {(1 - r.FlickRatio) * 100:0}% short.");
        if (F(r.InitV) && Math.Abs(r.InitV) > 3 && Math.Abs(r.InitV) > Math.Abs(r.InitH)) return ("placement", $"Your crosshair started {Math.Abs(r.InitV):0.0}° too {(r.InitV > 0 ? "low" : "high")}."); if (r.Blocked > 0) return ("cover", "Your shot hit cover."); if (r.TimedOut && r.Shots == 0) return ("slow", "The target left before you fired."); if (r.Misses > 0) return ("miss", $"You missed {r.Misses} time{(r.Misses == 1 ? "" : "s")} before the hit{(r.Success ? "" : " never came")}."); if (F(r.React) && r.React > 0.32) return ("slow", $"You started moving after {r.React * 1000:0} ms."); return init > 8 ? ("placement", $"The target appeared {init:0}° from your crosshair.") : ("slow", "The hit came late in the window.");
    }

    /// <summary>Patterns across many opportunities, strongest first.</summary>
    public static List<Advice> Diagnose(IReadOnlyList<OppResult> all, DrillDef d)
    {
        var o = new List<Advice>(); var v = all.Where(r => r.Invalid == null).ToList(); var act = v.Where(r => !r.NoShoot).ToList(); bool track = d.Task.Mode == "track";
        void Rule(string kind, List<OppResult> sample, Func<OppResult, bool> hit, double share, Func<int, int, string> text, string title, string cue, string skill, string retest)
        { if (sample.Count < MinSample) return; var m = sample.Where(hit).ToList(); double q = m.Count / (double)sample.Count; if (q < share) return; o.Add(new() { Kind = kind, Title = title, Finding = text(m.Count, sample.Count), Cue = cue, Skill = skill, Retest = retest, Sample = sample.Count, Matching = m.Count, Opps = m.Select(r => r.Index).ToList(), Severity = q / share }); }
        if (!track)
        {
            var fl = act.Where(r => F(r.FlickRatio)).ToList(); Rule("overshoot", fl, r => r.FlickRatio > 1.1, 0.4, (a, b) => $"You moved past the target on {a} of {b} first movements.", "Overshooting", "Aim to stop at the near edge, then finish with a small correction.", "flick", "Overshoot on fewer than 1 in 4 first movements."); Rule("undershoot", fl, r => r.FlickRatio < 0.82, 0.45, (a, b) => $"You stopped short on {a} of {b} first movements.", "Stopping short", "Trust one full movement instead of two small ones.", "flick", "Stop short on fewer than 1 in 4 first movements.");
            var pl = act.Where(r => F(r.InitV)).ToList(); Rule("low", pl, r => r.InitV > 2.5, 0.5, (a, b) => $"Your crosshair was too low before the target appeared {a} of {b} times.", "Starting too low", "Rest your crosshair where the target will be, before it appears.", "precision", "Start within 2.5° of the height on 3 of 4 targets."); Rule("early", v, r => r.Early > 0, 0.2, (a, b) => $"You fired before the target appeared in {a} of {b} opportunities.", "Firing early", "Take your finger off the button until you see the shape.", "discipline", "No more than 1 early shot in 10."); Rule("slowstart", act.Where(r => F(r.React)).ToList(), r => r.React > 0.3, 0.5, (a, b) => $"You needed more than 300 ms to start moving {a} of {b} times.", "Slow to choose", "Decide where you will look next before the target appears.", "switching", "Start moving within 300 ms on 3 of 4 targets."); Rule("rushed", act.Where(r => r.Fired).ToList(), r => !r.FirstShotHit && F(r.FirstHit) && r.FirstHit < 0.45 * r.Window && r.Misses >= 1, 0.35, (a, b) => $"You missed the first shot but had time left on {a} of {b} targets.", "Shooting too soon", "Wait for the crosshair to stop, then press.", "precision", "Hit with the first shot on 2 of 3 targets."); Rule("falsefire", v.Where(r => r.NoShoot).ToList(), r => r.Shots > 0, 0.25, (a, b) => $"You fired on {a} of {b} protected passes.", "Hitting protected shapes", "Name the shape first, then fire.", "discipline", "Hold fire on 9 of 10 protected passes.");
        }
        else
        {
            var turns = act.Where(r => F(r.TurnErrRadii)).ToList(); int n = turns.Count; if (n >= 4 && turns.Average(r => r.TurnErrRadii) > 1.35 * turns.Average(r => r.ErrRadii)) o.Add(new() { Kind = "reversal", Title = "Losing targets on reversals", Finding = $"Your aim error was {turns.Average(r => r.TurnErrRadii) / turns.Average(r => r.ErrRadii):0.0} times higher just after a direction change, across {n} passes.", Cue = "Stop your hand when it turns, then follow.", Skill = "tracking", Retest = "Keep the error after a reversal within 1.3 times your average.", Sample = n, Matching = n, Opps = turns.Select(r => r.Index).ToList(), Severity = 1.2 }); var re = act.SelectMany(r => r.Reacquire).ToList(); if (re.Count >= MinSample && Num.Median(re) > 0.3) o.Add(new() { Kind = "reacquire", Title = "Slow after cover", Finding = $"Getting back on target after cover took {Num.Median(re) * 1000:0} ms at the median, over {re.Count} exits.", Cue = "Keep moving at the target's speed while it is hidden.", Skill = "tracking", Retest = "Reach a median below 250 ms.", Sample = re.Count, Matching = re.Count(x => x > 0.3), Opps = act.Where(r => r.Reacquire.Count > 0).Select(r => r.Index).ToList(), Severity = 1.1 });
        }
        var L = act.Where(r => r.SideX < -1.5).ToList(); var R = act.Where(r => r.SideX > 1.5).ToList();
        if (L.Count >= MinSample / 2 && R.Count >= MinSample / 2 && L.Count + R.Count >= MinSample * 1.5) { double a = L.Average(r => r.Score), b = R.Average(r => r.Score); if (Math.Abs(a - b) > 0.12 && Math.Abs(a - b) > 0.8 * Math.Sqrt(Var(L) / L.Count + Var(R) / R.Count) * 2) { bool left = a < b; o.Add(new() { Kind = "side", Side = left ? "left" : "right", Title = $"Weaker to the {(left ? "left" : "right")}", Finding = $"You averaged {Math.Min(a, b) * 100:0} points on {(left ? L.Count : R.Count)} targets to the {(left ? "left" : "right")} and {Math.Max(a, b) * 100:0} on {(left ? R.Count : L.Count)} to the {(left ? "right" : "left")}.", Cue = "Set your arm so the weak side has more room on the pad.", Skill = d.Skill, Drill = d.Id, Retest = "Bring both sides within 8 points.", Sample = L.Count + R.Count, Matching = left ? L.Count : R.Count, Opps = (left ? L : R).Select(r => r.Index).ToList(), Severity = 1 + Math.Abs(a - b) }); } }
        return o.OrderByDescending(a => a.Severity).ToList();
        static double Var(List<OppResult> l) { double s = Num.Sd(l.Select(r => r.Score).ToList()); return double.IsFinite(s) ? s * s : 0; }
    }
    /// <summary>A copy of a drill that shows one side about three times as often, keeping the other side as a comparison.</summary>
    public static DrillDef SideDrill(DrillDef d, string side)
    {
        var c = Json.Clone(d); c.Id = d.Id + ".side_" + side; c.Name = d.Name + ", " + side + " side"; var eye = Vec3.Of(d.Rig.At) + Vec3.Up * d.Rig.Eye; var l = new List<WaveDef>();
        foreach (var w in d.Waves) { double x = w.T.Count > 0 ? (w.T[0].Path.To ?? w.T[0].Path.At)[0] - eye.X : 0; if (Math.Abs(x) < 0.05) { l.Add(w); continue; } bool isSide = side == "left" ? x < 0 : x > 0; if (w.Mirror) { var a = Json.Clone(w); a.Mirror = false; var b = MirrorWave(a); a.W = isSide ? 3 : 1; b.W = isSide ? 1 : 3; l.Add(a); l.Add(b); } else { var a = Json.Clone(w); a.W = isSide ? 3 : 1; l.Add(a); } } c.Waves = l; c.Task.Count = Math.Max(16, d.Task.Count); return c;
    }
    public static WaveDef MirrorWave(WaveDef w)
    {
        var c = Json.Clone(w); static void P(PathDef p) { p.At[0] = -p.At[0]; if (p.To != null) p.To[0] = -p.To[0]; if (p.Pts != null) foreach (var q in p.Pts) q[0] = -q[0]; if (p.Vel != null) p.Vel[0] = -p.Vel[0]; if (p.Axis != null) p.Axis[0] = -p.Axis[0]; }
        foreach (var t in c.T) { P(t.Path); t.Spin = -t.Spin; } if (c.Ride != null) P(c.Ride); if (c.Shove != null) c.Shove[1] = -c.Shove[1]; foreach (var p in c.Props) { p.At[0] = -p.At[0]; p.Yaw = -p.Yaw; if (p.Gaps != null) foreach (var g in p.Gaps) g[0] = -g[0]; if (p.Move != null) p.Move.Axis[0] = -p.Move.Axis[0]; } if (c.Cue?.Text is { } s) c.Cue.Text = s.Contains("eft") ? s.Replace("Left", "Right").Replace("left", "right") : s.Replace("Right", "Left").Replace("right", "left"); return c;
    }
}
