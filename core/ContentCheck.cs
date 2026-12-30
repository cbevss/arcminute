using System.Collections.Concurrent;
using System.Text;

namespace Arcminute.Core;

/// <summary>Structural and playable checks for drills. Also used to validate editor and imported packs before they load.</summary>
public static class DrillCheck
{
    public const int MaxDrills = 200, MaxWaves = 48, MaxParts = 64, MaxTargets = 16;
    public static List<string> Validate(PackDoc p)
    {
        var e = new List<string>(); if (p.Schema != PackDoc.SchemaId) e.Add($"Unsupported pack format '{p.Schema}'. This version reads {PackDoc.SchemaId}."); if (p.Id.Length is 0 or > 64 || p.Id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))) e.Add("The pack id may only use letters, digits, dots, dashes and underscores."); if (p.Drills.Count is 0 or > MaxDrills) e.Add($"A pack needs 1 to {MaxDrills} drills."); if (p.Name.Length is 0 or > 80) e.Add("The pack needs a name of up to 80 characters."); var ids = new HashSet<string>(); foreach (var d in p.Drills) { if (!ids.Add(d.Id)) e.Add($"Duplicate drill id {d.Id}."); e.AddRange(Validate(d).Select(x => $"{(d.Name.Length > 0 ? d.Name : d.Id)}: {x}")); } return e;
    }
    public static List<string> Validate(DrillDef d)
    {
        var e = new List<string>(); void Need(bool ok, string m) { if (!ok) e.Add(m); } bool Pt(double[]? a, int n = 3) => a != null && a.Length == n && a.All(v => double.IsFinite(v) && Math.Abs(v) <= 400);
        Need(d.Id.Length is > 0 and <= 80, "needs an id"); Need(d.Name.Length is > 0 and <= 60, "needs a name"); foreach (var (t, n) in new[] { (d.Trains, "trains"), (d.Cue, "cue"), (d.Success, "success"), (d.Fail, "fail"), (d.Why, "why") }) Need(t.Length is > 0 and <= 240, $"needs '{n}' text of up to 240 characters"); Need(Skills.All.Contains(d.Skill) || d.Skill is "scope" or "transition", $"unknown skill '{d.Skill}'");
        Need(d.Arena.Count <= MaxParts, "too many arena parts"); Need(d.Waves.Count is > 0 and <= MaxWaves, $"needs 1 to {MaxWaves} waves"); Need(d.Weapons.Count is > 0 and <= 4, "needs 1 to 4 weapons"); Need(d.Task.Count is > 0 and <= 200 && d.Task.Short is > 0 and <= 60, "count must be 1 to 200 and short 1 to 60"); Need(d.Task.Mode is "shoot" or "burst" or "track", $"unknown mode '{d.Task.Mode}'"); Need(d.Task.Order is "any" or "listed" or "prio", $"unknown order '{d.Task.Order}'"); Need(d.Task.Gate == null || Pt(d.Task.Gate, 4), "gate must be [x, y, z, radius]"); Need(d.Rig.K is "stand" or "walk", $"unknown rig '{d.Rig.K}'"); Need(Pt(d.Rig.At) && Pt(d.Rig.Bounds, 4), "rig position or bounds are out of range"); Need(d.Rig.Shoulder == null || Pt(d.Rig.Shoulder), "bad shoulder offset"); Need(d.Rig.Muzzle == null || Pt(d.Rig.Muzzle), "bad muzzle offset");
        void Path(PathDef q, string at) { Need(Paths.Kinds.Contains(q.K), $"{at}: unknown path '{q.K}'"); Need(Pt(q.At), $"{at}: position out of range"); Need(q.To == null || Pt(q.To), $"{at}: end point out of range"); Need(q.Pts == null || q.Pts.Length is > 0 and <= 64 && q.Pts.All(v => Pt(v)), $"{at}: bad points"); Need(q.Speed.Min > 0 && q.Speed.Max <= 200, $"{at}: speed must be 0 to 200"); Need(q.Every.Min >= 0 && q.Every.Max <= 60, $"{at}: bad timing"); Need(q.Vel == null || Pt(q.Vel), $"{at}: bad velocity"); }
        foreach (var w in d.Weapons) { Need(w.Mode is "semi" or "burst" or "auto" or "beam" or "charge", $"unknown weapon mode '{w.Mode}'"); Need(w.Rpm is >= 10 and <= 3000 && w.Pellets is >= 1 and <= 24 && w.Zoom is >= 1 and <= 20 && w.Kick.Length == 2 && w.Speed is >= 0 and <= 2000 && w.Burst is >= 1 and <= 12, $"{w.Name}: a weapon value is out of range"); }
        foreach (var p in d.Arena.Concat(d.Waves.SelectMany(w => w.Props))) { Need(Parts.Kinds.Contains(p.P), $"unknown part '{p.P}'"); Need(Pt(p.At) && Pt(p.S) && p.S.All(v => v > 0), $"{p.P}: size or position out of range"); Need(p.Move == null || p.Move.K is "sway" or "slide" or "open" or "loop" && Pt(p.Move.Axis) && p.Move.Period > 0.05, $"{p.P}: bad movement"); Need(p.Gaps == null || p.Gaps.All(g => g.Length is >= 2 and <= 4), $"{p.P}: bad gaps"); }
        for (int i = 0; i < d.Waves.Count; i++) { var w = d.Waves[i]; string at = $"wave {i + 1}"; Need(w.Window is >= 0.2 and <= 60, $"{at}: window must be 0.2 to 60 seconds"); Need(w.T.Count is > 0 and <= MaxTargets, $"{at}: needs 1 to {MaxTargets} targets"); if (w.Ride != null) Path(w.Ride, at + " ride"); Need(w.Swap == null || w.Swap.Length == 2 && w.Swap[1] >= 0 && w.Swap[1] < d.Weapons.Count, $"{at}: bad weapon change"); Need(w.Shove == null || Pt(w.Shove), $"{at}: bad shove"); foreach (var t in w.T) { Path(t.Path, at); Need(t.S.Length is 1 or 2 && t.S.All(v => v is > 0 and <= 20), $"{at}: bad target size"); Need(t.Hp is >= 1 and <= 200, $"{at}: bad hit count"); } }
        if (e.Count > 0) return e; try { foreach (var l in Enum.GetValues<Level>()) { var s = Scenario.Build(d, l, 1); if (l == Level.Standard && d.Waves.Any(w => w.Mirror) && !Symmetric(s.Arena)) e.Add("uses mirrored waves in an arena that is not the same on both sides"); } } catch (Exception x) when (x is FormatException or ArgumentException or OverflowException or IndexOutOfRangeException) { e.Add(x.Message); } return e;
    }
    public static bool Symmetric(Box[] a) => a.All(b => a.Any(c => (c.C - b.C.MirrorX).Length < 0.02 && (c.Half - b.Half).Length < 0.02 && (Math.Abs(Ang.Wrap(c.Yaw + b.Yaw)) < 0.5 || Math.Abs(Math.Abs(Ang.Wrap(c.Yaw + b.Yaw)) - 180) < 0.5) && Math.Abs(c.Pitch - b.Pitch) < 0.5 && (c.Move == null) == (b.Move == null)));

    /// <summary>
    /// What the drill asks of the player, without names, colours, cues or sizes. Two drills with the same key differ only in tuning.
    /// </summary>
    public static string Signature(DrillDef d)
    {
        var s = new StringBuilder(); string Q(double v, double step) => Math.Round(v / step).ToString(); s.Append(d.Task.Mode).Append('/').Append(d.Task.Order).Append(d.Task.NeedAds ? "/ads" : "").Append(d.Task.HoldFire ? "/hold" : "").Append('|').Append(d.Rig.K).Append(d.Rig.Lean ? "L" : "").Append(d.Rig.Crouch ? "C" : "").Append(d.Rig.Jump ? "J" : "").Append(d.Rig.Shoulder != null ? "3" : "").Append(d.Rig.Muzzle != null ? "m" : "").Append(d.Rig.Ride?.K).Append('|');
        foreach (var w in d.Weapons) s.Append(w.Mode).Append(w.Speed > 0 ? "P" : "").Append(w.Drop > 0 ? "D" : "").Append(w.Splash > 0 ? "S" : "").Append(w.Pellets > 1 ? "x" : "").Append(w.MoveSpread > 0 ? "v" : "").Append(w.Kick[0] > 0 ? "k" : "").Append(w.Mag > 0 ? "g" : "").Append(w.Lag > 0 ? "l" : "").Append(w.Sway > 0 ? "s" : "").Append(w.Breath > 0 ? "b" : "").Append(w.Zero != null ? "z" : "").Append(w.Ads ? "a" + Q(w.Zoom, 1.5) : "").Append(w.Rpm < 90 ? "slow" : "").Append(','); s.Append('|').Append(string.Join(",", d.Arena.Select(a => a.P + (a.Move != null ? "~" : "") + (a.Hazard ? "!" : "")).OrderBy(x => x))).Append('|');
        s.Append(string.Join(";", d.Waves.Select(w => string.Join("+", w.T.Select(t => $"{t.Path.K}{(t.Path.Hop > 0 ? "h" : "")}{(t.Path.Loop ? "o" : "")}{(t.Path.Shift != 1 ? "f" : "")}{t.Role[0]}{t.Shape[0]}{(t.Hp > 1 ? "n" : "")}{t.On?.Split(':')[0]}{(t.Turn != null ? ">" + t.Turn.To[0] : "")}{(t.Parent != null ? "c" : "")}{(t.Band != null ? "r" : "")}{(t.Extra ? "e" : "")}")) + (w.Props.Count > 0 ? "P" + string.Join("", w.Props.Select(p => p.P[0] + (p.Move != null ? "~" : "") + (p.Hazard ? "!" : ""))) : "") + (w.Ride != null ? "R" + w.Ride.K : "") + (w.Shove != null ? "V" : "") + (w.Swap != null ? "W" : "") + (w.Light != 1 ? "I" : "") + (w.Cue != null ? "c" + w.Cue.K[0] : "")).Distinct().OrderBy(x => x))); return s.ToString();
    }
    /// <summary>Space and time features used to tell apart drills whose structure matches.</summary>
    public static double[] Shape(DrillDef d)
    {
        var s = Scenario.Build(d, Level.Standard, 11); double dist = 0, ang = 0, vert = 0, spd = 0, dur = 0; int n = 0; var eye = s.StartPos + Vec3.Up * 1.6; foreach (var o in s.Opps) foreach (var t in o.Targets) { if (t.Parent >= 0) continue; var p = t.Path.At(0.5) - eye; dist += p.Length; ang += Math.Abs(Ang.YawOf(p) - s.StartYaw); vert += Ang.PitchOf(p); spd += t.Path.Velocity(0.4).Length / Math.Max(1, p.Length) * Ang.R2D; dur += o.Window; n++; }
        return new[] { dist / n / 10, ang / n / 12, vert / n / 8, spd / n / 15, dur / n / 2 };
    }
}

