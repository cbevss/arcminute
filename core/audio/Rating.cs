namespace Arcminute.Core.Audio;

public sealed record CategoryDef(string Id, string Name, string[] Drills, string How);
public sealed class CategoryScore { public CategoryDef C = null!; public double? Value; public int Runs; public Dictionary<string, (double Median, int Runs)> Drills = new(); public double? Before; }
public sealed record Rank(string Name, int Division, double From, double To) { public string Text => Division == 0 ? Name : $"{Name} {new string('I', Division)}"; }

/// <summary>
/// The Audio Skill Rating. Each category is the median of the player's last five official benchmark runs, times ten, so it runs from 0 to 1000.
/// The overall rating is the plain average of the categories. There is nothing hidden and no comparison with other people.
/// </summary>
public static class AudioRating
{
    /// <summary>Goes up whenever a benchmark's rounds or scoring change. Older results stay visible but are never mixed in.</summary>
    public const int Version = 1; public const int Window = 5, NeedForOverall = 6; public const double SpreadCost = 4;
    public static readonly CategoryDef[] Categories =
    {
        new("direction", "Direction", new[] { "blindturn" }, "Blind Turn"), new("vertical", "Height", new[] { "whichfloor" }, "Which Floor?"), new("distance", "Distance", new[] { "nearfar" }, "Near or Far"), new("reaction", "Reaction", new[] { "tone" }, "On the Tone"), new("tracking", "Tracking", new[] { "follow" }, "Follow the Steps"), new("discrimination", "Picking out", new[] { "signal" }, "Pick the Signal"), new("memory", "Memory", new[] { "echo" }, "Echo Order"), new("preaim", "Pre-aim", new[] { "exit", "sight" }, "Average of Hold the Exit and Sound to Sight"), new("environment", "Rooms", new[] { "partition", "blocked" }, "Average of Behind the Partition and Open or Blocked"), new("multi", "Several sources", new[] { "routes" }, "Two Routes"),
        new("consistency", "Consistency", Array.Empty<string>(), $"1000 minus {SpreadCost * 10:0} for every point your scores usually vary. Needs three runs of at least three benchmarks"),
    };
    /// <summary>Only official runs with a layout the player had not seen, played without help and with few interrupted rounds.</summary>
    public static bool Official(AudioRecord r) => r.Kind == "benchmark" && r.BenchV == Version && r.Fresh && !r.Assisted && !r.Tuned && !r.Adaptive && r.Voids <= 3; public static string Setup(AudioRecord r) => $"{r.Mode}|{r.Input}";
    static double Med(IEnumerable<double> v) => Num.Median(v);
    public static List<CategoryScore> Of(IReadOnlyList<AudioRecord> all, string setup, DateTime? until = null)
    {
        var h = all.Where(r => Official(r) && Setup(r) == setup && (until == null || r.Local <= until)).OrderBy(r => r.When, StringComparer.Ordinal).ToList(); var o = new List<CategoryScore>(); foreach (var c in Categories)
        {
            var s = new CategoryScore { C = c }; if (c.Id == "consistency") { var sd = h.GroupBy(r => r.Drill).Where(g => g.Count() >= 3).Select(g => Num.Sd(g.TakeLast(Window).Select(r => r.Score).ToList())).ToList(); s.Runs = sd.Count; if (sd.Count >= 3) s.Value = Math.Clamp(1000 - Num.Mean(sd) * SpreadCost * 10, 0, 1000); }
            else { foreach (var d in c.Drills) { var l = h.Where(r => r.Drill == d).ToList(); if (l.Count == 0) continue; s.Drills[d] = (Med(l.TakeLast(Window).Select(r => r.Score)), l.Count); s.Runs += l.Count; } if (s.Drills.Count == c.Drills.Length) s.Value = s.Drills.Values.Average(v => v.Median) * 10; } o.Add(s);
        } return o;
    }
    /// <summary>Overall rating, or nothing until enough categories have been measured. It is provisional until every one has.</summary>
    public static (double? Value, int Have, bool Provisional) Overall(IReadOnlyList<CategoryScore> c) { var v = c.Where(x => x.Value != null).ToList(); return (v.Count(x => x.C.Id != "consistency") >= NeedForOverall ? v.Average(x => x.Value!.Value) : null, v.Count, v.Count < c.Count); }
    static readonly (string Name, double From)[] ranks = { ("Murmur", 0), ("Whisper", 250), ("Echo", 400), ("Signal", 530), ("Resonance", 650), ("Clarity", 760), ("Absolute", 860) };
    /// <summary>Seven ranks of three divisions, third to first, evenly spaced inside each rank.</summary>
    public static Rank RankOf(double v) { int i = ranks.Length - 1; while (i > 0 && v < ranks[i].From) i--; double a = ranks[i].From, b = i + 1 < ranks.Length ? ranks[i + 1].From : 1000, w = (b - a) / 3; int k = Math.Clamp((int)((v - a) / w), 0, 2); return new(ranks[i].Name, 3 - k, a + k * w, a + (k + 1) * w); } public static IReadOnlyList<(string Name, double From)> Ranks => ranks;
    /// <summary>The rating after each official run, for the history graph.</summary>
    public static List<(DateTime At, double? Overall, List<CategoryScore> C)> Series(IReadOnlyList<AudioRecord> all, string setup) { var o = new List<(DateTime, double?, List<CategoryScore>)>(); foreach (var day in all.Where(r => Official(r) && Setup(r) == setup).GroupBy(r => r.Local.Date).OrderBy(g => g.Key)) { var c = Of(all, setup, day.Key.AddDays(1).AddTicks(-1)); o.Add((day.Key, Overall(c).Value, c)); } return o; }

