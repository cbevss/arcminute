using System.Text;
public class ReplayStoreTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "arcminute-tests-" + Guid.NewGuid().ToString("N")); public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    static readonly AimSettings Aim = new() { GainH = 0.03, GainV = 0.03 };
    static (Replay R, Sim S) Record(string id, ulong seed = 5, Level l = Level.Standard)
    {
        var spec = new RunSpec { Drill = id, Level = l, Seed = seed }; var raw = new List<InEvent>(); Bot.Run(spec.Build(), Aim, 3, log: raw); var rec = new Replay.Recorder(); var s = new Sim(spec.Build(), Aim); var r = new Replay { Spec = spec, Aim = Aim }; int i = 0; double snap = 1; for (double t = 0; !s.Finished && t < 400;) { t += 1 / 144.0; while (i < raw.Count && raw[i].T <= t) s.Push(rec.Add(raw[i++])); s.Advance(t); s.Push(rec.Add(InEvent.Frame(t + 0.0005, t))); if (t >= snap) { r.Snaps.Add(Replay.Snap(s, t)); snap = t + 1; } } r.Events = rec.Events; r.Length = s.T; r.Score = Scoring.Summarise(s.Results, spec.Def).Score; return (r, s);
    }
    [Theory, InlineData("r6siege.two_heights"), InlineData("r6siege.corner_slices"), InlineData("shared.crossing_rail"), InlineData("r6siege.scope_change")]
    public void SavedReplayRecreatesTheRun(string id)
    {
        var (r, s) = Record(id); var p = new Playback(Replay.FromBytes(r.ToBytes())); Assert.True(p.Matches, p.Problem); Assert.Equal(s.Results.Select(x => x.Score), p.Results.Select(x => x.Score)); Assert.Equal(s.Shots.Count, p.Shots.Count); Assert.Equal(s.Shots.Select(x => x.Valid), p.Shots.Select(x => x.Valid)); var q = p.At(p.Length / 2); Assert.True(q.Eye.Finite); Assert.True(p.At(p.Length * 2).T > 0);
    }
    [Fact] public void RetryRebuildsTheLeadIn()
    {
        var (r, s) = Record("r6siege.two_heights"); var p = new Playback(r); int k = 7; var spec = p.RetrySpec(k); var t = Json.Parse<RunSpec>(Json.Write(spec)).Build(); var src = p.S.Opps[k]; Assert.Equal(8, t.Opps.Length); for (int i = 0; i < 3; i++) { Assert.Equal(src.Delay, t.Opps[i].Delay); Assert.Equal(src.Window, t.Opps[i].Window); for (double x = 0; x < 1.4; x += 0.1) Assert.True((src.Targets[0].Path.At(x) - t.Opps[i].Targets[0].Path.At(x)).Length < 1e-9); Assert.NotNull(t.Opps[i].Start); }
        Assert.Equal(-src.Targets[0].Path.At(1).X, t.Opps[3].Targets[0].Path.At(1).X, 9); Assert.NotEqual(src.Targets[0].Path.At(1).Y, t.Opps[4].Targets[0].Path.At(1).Y); Assert.NotEqual(src.Delay, t.Opps[5].Delay); var sim = new Sim(t, Aim); var start = p.Samples.First(x => x.Opp == k && x.Phase == (byte)Phase.Delay); Assert.Equal(start.Yaw, sim.Yaw, 4); Assert.True(Bot.Run(t, Aim, 1).Finished);
    }
    [Fact] public void DamagedReplaysAreRefused()
    {
        var b = Record("shared.pair_switch").R.ToBytes(); var c = (byte[])b.Clone(); c[b.Length / 2] ^= 0x40; Assert.Contains("damaged", Assert.Throws<InvalidDataException>(() => Replay.FromBytes(c)).Message); Assert.Throws<InvalidDataException>(() => Replay.FromBytes(b[..(b.Length / 2)])); Assert.Throws<InvalidDataException>(() => Replay.FromBytes(Array.Empty<byte>())); Assert.Throws<InvalidDataException>(() => Replay.FromBytes(Encoding.UTF8.GetBytes("hello there"))); var n = (byte[])b.Clone(); n[4] = 9; Assert.Contains("newer", Assert.Throws<InvalidDataException>(() => Replay.FromBytes(n)).Message);
    }
    [Fact] public void OldDrillVersionsAndEnginesAreDetected() { var r = Record("shared.pair_switch").R; r.Spec.DrillV = 99; Assert.Contains("version", Assert.Throws<InvalidDataException>(() => new Playback(r)).Message); r.Spec.DrillV = 1; r.EngineV = 0; Assert.False(new Playback(r).Matches); r.EngineV = 1; r.Snaps[2][1] += 1; Assert.False(new Playback(r).Matches); }

    [Fact] public void EverythingSurvivesARestart()
    {
        var s = new Store(dir); s.Profiles.Add(new() { Name = "Main", GameId = "r6siege", Value = 12 }); s.Settings.ActiveProfile = s.Profiles[0].Id; s.SaveProfiles(); s.SaveSettings(); var (r, sim) = Record("r6siege.two_heights"); var rec = new RunRecord { Drill = "r6siege.two_heights", When = DateTime.UtcNow.ToString("o"), Summary = Scoring.Summarise(sim.Results, Catalogue.Find("r6siege.two_heights")!.Value.Drill) }; s.AddRun(rec, sim.Results, r); s.Notes[rec.Id] = "tired"; s.SaveNotes();
        var q = new Store(dir); Assert.Empty(q.Warnings); Assert.Equal("Main", q.Active!.Name); Assert.Single(q.History); Assert.Equal(rec.Summary.Score, q.History[0].Summary.Score); Assert.Equal(24, q.Opps(rec.Id).Count); Assert.True(new Playback(q.LoadReplay(rec.Id)).Matches); Assert.Equal("tired", q.Notes[rec.Id]);
    }
    [Fact] public void DamagedDocumentFallsBackToThePreviousCopy() { var s = new Store(dir); s.Settings.Theme = "one"; s.SaveSettings(); s.Settings.Theme = "two"; s.SaveSettings(); File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"schema\":2,\"sum\":\"0\",\"data\":{\"theme\":\"x\"}}"); var q = new Store(dir); Assert.Equal("one", q.Settings.Theme); Assert.Contains(q.Warnings, w => w.Contains("restored")); }
    [Fact] public void InterruptedWritesLoseNothing() { var s = new Store(dir); s.Settings.Theme = "kept"; s.SaveSettings(); File.WriteAllText(Path.Combine(dir, "settings.json.tmp"), "{\"schema\":2,\"su"); for (int i = 0; i < 3; i++) s.AddRun(new() { Drill = "a" + i }, new(), null); var h = Path.Combine(dir, "history.jsonl"); var b = File.ReadAllBytes(h); File.WriteAllBytes(h, b[..^40]); var q = new Store(dir); Assert.Equal("kept", q.Settings.Theme); Assert.Equal(2, q.History.Count); Assert.Single(q.Warnings); Assert.Empty(new Store(dir).Warnings); }
    [Fact] public void OldSchemaIsMigratedAndNewerIsRefused()
    {
        Directory.CreateDirectory(dir); string W(int v, string body) => $"{{\"schema\":{v},\"sum\":\"{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(body)))[..16]}\",\"data\":{body}}}"; File.WriteAllText(Path.Combine(dir, "settings.json"), W(1, "{\"volume\":0.35,\"crosshairSize\":9,\"theme\":\"clean\"}")); var s = new Store(dir); Assert.Equal(0.35, s.Settings.Audio.Master); Assert.Equal(9, s.Settings.Crosshair.Size); File.WriteAllText(Path.Combine(dir, "settings.json"), W(9, "{}")); Assert.Contains(new Store(dir).Warnings, w => w.Contains("newer"));
    }
    [Fact] public void BackupRestoreAndDelete()
    {
        var s = new Store(dir); s.Profiles.Add(new() { Name = "Before" }); s.SaveProfiles(); s.AddRun(new() { Drill = "x" }, new(), null); var z = s.Backup(); s.Profiles[0].Name = "After"; s.SaveProfiles(); var q = s.Restore(z); Assert.Equal("Before", q.Profiles[0].Name); Assert.Single(q.History); var bad = Path.Combine(dir, "bad.zip"); using (var a = System.IO.Compression.ZipFile.Open(bad, System.IO.Compression.ZipArchiveMode.Create)) { a.CreateEntry("settings.json"); using var w = new StreamWriter(a.CreateEntry("../evil.txt").Open()); w.Write("x"); } Assert.Throws<InvalidDataException>(() => q.Restore(bad)); Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(dir)!, "evil.txt"))); File.WriteAllText(Path.Combine(dir, "mine.txt"), "keep"); var e = q.DeleteAll(); Assert.Empty(e.Profiles); Assert.True(File.Exists(Path.Combine(dir, "mine.txt")));
    }
    [Fact] public void RetentionKeepsPersonalBests() { var s = new Store(dir); s.Settings.ReplayKeep = 2; var r = Record("shared.pair_switch").R; for (int i = 0; i < 5; i++) s.AddRun(new() { Drill = "shared.pair_switch", Summary = new() { Score = i == 0 ? 900 : 100 + i } }, new(), r); Assert.True(s.History[0].HasReplay); Assert.Equal(2, s.History.Count(h => h.HasReplay)); }
    [Fact] public void ExportsAreReadable() { var s = new Store(dir); s.AddRun(new() { Drill = "d", DrillName = "=cmd()", Summary = new() { Score = 512.5 } }, new(), null); var c = File.ReadAllLines(s.ExportCsv(Path.Combine(dir, "o.csv"))); Assert.Equal(2, c.Length); Assert.Contains("512.5", c[1]); Assert.DoesNotContain(",=cmd", c[1]); using var j = System.Text.Json.JsonDocument.Parse(File.ReadAllText(s.ExportJson(Path.Combine(dir, "o.json")))); Assert.Equal(1, j.RootElement.GetProperty("runs").GetArrayLength()); }

    [Fact] public void NewDrillSurvivesTheEditorRoundTrip()
    {
        var d = new DrillDef { Id = "user.first", Name = "My first drill", Skill = "flick", Trains = "a", Cue = "b", Success = "c", Fail = "d", Why = "e", Arena = { new() { P = "gapwall", At = new[] { 0, 0, 9.0 }, S = new[] { 6.0, 2.6, 0.2 }, Gaps = new[] { new[] { 1.5, 1.0, 0.4, 2.2 } } } }, Waves = { new() { Window = 2, T = { new() { Path = new() { K = "poly", At = new[] { 0, 1.5, 11 }, Pts = new[] { new[] { 1.8, 1.5, 11 }, new[] { 1.8, 1.1, 11.0 } }, Speed = new(2, 3) } } } } } }; var s = new Store(dir); var p = new PackDoc { Id = "user-pack", Name = "Mine", Drills = { d } }; s.SavePack(p); var q = Assert.Single(new Store(dir).UserPacks()); Assert.Equal(Json.Write(p), Json.Write(q)); var a = Bot.Run(Scenario.Build(d, Level.Standard, 3), Aim, 1); var b = Bot.Run(Scenario.Build(q.Drills[0], Level.Standard, 3), Aim, 1); Assert.True(a.Finished); Assert.Equal(a.Results.Select(r => r.Score), b.Results.Select(r => r.Score));
    }
    [Fact] public void ExercisesOnADeletedMapWaitForItAndTakeNothingElseWithThem()
    {
        var s = new Store(dir);
        var e = Json.Clone(Arcminute.Core.Audio.EnvLibrary.Maps.First()); e.Id = "own-gone1"; Arcminute.Core.Audio.EnvLibrary.User.Add(e); try
        {
            var a = Json.Clone(Catalogue.Packs.SelectMany(q => q.Drills).First(q => q.Env == null)); a.Id = "own.stay"; var b = Json.Clone(a); b.Id = "own.wait"; b.Env = "own-gone1"; s.SavePack(new() { Id = "my-maps", Name = "Mine", Drills = { a, b } }); Assert.Equal(2, Assert.Single(s.UserPacks()).Drills.Count);
            Arcminute.Core.Audio.EnvLibrary.User.Remove(e); var p = Assert.Single(s.UserPacks()); Assert.Equal("own.stay", Assert.Single(p.Drills).Id); Assert.Equal(1, s.Away); Assert.Empty(s.Warnings);
            var c = Json.Clone(a); c.Id = "own.new"; p.Drills.Add(c); s.SavePack(p); Assert.Equal(2, Assert.Single(s.UserPacks()).Drills.Count);
            Arcminute.Core.Audio.EnvLibrary.User.Add(e); Assert.Equal(new[] { "own.new", "own.stay", "own.wait" }, Assert.Single(s.UserPacks()).Drills.Select(q => q.Id).OrderBy(q => q));
        }
        finally { Arcminute.Core.Audio.EnvLibrary.User.Remove(e); }
    }
    [Theory, InlineData("{\"id\":\"a\",\"name\":\"n\",\"script\":\"evil()\",\"drills\":[]}"), InlineData("{\"id\":\"../../x\",\"name\":\"n\",\"drills\":[]}"), InlineData("not json"), InlineData("{\"schema\":\"arcminute.pack/9\",\"id\":\"a\",\"name\":\"n\",\"drills\":[]}"), InlineData("{\"id\":\"a\",\"name\":\"n\",\"drills\":[{\"id\":\"d\",\"name\":\"n\",\"trains\":\"a\",\"cue\":\"a\",\"success\":\"a\",\"fail\":\"a\",\"why\":\"a\",\"waves\":[{\"t\":[{\"path\":{\"k\":\"C:/x.exe\"}}]}]}]}")]
    public void HostilePacksAreRejected(string text) => Assert.Throws<InvalidDataException>(() => Store.ParsePack(text));
    [Fact] public void ChallengesRoundTripAndRejectTampering() { var r = Record("r6siege.two_heights").R; var c = new ChallengeFile { Title = "Beat me", Drill = "r6siege.two_heights", Seed = 5, From = "A", Score = r.Score, Ghost = Convert.ToBase64String(r.ToBytes()) }; var q = ChallengeFile.Parse(Json.Write(c)); Assert.Equal(r.Score, Scoring.Summarise(new Playback(q.GhostReplay()!).Results, q.Spec().Def).Score, 6); c.Score = 5000; Assert.Throws<InvalidDataException>(() => ChallengeFile.Parse(Json.Write(c))); c.Score = 10; c.Seed = 6; Assert.Throws<InvalidDataException>(() => ChallengeFile.Parse(Json.Write(c))); }
}
