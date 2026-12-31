namespace Arcminute.Core.Learn;

// Siege learning content. Data only: every type here is read from a file in data/siege or from an installed content update.

public sealed class IfDo { public string If { get; set; } = ""; public string Do { get; set; } = ""; }
public sealed class OpWhy { public string Op { get; set; } = ""; public string Why { get; set; } = ""; }
public sealed class SourceRef { public string Id { get; set; } = ""; public string Url { get; set; } = ""; public string Kind { get; set; } = "guide"; public string Claim { get; set; } = ""; public string Accessed { get; set; } = ""; }

public sealed class RoomName { public string Name { get; set; } = ""; public List<string> Alt { get; set; } = new(); public string? Note { get; set; } }
public sealed class FloorDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public List<RoomName> Rooms { get; set; } = new(); }
/// <summary>Two rooms that belong together across floors. From is always the lower one, so "above" means that To lies above From.</summary>
public sealed class FloorLink { public string From { get; set; } = ""; public string To { get; set; } = ""; public string Kind { get; set; } = "above"; public string? Note { get; set; } }

public sealed class SiegeMap
{
    public const string Current = "arcminute.siege-map/1"; public string Schema { get; set; } = Current; public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string About { get; set; } = ""; public string Version { get; set; } = "";
    public List<FloorDef> Floors { get; set; } = new(); public List<FloorLink> Links { get; set; } = new(); public List<string> Spawns { get; set; } = new(); public List<SiegeSite> Sites { get; set; } = new(); public List<SourceRef> Sources { get; set; } = new(); public List<string> Unsure { get; set; } = new(); public string Checked { get; set; } = "";
    public IEnumerable<(FloorDef Floor, RoomName Room)> Rooms => Floors.SelectMany(f => f.Rooms.Select(r => (f, r)));
}
public sealed class SiegeSite
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Floor { get; set; } = ""; public List<string> Rooms { get; set; } = new(); public string Overview { get; set; } = ""; public List<string> Key { get; set; } = new();
    public AttackGuide Attack { get; set; } = new(); public DefendGuide Defend { get; set; } = new(); public SiteOps Ops { get; set; } = new(); public List<HearDef> Audio { get; set; } = new(); public List<QuizDef> Quiz { get; set; } = new(); public List<SenseDef> Sense { get; set; } = new(); public List<Strategy> Strategies { get; set; } = new();
    public IEnumerable<Strategy> Side(bool attack) => Strategies.Where(s => s.Attack == attack);
}
public sealed class AttackGuide
{
    public string Plan { get; set; } = ""; public string Intel { get; set; } = ""; public string Entry { get; set; } = ""; public string Utility { get; set; } = ""; public string Breach { get; set; } = ""; public string Vertical { get; set; } = ""; public string Flank { get; set; } = ""; public string Time { get; set; } = ""; public string Plant { get; set; } = ""; public string Post { get; set; } = ""; public string Switch { get; set; } = ""; public string Solo { get; set; } = "";
    public List<string> Mistakes { get; set; } = new(); public List<IfDo> Counter { get; set; } = new();
    public IEnumerable<(string Title, string Text)> Parts => new[] { ("The plan", Plan), ("Finding out what they have", Intel), ("Getting in", Entry), ("Clearing gadgets", Utility), ("Breaching", Breach), ("From above and below", Vertical), ("Watching the flank", Flank), ("Using the clock", Time), ("Planting", Plant), ("After the plant", Post), ("When to change plan", Switch) };
}
public sealed class WallDef { public string What { get; set; } = ""; public string Why { get; set; } = ""; public string Who { get; set; } = ""; }
public sealed class DefendGuide
{
    public string Plan { get; set; } = ""; public List<WallDef> Walls { get; set; } = new(); public string Openings { get; set; } = ""; public string Hatches { get; set; } = ""; public string Vertical { get; set; } = ""; public string Intel { get; set; } = ""; public string Deny { get; set; } = ""; public string Area { get; set; } = ""; public string Roam { get; set; } = ""; public string Anchor { get; set; } = ""; public string Late { get; set; } = ""; public string Retake { get; set; } = ""; public string Solo { get; set; } = "";
    public List<string> Mistakes { get; set; } = new(); public List<IfDo> Adapt { get; set; } = new();
    public IEnumerable<(string Title, string Text)> Parts => new[] { ("The plan", Plan), ("Rotations and sightlines", Openings), ("Hatches", Hatches), ("Above and below", Vertical), ("Information", Intel), ("Stopping the breach", Deny), ("Slowing the push", Area), ("Roaming", Roam), ("Anchoring", Anchor), ("The last thirty seconds", Late), ("Retaking", Retake) };
}
public sealed class SiteOps { public List<OpWhy> Attack { get; set; } = new(); public List<OpWhy> Defend { get; set; } = new(); public List<OpWhy> Side(bool attack) => attack ? Attack : Defend; }
public sealed class HearDef { public string Hear { get; set; } = ""; public string Means { get; set; } = ""; public string Do { get; set; } = ""; }
public sealed class QuizDef { public string Q { get; set; } = ""; public List<string> Options { get; set; } = new(); public int Right { get; set; } public string Why { get; set; } = ""; }
public sealed class SenseOption { public string Do { get; set; } = ""; public string Good { get; set; } = ""; public string Bad { get; set; } = ""; /// <summary>3 best here, 2 reasonable, 1 poor, 0 loses the round.</summary>
    public int Mark { get; set; } }
