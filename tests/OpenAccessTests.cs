using System.Text.RegularExpressions;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
/// <summary>
/// A brand-new player with no results may use everything. This blocks a release.
/// tests/open.sh does the same through the real interface, by opening every address with an empty data folder.
/// </summary>
public class OpenAccessTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "arcminute-open-" + Guid.NewGuid().ToString("N")); public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
    static readonly string[] levels = { "beginner", "intermediate", "advanced", "expert" };
    [Fact] public void ANewPlayerHasNoHistoryAndASetupThatCanPlay() { var s = new Store(dir); Assert.Empty(s.History); Assert.Empty(new Shelf(s, SiegeLibrary.Built).Log); Assert.True(PlayerProfile.Start(16 / 9.0).Ready); }
    [Fact] public void EveryAimExerciseStartsAtEveryLevel()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); int n = 0; Parallel.ForEach(Catalogue.Packs.Concat(Catalogue.MapPacks).SelectMany(p => p.Drills).SelectMany(d => Enum.GetValues<Level>().Select(l => (d, l))), x => { try { var r = new RunSpec { Drill = x.d.Id, DrillV = x.d.V, Level = x.l, Seed = 5 }; if (r.Build().Opps.Length == 0) bad.Add(x.d.Id); Interlocked.Increment(ref n); } catch (Exception e) { bad.Add($"{x.d.Id} {x.l}: {e.Message}"); } }); Assert.Empty(bad); Assert.Equal((192 + 7 + 130) * 3, n);
    }
    [Fact] public void EveryAudioExerciseStartsAtEveryLevel()
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); int n = 0; Parallel.ForEach(AudioDrills.All.Concat(MapSounds.All).SelectMany(d => levels.Select(l => (d, l))), x => { try { var s = AudioSpec.For(x.d.Id, x.l, 5); if (Gen.Make(s, 0, s.D, null).Asks.Count == 0) bad.Add(x.d.Id); Interlocked.Increment(ref n); } catch (Exception e) { bad.Add($"{x.d.Id} {x.l}: {e.Message}"); } }); Assert.Empty(bad); Assert.Equal((12 + 157) * 4, n);
    }
    [Fact] public void AdvancedStrategiesProfessionalRoundsAndEveryCheckAreThere() { var l = SiegeLibrary.Built; Assert.Contains(l.Plans, p => p.S.Level == 3); Assert.True(l.Evidence.Rounds.Count > 100); Assert.All(l.Sites, s => Assert.NotEmpty(Quiz.Site(s.Map, s.Site))); foreach (var (id, _) in Situations.Topics) Assert.Contains(Situations.All, s => s.Topic == id); }
    /// <summary>The app has no idea of an unlock at all, so nothing can be locked by accident.</summary>
    [Fact] public void NothingInTheCodeOrTheContentKnowsAboutUnlocking()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root != null && !File.Exists(Path.Combine(root.FullName, "core", "Arcminute.Core.csproj"))) root = root.Parent; Assert.NotNull(root); var word = new Regex(@"\b(Unlock(s|ed|ing)?|IsLocked|LockedUntil|RequiredLevel|Prerequisite|Premium|Subscription|PayWall)\b"); var bad = new List<string>();
        foreach (var d in new[] { "core", Path.Combine("game", "src") }) foreach (var f in Directory.EnumerateFiles(Path.Combine(root!.FullName, d), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))) foreach (Match m in word.Matches(File.ReadAllText(f))) bad.Add($"{Path.GetFileName(f)}: {m.Value}"); Assert.Empty(bad);
    }
}
