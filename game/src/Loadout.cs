using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>The gun and sight for a drill. Every start screen offers them, and each drill remembers its own choice.</summary>
public static class Loadout
{
    public const string Own = "own"; public sealed record Glass(string Id, string Name, double Zoom);
    static readonly Glass[] plain = { new("1.5", "1.5x sight", 1.5), new("2.5", "2.5x sight", 2.5), new("4.0", "4.0x sight", 4), new("6.0", "6.0x sight", 6) };
    /// <summary>The sights of the player's game with the sensitivity from the setup. Games without a list get a few common magnifications.</summary>
    public static IReadOnlyList<Glass> Sights(PlayerProfile p) => p.Game is { Sights.Count: > 0 } g ? g.Sights.Select(s => new Glass(s.Id, s.Name + (s.Model == "unknown" ? "" : $", {Fmt.Num(p.SightValue(s))}"), Math.Clamp(Adapter.ZoomOf(s, p.VFov), Guns.MinZoom, Guns.MaxZoom))).ToList() : plain;

    static string Id(DrillDef d) { if (Core.Maps.SiegeDrills.Root(d.Id) is var root && root != d.Id) return root; int i = d.Id.IndexOf(".side_", StringComparison.Ordinal); return i > 0 ? d.Id[..i] : d.Id; }
    /// <summary>What a gun of this game starts with. Drills the player built keep the weapon they were given until another is chosen.</summary>
    static string Start(DrillDef? d) => d != null && Catalogue.Find(Id(d)) == null && !d.Id.StartsWith("own.") ? "" : Guns.Lists.FirstOrDefault(l => l.Game == App.Me().GameId)?.Start ?? "";
    static string Gun(DrillDef? d, GunPick k) => k.Gun == Own ? "" : Guns.Find(k.Gun) != null ? k.Gun : Start(d);
    public static GunPick Pick(DrillDef d) { var s = App.Store.Settings; if (s.Picks.TryGetValue(Id(d), out var k)) return k; k = Copy(s.LastGun); if (Start(d) == "") k.Gun = Catalogue.Find(Id(d)) == null ? Own : k.Gun; return k; }
    static GunPick Copy(GunPick k, bool sight = false) => new() { Gun = k.Gun, Barrel = k.Barrel, Grip = k.Grip, Sight = sight ? k.Sight : "" };
    public static Kit? For(DrillDef d, GunPick? k = null)
    {
        d = d.Base ?? d; k ??= Pick(d); var kit = new Kit(); if (Guns.Takes(d) && Gun(d, k) is { Length: > 0 } g) { kit.Gun = g; kit.Barrel = Guns.Barrels.Any(b => b.Id == k.Barrel) ? k.Barrel : ""; kit.Grip = Guns.Grips.Any(b => b.Id == k.Grip) ? k.Grip : ""; }
        return Sighted(kit, k);
    }
    static Kit? Sighted(Kit kit, GunPick k) { if (Sights(App.Me()).FirstOrDefault(s => s.Id == k.Sight) is { } q) { kit.Sight = q.Id; kit.Zoom = q.Zoom; } return kit.Empty ? null : kit; }

    // Listening rounds that end with a shot. They remember their choice in the same way.
    static string Id(Core.Audio.AudioSpec s) { var o = s.Source ?? s; return "ear:" + (o.Scene?.Id ?? (o.Preset != "" ? o.Preset : Core.Maps.SiegeDrills.Root(o.Drill))); }
    public static GunPick Pick(Core.Audio.AudioSpec s) => App.Store.Settings.Picks.TryGetValue(Id(s), out var k) ? k : Copy(App.Store.Settings.LastGun);
    public static Kit? For(Core.Audio.AudioSpec s, GunPick? k = null) { if (s.Bench || !s.Shoots) return null; k ??= Pick(s); var kit = new Kit(); if (Gun(null, k) is { Length: > 0 } g) { kit.Gun = g; kit.Barrel = Guns.Barrels.Any(b => b.Id == k.Barrel) ? k.Barrel : ""; kit.Grip = Guns.Grips.Any(b => b.Id == k.Grip) ? k.Grip : ""; } return Sighted(kit, k); }
    public static Kit? With(Core.Audio.AudioSpec s, string gun) { var k = Copy(Pick(s), true); k.Gun = gun == "" ? Own : gun; return For(s, k); }
    public static void Keep(Core.Audio.AudioSpec s, GunPick k) { App.Store.Settings.Picks[Id(s)] = k; App.Store.Settings.LastGun = Copy(k); App.Store.SaveSettings(); }
    // Sixth Sense takes any gun and sight, and remembers them like a drill does.
    public static GunPick Sixth() => App.Store.Settings.Picks.TryGetValue("sixth", out var k) ? k : Copy(App.Store.Settings.LastGun); public static void KeepSixth(GunPick k) { App.Store.Settings.Picks["sixth"] = k; App.Store.Settings.LastGun = Copy(k); App.Store.SaveSettings(); }
    public static Kit? ForSixth(GunPick? held = null) { var k = held ?? Sixth(); var kit = new Kit(); if (Gun(null, k) is { Length: > 0 } g) { kit.Gun = g; kit.Barrel = Guns.Barrels.Any(b => b.Id == k.Barrel) ? k.Barrel : ""; kit.Grip = Guns.Grips.Any(b => b.Id == k.Grip) ? k.Grip : ""; } return Sighted(kit, k); }
    /// <summary>What a run holds, as a choice that can be changed.</summary>
    public static GunPick Held(Kit? k, GunPick last) => new() { Gun = k is { Gun.Length: > 0 } ? k.Gun : Own, Barrel = k is { Gun.Length: > 0 } ? k.Barrel : last.Barrel, Grip = k is { Gun.Length: > 0 } ? k.Grip : last.Grip, Sight = k?.Sight ?? "" };
    /// <summary>The drill with one particular gun, or its own for an empty name. Everything else stays as the player chose it.</summary>
    public static Kit? With(DrillDef d, string gun) { var k = Copy(Pick(d), true); k.Gun = gun == "" ? Own : gun; return For(d, k); }
    /// <summary>The gun carried while walking through a map.</summary>
    public static GunDef? Carried => Guns.Find(Gun(null, App.Store.Settings.LastGun)); public static Recoil? CarriedRecoil => Carried is { } g ? Guns.Of(g, App.Store.Settings.LastGun.Barrel, App.Store.Settings.LastGun.Grip) : null;
    public static void Keep(DrillDef? d, GunPick k) { var s = App.Store.Settings; if (d != null) s.Picks[Id(d)] = k; if (d == null || Guns.Takes(d)) s.LastGun = Copy(k); App.Store.SaveSettings(); }

