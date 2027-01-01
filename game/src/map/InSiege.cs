using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
using Godot;

namespace Arcminute.Game;

/// <summary>
/// The one way Siege exercises get their map. Every start of a run goes through App.Play, AudioFlow.Play or SixthFlow.Play, and those ask here, so no
/// menu can start a Siege exercise anywhere else.
/// </summary>
public static class InSiege
{
    static SiegeSettings S => App.Store.Settings.Siege; static readonly Dictionary<string, Area> next = new();
    public static MapWant Want(string key) => S.Want.TryGetValue(key, out var w) ? w : new();
    public static void Keep(string key, MapWant w) { S.Want[key] = w; next.Remove(key); App.Store.SaveSettings(); }
    /// <summary>A playlist may visit another Siege map with every step. Otherwise each exercise uses the map chosen for it.</summary>
    public static MapWant? Tour => S.Rotate ? new() : null;
    /// <summary>Called when a run opens on a Siege map, so "last map" is always the one just played and the next random map is another one.</summary>
    public static void Went(Area a) { next.Remove(a.Key); if (S.Last != a.Env) { S.Last = a.Env; App.Store.SaveSettings(); } }
    /// <summary>The same exercise where it would be played now: on its Siege map when it belongs to Siege, unchanged otherwise.</summary>
    public static DrillDef Shown(DrillDef d) => SiegeDrills.Owned(d.Id) && Peek("aim:" + d.Id) is { } a ? SiegeDrills.Find(a.Id)!.Value.Drill : d;
    public static AudioSpec Shown(AudioSpec s) => s.Scene == null && !s.Drill.StartsWith("map.") && SiegeDrills.Owned(s.Preset) && Peek("ear:" + s.Preset) is { } a ? SiegeDrills.Into(s, a) : s;
    public static Control TourChoice() { var t = Ui.Toggle("Another Siege map for every step", S.Rotate, v => { S.Rotate = v; App.Store.SaveSettings(); }); t.TooltipText = "When it is off, each exercise uses the map chosen for it"; return t; }
    public static bool AnySiege(IEnumerable<string> ids) => ids.Any(SiegeDrills.Owned);

    static (Area? Area, string Why) Pick(string key, MapWant w, string level, SixthSetup? own) => SiegeDrills.Choose(key, w, S.Last, S.Favourite, App.NewSeed(), level, own, S.Last);
    static bool Quick(string key, MapWant w, string level, SixthSetup? own) { string env = w.Mode switch { "map" => w.Env, "last" => S.Last, "favourite" => S.Favourite, _ => "" }; return (env == "" || !SiegeDrills.IsSiege(env) || SiegeDrills.Ready(key, env, level, own)) && (own == null || env != "" && SiegeDrills.Ready(key, env, level, own)); }
    /// <summary>The place the next start will use, so a page can show it beforehand. Nothing while a map still has to be searched, or when it has no place.</summary>
    public static Area? Peek(string key, string level = "intermediate", SixthSetup? own = null)
    {
        if (next.TryGetValue(key, out var a)) { if (SiegeDrills.Ready(key, a.Env, level, own) && SiegeDrills.Areas(key, a.Env, level, own).Contains(a)) return a; next.Remove(key); } var w = Want(key); if (!Quick(key, w, level, own)) return null; var (r, _) = Pick(key, w, level, own); if (r != null) next[key] = r; return r;
    }
    /// <summary>Looks for the place in the background, so a page stays usable meanwhile. Afterwards Peek knows it.</summary>
    public static async void Seek(string key, string level, SixthSetup own, Action then) { var w = Want(key).Copy(); own = Json.Clone(own); try { var (a, _) = await System.Threading.Tasks.Task.Run(() => Pick(key, w, level, own)); if (a != null && Json.Write(w) == Json.Write(Want(key))) next[key] = a; } catch (Exception e) { GD.PrintErr(e.GetBaseException()); } then(); }
    /// <summary>Works out the place for a run and goes on with it. An imported map is searched in the background the first time.</summary>
    public static void Find(string key, Action<Area> then, Action back, string level = "intermediate", SixthSetup? own = null, MapWant? want = null)
    {
        if (want == null && Peek(key, level, own) is { } p) { Use(p, ""); return; } var w = want ?? Want(key);
        void Use(Area a, string why) { if (why != "") App.Toast(why); then(a); }
        void Done((Area? Area, string Why) r) { if (r.Area is { } a) Use(a, r.Why); else App.Go(new NoPlace(key, r.Why, level, own, a => Use(a, ""), back), false); }
        if (Quick(key, w, level, own)) { Done(Pick(key, w, level, own)); return; }
        var wait = new Waiting(EnvLibrary.Find(w.Mode == "map" ? w.Env : w.Mode == "last" ? S.Last : S.Favourite)?.Name ?? "", back); App.Go(wait, false); wait.Work = System.Threading.Tasks.Task.Run(() => Pick(key, w, level, own)); wait.Then = Done;
    }
    /// <summary>The place of a run that is already on a Siege map, or nothing.</summary>
    public static Area? Of(string id) { if (SiegeDrills.KeyOfBuilt(id) is not { } key) return null; var env = id[4..id.IndexOf(SiegeDrills.Mark, StringComparison.Ordinal)]; var a = SiegeDrills.Ready(key, env) ? SiegeDrills.Areas(key, env).FirstOrDefault(x => x.Id == id) : null; if (a != null) return a; var at = key.StartsWith("aim:") ? Catalogue.Find(id) is { } f ? f.Drill.Rig.At.Append(f.Drill.Rig.Yaw).ToArray() : null : AudioDrills.Find(id) is { } d && EnvLibrary.Find(env)?.Stands.Find(s => s.Id == d.Stand) is { } s ? new[] { s.At[0], s.At[1], s.At[2], s.Yaw } : null; if (at == null) return null; var e = EnvLibrary.Find(env)!; var (r, fl) = SiegeDrills.FloorAt(e, Vec3.Of(at[..3])); return new(key, env, id, r?.Id ?? "", r?.Name ?? e.Name, fl, at); }
    public static string MapName(string env) => EnvLibrary.Find(env)?.Name ?? env;
    public static string Say(Area a) => $"{MapName(a.Env)}, {a.Name}{(a.Floor == "" || a.Floor == a.Name ? "" : ", " + a.Floor.ToLowerInvariant())}";

