using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Arcminute.Core;

/// <summary>A number or a [min, max] pair drawn from the scenario seed.</summary>
[JsonConverter(typeof(SpanConverter))]
public readonly record struct Span(double Min, double Max)
{
    public static implicit operator Span(double v) => new(v, v);
    public double Pick(Rng r) => Max > Min ? r.Range(Min, Max) : Min;
    public double Mid => (Min + Max) / 2;
    public Span Scale(double k) => new(Min * k, Max * k);
}
public sealed class SpanConverter : JsonConverter<Span>
{
    public override Span Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
    {
        if (r.TokenType == JsonTokenType.Number) return r.GetDouble();
        if (r.TokenType != JsonTokenType.StartArray) throw new JsonException("expected a number or [min, max]");
        r.Read(); var a = r.GetDouble(); r.Read(); var b = r.GetDouble(); r.Read();
        if (r.TokenType != JsonTokenType.EndArray || b < a) throw new JsonException("expected [min, max] with min <= max");
        return new(a, b);
    }
    public override void Write(Utf8JsonWriter w, Span v, JsonSerializerOptions o)
    {
        if (v.Min == v.Max) { w.WriteNumberValue(v.Min); return; }
        w.WriteStartArray(); w.WriteNumberValue(v.Min); w.WriteNumberValue(v.Max); w.WriteEndArray();
    }
}

// ---- Authored data. Positions are [right, up, forward] in metres. Unknown members are rejected on load. ----

public sealed class PackDoc
{
    public const string SchemaId = "arcminute.pack/1";
    public string Schema { get; set; } = SchemaId;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Game { get; set; }
    public string Style { get; set; } = "";
    public string? Author { get; set; }
    public List<DrillDef> Drills { get; set; } = new();
}

public sealed class DrillDef
{
    public string Id { get; set; } = "";
    public int V { get; set; } = 1;
    public string Name { get; set; } = "";
    /// <summary>flick, precision, tracking, switching, burst, projectile, discipline or movement.</summary>
    public string Skill { get; set; } = "flick";
    public string Trains { get; set; } = "";
    public string Cue { get; set; } = "";
    public string Success { get; set; } = "";
    public string Fail { get; set; } = "";
    public string Why { get; set; } = "";
    /// <summary>What this exercise simplifies compared with a real game. Shown to the player.</summary>
    public string? Approx { get; set; }
    /// <summary>An environment to train in. Shots, sight and walking then meet its blocks as well as the arena's.</summary>
    public string? Env { get; set; }
    /// <summary>Doors, materials and objects set differently for this exercise.</summary>
    public Audio.EnvTweak? Room { get; set; }
    public List<PartDef> Arena { get; set; } = new();
    public RigDef Rig { get; set; } = new();
    public List<WeaponDef> Weapons { get; set; } = new() { new() };
    public TaskDef Task { get; set; } = new();
    public List<WaveDef> Waves { get; set; } = new();
    public LevelDef? Beginner { get; set; }
    public LevelDef? Advanced { get; set; }
    /// <summary>The drill as it was written, when this copy holds the player's own gun or sight.</summary>
    [JsonIgnore] public DrillDef? Base { get; set; }
}

public sealed class LevelDef
{
    public double Size { get; set; } = 1;
    public double Speed { get; set; } = 1;
    public double Window { get; set; } = 1;
    public double Delay { get; set; } = 1;
}

/// <summary>A piece of the range. Each part expands into one or more oriented boxes.</summary>
public sealed class PartDef
{
    /// <summary>box, gapwall, doorway, slats, stairs, ramp, pillar, clutter, rail, ledge, window, corridor.</summary>
    public string P { get; set; } = "box";
    public double[] At { get; set; } = { 0, 0, 0 };
    /// <summary>[width, height, depth]</summary>
    public double[] S { get; set; } = { 1, 1, 0.2 };
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    /// <summary>Openings for gapwall: [centre offset, width, bottom, top] each.</summary>
    public double[][]? Gaps { get; set; }
    public int N { get; set; }
    public double Gap { get; set; } = 0.5;
    public double Rise { get; set; } = 0.3;
    public ulong Seed { get; set; }
    public MoveDef? Move { get; set; }
    /// <summary>Touching this part costs score. Used for gates the player must dodge.</summary>
    public bool Hazard { get; set; }
    /// <summary>Drawn, but does not block shots or sight.</summary>
    public bool Ghost { get; set; }
}