    static Control Named(string name, Control c) => Ui.Col(3, Ui.Text(name, Ui.T.Small, Look.Muted), c);
    /// <summary>Kind of gun, then the gun. An empty name is the drill's own weapon.</summary>
    public static IEnumerable<Control> GunChoice(string gun, Action<string> set, string own = "The drill's own", bool named = true)
    {
        Control Named(string name, Control c) => named ? Loadout.Named(name, c) : c;
        var all = Guns.Lists.SelectMany(l => l.Guns).ToList(); var types = all.Select(g => g.Type).Distinct().ToList(); var now = Guns.Find(gun); yield return Named("Weapon", Ui.Choice(types.Prepend(own).ToList(), now == null ? 0 : 1 + types.IndexOf(now.Type), i => set(i == 0 ? "" : all.First(g => g.Type == types[i - 1]).Id), 210));
        if (now != null) { var l = all.Where(g => g.Type == now.Type).ToList(); yield return Named("Gun", Ui.Choice(l.Select(g => g.Name).ToList(), l.IndexOf(now), i => set(l[i].Id), 210)); }
    }
    /// <summary>Every choice for one drill, or for drills in general when none is given.</summary>
    public static Control Row(DrillDef? d, GunPick k, Action<GunPick> set, bool sight = true, string own = "The drill's own", float wide = 900, string bare = "The drill's own")
    {
        d = d?.Base ?? d; bool takes = d == null || Guns.Takes(d); string gun = takes ? Gun(d, k) : ""; void Do(Action<GunPick> f) { var n = Copy(k, true); f(n); set(n); } var row = Ui.Flow(14); if (takes) foreach (var c in GunChoice(gun, g => Do(n => n.Gun = g == "" ? Own : g), own)) row.AddChild(c); else row.AddChild(Named("Weapon", Ui.Text($"{d!.Weapons[0].Name}, part of this drill", Ui.T.Body).Min(210, 38)));
        if (sight) { var l = Sights(App.Me()); double z = d == null ? 0 : Guns.OwnZoom(d); row.AddChild(Named("Sight", Ui.Choice(l.Select(s => s.Name).Prepend(d == null ? bare : z > 1 ? $"The drill's own, {z:0.0#}x" : d.Weapons.Any(w => w.Ads) ? "The drill's own" : "Hipfire").ToList(), 1 + l.ToList().FindIndex(s => s.Id == k.Sight), i => Do(n => n.Sight = i == 0 ? "" : l[i - 1].Id), 210))); }
        if (gun != "") { row.AddChild(Named("Barrel", Ui.Choice(Guns.Barrels.Select(b => b.Id == "" ? "Nothing" : b.Name).ToList(), Math.Max(0, Array.FindIndex(Guns.Barrels, b => b.Id == k.Barrel)), i => Do(n => n.Barrel = Guns.Barrels[i].Id), 180))); row.AddChild(Named("Grip", Ui.Choice(Guns.Grips.Select(b => b.Id == "" ? "Nothing" : b.Name).ToList(), Math.Max(0, Array.FindIndex(Guns.Grips, b => b.Id == k.Grip)), i => Do(n => n.Grip = Guns.Grips[i].Id), 180))); }
        return Ui.Col(8, row, Guns.Find(gun) is { } g2 ? Ui.Text(About(g2, k), Ui.T.Small, Look.Muted, true, wide) : null);
    }
    static string About(GunDef g, GunPick k) { double up = Guns.Barrels.FirstOrDefault(b => b.Id == k.Barrel) is { Name: not null } b ? b.Up : 1; up *= Guns.Grips.FirstOrDefault(x => x.Id == k.Grip) is { Name: not null } p ? p.Up : 1; return $"{g.Rpm:0} rounds a minute, {g.Mag} in the magazine, " + (g.Back > 0 ? $"kicks up {g.First * up:0.0}° a shot." : $"climbs {g.Climb * up:0.0}° a shot."); }
}