    // ---- The choice itself ----
    /// <summary>Map, floor and place for one exercise. Every change is kept for this exercise and shown at once.</summary>
    public static Control Row(string key, Area? now, Action<Area?> moved, string level = "intermediate", SixthSetup? own = null)
    {
        var w = Want(key); var maps = SiegeDrills.Maps.OrderBy(e => MapFiles.Mine(e.Id) ? 1 : 0).ThenBy(e => e.Name).ToList(); var ids = new List<(string Mode, string Env, string Name)> { ("random", "", "Random Siege map"), ("last", "", S.Last == "" ? "Last map" : "Last map, " + MapName(S.Last)) }; if (S.Favourite != "" && SiegeDrills.IsSiege(S.Favourite)) ids.Add(("favourite", "", "Favourite, " + MapName(S.Favourite))); ids.AddRange(maps.Select(e => ("map", e.Id, e.Name + (MapFiles.Mine(e.Id) ? ", imported" : "")))); int cur = ids.FindIndex(x => x.Mode == w.Mode && (w.Mode != "map" || x.Env == w.Env)); if (cur < 0) cur = 0;
        void Go(MapWant n) { Keep(key, n); var (a, _) = Quick(key, n, level, own) ? Pick(key, n, level, own) : (null, ""); if (a != null) next[key] = a; moved(a); } static Control Named(string name, Control c) => Ui.Col(3, Ui.Text(name, Ui.T.Small, Look.Muted), c);
        var row = Ui.Flow(14, Named("Map", Ui.Choice(ids.Select(x => x.Name).ToList(), cur, i => Go(new() { Mode = ids[i].Mode, Env = ids[i].Env }), 290))); string env = now?.Env ?? (w.Mode == "map" ? w.Env : "");
        if (env != "" && SiegeDrills.Ready(key, env, level, own) && SiegeDrills.Areas(key, env, level, own) is { Count: > 0 } all)
        {
            var mine = w.Mode == "map" && w.Env == env ? w : new() { Env = env }; var floors = all.Select(a => a.Floor).Where(f => f != "").Distinct().ToList(); if (floors.Count > 1) row.AddChild(Named("Floor", Ui.Choice(floors.Prepend("Any floor").ToList(), floors.IndexOf(mine.Floor) + 1, i => Go(new() { Mode = "map", Env = env, Floor = i == 0 ? "" : floors[i - 1] }), 180))); var on = all.Where(a => mine.Floor == "" || a.Floor == mine.Floor).ToList();
            row.AddChild(Named("Area", Ui.Choice(on.Select(a => a.Name).Prepend("Best for this exercise").ToList(), on.FindIndex(a => a.Name == mine.Place) + 1, i => Go(new() { Mode = "map", Env = env, Floor = mine.Floor, Place = i == 0 ? "" : on[i - 1].Name }), 240))); bool fav = S.Favourite == env; row.AddChild(Named(" ", Ui.Button(fav ? "Favourite map" : "Make favourite", () => { S.Favourite = fav ? "" : env; App.Store.SaveSettings(); moved(now); }, "Quiet", fav ? "Take it off again" : "Then Favourite can be chosen for any exercise"))); if (w.Mode == "random") row.AddChild(Named(" ", Ui.Button("Another map", () => { S.Last = env; Go(w.Copy()); }, "Quiet")));
        }
        return Ui.Col(6, row, Ui.Text(now != null ? "You start in " + Say(now) + "." : w.Mode == "map" ? $"{MapName(w.Env)} is searched for a good place when you start." : "", Ui.T.Small, Look.Muted));
    }
    /// <summary>The floor plan with the place marked.</summary>
    public static Control Plan(Area a, float w = 400, float h = 300) { var m = new EnvMap { CustomMinimumSize = new(w, h), MouseFilter = Control.MouseFilterEnum.Ignore, FocusMode = Control.FocusModeEnum.None, Names = w > 480 }; m.Show(EnvInst.Get(a.Env)); m.Follow(Vec3.Of(a.At[..3])); if (a.Room != "") m.Sel = a.Room; m.Marks.Add(new(Vec3.Of(a.At[..3]), "You", "me", a.At[3])); return m; }
    /// <summary>A start screen over the real place: words on the left, the view and the floor plan on the right.</summary>
    public static Control Veil(Control c, Area a)
    {
        var g = new Gradient { Offsets = new[] { 0f, .5f, 1f }, Colors = new[] { new Color(Look.Ink, .93f), new Color(Look.Ink, .8f), new Color(Look.Ink, .3f) } }; var bg = new TextureRect { Texture = new GradientTexture2D { Gradient = g, Width = 256, Height = 4, FillTo = new(1, 0) }, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = Control.MouseFilterEnum.Ignore }; bg.SetAnchorsPreset(Control.LayoutPreset.FullRect); c.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var plan = Ui.W(1000) < 900 ? null : Plan(a, 380, 290); if (plan != null) { plan.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd; plan.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; } var m = Ui.Pad(Ui.Row(30, c, plan), 140, 0, 60, 60); m.SetAnchorsPreset(Control.LayoutPreset.FullRect); return new Control().Add(bg, m);
    }
}

