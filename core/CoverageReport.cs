using System.Text;
namespace Arcminute.Core;
public static class CoverageReport
{
    static string S(Cover c) => c switch { Cover.Verified => "Verified", Cover.Calibrated => "Calibrated", _ => "Practice only" };
    public static int Write(string path)
    {
        var b = new StringBuilder("# Coverage report\n\nGenerated from the profiles and drills embedded in this build. States are computed from evidence and tests, not copied from a claim.\n\n"); var games = Games.All; var today = DateOnly.FromDateTime(DateTime.UtcNow); int drills = Catalogue.Packs.Where(p => p.Id != "shared").Sum(p => p.Drills.Count); b.AppendLine($"Game packs: {Catalogue.Packs.Count(p => p.Id != "shared")}. Game drills: {drills}. Shared drills, not counted above: {Catalogue.Packs.FirstOrDefault(p => p.Id == "shared")?.Drills.Count ?? 0}.\n"); var hip = games.Select(g => (g, r: Coverage.Hip(g))).ToList(); b.AppendLine($"Hipfire: {hip.Count(x => x.r.State == Cover.Verified)} verified, {hip.Count(x => x.r.State == Cover.Calibrated)} calibrated, {hip.Count(x => x.r.State == Cover.PracticeOnly)} practice only.\n\n| Game | Hipfire | Turn formula | Field of view | Sights verified / calibrated / practice | Drills | Checked |\n| --- | --- | --- | --- | --- | ---: | --- |");
        foreach (var (g, r) in hip) { var s = g.Sights.Select(x => Coverage.Sight(g, x).State).ToList(); b.AppendLine($"| {g.Name} | {S(r.State)} | {(g.Hip.Model == "unknown" ? "None found, measure it" : "Published")} | {S(Coverage.Projection(g).State)} | {s.Count(x => x == Cover.Verified)} / {s.Count(x => x == Cover.Calibrated)} / {s.Count(x => x == Cover.PracticeOnly)} | {Catalogue.Packs.FirstOrDefault(p => p.Id == g.Id)?.Drills.Count ?? 0} | {g.Checked}{(Coverage.Stale(g, today) ? " (stale)" : "")} |"); }
        b.AppendLine("\n## Missing evidence\n"); foreach (var g in games) { b.AppendLine($"### {g.Name}\n"); foreach (var r in Coverage.Rows(g)) b.AppendLine($"- **{r.Capability}: {S(r.State)}.** {string.Join(" ", r.Reasons)}".TrimEnd()); foreach (var m in g.Missing) b.AppendLine($"- Missing: {m}"); foreach (var c in g.Conflicts) b.AppendLine($"- Disagreement: {c}"); foreach (var e in g.Evidence) b.AppendLine($"- Source ({e.Kind}): {(e.Url != "" ? e.Url : e.Claim)}"); b.AppendLine(); } File.WriteAllText(path, b.ToString()); Console.WriteLine($"{games.Count} games, {drills} drills -> {path}"); return 0;
    }
}
