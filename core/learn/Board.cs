namespace Arcminute.Core.Learn;

/// <summary>
/// The tactical board. It is a diagram, not a map: rooms are grouped by floor and placed by how closely they belong to the site,
/// because we have no permission to redraw the real layouts. Where a player stands comes only from the rooms their instructions name.
/// </summary>
public sealed class Board
{
    public sealed record Node(string Room, string Floor, float X, float Y, bool Site); public sealed record Step(int Phase, int Seat, string Text, string? Room, bool Say, string? Stand = null); /// <summary>One "if this happens" of the plan. After is the phase it clearly belongs to, or -1 when it can happen at any time.</summary>
    public sealed record Fork(int After, string If, string Do);
    public readonly List<Node> Nodes = new(); public readonly List<(int A, int B, string Kind)> Links = new(); public readonly List<Step> Steps = new(); public readonly List<Fork> Forks = new(); public readonly List<string> Floors = new(); public bool Attack; /// <summary>Seconds of a round each phase stands for, for the timeline only.</summary>
    public static readonly (string Name, int Seconds)[] Clock = { ("Preparation", 45), ("Early round", 60), ("Mid round", 70), ("Late round", 50) };

    /// <summary>The rooms a sentence names, longest name first so "Kitchen stairs" is not read as "Kitchen".</summary>
    public static List<string> Mentioned(string text, IReadOnlyList<(string Room, List<string> Names)> rooms) => Found(text, rooms).Select(h => h.Room).Distinct().ToList();
    static List<(int At, string Room)> Found(string text, IReadOnlyList<(string Room, List<string> Names)> rooms)
    {
        var hit = new List<(int At, string Room)>(); var taken = new bool[text.Length + 1]; foreach (var (room, n) in rooms.SelectMany(r => r.Names.Select(n => (r.Room, n))).OrderByDescending(x => x.n.Length).ThenBy(x => x.n, StringComparer.Ordinal)) { for (int i = 0; (i = text.IndexOf(n, i, n.Length <= 3 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) >= 0; i += n.Length) { bool edge = (i == 0 || !char.IsLetterOrDigit(text[i - 1])) && (i + n.Length == text.Length || !char.IsLetterOrDigit(text[i + n.Length])); if (!edge || taken[i] || !char.IsUpper(text[i]) && !char.IsDigit(text[i])) continue; for (int k = i; k < i + n.Length; k++) taken[k] = true; hit.Add((i, room)); } } return hit.OrderBy(h => h.At).ToList();
    }
    static readonly HashSet<string> going = new() { "into", "to", "hold", "holding", "reach", "enter", "take", "clear", "inside", "in", "through" }, notGoing = new() { "door", "doors", "stairs", "hatch", "way", "wall", "next", "close", "listen", "open", "joined", "point", "line", "attention", "route", "window", "back" };
    /// <summary>
    /// Where a player goes, as far as the sentence says: the room it sends them to, not the one it starts with or the one their drone looks at.
    /// Attackers are outside during preparation, whatever rooms their drones visit.
    /// </summary>
    public static string? Place(string text, IReadOnlyList<(string Room, List<string> Names)> rooms, bool attack, int phase)
    {
        if (attack && phase == 0) return null; string? first = null, to = null; foreach (var (at, room) in Found(text, rooms))
        {
            int from = Math.Max(0, Math.Max(text.LastIndexOfAny(new[] { '.', ',', ';', ':' }, Math.Max(0, at - 1)), text.LastIndexOf(" and ", Math.Max(0, at - 1), StringComparison.Ordinal))); var w = text[from..at].ToLowerInvariant().Split(new[] { ' ', ',', '.', ';', ':' }, StringSplitOptions.RemoveEmptyEntries).ToList(); if (w.Any(x => x.StartsWith("drone") || x.StartsWith("camera") || x is "cam" or "cams" or "watch" or "toward" or "towards")) continue; if (w.Contains("from") && !(w[^1] == "into" || w.Count > 1 && w[^1] == "the" && w[^2] == "into") || w.Contains("from") && w.Any(x => x is "wall" or "open" or "shoot" or "look" or "see" or "holes" or "throw")) continue;
            while (w.Count > 0 && w[^1] is "the" or "of") w.RemoveAt(w.Count - 1); first ??= room; bool one = text.IndexOf(". ", 0, at, StringComparison.Ordinal) < 0; if (one && w.Count > 0 && going.Contains(w[^1]) && !(w.Count > 1 && w[^1] == "to" && notGoing.Contains(w[^2]))) to = room;
        }
        return to ?? first;
    }
    /// <summary>The phase a condition clearly speaks about. Anything else can happen at any time.</summary>
    static int When(string s)
    {
        s = " " + s.ToLowerInvariant(); bool Has(params string[] l) => l.Any(x => s.Contains(x)); return Has("preparation", " banned", "before the round") ? 0 : Has("at the start", "first minute", "first thirty", "first seconds") ? 1 : Has("plant", "defuser is", "seconds left", "seconds or less", "late in the round", "last minute", "time is running") ? 3 : -1;
    }
    static readonly HashSet<string> plain = new("The They A An Nobody Two Three Four One Both Someone Somebody You Your No All Only Everyone Everybody Nothing There This That It Its Attackers Defenders Anchors Roamers Drones Shots Traps Holes Mines Devices Time Noise Gas Any Several Neither Either Most Another Their Enemies Opponents Upstairs Downstairs".Split(' '));
    /// <summary>A condition as the start of a sentence: "If they open the wall". Names keep their capital letter.</summary>
    public static string If(string s) { s = s.Trim().TrimEnd('.'); if (s.StartsWith("If ", StringComparison.OrdinalIgnoreCase)) return "If " + s[3..]; if (s.StartsWith("When ", StringComparison.Ordinal)) return s; int e = s.IndexOf(' '); return s.Length > 0 && plain.Contains(e < 0 ? s : s[..e]) ? "If " + char.ToLowerInvariant(s[0]) + s[1..] : "If " + s; }
    public Board(SiegeMap m, SiegeSite s, Strategy p)
    {
        Attack = p.Attack; var names = m.Rooms.Select(r => (r.Room.Name, Names: r.Room.Alt.Where(a => a.Length > 2).Prepend(r.Room.Name).ToList())).ToList(); var floorOf = m.Rooms.ToDictionary(r => r.Room.Name, r => r.Floor.Id); var used = new HashSet<string>(s.Rooms);
        for (int ph = 0; ph < 4; ph++) for (int seat = 0; seat < p.Team.Count; seat++) { var t = p.Team[seat].Phase(ph); var at = Mentioned(t, names); foreach (var r in at) used.Add(r); Steps.Add(new(ph, seat, t, at.FirstOrDefault(), false, Place(t, names, Attack, ph))); if (ph == 1 && p.Team[seat].Say != "") Steps.Add(new(ph, seat, p.Team[seat].Say, null, true)); }
        for (int i = 0; i < p.Turns.Count; i++) Forks.Add(new(When(p.Turns[i].If), p.Turns[i].If, p.Turns[i].Do)); foreach (var t in p.Turns) foreach (var r in Mentioned(t.If + " " + t.Do, names)) used.Add(r); foreach (var k in m.Links) if (s.Rooms.Contains(k.From) || s.Rooms.Contains(k.To)) { used.Add(k.From); used.Add(k.To); }
        Floors.AddRange(m.Floors.Select(f => f.Id).Where(f => used.Any(r => floorOf[r] == f)).OrderByDescending(Level)); foreach (var f in Floors) { var l = used.Where(r => floorOf[r] == f).OrderBy(r => s.Rooms.Contains(r) ? 0 : 1).ThenByDescending(r => Steps.Count(x => x.Room == r)).ThenBy(r => r, StringComparer.Ordinal).ToList(); int n = l.Count, cols = Math.Max(3, (int)Math.Ceiling(n / 2.0)); var order = new List<int>(); for (int k = 0; k < cols; k++) order.Add(cols / 2 + (k % 2 == 0 ? k / 2 : -(k + 1) / 2)); int row0 = f == s.Floor ? 1 : 0; for (int i = 0; i < n; i++) { int c = order[i % cols] , r = i / cols; Nodes.Add(new(l[i], f, (Math.Clamp(c, 0, cols - 1) + 0.5f) / cols, n <= cols ? 0.5f : (r + 0.5f) / (float)Math.Ceiling(n / (double)cols), s.Rooms.Contains(l[i]))); } }
        foreach (var k in m.Links) { int a = Nodes.FindIndex(n => n.Room == k.From), b = Nodes.FindIndex(n => n.Room == k.To); if (a >= 0 && b >= 0) Links.Add((a, b, k.Kind)); }
    }
    static readonly (string Word, string Tag)[] tools = { ("reinforce", "Reinforce"), ("rotation", "Rotation"), ("barricade", "Barricade"), ("deployable shield", "Shield"), ("barbed wire", "Wire"), ("proximity alarm", "Alarm"), ("nitro", "Nitro cell"), ("impact", "Impact"), ("camera", "Camera"), ("drone", "Drone"), ("breach", "Breach"), ("smoke", "Smoke"), ("stun", "Stun"), ("flash", "Stun"), ("claymore", "Claymore"), ("frag", "Frag"), ("trap", "Trap"), ("jammer", "Jammer"), ("plant", "Plant"), ("rappel", "Rappel") };
    /// <summary>The utility a sentence names, in the order of the table.</summary>
    public static List<string> Tools(string text) => tools.Where(t => { for (int i = 0; (i = text.IndexOf(t.Word, i, StringComparison.OrdinalIgnoreCase)) >= 0; i++) if (i == 0 || !char.IsLetter(text[i - 1])) return true; return false; }).Select(t => t.Tag).Distinct().ToList();
    /// <summary>What has been used or placed in each room up to a step, by the players' own instructions.</summary>
    public Dictionary<int, List<string>> Used(int step) { var o = new Dictionary<int, List<string>>(); for (int i = 0; i <= step && i < Steps.Count; i++) if (Steps[i] is { Say: false, Room: { } r } x) { int n = Nodes.FindIndex(z => z.Room == r); if (n < 0) continue; foreach (var t in Tools(x.Text)) { if (!o.TryGetValue(n, out var l)) o[n] = l = new(); if (!l.Contains(t)) l.Add(t); } } return o; }
    static int Level(string f) => f == "B" ? 0 : f[0] - '0';
    /// <summary>Where each player is at a step: the last room their own instructions sent them to, or nothing if they are still outside or no room has been named.</summary>
    public int?[] At(int step) { var a = new int?[5]; for (int i = 0; i <= step && i < Steps.Count; i++) if (Steps[i].Stand is { } r) { int n = Nodes.FindIndex(x => x.Room == r); if (n >= 0) a[Steps[i].Seat] = n; } return a; }
}