public sealed class SenseDef { public string Side { get; set; } = "attack"; public string? Topic { get; set; } public string State { get; set; } = ""; public string Ask { get; set; } = ""; public List<SenseOption> Options { get; set; } = new(); public string More { get; set; } = ""; public string Flip { get; set; } = ""; }

public sealed class BanSwap { public string Op { get; set; } = ""; public string Swap { get; set; } = ""; public string Change { get; set; } = ""; }
public sealed class Member
{
    public string Op { get; set; } = ""; public string Role { get; set; } = ""; public string Also { get; set; } = ""; public string Gear { get; set; } = ""; public string Job { get; set; } = ""; public string Prep { get; set; } = ""; public string Early { get; set; } = ""; public string Mid { get; set; } = ""; public string Late { get; set; } = ""; public string Say { get; set; } = ""; public string Alt { get; set; } = ""; public string Swap { get; set; } = "";
    public string Phase(int i) => i switch { 0 => Prep, 1 => Early, 2 => Mid, _ => Late };
}
public sealed class Strategy
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Named { get; set; } = "arcminute"; public string Side { get; set; } = "attack"; public string Style { get; set; } = "ranked"; public int Level { get; set; } = 1; public string Evidence { get; set; } = "original"; public List<string> Refs { get; set; } = new(); public string Basis { get; set; } = "";
    public string Summary { get; set; } = ""; public string Needs { get; set; } = ""; public string Prep { get; set; } = ""; public string Early { get; set; } = ""; public string Mid { get; set; } = ""; public string Late { get; set; } = ""; public List<IfDo> Turns { get; set; } = new(); public List<string> Say { get; set; } = new(); public List<string> Mistakes { get; set; } = new(); public string Beat { get; set; } = ""; public string Planb { get; set; } = "";
    public string Why { get; set; } = ""; public string Weak { get; set; } = ""; public string Good { get; set; } = ""; public List<BanSwap> Bans { get; set; } = new(); public List<Member> Team { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public bool Attack => Side == "attack"; public string Phase(int i) => i switch { 0 => Prep, 1 => Early, 2 => Mid, _ => Late };
    public static readonly string[] Phases = { "Preparation", "Early round", "Mid round", "Late round" };
}