public sealed class MoveDef
{
    /// <summary>sway: smooth back and forth. slide: constant-speed back and forth. open: one move at time At. loop: travels Axis then jumps back.</summary>
    public string K { get; set; } = "sway";
    public double[] Axis { get; set; } = { 1, 0, 0 };
    public double Period { get; set; } = 3;
    public double Phase { get; set; }
    public Span At { get; set; } = 0;
    public double Dur { get; set; } = 0.4;
}

public sealed class RigDef
{
    /// <summary>stand: look only. walk: move with the movement keys inside Bounds.</summary>
    public string K { get; set; } = "stand";
    public double[] At { get; set; } = { 0, 0, 0 };
    public double Yaw { get; set; }
    public double Pitch { get; set; }
    /// <summary>[min x, max x, min z, max z]</summary>
    public double[] Bounds { get; set; } = { -2, 2, -1, 1 };
    public double Speed { get; set; } = 3.5;
    public double Accel { get; set; } = 30;
    public double Stop { get; set; } = 40;
    public bool Lean { get; set; }
    public bool Crouch { get; set; }
    public bool Jump { get; set; }
    /// <summary>In an environment: how far the player may walk from the start in metres. 0 is anywhere.</summary>
    public double Roam { get; set; }
    public double Eye { get; set; } = 1.6;
    public double CrouchEye { get; set; } = 1.0;
    /// <summary>Third-person camera offset [right, up, back]. Null means first person.</summary>
    public double[]? Shoulder { get; set; }
    /// <summary>Muzzle offset from the eye [right, up, forward]. Shots must clear cover from here too.</summary>
    public double[]? Muzzle { get; set; }
    /// <summary>The whole platform moves along this path for the length of the run.</summary>
    public PathDef? Ride { get; set; }
}

public sealed class WeaponDef
{
    public string Name { get; set; } = "Single";
    /// <summary>semi, burst, auto, beam, charge.</summary>
    public string Mode { get; set; } = "semi";
    public double Rpm { get; set; } = 400;
    public int Burst { get; set; } = 3;
    public double BurstGap { get; set; } = 0.3;
    public int Mag { get; set; }
    public double Reload { get; set; } = 1.5;
    /// <summary>0 is hitscan. Metres per second otherwise.</summary>
    public double Speed { get; set; }
    public double Drop { get; set; }
    public double Splash { get; set; }
    public int Pellets { get; set; } = 1;
    public double Spread { get; set; }
    public double MoveSpread { get; set; }
    public double AirSpread { get; set; }
    public double HipSpread { get; set; }
    /// <summary>Extra spread per shot in degrees, recovering over Settle seconds.</summary>
    public double Bloom { get; set; }
    public double Settle { get; set; } = 0.35;
    /// <summary>Recoil per shot [up, sideways] in degrees, with a seeded original side pattern.</summary>
    public double[] Kick { get; set; } = { 0, 0 };
    public double KickBack { get; set; } = 6;
    /// <summary>Recoil of a real gun. Only Guns.Fit sets it, so no drill file can hold it.</summary>
    [JsonIgnore] public Recoil? Recoil { get; set; }
    public double Sway { get; set; }
    public double Breath { get; set; }
    /// <summary>Seconds for the real aim point to settle onto the crosshair. 0 disables it.</summary>
    public double Lag { get; set; }
    public double Charge { get; set; } = 0.6;
    public bool Ads { get; set; }
    public double AdsTime { get; set; } = 0.2;
    public double Zoom { get; set; } = 1;
    /// <summary>Selectable range marks in metres. Scroll to change. Compensates Drop at that range.</summary>
    public double[]? Zero { get; set; }
}

public sealed class TaskDef
{
    /// <summary>shoot: land the required hits. burst: sustained fire on target. track: keep the crosshair on. </summary>
    public string Mode { get; set; } = "shoot";
    public int Count { get; set; } = 24;
    public int Short { get; set; } = 8;
    /// <summary>any, listed or prio.</summary>
    public string Order { get; set; } = "any";
    /// <summary>[x, y, z, radius in degrees]: aim here to begin each opportunity.</summary>
    public double[]? Gate { get; set; }
    public Span Delay { get; set; } = new(0.5, 1.3);
    public double Gap { get; set; } = 0.35;
    /// <summary>Score multiplier for each wasted or early shot.</summary>
    public double Miss { get; set; } = 0.8;
    /// <summary>Share of the score that depends on speed.</summary>
    public double SpeedShare { get; set; } = 0.5;
    public bool NeedAds { get; set; }
    public bool HoldFire { get; set; }
}

