using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>
/// Lays a strategy over a building that can be walked through. The rooms of the plan are matched by name when the player brought their own copy of the map.
/// In any other building every match is a stand-in for learning the order of the jobs, and the window says so.
/// </summary>
public partial class PlanWalkBox : Overlay
{
    static string env = ""; readonly SiegeMap m; readonly SiegeSite s; readonly Strategy p; readonly Board b; readonly List<string> need; Button go = null!; protected override float Width => 980;
    public PlanWalkBox(SiegeMap map, SiegeSite site, Strategy plan) { m = map; s = site; p = plan; b = new(m, s, p); need = s.Rooms.Concat(b.Steps.Where(x => x.Stand != null).Select(x => x.Stand!)).Distinct().ToList(); }
    static List<(string Id, string Name, int Level)> Rooms(EnvDef e) => EnvQuiz.Levels(e).SelectMany((l, i) => l.Rooms.Select(r => (r.Id, $"{r.Name}, {l.Name.ToLowerInvariant()}", i))).ToList();
    static string Plain(string t) => new(t.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    /// <summary>Rooms of the building that carry the name of a room of the plan.</summary>
    Dictionary<string, string> ByName(EnvDef e)
    {
        var o = new Dictionary<string, string>(); var all = EnvQuiz.Levels(e).SelectMany(l => l.Rooms).ToList(); foreach (var n in need) { var names = m.Rooms.Where(r => r.Room.Name == n).SelectMany(r => r.Room.Alt.Prepend(r.Room.Name)).Select(Plain).ToHashSet(); if (all.Find(r => names.Contains(Plain(r.Name))) is { } hit) o[n] = hit.Id; } return o;
    }
    /// <summary>Gives every room without a match one of its own, on the matching floor when the building has one.</summary>
    void Rest(EnvDef e, Dictionary<string, string> on)
    {
        var free = Rooms(e).Where(r => !on.ContainsValue(r.Id)).ToList(); var floors = m.Floors.Select(f => f.Id).ToList(); var used = need.Select(n => floors.IndexOf(m.Rooms.First(r => r.Room.Name == n).Floor.Id)).Distinct().OrderBy(x => x).ToList();
        foreach (var n in need) { if (on.ContainsKey(n)) continue; if (free.Count == 0) free = Rooms(e); if (free.Count == 0) return; int lv = used.IndexOf(floors.IndexOf(m.Rooms.First(r => r.Room.Name == n).Floor.Id)); int at = free.FindIndex(r => r.Level == lv); if (at < 0) at = 0; on[n] = free[at].Id; free.RemoveAt(at); }
    }
    protected override void Fill()
    {
        var maps = EnvLibrary.Maps.OrderBy(e => MapFiles.Mine(e.Id) ? 0 : 1).ThenByDescending(e => MapFiles.Mine(e.Id) ? ByName(e).Count : 0).ThenBy(e => MapHub.GameOf(e.Id) == "r6siege" ? 0 : 1).ThenByDescending(e => EnvQuiz.Levels(e).Count).ThenBy(e => e.Name).ToList(); if (maps.All(e => e.Id != env)) env = maps[0].Id; var e = EnvLibrary.Find(env)!; string key = $"{m.Id}|{env}"; var st = Learn.Shelf.State;
        if (!st.Places.TryGetValue(key, out var on)) { if (MapFiles.Mine(env)) on = ByName(e); else on = new(); } foreach (var k in on.Keys.Where(k => on[k] != "" && e.Rooms.All(r => r.Id != on[k])).ToList()) on.Remove(k);
        // An empty entry is a room the player left out. A room without an entry is new here, since another plan of this map did not need it.
        if (MapFiles.Mine(env)) foreach (var (k, r) in ByName(e)) on.TryAdd(k, r); else Rest(e, on); bool None() => need.All(n => on.GetValueOrDefault(n, "") == ""); var rooms = Rooms(e); void Keep() { st.Places[key] = on; Learn.Shelf.Save(); go.Disabled = None(); } void Again() { Box.Clear(); Fill(); }
        int named = ByName(e).Count(x => on.GetValueOrDefault(x.Key) == x.Value); string say = MapFiles.Mine(env) ? named == need.Count ? "Every room of the plan was found by name." : $"{named} of {need.Count} rooms were found by name. Choose the others below, or leave them out." : $"{e.Name} is an original building, not {m.Name}. Its rooms stand in for the real ones, so you learn who does what and in which order, not the real layout.";
        var g = Ui.Grid(2, 24, 6); foreach (var n in need) { var q = n; g.AddChild(Ui.Text(n + (s.Rooms.Contains(n) ? " (bomb site)" : ""), Ui.T.Body).Grow()); int at = rooms.FindIndex(r => r.Id == on.GetValueOrDefault(n)); g.AddChild(Ui.Choice(rooms.Select(r => r.Name).Prepend("Leave out").ToList(), at + 1, i => { if (i == 0) on[q] = ""; else on[q] = rooms[i - 1].Id; Keep(); }, 420)); } var sc = Ui.Scroll(g); sc.CustomMinimumSize = new(0, Math.Min(360, 50 * need.Count + 10));
        go = Ui.Button("Start walking", () => Go_(e, on), "Primary"); go.Disabled = None();
        Box.Add(Ui.Text("Walk through the plan", Ui.T.Head), Ui.Row(14, Ui.Text("Building", Ui.T.Body, Look.Muted), Ui.Choice(maps.Select(x => x.Name + (MapFiles.Mine(x.Id) ? " (yours)" : "")).ToList(), maps.FindIndex(x => x.Id == env), i => { env = maps[i].Id; Again(); }, 340), Ui.Button("Fill the gaps", () => { foreach (var n in need) if (on.GetValueOrDefault(n) == "") on.Remove(n); Rest(e, on); Keep(); Again(); }, "Quiet", "Chooses a stand-in for every room that has none"), Ui.Button("Match by name again", () => { st.Places.Remove(key); Learn.Shelf.Save(); Again(); }, "Quiet")), Ui.Text(say, Ui.T.Body, Look.Muted, true, 900), sc, Ui.Row(12, go, Ui.Button("Close", Close, "Quiet")));
    }
    void Go_(EnvDef e, Dictionary<string, string> on)
    {
        go.Disabled = true; go.Text = "Finding places to stand"; App.Later(() => Spots(e, on), t =>
        {
            if (!IsInsideTree()) return; if (!t.IsCompletedSuccessfully || t.Result.Count == 0) { go.Disabled = false; go.Text = "Start walking"; App.Toast("Nobody can stand in the chosen rooms. Choose others."); return; } var at = t.Result; string id = p.Id;
            var plan = new RoamScreen.Plan { Name = p.Name, Note = MapFiles.Mine(e.Id) ? $"{m.Name}, {s.Name}, in your own map." : $"{m.Name}, {s.Name}. Rooms of {e.Name} stand in for the real ones.", Done = () => Links.Open($"plan/{id}/board") }; foreach (var x in b.Steps.Where(x => !x.Say)) { bool ok = x.Stand != null && at.TryGetValue(x.Stand, out _); plan.Steps.Add((Board.Clock[x.Phase].Name, Learn.Lib.OpName(p.Team[x.Seat].Op), x.Text, ok ? at[x.Stand!].P : null, ok ? MapFiles.Mine(e.Id) || at[x.Stand!].Name == x.Stand ? x.Stand! : $"{x.Stand} (here {at[x.Stand!].Name})" : x.Stand ?? (p.Attack && x.Phase == 0 ? "Outside, with a drone" : ""))); }
            Close(); RoamScreen.With(plan); if (plan.Steps.Find(x => x.At != null).At is { } first) RoamScreen.StartAt(first, 0); App.Go(new RoamScreen(e.Id, plan.Done), false);
        });
    }
    /// <summary>A place to stand in each chosen room, as near to its middle as possible.</summary>
    static Dictionary<string, (Vec3 P, string Name)> Spots(EnvDef e, Dictionary<string, string> on)
    {
        var nav = Nav.Of(e.Id); var env = nav.E; var o = new Dictionary<string, (Vec3, string)>(); foreach (var (n, id) in on) { var r = env.Rooms.FirstOrDefault(r => r.D.Id == id); if (r == null) continue; var mid = new Vec3((r.Lo.X + r.Hi.X) / 2, r.Lo.Y, (r.Lo.Z + r.Hi.Z) / 2); int best = -1; double d = 1e9; for (int i = 0; i < nav.P.Count; i++) if (nav.Room[i] == r.I && (nav.P[i] - mid).Length is var q && q < d) { d = q; best = i; } if (best >= 0) o[n] = (nav.P[best], r.D.Name); } return o;
    }
}
