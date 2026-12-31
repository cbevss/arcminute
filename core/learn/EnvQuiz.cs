using Arcminute.Core.Audio;
using Arcminute.Core.Maps;

namespace Arcminute.Core.Learn;

/// <summary>Map knowledge for the training buildings, asked straight from their geometry, so it also works for maps a player made.</summary>
public static class EnvQuiz
{
    public static List<Question> Make(EnvDef d, ulong seed)
    {
        var r = new Rng(seed); var l = new List<Question>(); var rooms = d.Rooms.GroupBy(x => x.Name).Where(g => g.Count() == 1).Select(g => g.First()).ToList(); if (rooms.Count < 4) return l; var by = d.Rooms.ToDictionary(x => x.Id); string Id(string k) => $"env/{d.Id}/{k}"; List<Choice> Mix(string right, IEnumerable<string> wrong, int n = 3) { var w = wrong.Where(x => x != right).Distinct().ToList(); r.Shuffle(w); var o = w.Take(n).Select(x => new Choice(x, 0)).Append(new(right, 3)).ToList(); r.Shuffle(o); return o; } void Add(string id, string topic, string ask, string right, IEnumerable<string> wrong, string why) { var o = Mix(right, wrong); if (o.Count >= 3) l.Add(new() { Id = Id(id), Kind = "callout", Map = d.Id, Topic = topic, Ask = ask, Options = o, Why = why }); }
        var next = new Dictionary<string, HashSet<string>>(); void Join(string a, string b) { if (a == b) return; (next.TryGetValue(a, out var x) ? x : next[a] = new()).Add(b); (next.TryGetValue(b, out var y) ? y : next[b] = new()).Add(a); } foreach (var o in d.Doors) if (o.Kind is "door" or "opening" && o.Walk) Join(o.A, o.B); foreach (var s in d.Stairs) Join(s.A, s.B);
        foreach (var x in rooms) { if (!next.TryGetValue(x.Id, out var n)) continue; var good = n.Select(i => by[i].Name).Where(q => q != x.Name).Distinct().ToList(); var far = rooms.Where(q => q.Id != x.Id && !n.Contains(q.Id)).Select(q => q.Name).ToList(); if (good.Count == 0 || far.Count < 2) continue; var g = good[r.Int(good.Count)]; Add("next/" + x.Id, "vertical", $"Which place can you walk into straight from {x.Name}?", g, far, $"{x.Name} opens onto {string.Join(", ", good)}."); }
        foreach (var a in rooms) foreach (var b in rooms) if (Math.Abs(b.Box[1] - a.Box[4]) < .7 && Math.Min(a.Box[3], b.Box[3]) - Math.Max(a.Box[0], b.Box[0]) > 1.5 && Math.Min(a.Box[5], b.Box[5]) - Math.Max(a.Box[2], b.Box[2]) > 1.5) { var also = rooms.Where(q => q != b && Math.Abs(q.Box[1] - a.Box[4]) < .7 && Math.Min(a.Box[3], q.Box[3]) > Math.Max(a.Box[0], q.Box[0]) && Math.Min(a.Box[5], q.Box[5]) > Math.Max(a.Box[2], q.Box[2])).Select(q => q.Name).ToHashSet(); Add($"above/{a.Id}/{b.Id}", "vertical", $"What is above {a.Name}?", b.Name, rooms.Where(q => q != a && !also.Contains(q.Name)).Select(q => q.Name), $"{b.Name} lies over {a.Name}, so steps there are heard through the ceiling."); }
        var levels = Levels(d); if (levels.Count > 1) foreach (var x in rooms) { string f = levels.First(v => v.Rooms.Contains(x)).Name; Add("floor/" + x.Id, "floors", $"On which level is {x.Name}?", f, levels.Select(v => v.Name), ""); }
        foreach (var s in d.Stairs) Add("stairs/" + s.Id, "vertical", $"Where do the stairs from {by[s.A].Name} lead?", by[s.B].Name, rooms.Where(q => q.Id != s.A && !(next.GetValueOrDefault(s.A)?.Contains(q.Id) ?? false)).Select(q => q.Name), ""); foreach (var h in d.Doors.Where(o => o.Kind == "hatch")) { var (lo, hi) = by[h.A].Box[1] < by[h.B].Box[1] ? (by[h.A], by[h.B]) : (by[h.B], by[h.A]); Add("hatch/" + h.Id, "vertical", $"A hatch in the floor of {hi.Name} drops into which room?", lo.Name, rooms.Where(q => q != hi).Select(q => q.Name), ""); }
        foreach (var q in l) if (q.Why == "") q.Why = $"The answer is {q.Options.First(o => o.Mark == 3).Text}."; r.Shuffle(l); return l;
    }
    /// <summary>The storeys of a place from lowest to highest, with the rooms on each.</summary>
    public static List<(string Name, double Y, List<RoomDef> Rooms)> Levels(EnvDef d)
    {
        var l = new List<(double Y, List<RoomDef> R)>(); foreach (var x in d.Rooms.OrderBy(q => q.Box[1])) { if (l.Count > 0 && x.Box[1] - l[^1].Y < 1.7) l[^1].R.Add(x); else l.Add((x.Box[1], new() { x })); } int ground = 0; for (int i = 0; i < l.Count; i++) if (Math.Abs(l[i].Y) < Math.Abs(l[ground].Y)) ground = i; string N(int i) => (i - ground) switch { 0 => l.Count == 1 ? "Ground" : "Ground level", 1 => "Upper level", -1 => "Lower level", > 1 when i == l.Count - 1 => "Top level", -2 => "Lowest level", var k => k > 0 ? $"Level {k}" : $"Level {k}" }; return l.Select((x, i) => (N(i), x.Y, x.R)).ToList();
    }
}