/// <summary>What a claim rests on. Shown on every strategy.</summary>
public sealed record EvidenceKind(string Id, string Name, string Means)
{
    public static readonly EvidenceKind[] All =
    {
        new("tournament", "Tournament verified", "Seen directly in an official match record."), new("explained", "Professional explanation", "Explained in public by a named professional player or coach."), new("adaptation", "Competitive adaptation", "Our own plan, built on a documented competitive round or approach."),
        new("ranked", "Ranked recommendation", "Supported by a credible current ranked guide."), new("original", "Arcminute original", "Our own plan for practice. Nobody else has endorsed it."), new("historical", "Historical", "Belongs to an older patch or map version."), new("review", "Needs review", "May be out of date, or lacks support."),
    };
    public static EvidenceKind Get(string id) => All.FirstOrDefault(e => e.Id == id) ?? All[^1];
}
public sealed record RoleKind(string Id, bool Attack, string Name, string Does, string Done, string Slip, string Fallback, string Drill)
{
    /// <summary>What each role owes the team whatever the site. Done is how to tell it went well, Drill an aim or audio drill that trains it.</summary>
    public static readonly RoleKind[] All =
    {
        new("entry", true, "Primary entry", "Takes the first fight and the first room.", "You opened space, or your team traded you within three seconds.", "Going in before the drone or the flash.", "If you die first, tell the team which angle held you and stop talking.", "r6siege.door_transfer"),
        new("second", true, "Secondary entry", "Follows the entry closely enough to trade.", "Every time the entry fell, you had a shot at the player who did it.", "Standing so far back that the trade is gone.", "If the entry is down, you are the entry. Ask for a new drone first.", "r6siege.two_heights"),
        new("breach", true, "Hard breach", "Stays alive until the main wall or hatch is open.", "The wall opened on time and you were still alive.", "Placing the charge before the denial gadget is gone.", "If the main wall is lost, name the next one at once so the team can move.", "r6siege.slit_hold"),
        new("support", true, "Support", "Carries what the others need: drones, smokes, the defuser.", "Nobody ran out of information or cover.", "Spending every drone in preparation.", "If the plan breaks, your drone decides what happens next.", "r6siege.scope_change"),
        new("flex", true, "Flex", "Fills whatever the round lacks.", "The gap in the plan was covered before anyone asked.", "Copying a job somebody already has.", "Take over the most important job that is now empty.", "r6siege.alternate_lean"),
        new("intel", true, "Intelligence", "Keeps the team's picture of the site up to date.", "The entry always knew the next room.", "Watching a camera while the team walks in blind.", "If your gadget is gone, use drones and sound and say how old the news is.", "audio:direction"),
        new("flank", true, "Flank watch", "Makes sure nobody comes from behind.", "No teammate was shot in the back.", "Leaving the post to join the push.", "If you must move, say which door is now open behind the team.", "r6siege.slit_hold"),
        new("clear", true, "Utility removal", "Removes the gadgets that hold the attack up.", "The push met no gadget it did not know about.", "Clearing gadgets the plan never needed gone.", "If you run short, clear only what covers the plant spot.", "r6siege.two_heights"),
        new("vertical", true, "Vertical control", "Works from the floor above or below.", "Defenders had to leave a power position because of you.", "Opening floor over an empty corner.", "If the floor is contested, hold the stairs and call what you hear.", "audio:floor"),
        new("anchor", false, "Anchor", "Stays on site and lives.", "You were alive and on site in the last thirty seconds.", "Leaving site to chase a kill.", "If the site is split, hold the bomb the attackers can plant on.", "r6siege.slit_hold"),
        new("anchor2", false, "Secondary anchor", "Covers the other bomb and trades the first anchor.", "Both bombs were always watched.", "Holding the same angle as the anchor.", "If the anchor falls, take the safest spot that sees the plant.", "r6siege.two_heights"),
        new("roam", false, "Roamer", "Costs the attackers time away from site.", "They used time or drones on you and you got back.", "Dying far from site in the first minute.", "If you are found, fall back early. Time spent is already a win.", "r6siege.corner_slices"),
        new("shallow", false, "Shallow roamer", "Holds the rooms next to site, then falls back.", "The push arrived late and you were still alive.", "Staying one fight too long.", "If the way back is cut, stay quiet and play for the late flank.", "r6siege.alternate_lean"),
        new("intel", false, "Intelligence", "Keeps cameras alive and calls what they show.", "The team knew where the push was before it came.", "Watching cameras while someone walks up to you.", "If cameras are gone, call sounds and how sure you are.", "audio:direction"),
        new("deny", false, "Breach denial", "Keeps the key reinforced walls shut.", "The key wall opened late, or never.", "Holding the wall so long that you die to a grenade.", "If the wall opens, hold the line of sight it gave them.", "r6siege.slit_hold"),
        new("projectile", false, "Projectile denial", "Protects the gadgets the hold relies on.", "The key gadgets were still up for the final push.", "Placing everything where one drone sees it all.", "If your gadgets are spent, become a second anchor.", "r6siege.two_heights"),
        new("area", false, "Area denial", "Makes the way in slow and painful.", "The push stalled where you wanted it to.", "Using it all in the first minute.", "Save one for the plant, whatever else happens.", "r6siege.door_transfer"),
        new("flex", false, "Flex", "Fills whatever the hold lacks.", "The gap was covered before anyone asked.", "Copying a job somebody already has.", "Take over the most important job that is now empty.", "r6siege.alternate_lean"),
        new("support", false, "Support", "Helps the others set up and stay alive.", "Preparation finished early and nobody was left alone.", "Doing your own setup first.", "If the setup is not done, finish the wall that covers the plant.", "r6siege.scope_change"),
    };
    public static RoleKind? Get(string id, bool attack) => All.FirstOrDefault(r => r.Id == id && r.Attack == attack);
}
public static class Styles { public static readonly (string Id, string Name)[] All = { ("ranked", "Recommended for ranked"), ("coordinated", "Coordinated five-stack"), ("beginner", "Beginner friendly"), ("aggressive", "Aggressive"), ("intel", "Information first"), ("utility", "Utility first"), ("bans", "When common picks are banned") }; public static string Name(string id) => All.FirstOrDefault(a => a.Id == id).Name ?? id; }

