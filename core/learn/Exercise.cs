using Arcminute.Core.Audio;
using Arcminute.Core.Maps;

namespace Arcminute.Core.Learn;

/// <summary>Turns the short exercise names used in the learning content into a page that exists. Every use goes through here, so a name that leads nowhere is found by the content check.</summary>
public static class Exercise
{
    /// <summary>Where an exercise opens from a page about a game. From the Siege section every exercise opens in its Siege map version.</summary>
    public static string Link(string id, string game = "") => game == SiegeDrills.Game && SiegeDrills.KeyOf(id) != null && !SiegeDrills.Owned(id) ? "siege/" + id : id.Contains('/') ? "preset/" + id : AudioDrills.Find(id) != null ? "audio/" + id : "drill/" + id;
    /// <summary>"audio:floor" is a listening skill, "aim:burst" an aim skill for a game, and anything else the id of one exercise.</summary>
    public static (string Link, string Name)? Of(string key, string game = "")
    {
        if (key.StartsWith("aim:"))
        {
            string k = key[4..]; if (!Skills.All.Contains(k)) return null; var d = Catalogue.Packs.Where(p => p.Id == game || p.Id == "shared").OrderBy(p => p.Id == game ? 0 : 1).Concat(Catalogue.Packs).SelectMany(p => p.Drills).FirstOrDefault(d => d.Skill == k && (game != SiegeDrills.Game || SiegeDrills.KeyOf(d.Id) != null)); return d == null ? null : (Link(d.Id, game), d.Name);
        }
        if (key.StartsWith("audio:")) { string k = key[6..]; key = k switch { "direction" => "partition", "floor" => "whichfloor", "distance" => "nearfar", "moving" => "follow", "route" => "routes", _ => k }; return AudioDrills.Find(key) is { } a ? (Link(key, game), a.Name) : null; }
        return AudioDrills.Find(key) is { } b ? (Link(key, game), b.Name) : Catalogue.Find(key) is { } f ? (Link(key, game), f.Drill.Name) : AudioGames.Preset(key) is { } q ? (Link(key, game), q.Name) : null;
    }
}
