using System.Text;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>Maps the player built or imported. Each is one checked data file in the player's own folder.</summary>
public static class MapFiles
{
    public static string Folder => Path.Combine(App.Store.Root, "maps"); static string At(string id) => Path.Combine(Folder, id + OwnMap.Ext); static readonly UTF8Encoding U = new(false);
    public static void Load()
    {
        Directory.CreateDirectory(Folder); foreach (var e in EnvLibrary.User) { EnvLibrary.Forget(e.Id); MapSounds.Forget(e.Id); SiegeDrills.Forget(e.Id); EnvLibrary.Remove(e.Id); } foreach (var f in Directory.EnumerateFiles(Folder, "*" + OwnMap.Ext).OrderBy(f => f, StringComparer.Ordinal)) try { Put(Read(f)); } catch (Exception e) { App.Store.Warnings.Add($"{Path.GetFileName(f)}: {e.Message.Split('\n')[0]}"); }
    }
    static OwnMap Read(string f) { if (new FileInfo(f).Length > OwnMap.MaxText) throw new InvalidDataException("This map file is too large."); return OwnMap.Parse(File.ReadAllText(f, U)); }
    static readonly object spots = new(); static string Spots(string id) => Path.Combine(Folder, id + ".places");
    static void Put(OwnMap m) { EnvLibrary.Forget(m.Env.Id); MapSounds.Forget(m.Env.Id); SiegeDrills.Forget(m.Env.Id); if (m.Mesh() is { } t) EnvLibrary.AddMesh(m.Env.Id, t); EnvLibrary.Add(m.Env); SiegeDrills.Forget(m.Env.Id); SiegeDrills.Keep = d => { if (Mine(d.Env)) try { lock (spots) Store.WriteAtomic(Spots(d.Env), U.GetBytes(Json.Write(d))); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }; if (File.Exists(Spots(m.Env.Id)) && new FileInfo(Spots(m.Env.Id)).Length < 1 << 20) try { if (!SiegeDrills.Remember(Json.Parse<PlaceDoc>(File.ReadAllText(Spots(m.Env.Id), U)))) File.Delete(Spots(m.Env.Id)); } catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException or IOException or UnauthorizedAccessException) { } }
    public static bool Mine(string id) => EnvLibrary.User.Any(e => e.Id == id);
    /// <summary>The stored file, with its model. An unsaved description can replace the one inside.</summary>
    public static OwnMap Get(string id) => Read(At(id));
    /// <summary>Checks a map, writes it and puts it into the app. Everything that shows it reads the new version from then on.</summary>
    public static void Save(OwnMap m)
    {
        if (m.Env.Map is { } i) i.Scale.Status = ScaleRule.Status(i.Scale); var e = OwnMap.Check(m.Env); if (e.Count > 0) throw new InvalidDataException(string.Join("\n", e.Take(4))); var c = OwnMap.Parse(Json.Write(m)); _ = new EnvInst(c.Env, null, false, false); Directory.CreateDirectory(Folder); Store.WriteAtomic(At(c.Env.Id), U.GetBytes(Json.Write(c))); Put(c); Packs(); Learn.Reindex();
    }
    /// <summary>Moves the player's own exercises along when a map gets another scale. Returns how many could not follow.</summary>
    public static int Rescaled(string id, double f)
    {
        int bad = 0; foreach (var p in App.UserPacks.Where(p => p.Drills.Any(d => d.Env == id)).ToList()) { var q = Json.Clone(p); foreach (var d in q.Drills.Where(d => d.Env == id)) { OwnMap.Rescale(d, f); d.V++; } try { App.Store.SavePack(q); } catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { bad += q.Drills.Count(d => d.Env == id); } }
        foreach (var s in App.Audio.Scenes().Where(s => s.Env == id)) { OwnMap.Rescale(s, f); try { App.Audio.SaveScene(s); } catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { bad++; } } Packs(); Learn.Reindex(); return bad;
    }
    public static void Delete(string id) { File.Delete(At(id)); File.Delete(At(id) + ".bak"); File.Delete(Spots(id)); File.Delete(Spots(id) + ".bak"); EnvLibrary.Remove(id); EnvLibrary.Forget(id); MapSounds.Forget(id); SiegeDrills.Forget(id); Packs(); Learn.Reindex(); }
    /// <summary>Exercises on a map that is gone wait in their pack and come back with the map.</summary>
    static void Packs() => App.UserPacks = App.Store.UserPacks();
    /// <summary>Adds a map file from somebody else under a new id when that id is taken.</summary>
    public static string Add(string file) { var m = Read(file); if (EnvLibrary.Find(m.Env.Id) != null) { m.Env.Id = OwnMap.NewId(); if (m.Env.Mesh != null) m.Env.Mesh = m.Env.Id + ".tri"; } Save(m); return m.Env.Id; }
    /// <summary>An editable copy of any environment.</summary>
    public static OwnMap Copy(string id) { if (Mine(id)) { var o = Get(id); o.Env.Id = OwnMap.NewId(); if (o.Env.Mesh != null) o.Env.Mesh = o.Env.Id + ".tri"; o.Env.Name = Short(o.Env.Name) + " (copy)"; return o; } var d = Json.Clone(EnvLibrary.Find(id) ?? throw new InvalidDataException("This map is not installed.")); d.Id = OwnMap.NewId(); d.Name = Short(d.Name) + " (copy)"; d.Map ??= new() { Games = { "custom" }, Licence = "MIT, original work", Scale = new() { Status = "original" } }; d.Map.Source = $"Changed from {EnvLibrary.Find(id)!.Name}, an original Arcminute map."; return new() { Env = d }; } static string Short(string s) => s.Length > 50 ? s[..50] : s;
    /// <summary>A small building to start from: one room with a door to a yard.</summary>
    public static OwnMap Fresh() => new() { Env = new() { Id = OwnMap.NewId(), Name = "New map", About = "Made in the map editor.", Ambience = "outdoor", Noise = -50, Rooms = { new() { Id = "yard", Name = "Yard", Box = new double[] { -12, 0, -14, 12, 8, 0 }, Wall = "concrete", Floor = "concrete", Ceil = "concrete", Open = new() { "x0", "x1", "z0", "top" } }, new() { Id = "room1", Name = "Room 1", Box = new double[] { -5, 0, 0, 5, 3, 8 }, Wall = "plaster", Floor = "wood", Ceil = "concrete" } }, Doors = { new() { Id = "door1", Name = "Front door", Kind = "door", At = new double[] { 0, 0, 0 }, N = "z", W = 1.1, H = 2.1, A = "yard", B = "room1" } }, Stands = { new() { Id = "start", At = new double[] { 0, 0, -8 }, Yaw = 0 } }, Map = new() { Games = { "custom" }, Setting = "Your own", By = "You", Licence = "Your own work", Source = "Made in the Arcminute map editor.", Scale = new() { Status = "original", Note = "Built in metres in the editor." } } } };
}