// ---- Operators ----
public sealed class Loadout { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Side { get; set; } = ""; public List<string> Tags { get; set; } = new(); public int Health { get; set; } public int Speed { get; set; } public List<string[]> Primary { get; set; } = new(); public List<string[]> Secondary { get; set; } = new(); public List<string> Gadgets { get; set; } = new(); public string Ability { get; set; } = ""; [System.Text.Json.Serialization.JsonIgnore] public bool Attack => Side == "attack"; }
public sealed class LoadoutDoc { public string Schema { get; set; } = ""; public string Season { get; set; } = ""; public string Checked { get; set; } = ""; public string Source { get; set; } = ""; public List<Loadout> Operators { get; set; } = new(); }
public sealed class GearWhen { public string G { get; set; } = ""; public string When { get; set; } = ""; }
public sealed class OpChange { public string Op { get; set; } = ""; public string Change { get; set; } = ""; }
public sealed class OperatorGuide
{
    public string Id { get; set; } = ""; public string Does { get; set; } = ""; public string Role { get; set; } = ""; public List<string> Others { get; set; } = new(); public int Aim { get; set; } public int Team { get; set; } public int Solo { get; set; } public int Five { get; set; } public List<string> Strong { get; set; } = new(); public List<string> Weak { get; set; } = new(); public string Use { get; set; } = ""; public List<GearWhen> Gear { get; set; } = new();
    public List<OpWhy> Pairs { get; set; } = new(); public List<OpWhy> Beats { get; set; } = new(); public List<OpWhy> LosesTo { get; set; } = new(); public List<string> Mistakes { get; set; } = new(); public List<string> Advanced { get; set; } = new(); public List<string> Say { get; set; } = new(); public List<OpChange> Alts { get; set; } = new(); public string? Unsure { get; set; }
}
public sealed class OperatorDoc { public string Schema { get; set; } = ""; public string Season { get; set; } = ""; public string Checked { get; set; } = ""; public List<SourceRef> Sources { get; set; } = new(); public List<OperatorGuide> Operators { get; set; } = new(); }
public sealed class JobDef { public string Id { get; set; } = ""; public string Side { get; set; } = ""; public string Name { get; set; } = ""; public string Short { get; set; } = ""; }
public sealed class JobDoc { public string Schema { get; set; } = ""; public string Note { get; set; } = ""; public List<JobDef> Jobs { get; set; } = new(); public Dictionary<string, Dictionary<string, int>> Operators { get; set; } = new(); }