public sealed class DrillRunCheck { public string Id = ""; public string Level = ""; public ulong Seed; public double Score, Seconds, Est, Hit, SpamScore, IdleScore, NormalScore = double.NaN; public List<string> Problems = new(); public int Trials; }

public static class ContentCheck
{
    /// <summary>The least a player with ordinary reactions must manage, as a share of the precise bot's score.</summary>
    public const double MinNormal = 0.35, MinNormalAdvanced = 0.12;
    /// <summary>Plays one drill headlessly with a careful bot, a spamming bot and an idle bot, then checks fairness.</summary>
    public static DrillRunCheck Play(DrillDef d, Level l, ulong seed, bool extremes)
    {
        var o = new DrillRunCheck { Id = d.Id, Level = l.ToString(), Seed = seed }; var a = new AimSettings { GainH = 0.03, GainV = 0.03 }; var sc = Scenario.Build(d, l, seed); o.Est = sc.EstimatedSeconds; var never = new Dictionary<int, int>();
        var s = Bot.Run(sc, a, seed, b => { b.Perfect = true; }); var sum = Scoring.Summarise(s.Results, d); o.Score = sum.Score; o.Seconds = s.T; o.Trials = s.Results.Count; o.Hit = d.Task.Mode == "track" ? sum.OnTarget : sum.HitRate;
        if (!s.Finished) o.Problems.Add("run did not finish"); if (s.Results.Count != sc.Opps.Length) o.Problems.Add($"{s.Results.Count} of {sc.Opps.Length} opportunities recorded");
        foreach (var r in s.Results) { var op = sc.Opps[r.Index]; if (r.NoShoot) continue; if (d.Task.Mode == "track" ? r.VisibleTime < 0.25 * Math.Min(r.Window, 4) : double.IsNaN(r.InitH)) o.Problems.Add($"opportunity {r.Index} (wave {r.Wave}{(r.Mirrored ? "m" : "")}): target never clearly visible (round {(r.Success ? "cleared" : "missed")}, seen {r.VisibleTime:0.0} s)"); else if (d.Task.Mode != "track" && !r.Success) o.Problems.Add($"opportunity {r.Index} (wave {r.Wave}{(r.Mirrored ? "m" : "")}): not completed by the precise bot, {r.Hits}/{r.Need} hits, {r.Shots} shots, {r.Blocked} blocked"); else if (d.Task.Mode == "track" && r.OnTime / Math.Max(0.01, r.VisibleTime) < 0.6) o.Problems.Add($"opportunity {r.Index} (wave {r.Wave}): precise bot on target only {r.OnTime / r.VisibleTime:P0}"); if (Math.Abs(r.InitH) > 60 && op.Cue == null) o.Problems.Add($"opportunity {r.Index} (wave {r.Wave}): appears {r.InitH:0} degrees away with no cue"); }
        // Overlap and burial.
        var probe = new Sim(sc, a); foreach (var op in sc.Opps) { for (int i = 0; i < op.Targets.Length; i++) { var t = op.Targets[i]; if (t.Parent >= 0) continue; var p = t.Path.At(Math.Min(0.6, op.Window / 2)); if (p.Y - (t.Shape == Shape.Pill ? t.A + t.B : t.Shape == Shape.Orb ? t.A : t.B) < -0.05 && s.S.Rig.Ride == null) o.Problems.Add($"opportunity {op.Index}: target {i} goes below the floor"); for (int j = 0; j < i; j++) { var u = op.Targets[j]; if (u.Parent >= 0 || t.On != Trigger.Time || u.On != Trigger.Time) continue; double tt = Math.Max(t.At, u.At); if (tt - t.At > t.Stay || tt - u.At > u.Stay || tt > op.Window) continue; if ((t.Path.At(tt - t.At) - u.Path.At(tt - u.At)).Length < (t.Radius + u.Radius) * 0.7) o.Problems.Add($"opportunity {op.Index}: targets {i} and {j} overlap"); } } }
        if (extremes) { var human = Bot.Play(sc, a, seed); var spam = Bot.Play(sc, a, seed, b => b.Spam = true); var idle = Scoring.Summarise(Idle(sc, a).Results, d); o.NormalScore = human.Score; if (l != Level.Advanced && human.Score < MinNormal * sum.Score || human.Score < MinNormalAdvanced * sum.Score) o.Problems.Add($"normal play scores only {human.Score:0} of {sum.Score:0}, so a person could hardly do it"); o.SpamScore = spam.Score; o.IdleScore = idle.Score; if (d.Task.Mode != "track" && spam.Score >= Math.Max(human.Score, 1) * 0.9) o.Problems.Add($"constant fire scores {spam.Score:0} against {human.Score:0} for normal play"); if (idle.Score > 0.45 * Math.Max(1, sum.Score)) o.Problems.Add($"doing nothing scores {idle.Score:0} against {sum.Score:0}"); }
        o.Problems = o.Problems.GroupBy(p => System.Text.RegularExpressions.Regex.Replace(p, "opportunity \\d+", "")).Select(g => g.First() + (g.Count() > 1 ? $" (x{g.Count()})" : "")).ToList(); return o;
    }
    static Sim Idle(Scenario sc, AimSettings a) { var s = new Sim(sc, a); double t = 0; while (!s.Finished && t < 900) { t += 0.05; s.Advance(t); s.Fx.Clear(); } return s; }

