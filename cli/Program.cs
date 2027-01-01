using Arcminute.Core;
using Arcminute.Core.Audio;

// Developer tool: headless content checks, coverage and the experiment study. Not shipped with the player build.
string cmd = args.Length > 0 ? args[0] : "help"; string Arg(string n, string d) { int i = Array.IndexOf(args, "--" + n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : d; }
switch (cmd)
{
    case "content": return ContentCheck.Main(Arg("pack", ""), int.Parse(Arg("seeds", "3")), Arg("drill", ""), args.Contains("-v"));
    case "coverage": return CoverageReport.Write(Arg("out", "docs/COVERAGE.md"));
    case "study": return Study.Run(int.Parse(Arg("n", "400")), args.Contains("--tuning"), Arg("out", ""));
    case "pace": return PaceTable.Write(Arg("out", "data/pace.json"));
    case "tune": foreach (var kt in new[] { 2.25, 2.35, 2.45, 2.55 }) { var R = new Rules { KTry = kt, KQuick = kt + 0.35 }; int N = int.Parse(Arg("n", "1500")); string Line(TestKind k, bool m) { var t = Study.Table(N, 1, k, m, R).ToDictionary(r => r.Name); return $"find {(t["Clear optimum, 25% faster"].Try + t["Clear optimum, 25% slower"].Try) / 2:P1} uneven {t["Clear optimum, uneven player"].Try:P0} modest {t["Modest optimum, 20% faster"].Try:P0} | false flat {t["Flat performance"].False:P1} noisy {t["Noisy tie"].False:P1} outliers {t["Outliers, flat"].False:P1} learning {t["Learning during the test, flat"].False:P1}"; } Console.WriteLine($"KTry {R.KTry:0.00} KQuick {R.KQuick:0.00}\n  full     {Line(TestKind.Full, false)}\n  extended {Line(TestKind.Full, true)}\n  quick    {Line(TestKind.Quick, false)}"); } return 0;
    case "aim": return AimCurve.Run(int.Parse(Arg("n", "20")));
    case "device": return AudioTool.Device(double.Parse(Arg("seconds", "4")), args.Contains("--trace"), Arg("pick", ""), int.Parse(Arg("buffer", "0")));
    case "siege": return Arcminute.Core.Learn.SiegeTool.Run(args.Contains("--write"), args.Contains("-v"), Array.IndexOf(args, "--touched") is >= 0 and var t && t + 1 < args.Length ? args[t + 1] : null);
    case "sixth": foreach (var e in Arcminute.Core.Audio.EnvLibrary.All.Where(e => Arg("map", "") is var m && (m == "" || m == e.Id))) { var line = new List<string>(); foreach (var l in Arcminute.Core.Sixth.SixthSetup.Levels) { var clock = System.Diagnostics.Stopwatch.StartNew(); var s = Arcminute.Core.Sixth.Formation.Spots(e.Id, l.S); line.Add($"{l.Id} {s.Count} places in {clock.ElapsedMilliseconds} ms: " + string.Join("; ", s.Select(x => $"{x.Name} {x.R}"))); } Console.WriteLine($"{e.Id} ({string.Join(",", e.Map?.Games ?? new())})\n  " + string.Join("\n  ", line)); } return 0;
    case "siegedrills": return Arcminute.Core.Maps.DrillTool.Finish(Arg("map", ""), args.Contains("--write"));
    case "places": return Arcminute.Core.Maps.DrillTool.Places(Arg("map", ""), args.Contains("--write"), int.Parse(Arg("seeds", "1")), Arg("add", ""), int.Parse(Arg("part", "1/1").Split('/')[0]) - 1, int.Parse(Arg("part", "1/1").Split('/')[1]));
    case "docs": return Docs.Run();
    case "maps": return Arcminute.Core.Maps.Verify.Main(Arg("map", ""), args.Contains("--write") ? "docs/MAP_VERIFICATION.md" : "", args.Contains("-v"));
    case "mapdrills": if (args.Contains("--pick")) return Arcminute.Core.Maps.DrillTool.Pick("tools/author/drills", Arg("map", "")); if (args.Contains("--probe")) return Arcminute.Core.Maps.DrillTool.Probe(Arg("map", "")); return Arcminute.Core.Maps.DrillTool.Build("tools/author/drills", "data/mapdrills", Arg("map", ""), args.Contains("--write"), args.Contains("-v"));
    case "mapsounds": return Arcminute.Core.Maps.DrillTool.Sounds(Arg("only", ""), args.Contains("-v"), int.Parse(Arg("seeds", "1")));
    case "sounds": return AudioTool.Library(Arg("out", "out/sounds"));
    case "mix": return AudioTool.Bench(double.Parse(Arg("seconds", "20")));
    default: Console.WriteLine("commands: docs | siege [--write] | maps [--write] | mapdrills [--write] | mapsounds | content [--pack id] [--drill id] [--seeds n] [-v] | coverage | study [--n n] [--tuning] | pace | tune [--n n] | aim [--n n]"); return 0;
}