// ---- Match evidence ----
public sealed class SeenOp { public string Op { get; set; } = ""; public string Who { get; set; } = ""; public string Did { get; set; } = ""; }
public sealed class BanSeen { public string Op { get; set; } = ""; public int? Round { get; set; } }
public sealed class ProRound
{
    public string Id { get; set; } = ""; public string Map { get; set; } = ""; public string Site { get; set; } = ""; public string Event { get; set; } = ""; public string Stage { get; set; } = ""; public string Date { get; set; } = ""; public string Patch { get; set; } = ""; public string Atk { get; set; } = ""; public string Defn { get; set; } = ""; public int Round { get; set; } public string Win { get; set; } = ""; public string How { get; set; } = ""; public string? Plant { get; set; } public List<SeenOp> Seen { get; set; } = new(); public List<BanSeen> Bans { get; set; } = new(); public string? Official { get; set; } public string? Video { get; set; } public string Stats { get; set; } = "";
    /// <summary>Seconds into the video, only when a source gives the time.</summary>
    public int? At { get; set; } /// <summary>The page to watch, at the right moment when it is known.</summary>
    public string? Watch => Video == null ? null : At is { } s ? Video + (Video.Contains('?') ? "&" : "?") + $"t={s}s" : Video; /// <summary>How well the round is documented, and why.</summary>
    public (string Name, string Why) Sure => Official != null && Video != null ? ("High", "The result is on the official match page, the round record names the plays, and the match can be watched.") : Official != null ? ("Medium", "The result is on the official match page and the round record names the plays, but we found no public video.") : ("Low", "Only a statistics page records this round.");
    public string Where => $"{Event}{(Stage == "" ? "" : ", " + Stage.Replace('-', ' '))}, {Date}, round {Round}";
}
public sealed class SiteTally { public string Map { get; set; } = ""; public string Site { get; set; } = ""; public int Rounds { get; set; } public int Attack { get; set; } }
public sealed class EvidenceDoc { public string Schema { get; set; } = ""; public string Checked { get; set; } = ""; public int Reviewed { get; set; } public List<string> Events { get; set; } = new(); public string Note { get; set; } = ""; public List<SiteTally> Tallies { get; set; } = new(); public List<ProRound> Rounds { get; set; } = new(); }

// ---- Catalogue of maps ----
/// <summary>Facts from Ubisoft's own map page.</summary>
public sealed class MapFact { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Place { get; set; } = ""; public string Released { get; set; } = ""; public string Reworked { get; set; } = ""; public List<string> Playlists { get; set; } = new(); public string About { get; set; } = ""; public bool Bomb { get; set; } = true; /// <summary>Played at the two 2026 events we reviewed.</summary>
    public bool Pro { get; set; } public string Url { get; set; } = ""; public bool Ranked => Playlists.Contains("Ranked"); }
public sealed class MapCatalogue { public string Schema { get; set; } = ""; public string Season { get; set; } = ""; public string Checked { get; set; } = ""; public string Source { get; set; } = ""; public List<MapFact> Maps { get; set; } = new(); }