/// <summary>One kind of opportunity. The schedule rotates through every wave and its mirror evenly.</summary>
public sealed class WaveDef
{
    public string? Tag { get; set; }
    public int W { get; set; } = 1;
    public int Lv { get; set; }
    public bool Mirror { get; set; }
    public Span? Delay { get; set; }
    public double Window { get; set; } = 1.5;
    public List<TargetDef> T { get; set; } = new();
    public List<PartDef> Props { get; set; } = new();
    public PathDef? Ride { get; set; }
    /// <summary>[time, yaw degrees, pitch degrees] pushes the view once.</summary>
    public double[]? Shove { get; set; }
    /// <summary>[time, weapon index] forces a weapon or sight change.</summary>
    public double[]? Swap { get; set; }
    public CueDef? Cue { get; set; }
    /// <summary>Scene brightness from 0.2 to 1.6.</summary>
    public double Light { get; set; } = 1;
    public double? Gate { get; set; }
    /// <summary>In an environment: where this opportunity is played from [x, y, z, yaw, pitch].</summary>
    public double[]? Stand { get; set; }
    /// <summary>Random offset applied to every target in the wave [x, y, z] metres each way.</summary>
    public double[]? Jit { get; set; }
}

public sealed class CueDef
{
    /// <summary>arrow, bearing, sound, range, shape. Sound cues always have a visual equivalent.</summary>
    public string K { get; set; } = "arrow";
    public Span At { get; set; } = 0;
    public string? Text { get; set; }
    /// <summary>Index of the target the cue points to.</summary>
    public int To { get; set; }
}

public sealed class TargetDef
{
    /// <summary>plate (width, height), orb (radius) or pill (radius, height).</summary>
    public string Shape { get; set; } = "plate";
    public double[] S { get; set; } = { 0.4, 0.5 };
    /// <summary>True when S is given in degrees as seen from the start position.</summary>
    public bool Deg { get; set; }
    public PathDef Path { get; set; } = new();
    /// <summary>hostile, marked, protected, decoy, beacon or unknown.</summary>
    public string Role { get; set; } = "hostile";
    public int Hp { get; set; } = 1;
    /// <summary>Seconds after the opportunity opens.</summary>
    public Span At { get; set; } = 0;
    /// <summary>hit:N (after target N is finished), hp:N:K (after N has taken K hits), fire (first shot), cue.</summary>
    public string? On { get; set; }
    /// <summary>[time after activation, new role index into Roles]</summary>
    public TurnDef? Turn { get; set; }
    public int? Parent { get; set; }
    /// <summary>Degrees per second around the parent, for attached weak points.</summary>
    public double Spin { get; set; }
    /// <summary>Lower goes first when the task order is prio.</summary>
    public int Prio { get; set; }
    /// <summary>[min, max] metres. Hits outside this distance do not count.</summary>
    public double[]? Band { get; set; }
    /// <summary>Seconds this target stays. 0 means until the window closes.</summary>
    public Span Stay { get; set; } = 0;
    /// <summary>Not required to clear the opportunity.</summary>
    public bool Extra { get; set; }
}
public sealed class TurnDef { public Span At { get; set; } = 0.5; public string To { get; set; } = "hostile"; }

/// <summary>Where a thing is over time. See Paths.Build for the exact behaviour of each kind.</summary>
public sealed class PathDef
{
    public string K { get; set; } = "still";
    public double[] At { get; set; } = { 0, 1.5, 10 };
    public double[]? To { get; set; }
    public double[][]? Pts { get; set; }
    public Span Speed { get; set; } = 3;
    /// <summary>Seconds between direction changes, or the hold time for a peek.</summary>
    public Span Every { get; set; } = 1;
    public double Amp { get; set; }
    public Span Period { get; set; } = 1;
    public double R { get; set; } = 3;
    public double[]? Vel { get; set; }
    public double G { get; set; } = 9.8;
    public double[]? Axis { get; set; }
    /// <summary>Chance of a hop at each reversal, 0 to 1.</summary>
    public double Hop { get; set; }
    /// <summary>Loop a line or polyline back and forth.</summary>
    public bool Loop { get; set; }
    /// <summary>For line and poly: multiply speed by this halfway along.</summary>
    public double Shift { get; set; } = 1;
}