    // ---- Daily, weekly, monthly ----
    static ulong Seed(string kind, int n, string drill) => Rng.Hash($"{kind}|{Version}|{drill}", (ulong)n) >> 1 | 1;
    static List<AudioSpec> Set(string kind, int n, int count) { var l = AudioDrills.All.Select(d => d.Id).ToList(); new Rng(Rng.Hash(kind, (ulong)n)).Shuffle(l); return l.Take(count).Select(d => AudioSpec.Benchmark(d, Seed(kind, n, d))).ToList(); }
    /// <summary>Two benchmarks for the day, the same for everyone with this version. Only the first attempt at each counts.</summary>
    public static List<AudioSpec> Daily(DateOnly d) => Set("day", d.DayNumber, 2); public static int Week(DateOnly d) => (d.DayNumber + 6) / 7; /// <summary>Six benchmarks for the week, starting on Monday.</summary>
    public static List<AudioSpec> Weekly(DateOnly d) => Set("week", (d.DayNumber - ((int)d.DayOfWeek + 6) % 7) / 7, 6); public static List<AudioSpec> Assessment(ulong seed) => AudioDrills.All.Select(d => AudioSpec.Benchmark(d.Id, Rng.Hash(seed, Rng.Hash(d.Id)) >> 1 | 1)).ToList();
    public sealed class Month { public DateTime From; public int Runs, Before; public double Minutes; public List<(string Name, double? Now, double? Then, int N, int M)> Drills = new(); public double? Rating, RatingBefore; public int Days; }
    /// <summary>A month against the month before it, per drill, using runs that can be compared with each other.</summary>
    public static Month Report(IReadOnlyList<AudioRecord> all, DateTime month, string setup) { var a = new DateTime(month.Year, month.Month, 1); var b = a.AddMonths(1); var p = a.AddMonths(-1); var now = all.Where(r => r.Counts && r.Local >= a && r.Local < b).ToList(); var then = all.Where(r => r.Counts && r.Local >= p && r.Local < a).ToList(); var m = new Month { From = a, Runs = now.Count, Before = then.Count, Minutes = now.Sum(r => r.Seconds) / 60, Days = now.Select(r => r.Local.Date).Distinct().Count() }; foreach (var d in AudioDrills.All) { var x = now.Where(r => r.Drill == d.Id && Official(r) && Setup(r) == setup).ToList(); var y = then.Where(r => r.Drill == d.Id && Official(r) && Setup(r) == setup).ToList(); if (x.Count + y.Count > 0) m.Drills.Add((d.Name, x.Count > 0 ? x.Average(r => r.Score) : null, y.Count > 0 ? y.Average(r => r.Score) : null, x.Count, y.Count)); } m.Rating = Overall(Of(all, setup, b.AddTicks(-1))).Value; m.RatingBefore = Overall(Of(all, setup, a.AddTicks(-1))).Value; return m; }
}
