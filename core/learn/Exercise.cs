using Arcminute.Core.Audio;

namespace Arcminute.Core.Learn;

/// <summary>Turns the short exercise names used in the learning content into a page that exists. Every use goes through here, so a name that leads nowhere is found by the content check.</summary>
public static class Exercise
{
    /// <summary>"audio:floor" is a listening skill, "aim:burst" an aim skill for a game, and anything else the id of one exercise.</summary>
    public static (string Link, string Name)? Of(string key, string game = "")
    {
        if (key.StartsWith("aim:"))
        {
            string k = key[4..]; if (!Skills.All.Contains(k)) return null; var d = Catalogue.Packs.Where(p => p.Id == game || p.Id == "shared").OrderBy(p => p.Id == game ? 0 : 1).Concat(Catalogue.Packs).SelectMany(p => p.Drills).FirstOrDefault(d => d.Skill == k); return d == null ? null : ("drill/" + d.Id, d.Name);
        }
        if (key.StartsWith("audio:")) { string k = key[6..]; key = k switch { "direction" => "partition", "floor" => "whichfloor", "distance" => "nearfar", "moving" => "follow", "route" => "routes", _ => k }; return AudioDrills.Find(key) is { } a ? ("audio/" + key, a.Name) : null; }
        return AudioDrills.Find(key) is { } b ? ("audio/" + key, b.Name) : Catalogue.Find(key) is { } f ? ("drill/" + key, f.Drill.Name) : null;
    }
}