/// <summary>Shown while an imported map is searched for a place.</summary>
public partial class Waiting : Control
{
    readonly string map; readonly Action back; public System.Threading.Tasks.Task<(Area? Area, string Why)>? Work; public Action<(Area?, string)>? Then; bool gone; public Waiting(string map, Action back) { this.map = map; this.back = back; }
    public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); AddChild(AudioRunner.Veil(Ui.Col(14, Ui.Text("Finding a place", Ui.T.Title), Ui.Text($"{(map == "" ? "The Siege maps are" : map + " is")} searched for places that suit this exercise. This happens once and can take up to a minute.", Ui.T.Lead, Look.Muted, true, 760), Ui.Gap(0, 8), Ui.Button("Leave", () => { gone = true; back(); }, "Outline")), 1)); }
    public override void _Process(double d) { if (gone || Work is not { IsCompleted: true } w) return; gone = true; if (w.IsFaulted) { App.Toast("The map could not be searched."); GD.PrintErr(w.Exception?.GetBaseException()); back(); } else Then?.Invoke(w.Result); }
}
/// <summary>The chosen map has no place for an exercise. Other Siege maps are offered, never a room from elsewhere.</summary>
public partial class NoPlace : Control
{
    readonly string key, why, level; readonly SixthSetup? own; readonly Action<Area> then; readonly Action back; public NoPlace(string key, string why, string level, SixthSetup? own, Action<Area> then, Action back) { this.key = key; this.why = why; this.level = level; this.own = own; this.then = then; this.back = back; }
    public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); var others = Ui.Flow(12); foreach (var e in SiegeDrills.Maps.Where(e => SiegeDrills.Ready(key, e.Id, level, own))) if (SiegeDrills.Areas(key, e.Id, level, own) is { Count: > 0 } l) others.AddChild(Ui.Button(e.Name, () => then(l[0]))); AddChild(AudioRunner.Veil(Ui.Col(14, Ui.Text(SiegeDrills.NameOf(key), Ui.T.Title), Ui.Text(why, Ui.T.Lead, null, true, 760), others.GetChildCount() > 0 ? Ui.Text("It can be played on these Siege maps:", Ui.T.Body, Look.Muted) : null, others, Ui.Gap(0, 8), own != null && SiegeDrills.Maps.Any(e => SiegeDrills.Doc(e.Id) != null && !SiegeDrills.Ready(key, e.Id, level, own)) ? Ui.Button("Look on the other Siege maps", () => InSiege.Find(key, then, back, level, own, new()), "Primary") : null, Ui.Button("Leave", back, "Outline")), 1)); }
}
