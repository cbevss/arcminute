using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

/// <summary>Every saved run in one list, aim and listening together.</summary>
public partial class ReplaysScreen : LearnPage
{
    static string kind = "", game = "", map = ""; static bool best; sealed record Row_(string Name, string When, double Score, string Kind, string Game, string Map, string Sub, Action Watch, Action Drop);
    public static void Watch(RunRecord r, Action? back = null) { back ??= Links.Return; try { App.Go(new ReplayScreen(App.Store.LoadReplay(r.Id), r, -1, back), false); } catch (InvalidDataException e) { App.Toast(e.Message); } }
    public static void For(string env) { kind = game = ""; map = env; App.Open("replays"); }
    static IEnumerable<Row_> Rows()
    {
        foreach (var x in App.Store.History) if (x.HasReplay) { var r = x; string m = r.Drill.StartsWith("map.") ? r.Drill.Split('.')[1] : ""; yield return new(r.DrillName, r.When, r.Summary.Score / 10, "aim", m != "" ? MapHub.GameOf(m) : r.Game, m, $"{Skills.Label(r.Skill)}, {r.Level.ToString().ToLowerInvariant()}", () => Watch(r), () => App.Store.DeleteReplay(r.Id)); }
        foreach (var x in App.Audio.History) if (x.HasReplay) { var r = x; var d = AudioDrills.Find(r.Drill); string m = EnvLibrary.Find(r.Env)?.Map != null ? r.Env : ""; yield return new(r.Name, r.When, r.Score, d?.Both == true ? "both" : "audio", m != "" ? MapHub.GameOf(m) : r.Game, m, r.Kind == "benchmark" ? "Benchmark" : AudioDrills.LevelName(r.Level), () => AudioFlow.Replay(r, Links.Return), () => App.Audio.DropReplay(r.Id)); }
    }
    public override void _Ready() { Frame("Replays", "Watch any run again from your own eyes, from outside or from above", "page/replays"); Fill(); }
    void Fill()
    {
        Body.Clear(); var all = Rows().ToList(); if (all.Count == 0) { Body.Add(Head("No replays yet"), Note(App.Store.Settings.SaveReplays ? "Every run you finish is saved here, on this computer." : "Saving replays is switched off in Settings, under Data."), Ui.Button("Choose an exercise", () => Links.Open("maphub/exercises"), "Outline")); return; }
        var kinds = new[] { "", "aim", "audio", "both" }; var games = all.Select(r => r.Game).Where(g => g != "").Distinct().OrderBy(MapHub.GameName).ToList(); var maps = all.Select(r => r.Map).Where(m => m != "").Distinct().OrderBy(AudioFlow.EnvName).ToList(); if (!games.Contains(game)) game = ""; if (!maps.Contains(map)) map = "";
        Body.Add(Ui.Flow(12, Ui.Choice(new[] { "Every kind", "Aim", "Listening", "Combined" }, Array.IndexOf(kinds, kind), i => { kind = kinds[i]; Fill(); }, 170), games.Count < 2 ? null : Ui.Choice(games.Select(MapHub.GameName).Prepend("Every game").ToList(), games.IndexOf(game) + 1, i => { game = i == 0 ? "" : games[i - 1]; Fill(); }, 220), maps.Count == 0 ? null : Ui.Choice(maps.Select(AudioFlow.EnvName).Prepend("Every place").ToList(), maps.IndexOf(map) + 1, i => { map = i == 0 ? "" : maps[i - 1]; Fill(); }, 220), Ui.Choice(new[] { "Newest first", "Best first" }, best ? 1 : 0, i => { best = i == 1; Fill(); }, 170)));
        var l = all.Where(r => (kind == "" || r.Kind == kind) && (game == "" || r.Game == game) && (map == "" || r.Map == map)); l = best ? l.OrderByDescending(r => r.Score) : l.OrderByDescending(r => r.When, StringComparer.Ordinal); var list = l.ToList(); if (list.Count == 0) Body.Add(Note("No replays match."));
        foreach (var x in list.Take(80)) { var r = x; Body.Add(Ui.Row(16, Ui.Text($"{r.Score:0}", Ui.T.Reading).Min(64), Ui.Col(0, Ui.Text(r.Name, Ui.T.Strong).Trim(), Ui.Text($"{Fmt.When(r.When)}. {r.Sub}{(r.Map != "" ? ". " + AudioFlow.EnvName(r.Map) : "")}", Ui.T.Body, Look.Muted).Trim()).Grow(), Ui.Button("Watch", r.Watch), Ask.Button("Delete", "Delete this replay? The score stays.", "Delete replay", () => { r.Drop(); Fill(); })), Ui.Rule()); } if (list.Count > 80) Body.Add(Note($"Showing 80 of {list.Count}. Narrow the list to see others."));
    }
}
