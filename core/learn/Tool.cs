namespace Arcminute.Core.Learn;

/// <summary>The developer's content check: everything a release needs, plus what an operator or map change would touch.</summary>
public static class SiegeTool
{
    /// <param name="touched">An operator or map id. Lists everything to look at again when it changes.</param>
    public static int Run(bool write, bool all, string? touched = null)
    {
        var lib = new SiegeLibrary(null); if (touched != null) { var t = lib.Op(touched) != null ? lib.TouchedByOperator(touched) : lib.TouchedByMap(touched); if (t.Count == 0) { Console.WriteLine($"No operator or map is called '{touched}'."); return 1; } foreach (var x in t) Console.WriteLine(x); Console.WriteLine($"{t.Count} things to review."); return 0; } var e = LearnCheck.All(lib); e.AddRange(Situations.Check(Situations.Doc)); e.AddRange(Comms.Check()); e.AddRange(Practice.Check()); var rep = LearnCheck.Repeats(lib); foreach (var x in (all ? e : e.Take(60)).Concat(rep.Take(all ? 999 : 10).Select(r => "repeated text: " + r))) Console.WriteLine(x);
        foreach (var u in lib.Unplaced.GroupBy(r => (r.Map, r.Site))) Console.WriteLine($"note: {u.Count()} professional rounds on {u.Key.Map} {u.Key.Site} match no site in the guide"); foreach (var m in lib.Maps) if (lib.Stale(m, DateOnly.FromDateTime(DateTime.Now)) is { } s) Console.WriteLine($"note: {m.Name}: {s}");
        Console.WriteLine($"{lib.Maps.Count}/{lib.Catalogue.Maps.Count} maps, {lib.Sites.Count()} sites, {lib.Plans.Count(p => p.S.Attack)} attacking and {lib.Plans.Count(p => !p.S.Attack)} defending strategies, {lib.Guides.Operators.Count} operators, {lib.Evidence.Rounds.Count} professional rounds, {Situations.All.Count} situations. {e.Count} problems, {rep.Count} repeated lines."); if (write) File.WriteAllText("docs/SIEGE_MAP_COVERAGE.md", LearnCheck.Report(lib)); return e.Count == 0 ? 0 : 1;
    }
}