public static class Json
{
    public static readonly JsonSerializerOptions Strict = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, IgnoreReadOnlyProperties = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = 24,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, WriteIndented = false,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    public static readonly JsonSerializerOptions Loose = new(Strict) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip, WriteIndented = true };
    /// <summary>For saved player data, where a measurement that never happened is stored as "NaN".</summary>
    public static readonly JsonSerializerOptions Data = new(Loose) { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals, WriteIndented = false };
    /// <summary>Why a file could not be read, in words for the person who chose it.</summary>
    public static string Why(JsonException e) { var m = System.Text.RegularExpressions.Regex.Match(e.Message, "property '([^']{1,60})' could not be mapped"); if (m.Success) return $"It contains \"{m.Groups[1].Value}\", which Arcminute does not use."; if (e.Path is { Length: > 2 and < 120 } p) return $"The part at {p[2..]} cannot be read."; return e.LineNumber is { } l ? $"It breaks off or is damaged at line {l + 1}." : "It is damaged."; }
    public static T Parse<T>(string s) => JsonSerializer.Deserialize<T>(s, Strict) ?? throw new JsonException("empty document");
    public static string Write<T>(T v, bool pretty = false) => JsonSerializer.Serialize(v, pretty ? Loose : Strict);
    public static T Clone<T>(T v) => Parse<T>(Write(v));
}

/// <summary>Built-in content, embedded in the core library so the game, tests and tools read identical data.</summary>
public static class Catalogue
{
    static readonly Lazy<List<PackDoc>> packs = new(() => Load<PackDoc>("packs/").OrderBy(p => Order(p.Id)).ToList());
    public static IReadOnlyList<PackDoc> Packs => packs.Value;
    static readonly Lazy<List<PackDoc>> maps = new(() => Load<PackDoc>("mapdrills/"));
    /// <summary>Exercises inside the training environments, one pack for each environment.</summary>
    public static IReadOnlyList<PackDoc> MapPacks => maps.Value;
    static readonly string[] order = { "r6siege", "valorant", "cs2", "apex", "overwatch2", "warzone", "fortnite", "marvelrivals", "thefinals", "bf6", "bf2042", "bo7", "mw3_2023", "pubg", "deltaforce", "tarkov", "arenabreakout", "hunt", "rust", "dayz", "haloinfinite", "destiny2", "titanfall2", "quakechampions", "tf2", "doometernal", "deadlock", "arcraiders", "helldivers2", "sandstorm", "readyornot", "squad" };
    public static IReadOnlyList<string> GameOrder => order;
    static int Order(string id) { int i = Array.IndexOf(order, id); return id == "shared" ? -1 : i < 0 ? 999 : i; }
    public static List<T> Load<T>(string prefix)
    {
        var a = Assembly.GetExecutingAssembly(); var l = new List<T>();
        foreach (var n in a.GetManifestResourceNames().Where(n => n.StartsWith(prefix)).OrderBy(n => n, StringComparer.Ordinal))
        {
            using var s = new StreamReader(a.GetManifestResourceStream(n)!);
            try { l.Add(Json.Parse<T>(s.ReadToEnd())); } catch (JsonException e) { throw new InvalidDataException($"{n}: {e.Message}", e); }
        }
        return l;
    }
    /// <summary>Share of each window that ordinary play uses, measured with the simulated player by "arcminute-tool pace".</summary>
    static readonly Lazy<Dictionary<string, double>> pace = new(() => { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("pace.json"); if (s == null) return new(); using var r = new StreamReader(s); return Json.Parse<Dictionary<string, double>>(r.ReadToEnd()); });
    public static double WindowShare(string drillId) { int z = drillId.IndexOf(".z", StringComparison.Ordinal); return pace.Value.GetValueOrDefault(z > 0 && !pace.Value.ContainsKey(drillId) ? drillId[..z] : drillId, 0.45); }
    public static (PackDoc Pack, DrillDef Drill)? Find(string drillId)
    {
        if (drillId.StartsWith("map.") && drillId.Contains(Maps.SiegeDrills.Mark)) return Maps.SiegeDrills.Find(drillId); foreach (var p in drillId.StartsWith("map.") ? MapPacks : Packs) foreach (var d in p.Drills) if (d.Id == drillId) return (p, d);
        return null;
    }
}
