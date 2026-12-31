using System.Collections.Concurrent;
using Arcminute.Core.Audio;

namespace Arcminute.Core.Maps;

/// <summary>Developer commands for the exercises inside environments: find what fits, build the packs, play them.</summary>
public static class DrillTool
{
    public static string PackName(string env) => "map." + env;
    /// <summary>Which kinds of exercise work from each named place.</summary>
    public static int Probe(string env)
    {
        var d = EnvLibrary.Find(env)!; Extra(env); var rows = DrillMaker.Kinds.SelectMany(k => d.Stands.SelectMany(s => new[] { -50, 0, 50 }.Select(t => (K: k, S: s, T: t)))).AsParallel().AsOrdered().Select(x => { try { var q = DrillMaker.Make(env, new() { Id = "p", Name = "p", Kind = x.K.Id, At = new[] { x.S.At[0], x.S.At[1], x.S.At[2], x.S.Yaw + x.T } }); return (x.K, x.S, x.T, N: q.Waves.Count, L: q.Waves.Select(w => w.Tag).Distinct().Count()); } catch (FormatException) { return (x.K, x.S, x.T, N: 0, L: 0); } }).ToList();
        foreach (var g in rows.GroupBy(r => r.K.Id)) Console.WriteLine($"{g.Key,-9} " + string.Join("  ", g.Where(r => r.N > 0).OrderByDescending(r => r.L).Take(8).Select(r => $"{r.S.Id}{(r.T == 0 ? "" : r.T > 0 ? "+" : "-")}:{r.N}/{r.L}"))); return 0;
    }
    /// <summary>Good places for windows and stairs, which the named places seldom face.</summary>
    static void Extra(string env)
    {
        var e = EnvInst.Get(env); var n = Nav.Of(env); var r = new Rng(5); var at = Enumerable.Range(0, 150).Select(_ => n.P[r.Int(n.P.Count)]).ToList(); foreach (var kind in new[] { "window", "stairs", "vertical" }) { var o = at.AsParallel().SelectMany(p => { var l = new List<(int N, int L, double[] At)>(); foreach (int y in new[] { 0, 90, 180, 270 }) try { var q = DrillMaker.Make(env, new() { Id = "p", Name = "p", Kind = kind, At = new[] { Math.Round(p.X, 1), p.Y, Math.Round(p.Z, 1), y } }); l.Add((q.Waves.Count, q.Waves.Select(w => w.Tag).Distinct().Count(), new[] { Math.Round(p.X, 1), Math.Round(p.Y, 2), Math.Round(p.Z, 1), y })); } catch (FormatException) { } return l; }).OrderByDescending(x => x.L * 2 + x.N).Take(5).ToList(); Console.WriteLine($"{kind,-9} " + string.Join("  ", o.Select(x => $"[{string.Join(",", x.At)}]:{x.N}/{x.L}"))); }
    }
    /// <summary>
    /// Finds a place for every exercise in a plan file that has none yet: many places and directions are tried, the richest ones are played by the
    /// scripted player, and the first that passes at every level is kept. Places already used on the same map count against a candidate.
    /// </summary>
    public static int Pick(string dir, string only)
    {
        int bad = 0; foreach (var f in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var doc = Json.Parse<WishDoc>(File.ReadAllText(f)); if (only != "" && doc.Env != only) continue; var env = doc.Env; var d = EnvLibrary.Find(env)!; var nav = Nav.Of(env); var used = doc.Aim.Where(q => q.At.Any(v => v != 0)).Select(q => (Vec3.Of(q.At[..3]), q.At[3])).ToList(); bool changed = false;
            foreach (var w in doc.Aim.Where(q => q.At.All(v => v == 0)))
            {
                var r = new Rng(Rng.Hash(env + w.Id, 3)); var places = d.Stands.Select(s => Vec3.Of(s.At)).ToList(); for (int i = 0, k = 0; i < 70 && k < 4000; k++) { int n = r.Int(nav.P.Count); if (!nav.Walked(n)) continue; i++; var p = nav.P[n]; if (places.All(q => (q - p).Length > 2)) places.Add(new(Math.Round(p.X, 1), Math.Round(p.Y, 3), Math.Round(p.Z, 1))); }
                var found = places.SelectMany(p => Enumerable.Range(0, 8).Select(k => (P: p, Yaw: k * 45.0))).AsParallel().Select(c => { var q = Json.Clone(w); q.At = new[] { c.P.X, c.P.Y, c.P.Z, c.Yaw }; q.Id = $"map.{env}.{w.Id}"; try { var drill = DrillMaker.Make(env, q); int names = drill!.Waves.SelectMany(x => (x.Tag ?? "").Split(" and ")).Distinct().Count(); double score = Math.Min(names, 6) * 2 + Math.Min(drill.Waves.Count, 9); foreach (var (p, y) in used) { double m = (p - c.P).Length; if (m < 7) score -= (7 - m) * (Math.Abs(Ang.Wrap(y - c.Yaw)) < 100 ? 1.1 : .5); } return (Q: q, D: (DrillDef?)drill, S: score); } catch (FormatException) { return (Q: q, D: null, S: -99.0); } }).Where(x => x.D != null).OrderByDescending(x => x.S).ThenBy(x => string.Join(",", x.Q!.At), StringComparer.Ordinal).Take(24).ToList();
                bool ok = false; string last = "nothing fits"; foreach (var part in found.Chunk(6)) { var tried = part.AsParallel().AsOrdered().Select(x => (x, P: DrillCheck.Validate(new PackDoc { Id = PackName(env), Name = env, Style = "s", Game = doc.Game, Drills = { Dressed(x.D!) } }).Concat(Enum.GetValues<Level>().SelectMany(v => { try { return ContentCheck.Play(x.D!, v, 7919, true).Problems; } catch (Exception e) { return new List<string> { "crashed " + e.Message }; } })).ToList())).ToList(); var good = tried.FirstOrDefault(t => t.P.Count == 0); if (good.x.D is { } best) { w.At = good.x.Q.At; if (best.Room != null) w.Room = best.Room; used.Add((Vec3.Of(w.At[..3]), w.At[3])); Console.WriteLine($"ok   {env,-12} {w.Id,-12} {w.Kind,-9} [{string.Join(", ", w.At)}] {best.Waves.Count} rounds: {best.Trains}"); ok = changed = true; break; } last = tried[0].P[0]; }
                if (!ok) { Console.WriteLine($"FAIL {env,-12} {w.Id,-12} {w.Kind}: {last} ({found.Count} tried)"); bad++; }
            }
            if (changed) File.WriteAllText(f, Json.Write(doc));
        }
        return bad == 0 ? 0 : 1;
    }
    static DrillDef Dressed(DrillDef d) { var q = Json.Clone(d); if (q.Name.Length == 0) q.Name = "Unnamed"; return q; }
    public static int Build(string dir, string outDir, string only, bool write, bool verbose)
    {
        int bad = 0; var packs = new List<PackDoc>(); foreach (var f in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var w = Json.Parse<WishDoc>(File.ReadAllText(f)); if (only != "" && w.Env != only) continue; var pack = new PackDoc { Id = PackName(w.Env), Game = w.Game, Name = EnvLibrary.Find(w.Env)?.Name ?? throw new InvalidDataException(w.Env), Style = "Exercises inside " + EnvLibrary.Find(w.Env)!.Name }; var made = w.Aim.AsParallel().AsOrdered().Select(q => { q.Id = $"map.{w.Env}.{q.Id}"; try { return (Q: q, D: (DrillDef?)DrillMaker.Make(w.Env, q), E: ""); } catch (FormatException e) { return (Q: q, D: null, E: e.Message); } }).ToList(); foreach (var (q, d, e) in made) if (d == null) { Console.WriteLine($"FAIL {q.Id,-34} {q.Kind}: {e}"); bad++; } else pack.Drills.Add(d);
            if (pack.Drills.Count == 0) continue; foreach (var e in DrillCheck.Validate(pack)) { Console.WriteLine($"FAIL {pack.Id}: {e}"); bad++; } packs.Add(pack);
        }
        bad += Play(packs.SelectMany(p => p.Drills).ToList(), verbose, 8); if (write) { Directory.CreateDirectory(outDir); foreach (var p in packs) File.WriteAllText(Path.Combine(outDir, p.Id["map.".Length..] + ".json"), Json.Write(p)); Console.WriteLine($"{packs.Count} packs written"); } return bad == 0 ? 0 : 1;
    }
    public static int Play(List<DrillDef> l, bool verbose, int seeds = 1)
    {
        var bag = new ConcurrentBag<DrillRunCheck>(); var jobs = (from d in l from v in Enum.GetValues<Level>() from s in Enumerable.Range(1, seeds) select (d, v, s)).ToList(); Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount - 2) }, j => { try { bag.Add(ContentCheck.Play(j.d, j.v, (ulong)j.s * 7919, j.s == 1)); } catch (Exception e) { bag.Add(new() { Id = j.d.Id, Level = j.v.ToString(), Problems = { "crashed: " + e.Message + e.StackTrace?.Split('\n').FirstOrDefault() } }); } }); int bad = 0;
        foreach (var d in l) { var g = bag.Where(r => r.Id == d.Id).ToList(); var p = g.Where(r => r.Problems.Count > 0).ToList(); var st = g.First(r => r.Level == "Standard"); if (verbose || p.Count > 0) Console.WriteLine($"{(p.Count > 0 ? "FAIL" : "ok  ")} {d.Id,-34} waves {d.Waves.Count,2}  perfect {st.Score,4:0}  normal {st.NormalScore,4:0}  spam {st.SpamScore,4:0}  idle {st.IdleScore,4:0}  {st.Seconds,4:0}s"); foreach (var r in p.OrderBy(r => r.Level)) foreach (var x in r.Problems.Take(3)) Console.WriteLine($"       {r.Level}: {x}"); bad += p.Count; }
        foreach (var x in ContentCheck.Duplicates(l)) { Console.WriteLine("DUPLICATE " + x); bad++; } Console.WriteLine($"{l.Count} exercises, {jobs.Count} runs, {bad} problems"); return bad;
    }

    /// <summary>Builds and plays every listening and combined exercise with an exact and an ordinary scripted player.</summary>
    public static int Sounds(string only, bool verbose, int seeds)
    {
        int bad = 0; var l = MapSounds.All.Where(d => only == "" || d.Map == only || d.Id == only || d.Kind == only).ToList(); var aim = new AimSettings { GainH = .022 * 1.2, GainV = .022 * 1.2 }; var jobs = (from d in l from v in new[] { "beginner", "advanced", "expert" } from s in Enumerable.Range(1, seeds) select (d, v, s)).ToList(); var bag = new ConcurrentBag<(string Id, string V, double Best, double Bad, double Sec, double Slow, List<string> P)>(); var again = new ConcurrentBag<(string Id, string V, int S, int At, List<string> P)>();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount - 2) }, j =>
        {
            var p = new List<string>(); double best = 0, worst = 0, sec = 0, slow = 0; int at = 0; try
            {
                var spec = AudioSpec.For(j.d.Id, j.v, (ulong)j.s * 6151); var w = new HashSet<string>(); for (int i = 0; i < spec.Trials; i++) { var clock = System.Diagnostics.Stopwatch.StartNew(); var t = Gen.Make(spec, i, spec.D, null); if (i > 0 && clock.Elapsed.TotalMilliseconds > slow) { slow = clock.Elapsed.TotalMilliseconds; at = i; } var e = t.Env; w.Add(t.Tag + t.Zone); if (t.Asks.Count == 0) p.Add($"round {i}: nothing to answer"); if (t.Hears.Count == 0 && j.d.Kind != "ground") p.Add($"round {i}: silent"); foreach (var a in t.Asks) { if (a.K == AskKind.Pick && (a.Right < 0 || a.Right >= a.Options.Length || a.Options.Distinct().Count() != a.Options.Length)) p.Add($"round {i}: bad choices for {a.Key}"); if (!(a.Window > .3)) p.Add($"round {i}: no time to answer {a.Key}"); } if (t.Pop is { } q) { var mid = q.Pos(q.At + q.Settle); if (!e.Sees(t.Eye, mid) || !e.Sees(t.Eye, mid + Vec3.Up * q.Half)) p.Add($"round {i}: the target cannot be seen from {t.Stand}"); if (j.d.Kind is not "exit" && e.Sees(t.Eye, q.Pos(q.At)) && e.Sees(t.Eye, q.Pos(q.At) + Vec3.Up * q.Half)) p.Add($"round {i}: the target does not start behind cover"); } var ac = new Acoustics(e); double loud = -200; foreach (var h in t.Hears.Where(h => h.Emit == t.Emits.First(x => x.Main).I && !h.Ref)) { var (_, _, x, y) = ac.Heard(h.Path?.At(h.T) ?? h.At, t.Eye); loud = Math.Max(loud, Db.Of(h.Gain) - 20 + Math.Max(x, y) - (e.Noise + t.Noise * .6)); } if (loud < -6) p.Add($"round {i}: too quiet to hear, {loud:0} dB against the background ({t.Tag})"); }
                if (spec.Trials > 5 && j.d.Kind != "order" && w.Count < 3) p.Add($"only {w.Count} kinds of round"); if (j.d.Kind is "exit" or "enter" or "trail" or "knock" && j.v == "beginner") { int ways = Enumerable.Range(0, spec.Trials).Select(i => Gen.Make(spec, i, spec.D, null).Tag.Split(',')[0]).Distinct().Count(); if (ways < 2) p.Add("they always come the same way"); } AudioBot.Play(spec, aim, new(1), 100, out var sim); best = sim.Score; sec = sim.T; AudioBot.Play(spec, aim, new(2, 40, .6, .85), 100, out var poor); worst = poor.Score; if (best < 80) p.Add($"an exact player only scores {best:0}: " + string.Join(", ", sim.Rounds.Where(r => r.Score < 80).Take(4).Select(r => $"{r.I} {r.Tag} {r.Score:0}"))); if (worst > best - 20) p.Add($"a poor player scores {worst:0} against {best:0}");
            }
            catch (Exception e) { p.Add("crashed: " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()); } if (slow > 1500) again.Add((j.d.Id, j.v, j.s, at, p)); bag.Add((j.d.Id, j.v, best, worst, sec, slow, p));
        });
        // The runs above share the processor, so a slow round is timed again on its own before it counts.
        foreach (var q in again) { var spec = AudioSpec.For(q.Id, q.V, (ulong)q.S * 6151); Gen.Make(spec, q.At, spec.D, null); double ms = double.MaxValue; for (int k = 0; k < 3; k++) { var clock = System.Diagnostics.Stopwatch.StartNew(); Gen.Make(spec, q.At, spec.D, null); ms = Math.Min(ms, clock.Elapsed.TotalMilliseconds); } if (ms > 1000) q.P.Add($"a round takes {ms:0} ms to prepare"); }
        foreach (var d in l) { var g = bag.Where(b => b.Id == d.Id).ToList(); var p = g.Where(x => x.P.Count > 0).ToList(); if (verbose || p.Count > 0) Console.WriteLine($"{(p.Count > 0 ? "FAIL" : "ok  ")} {d.Id,-34} {d.Kind,-10} exact {g.Average(x => x.Best),3:0}  poor {g.Average(x => x.Bad),3:0}  {g.Average(x => x.Sec),4:0}s  slowest {g.Max(x => x.Slow),4:0} ms"); foreach (var x in p) foreach (var q in x.P.Take(2)) Console.WriteLine($"       {x.V}: {q}"); bad += p.Count; }
        Console.WriteLine($"{l.Count} exercises ({l.Count(d => !d.Both)} listening, {l.Count(d => d.Both)} combined), {jobs.Count} runs, {bad} with problems"); return bad == 0 ? 0 : 1;
    }
}
