using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
/// <summary>The Siege guides, the team builder, the questions and what the player keeps from them.</summary>
public class LearnTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "arcminute-learn-" + Guid.NewGuid().ToString("N")); public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
    static SiegeLibrary Lib => SiegeLibrary.Built; static SiegeLibrary Fresh() => new(null);

    // ---- Content ----
    [Fact] public void TheWholeLibraryPassesTheReleaseCheck() { Assert.Empty(Lib.Problems); Assert.Empty(LearnCheck.All(Lib)); Assert.Empty(LearnCheck.Repeats(Lib)); Assert.Empty(Situations.Check(Situations.Doc)); Assert.Empty(Comms.Check()); Assert.Empty(Practice.Check()); }
    [Fact] public void EveryMapSiteAndOperatorHasAGuide() { Assert.Equal(27, Lib.Maps.Count); Assert.Equal(103, Lib.Sites.Count()); Assert.Equal(78, Lib.Guides.Operators.Count); Assert.All(Lib.Catalogue.Maps, m => Assert.NotNull(Lib.Map(m.Id))); Assert.All(Lib.Loadouts.Operators, o => Assert.NotNull(Lib.Guide(o.Id))); Assert.All(Lib.Sites, s => { Assert.Contains(s.Site.Strategies, p => p.Attack); Assert.Contains(s.Site.Strategies, p => !p.Attack); Assert.NotEmpty(s.Site.Quiz); }); }
    [Fact] public void EveryStrategyHasFiveLegalPlayersWithSomethingToDo() => Assert.All(Lib.Plans, x => { var p = x.S; Assert.Equal(5, p.Team.Select(t => t.Op).Distinct().Count()); foreach (var t in p.Team) { var o = Lib.Op(t.Op)!; Assert.Equal(p.Attack, o.Attack); Assert.Contains(t.Gear, o.Gadgets); for (int i = 0; i < 4; i++) Assert.False(string.IsNullOrWhiteSpace(t.Phase(i))); } });
    [Fact] public void BanPlansNameSomebodyWhoIsNotAlreadyThere() => Assert.All(Lib.Plans, x => Assert.All(x.S.Bans, b => { Assert.Contains(x.S.Team, t => t.Op == b.Op); Assert.DoesNotContain(x.S.Team, t => t.Op == b.Swap); Assert.Equal(x.S.Attack, Lib.Op(b.Swap)!.Attack); }));
    /// <summary>Nothing may be called professional without a match somebody can look up.</summary>
    [Fact] public void ProfessionalClaimsHaveASource() { Assert.All(Lib.Evidence.Rounds, r => Assert.StartsWith("https://", r.Stats)); var p = Lib.Plans.Where(x => x.S.Evidence is "adaptation" or "tournament" or "explained").ToList(); Assert.NotEmpty(p); Assert.All(p, x => Assert.Contains(x.S.Refs, r => Lib.Round(r) != null || r.StartsWith("https://") || Lib.Map(x.Map.Id)!.Sources.Any(q => q.Id == r))); }
    [Fact] public void ChangingAnOperatorListsWhatItTouches() { var l = Lib.TouchedByOperator("thermite"); Assert.True(l.Count > 20); Assert.Contains(l, x => x.StartsWith("strategy ")); Assert.Empty(Lib.TouchedByOperator("zzqx")); Assert.NotNull(Lib.Stale(Lib.Maps[0], DateOnly.FromDateTime(DateTime.Now).AddDays(400))); }

    // ---- Content updates ----
    [Fact] public void UpdatesReplaceAMapOnlyWhenTheyAreSound()
    {
        var lib = Fresh(); var m = Json.Clone(lib.Map("clubhouse")!); m.Checked = "2027-01-01"; Assert.Empty(lib.Apply(Json.Write(m))); Assert.Equal("2027-01-01", lib.Map("clubhouse")!.Checked); m.Sites[0].Strategies[0].Team[0].Op = "nobody"; m.Checked = "2027-02-02"; Assert.NotEmpty(lib.Apply(Json.Write(m))); Assert.Equal("2027-01-01", lib.Map("clubhouse")!.Checked);
        foreach (var bad in new[] { "", "{}", "[]", "null", "{\"schema\":\"arcminute.map/1\"}", "{\"schema\":\"x\",\"run\":\"cmd\"}", Json.Write(lib.Map("bank")!).Insert(1, "\"script\":\"x\",") }) Assert.NotEmpty(lib.Apply(bad)); Assert.NotEmpty(lib.Apply(new string(' ', SiegeLibrary.MaxFile + 1)));
    }

    [Fact] public void UpdatesAreReadInAnOrderInWhichTheyFindEachOther()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arcminute-order-" + Guid.NewGuid().ToString("N")); try
        {
            var lib = Fresh(); var o = Json.Clone(lib.Loadouts); var x = Json.Clone(o.Operators[0]); string old = x.Id; x.Id = "newcomer"; x.Name = "Newcomer"; o.Operators.Add(x); var j = Json.Clone(lib.Jobs); j.Operators["newcomer"] = new(j.Operators[old]);
            var shelf = new Shelf(new Store(dir)); Assert.Empty(shelf.Install(Json.Write(o), lib)); Assert.Empty(shelf.Install(Json.Write(j), lib)); var folder = Directory.EnumerateDirectories(dir, "updates", SearchOption.AllDirectories).Single(); Assert.Equal(2, Directory.EnumerateFiles(folder, "*.json").Count());
            var again = new SiegeLibrary(folder); Assert.Empty(again.Problems); Assert.Equal(2, again.Updates.Count); Assert.Contains("loadouts", again.Updates[0]); Assert.True(again.Jobs.Operators.ContainsKey("newcomer"));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact] public void UpdatesThatNeedEachOtherInEitherOrderAreBothTaken()
    {
        var dir = Path.Combine(Path.GetTempPath(), "arcminute-pair-" + Guid.NewGuid().ToString("N")); try
        {
            var lib = Fresh(); var c = Json.Clone(lib.Loadouts); var x = Json.Clone(c.Operators[0]); x.Id = "newcomer"; x.Name = "Newcomer"; c.Operators.Add(x); var j = Json.Clone(lib.Jobs); j.Operators["newcomer"] = new(j.Operators[c.Operators[0].Id]);
            Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "a.json"), Json.Write(j)); File.WriteAllText(Path.Combine(dir, "b.json"), Json.Write(c)); File.WriteAllText(Path.Combine(dir, "c.json"), "{}"); var again = new SiegeLibrary(dir); Assert.Equal(new[] { "a.json", "b.json" }, again.Updates.OrderBy(u => u)); Assert.Single(again.Problems); Assert.StartsWith("c.json", again.Problems[0]);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
    [Fact] public void ASituationsFileWithImpossibleRangesIsRefusedAndNotUsed()
    {
        foreach (int step in new[] { 0, -1 }) { var d = Json.Clone(Situations.Doc); d.Situations.First(s => s.Vars.Count > 0).Vars[0].Step = step; int n = Situations.All.Count; Assert.NotEmpty(Fresh().Apply(Json.Write(d))); Assert.Equal(n, Situations.All.Count); Assert.All(Situations.All, s => Assert.All(s.Vars, v => Assert.True(v.Step > 0))); }
    }

    [Fact] public void ARefusedUpdateLeavesEverythingAsItWas()
    {
        var lib = Fresh(); string before = string.Join("|", lib.Plans.Select(p => p.S.Id)) + lib.Loadouts.Operators.Count; var m = Json.Clone(lib.Map("bank")!); m.Checked = "2027-01-01"; m.Sites[0].Strategies[0].Id = lib.Map("oregon")!.Sites[0].Strategies[0].Id; Assert.NotEmpty(lib.Apply(Json.Write(m))); Assert.Equal(before, string.Join("|", lib.Plans.Select(p => p.S.Id)) + lib.Loadouts.Operators.Count);
    }

    // ---- What the pages rest on ----
    [Fact] public void EveryExerciseNamedInTheLessonsExists()
    {
        foreach (var r in RoleKind.All) Assert.True(Exercise.Of(r.Drill, "r6siege") != null, r.Id + " " + r.Drill); foreach (var g in Practice.Doc.Games) foreach (var p in g.Plans) if (!string.IsNullOrEmpty(p.Link)) Assert.True(Exercise.Of(p.Link, g.Id) != null, p.Id + " " + p.Link); foreach (var s in Skills.All) Assert.NotNull(Exercise.Of("aim:" + s, "cs2")); Assert.Equal("audio/whichfloor", Exercise.Of("audio:floor")!.Value.Link); Assert.Null(Exercise.Of("audio:nothing")); Assert.Null(Exercise.Of("aim:nothing"));
    }
    [Fact] public void AboveMeansAbove()
    {
        int n = 0; foreach (var m in Lib.Maps) { int Lv(string room) => m.Floors.FindIndex(f => f.Rooms.Any(r => r.Name == room)); foreach (var l in m.Links.Where(l => l.Kind != "stairs")) Assert.True(Lv(l.To) > Lv(l.From), $"{m.Id}: {l.From}, {l.To}"); for (ulong s = 1; s < 4; s++) foreach (var q in Quiz.Callouts(m, null, s).Where(q => q.Ask.StartsWith("What is directly above "))) { n++; string low = q.Ask["What is directly above ".Length..^1], up = q.Options.MaxBy(o => o.Mark)!.Text; Assert.True(Lv(up) > Lv(low), $"{m.Id}: {q.Ask} {up}"); Assert.StartsWith($"{up} is above {low}", q.Why); } foreach (var (a, b) in Quiz.Pairs(m, null, 5, 60)) if (b.StartsWith("Below ")) Assert.True(Lv(a) < Lv(b[6..]), $"{m.Id}: {a}, {b}"); } Assert.True(n > 100);
    }
    [Fact] public void EverySeatCanBeAskedAboutItsOwnPart()
    {
        foreach (var (m, s, p) in Lib.Plans.Where((_, i) => i % 7 == 0)) { Assert.True(Quiz.Goals(Lib, p).Count >= 3); for (int i = 0; i < p.Team.Count; i++) { var l = Quiz.Duties(Lib, m, s, p, i, 3); Assert.True(l.Count >= 3, $"{p.Id} seat {i}"); Assert.All(l, q => { Assert.Equal(q.Options.Count, q.Options.Select(o => o.Text).Distinct().Count()); Assert.Single(q.Options, o => o.Mark == 3); }); } }
        Assert.DoesNotContain(Lib.Plans.SelectMany(p => Quiz.Goals(Lib, p.S)), g => Lib.Loadouts.Operators.Any(o => o.Name.Length > 3 && g.Contains(": " + char.ToLowerInvariant(o.Name[0]) + o.Name[1..] + " ")));
    }
    [Fact] public void CalloutQuestionsKnowTheirRoomAndNeverRepeatTheAnswer()
    {
        foreach (var m in Lib.Maps) { var rooms = m.Rooms.Select(r => r.Room.Name).ToHashSet(); foreach (var q in Quiz.Callouts(m, null, 2)) { Assert.Contains(q.Room, rooms); Assert.Equal(q.Options.Count, q.Options.Select(o => o.Text).Distinct().Count()); Assert.Single(q.Options, o => o.Mark == 3); } foreach (var s in m.Sites) Assert.Superset(s.Rooms.ToHashSet(), Quiz.Around(m, s)); }
        Assert.True(Quiz.Short("CCTV")); Assert.True(Quiz.Short("VIP")); Assert.False(Quiz.Short("Bar")); Assert.False(Quiz.Short("1"));
    }
    [Fact] public void TheBoardShowsOnlyUtilityTheInstructionsName()
    {
        Assert.Equal(new[] { "Drone" }, Board.Tools("Drone Kitchen and look below")); Assert.Contains("Smoke", Board.Tools("Throw two smokes")); Assert.Empty(Board.Tools("Hold the undroned angle")); foreach (var (m, s, p) in Lib.Plans.Where((_, i) => i % 11 == 0)) { var b = new Board(m, s, p); int last = 0; for (int i = 0; i < b.Steps.Count; i++) { var u = b.Used(i); int n = u.Sum(x => x.Value.Count); Assert.True(n >= last); last = n; Assert.All(u.Keys, k => Assert.InRange(k, 0, b.Nodes.Count - 1)); } }
    }
    [Fact] public void TheBestDecisionIsNotAlwaysTheFirstAnswer()
    {
        var first = new int[4]; int n = 0; foreach (var (m, s) in Lib.Sites) foreach (var q in Quiz.Order(Quiz.Sense(m, s).ToList(), Array.Empty<LearnRecord>(), 20, (ulong)(++n))) { int at = q.Options.FindIndex(o => o.Mark == q.Best); first[Math.Min(3, at)]++; } int all = first.Sum(); Assert.True(first[0] < all * .45, $"{first[0]} of {all}"); Assert.True(first[1] > all * .1 && first[2] > all * .1);
    }
    [Fact] public void AttackersStayOutsideDuringPreparationAndGoWhereTheyAreSent()
    {
        var names = new List<(string, List<string>)> { ("Main Stairs", new() { "Main Stairs" }), ("Vault Lobby", new() { "Vault Lobby" }), ("Server Room", new() { "Server Room", "Server" }), ("Kitchen", new() { "Kitchen" }) };
        Assert.Null(Board.Place("Leave your drone in the corner of Server.", names, true, 0)); Assert.Equal("Vault Lobby", Board.Place("Come down Main Stairs and hold Vault Lobby.", names, true, 1)); Assert.Equal("Kitchen", Board.Place("Go into Kitchen from Main Stairs.", names, true, 2)); Assert.Equal("Vault Lobby", Board.Place("Push from Kitchen into Vault Lobby.", names, true, 2)); Assert.Equal("Vault Lobby", Board.Place("Drone Kitchen, then enter Vault Lobby.", names, true, 1)); Assert.Equal("Server Room", Board.Place("Reinforce Server Room.", names, false, 0));
        foreach (var (m, s, p) in Lib.Plans.Where(x => x.S.Attack)) { var b = new Board(m, s, p); int last = b.Steps.FindLastIndex(x => x.Phase == 0); Assert.All(b.At(last), x => Assert.Null(x)); }
    }
    [Fact] public void ConditionsReadAsSentencesAndSitInTheRightPhase()
    {
        Assert.Equal("If nobody shows", Board.If("Nobody shows.")); Assert.Equal("If the radar is off", Board.If("If the radar is off")); Assert.Equal("If CEO Office is held by two", Board.If("CEO Office is held by two")); Assert.Equal("If Mute is banned", Board.If("Mute is banned"));
        foreach (var (m, s, p) in Lib.Plans) { var b = new Board(m, s, p); Assert.Equal(p.Turns.Count, b.Forks.Count); foreach (var f in b.Forks) { Assert.DoesNotContain("If if", Board.If(f.If), StringComparison.OrdinalIgnoreCase); if (f.If.Contains("planted")) Assert.Equal(3, f.After); } }
    }
    [Fact] public void VerticalQuestionsNeverCallATrueAnswerWrong()
    {
        foreach (var m in Lib.Maps) foreach (var q in Quiz.Callouts(m, null, 5).Where(q => q.Topic == "vertical")) { var near = m.Links.Where(k => k.From == q.Room || k.To == q.Room).SelectMany(k => new[] { k.From, k.To }).ToHashSet(); Assert.All(q.Options.Where(o => o.Mark == 0), o => Assert.DoesNotContain(o.Text, near)); if (q.Ask.Contains("hatch")) foreach (var k in m.Links.Where(k => k.Kind == "hatch" && (k.From == q.Room || k.To == q.Room))) Assert.Contains(k.From == q.Room ? k.To : k.From, q.Typed); }
    }
    [Fact] public void AVideoLinkNeverInventsAMoment() { foreach (var r in Lib.Evidence.Rounds) Assert.Equal(r.At == null ? r.Video : r.Watch, r.Watch); var x = new ProRound { Video = "https://example.com/watch?v=a", At = 90 }; Assert.EndsWith("&t=90s", x.Watch); }
    [Fact] public void FileNamesOfStrategiesStayInTheirFolder() { foreach (var s in new[] { "../x", "a/b", "a\\b", "", "con:x", "a.b" }) Assert.False(Shelf.Plain(s), s); Assert.True(Shelf.Plain("own-12ab")); }

    // ---- Team builder ----
    static TeamAsk Ask(string site, bool atk, int n = 5) => new() { Site = site, Attack = atk, Seats = Enumerable.Range(0, n).Select(i => new Seat { Name = "Player " + (i + 1) }).ToList() };
    [Fact] public void EveryRecommendedTeamIsLegalOnEverySite()
    {
        var t = new TeamBuilder(Lib); Parallel.ForEach(Lib.Sites, s => { foreach (var atk in new[] { true, false }) { var l = t.Build(Ask(s.Site.Id, atk)); Assert.Equal(3, l.Count); foreach (var p in l) { Assert.Equal(5, p.Ops.Distinct().Count()); Assert.All(p.Ops, o => Assert.Equal(atk, Lib.Op(o)!.Attack)); } Assert.True(l[0].Ops.Except(l[1].Ops).Count() >= 2); } });
    }
    [Fact] public void BansLocksAndMissingOperatorsAreRespected()
    {
        var t = new TeamBuilder(Lib); var site = Lib.Map("clubhouse")!.Sites[0].Id; var a = Ask(site, true); a.Bans.AddRange(new[] { "thermite", "hibana" }); a.Seats[2].Lock = "ace"; a.Seats[0].Owns.AddRange(new[] { "sledge", "ash", "buck" }); foreach (var p in t.Build(a)) { Assert.DoesNotContain("thermite", p.Ops); Assert.DoesNotContain("hibana", p.Ops); Assert.Equal("ace", p.Picks.Single(x => x.Seat == 2).Op); Assert.Contains(p.Picks.Single(x => x.Seat == 0).Op, a.Seats[0].Owns); }
        a.Seats[1].Lock = "ace"; Assert.NotEmpty(t.Problems(a)); a.Seats[1].Lock = "mute"; Assert.NotEmpty(t.Problems(a)); a.Seats[1].Lock = "hibana"; Assert.NotEmpty(t.Problems(a));
    }
    [Fact] public void TheSameTeamQuestionGetsTheSameAnswer() { var t = new TeamBuilder(Lib); var a = Ask(Lib.Sites.First().Site.Id, false); Assert.Equal(t.Build(a)[0].Ops, t.Build(a)[0].Ops); }
    [Fact] public void OperatorAdviceNeverSuggestsWhatCannotBePicked() { var t = new TeamBuilder(Lib); foreach (var s in Lib.Sites.Take(20)) { var l = t.Recommend(new() { Site = s.Site.Id, Attack = true, Team = { "thermite", "thatcher" }, Bans = { "ace" } }); Assert.True(l.Count >= 5); Assert.DoesNotContain(l, x => x.Op is "thermite" or "thatcher" or "ace" || !Lib.Op(x.Op)!.Attack); Assert.All(l.Take(5), x => Assert.NotEmpty(x.Parts)); } }

    // ---- Questions ----
    static void Good(Question q) { Assert.True(q.Options.Count >= 2, q.Id); Assert.False(string.IsNullOrWhiteSpace(q.Ask + q.State), q.Id); Assert.Equal(q.Options.Count, q.Options.Select(o => o.Text).Distinct().Count()); Assert.True(q.Best > 0, q.Id); Assert.DoesNotContain(q.Options, o => o.Text.Contains('{') || o.Good.Contains('{') || o.Bad.Contains('{')); Assert.DoesNotContain('{', q.Ask + q.State + q.Why + q.More + q.Flip); }
    [Fact] public void EveryQuestionHasOneBestAnswer()
    {
        foreach (var (m, s) in Lib.Sites) { foreach (var q in Quiz.Site(m, s)) { Good(q); Assert.Equal(1, q.Options.Count(o => o.Mark == q.Best)); } foreach (var q in Quiz.Sense(m, s)) Good(q); }
        foreach (var m in Lib.Maps) { var l = Quiz.Callouts(m, null, 5); Assert.NotEmpty(l); foreach (var q in l) { Good(q); Assert.Equal(1, q.Options.Count(o => o.Mark == q.Best)); } foreach (var q in Comms.Moments(m, 7)) Good(q); } foreach (var q in Quiz.Operators(Lib, null, 3)) Good(q);
    }
    [Fact] public void ChangingSituationsReallyChange() { foreach (var d in Situations.All) { var l = Enumerable.Range(1, 40).Select(i => Situations.Make(d, (ulong)i)).ToList(); foreach (var q in l) Good(q); if (d.Vars.Count > 0) Assert.True(l.Select(q => q.State).Distinct().Count() > 1, d.Id); } }
    [Fact] public void TypedCalloutsForgiveSpellingButNotMeaning() { Assert.True(Quiz.Same("cctv room", new[] { "CCTV Room" })); Assert.True(Quiz.Same("Kitchn", new[] { "Kitchen" })); Assert.False(Quiz.Same("garage", new[] { "Kitchen" })); Assert.False(Quiz.Same("", new[] { "Kitchen" })); }
    [Fact] public void CallsAreMarkedByTheirParts() { var t = Comms.Build(Lib.Map("bank")!, 4); Assert.Equal(1, t.Judge(t.Who, t.Where, t.Doing, t.Sure).Mark, 6); Assert.True(t.Judge(t.Who, (t.Where + 1) % t.Rooms.Count, t.Doing, t.Sure).Mark < t.Judge(t.Who, -1, t.Doing, t.Sure).Mark); }
    [Fact] public void AWrongAnswerComesBackFirst() { var (m, s) = Lib.Sites.First(); var all = Quiz.Site(m, s).ToList(); var log = all.Select((q, i) => new LearnRecord { Item = q.Id, Kind = "quiz", Mark = i == 2 ? 0 : 1 }).ToList(); Assert.Equal(all[2].Id, Quiz.Order(all, log, all.Count, 1)[0].Id); }

    // ---- What the player keeps ----
    [Fact] public void FavouritesNotesAndResultsSurviveARestart()
    {
        var s = new Shelf(new Store(dir), Lib); s.Star("map/bank"); s.Note("site/x", "Watch the hatch"); s.Collect("Ranked", "map/bank"); s.Add(new() { Kind = "quiz", Item = "a", Mark = .5 }); s.Add(new() { Kind = "practice", Mark = double.NaN, Typed = true }); s.Visit("op/ash"); s.Save();
        var t = new Shelf(new Store(dir), Lib); Assert.True(t.Starred("map/bank")); Assert.Equal("Watch the hatch", t.State.Notes["site/x"]); Assert.Contains("map/bank", t.State.Collections["Ranked"]); Assert.Equal(2, t.Log.Count); Assert.Equal(0, t.Log[1].Mark); File.AppendAllText(Path.Combine(dir, "learn", "log.jsonl"), "0000 {broken\n"); Assert.Equal(2, new Shelf(new Store(dir), Lib).Log.Count);
    }
    static OwnStrategy Mine() { var (m, s, p) = Lib.Plans.First(); var q = Json.Clone(p); q.Id = "own-test"; q.Evidence = "original"; q.Refs.Clear(); return new() { Map = m.Id, Site = s.Id, Plan = q, Season = "Y11S4" }; }
    [Fact] public void OwnStrategiesAreSavedSharedAndChecked()
    {
        var s = new Shelf(new Store(dir), Lib); s.SaveOwn(Mine(), Lib); s.LoadOwn(Lib); Assert.Single(s.Own); var t = Json.Write(s.Own[0]); Assert.Equal(t, Json.Write(OwnStrategy.Parse(t, Lib))); Assert.Throws<InvalidDataException>(() => OwnStrategy.Parse(t.Insert(1, "\"exec\":\"x\","), Lib));
        var o = Mine(); o.Plan.Evidence = "tournament"; Assert.NotEmpty(OwnStrategy.Check(o, Lib)); o = Mine(); o.Plan.Team[1].Op = o.Plan.Team[0].Op; Assert.NotEmpty(OwnStrategy.Check(o, Lib)); o = Mine(); o.Plan.Id = Lib.Plans.First().S.Id; Assert.Throws<InvalidDataException>(() => s.SaveOwn(o, Lib)); o = Mine(); o.Plan.Id = "../../evil"; Assert.NotEmpty(OwnStrategy.Check(o, Lib));
    }

    // ---- Getting better ----
    [Fact] public void RoutinesFillTheirTimeForEveryGoalWithoutAnyHistory() { foreach (var g in Improve.Goals) foreach (var n in Improve.Lengths) { var l = Improve.Plan(new() { Goal = g.Id, Minutes = n, Map = "bank", Site = Lib.Map("bank")!.Sites[0].Id, Op = "ash" }, Array.Empty<RunRecord>(), Array.Empty<AudioRecord>(), Array.Empty<LearnRecord>(), Lib); Assert.True(l.Count > 0, g.Id); Assert.True(l.Sum(x => x.Minutes) is var t && t >= n * .6 && t <= n + 1, $"{g.Id} asked {n}, got {t}"); if (g.Id is "all" or "aim" or "siege") Assert.Equal(l.Count, l.Select(x => x.Link).Distinct().Count()); } }
    [Fact] public void NoWeaknessIsClaimedWithoutResults() => Assert.Empty(Improve.Find(Array.Empty<RunRecord>(), Array.Empty<AudioRecord>(), Array.Empty<LearnRecord>(), Lib));
    [Fact] public void MeasuredAndTypedResultsAreNeverMixed()
    {
        var log = new List<LearnRecord>(); for (int i = 0; i < 8; i++) log.Add(new() { Kind = "quiz", Map = "bank", Mark = i < 4 ? 0 : 1, When = $"2027-01-0{i + 1}T10:00:00" }); log.Add(new() { Kind = "practice", Map = "bank", Mark = .1, Typed = true, When = "2027-01-09T10:00:00" }); List<StatLine> L(string k) => Breakdown.Of("map", k, Array.Empty<RunRecord>(), Array.Empty<AudioRecord>(), log, (_, k) => k);
        var a = Assert.Single(L("know")); Assert.Equal(8, a.Runs); Assert.Equal(50, a.Mean, 6); Assert.Equal(100, a.Change!.Value, 6); Assert.Equal(1, Assert.Single(L("typed")).Runs); Assert.Empty(L("aim"));
    }
    [Fact] public void InGamePracticeExistsForEverySeat() { Assert.Equal(8, Practice.Doc.Games.Count); foreach (var (m, s, p) in Lib.Plans.Where((_, i) => i % 9 == 0)) { for (int i = 0; i < 5; i++) { var g = Practice.Solo(m, s, p, i, Lib); Assert.True(g.Minutes > 0); Assert.Contains("<h1>", Practice.Sheet(m, s, p, i, Lib, "<b>x</b>")); Assert.DoesNotContain("<b>x</b>", Practice.Sheet(m, s, p, i, Lib, "<b>x</b>")); } Assert.NotEmpty(Practice.Five(m, s, p, Lib).Parts()); } }
}