    public static int Main(string pack, int seeds, string drill, bool verbose)
    {
        int bad = 0; var drills = new List<DrillDef>(); foreach (var p in Catalogue.Packs) { if (pack != "" && p.Id != pack) continue; foreach (var e in DrillCheck.Validate(p)) { Console.WriteLine($"INVALID {p.Id}: {e}"); bad++; } drills.AddRange(p.Drills.Where(d => drill == "" || d.Id == drill)); }
        var jobs = (from d in drills from l in Enum.GetValues<Level>() from s in Enumerable.Range(1, seeds) select (d, l, s)).ToList(); var res = new ConcurrentBag<DrillRunCheck>(); Parallel.ForEach(jobs, j => { try { res.Add(Play(j.d, j.l, (ulong)j.s * 7919, j.s == 1)); } catch (Exception e) { res.Add(new() { Id = j.d.Id, Level = j.l.ToString(), Seed = (ulong)j.s, Problems = { "crashed: " + e.Message + e.StackTrace?.Split('\n').FirstOrDefault() } }); } });
        foreach (var g in res.GroupBy(r => r.Id).OrderBy(g => g.Key)) { var p = g.Where(r => r.Problems.Count > 0).ToList(); var st = g.Where(r => r.Level == "Standard").ToList(); if (verbose || p.Count > 0) Console.WriteLine($"{(p.Count > 0 ? "FAIL" : "ok  ")} {g.Key,-38} perfect {st.Average(r => r.Score),4:0}  normal {st.Where(r => double.IsFinite(r.NormalScore)).Select(r => r.NormalScore).DefaultIfEmpty(double.NaN).Min(),4:0}  spam {st.Max(r => r.SpamScore),4:0}  idle {st.Max(r => r.IdleScore),4:0}  {st.Average(r => r.Seconds),4:0}s est {st.Average(r => r.Est),4:0}s"); foreach (var r in p.OrderBy(r => r.Level).Take(verbose ? 9 : 3)) foreach (var x in r.Problems.Take(4)) Console.WriteLine($"       {r.Level}/{r.Seed}: {x}"); bad += p.Count; }
        var dup = Duplicates(drills); foreach (var x in dup) { Console.WriteLine("DUPLICATE " + x); bad++; } Console.WriteLine($"{drills.Count} drills, {jobs.Count} runs, {bad} problems"); return bad == 0 ? 0 : 1;
    }
    public static List<string> Duplicates(List<DrillDef> all)
    {
        var o = new List<string>(); foreach (var g in all.GroupBy(DrillCheck.Signature).Where(g => g.Count() > 1)) { var l = g.ToList(); for (int i = 0; i < l.Count; i++) for (int j = 0; j < i; j++) { var a = DrillCheck.Shape(l[i]); var b = DrillCheck.Shape(l[j]); double dist = Math.Sqrt(a.Zip(b).Sum(z => (z.First - z.Second) * (z.First - z.Second))); if (dist < 0.8) o.Add($"{l[i].Id} and {l[j].Id} share a structure and differ by only {dist:0.00}"); } } return o;
    }
}
