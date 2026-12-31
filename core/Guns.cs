using System.Text.Json.Serialization;

namespace Arcminute.Core;

/// <summary>A gun of the player's game as published: fire rate, magazine and recoil without attachments. Angles are degrees, times seconds.</summary>
public sealed class GunDef
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Type { get; set; } = ""; public bool Auto { get; set; } public double Rpm { get; set; } public int Mag { get; set; } public double Reload { get; set; } public double Ads { get; set; }
    /// <summary>What the first shot kicks, and the average for each shot until the limit is reached.</summary>
    public double First { get; set; } public double Climb { get; set; }
    /// <summary>Where a spray of Over shots ends sideways, right is positive, and the random part of that.</summary>
    public double Side { get; set; } public int Over { get; set; } public double Spread { get; set; }
    /// <summary>For guns that settle between shots: seconds until the view is back.</summary>
    public double Back { get; set; }
}
public sealed class GunList
{
    public string Schema { get; set; } = ""; public string Game { get; set; } = ""; public string Build { get; set; } = ""; public string Checked { get; set; } = ""; public string Note { get; set; } = ""; public double Limit { get; set; } = 30; /// <summary>The gun offered first.</summary>
    public string Start { get; set; } = "";
    public List<Evidence> Sources { get; set; } = new(); public List<string> Conflicts { get; set; } = new(); public List<string> Missing { get; set; } = new(); public List<GunDef> Guns { get; set; } = new();
}

/// <summary>What the player holds in one run. A sight is stored as its magnification, so a replay never depends on the settings it was made with.</summary>
public sealed class Kit
{
    public string Gun { get; set; } = ""; public string Barrel { get; set; } = ""; public string Grip { get; set; } = "";
    /// <summary>The sight's name in the player's game. Empty means the drill's own.</summary>
    public string Sight { get; set; } = ""; public double Zoom { get; set; }
    [JsonIgnore] public bool Empty => Gun == "" && Sight == "";
}

/// <summary>Recoil of one gun, worked out from the published numbers for the simulation.</summary>
public sealed record Recoil(double First, double Step, double Limit, double Side, double Jitter, double Back, double Wait);

/// <summary>
/// The view thrown off by recoil. Pulling against it uses it up, so only what the player did not pull comes back down
/// when the shooting stops. How fast that happens is Arcminute's own choice, because nobody has published it.
/// </summary>
public sealed class Kick
{
    public double Yaw, Pitch, Climbed; int n; double last = -9;
    public void Clear() { Yaw = Pitch = Climbed = 0; n = 0; }
    public void Shot(Recoil r, double t, double aimPitch, Rng rng)
    {
        if (t - last > Math.Max(0.4, r.Wait * 1.5)) n = 0; last = t; double up = Math.Min(n == 0 ? r.First : r.Step, Math.Max(0, r.Limit - Climbed)); up = Math.Min(up, Math.Max(0, 88 - aimPitch)); Climbed += up; Pitch += up; Yaw += r.Side + r.Jitter * (2 * rng.Unit() - 1); n++;
    }
    /// <summary>What is left of a hand movement after it has cancelled recoil on one axis.</summary>
    public static double Pull(ref double kick, double move) { if (kick * move >= 0) return move; double k = Math.Min(Math.Abs(kick), Math.Abs(move)) * Math.Sign(move); kick += k; return move - k; }
    public void Settle(Recoil r, double t, double dt) { if (t - last <= r.Wait || Yaw == 0 && Pitch == 0 && Climbed == 0) return; double k = Math.Exp(-dt * 4 / r.Back); Yaw *= k; Pitch *= k; Climbed *= k; }
}

public static class Guns
{
    static readonly Lazy<List<GunList>> lists = new(() => Catalogue.Load<GunList>("guns/")); static readonly Lazy<Dictionary<string, (GunDef G, GunList L)>> by = new(() => lists.Value.SelectMany(l => l.Guns.Select(g => (g, l))).ToDictionary(x => x.g.Id, x => (x.g, x.l)));
    public static IReadOnlyList<GunList> Lists => lists.Value; public static GunDef? Find(string id) => by.Value.TryGetValue(id, out var x) ? x.G : null;
    /// <summary>Attachments and the share of the recoil that is left with them.</summary>
    public static readonly (string Id, string Name, double Up, double First, double Side)[] Barrels = { ("", "No barrel attachment", 1, 1, 1), ("flash", "Flash hider", .85, 1, 1), ("comp", "Compensator", 1, 1, .65), ("brake", "Muzzle brake", 1, .5, 1) };
    public static readonly (string Id, string Name, double Up)[] Grips = { ("", "No vertical grip", 1), ("vertical", "Vertical grip", .8) };
    public const double MinZoom = 1, MaxZoom = 20;

    /// <summary>
    /// The published climb is an average up to the limit that includes the first kick, so the other shots share the rest.
    /// The published sideways spread is read as the range that about 95 of 100 sprays end in, with equal random steps.
    /// </summary>
    public static Recoil Of(GunDef g, string barrel = "", string grip = "")
    {
        var b = Barrels.First(x => x.Id == barrel); var p = Grips.First(x => x.Id == grip); double limit = by.Value[g.Id].L.Limit, step = 60 / g.Rpm; if (g.Back > 0) return new(g.First * b.First * b.Up * p.Up, g.First * b.Up * p.Up, limit, 0, 0, g.Back, Math.Min(.06, step));
        int n = Math.Max(1, g.Over - 1); double kicks = Math.Max(2, Math.Min(limit / g.Climb, n)); double rest = Math.Max(0, (g.Climb * kicks - g.First) / (kicks - 1)); return new(g.First * b.First * b.Up * p.Up, rest * b.Up * p.Up, limit, g.Side / n * b.Side, g.Spread / 2 * Math.Sqrt(3.0 / n) * b.Side, .4, step + .05);
    }

    /// <summary>Whether a weapon of a drill can be swapped. Bows, rockets, pellets, charged, swaying, slow and tracking weapons are what their drill is about.</summary>
    static bool Swaps(WeaponDef w) => w.Mode is "semi" or "auto" && w.Speed == 0 && w.Pellets == 1 && w.Splash == 0 && w.Lag == 0 && w.Sway == 0 && w.Breath == 0 && w.Zero == null && w.Rpm >= 120;
    public static bool Takes(DrillDef d) => (d.Base ?? d).Weapons.All(Swaps);
    /// <summary>The magnification the drill comes with, or 1.</summary>
    public static double OwnZoom(DrillDef d) => (d.Base ?? d).Weapons.Max(w => w.Zoom);
    /// <summary>Why this cannot be used, or nothing.</summary>
    public static string? Problem(Kit k, DrillDef? d = null) => k.Gun == null || k.Barrel == null || k.Grip == null || k.Sight == null ? "The gun or sight is not described." : k.Gun != "" && Find(k.Gun) == null ? "The gun is not known here." : k.Gun != "" && d != null && !Takes(d) ? "The drill keeps its own weapon." : Barrels.All(b => b.Id != k.Barrel) || Grips.All(g => g.Id != k.Grip) ? "The attachment is not known here." : k.Sight.Length > 24 ? "The name of the sight is too long." : k.Sight != "" && !(k.Zoom >= MinZoom && k.Zoom <= MaxZoom) ? "The sight has an impossible magnification." : null;

    /// <summary>A sight's id as it reads best. Siege names its sights by their magnification.</summary>
    public static string SightName(string id) => id == "" ? "" : char.IsAsciiDigit(id[^1]) && double.TryParse(id, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? id + "x" : char.ToUpper(id[0]) + id[1..].Replace('_', ' ');
    /// <summary>What is held, in one line. Nothing for the drill's own weapon and sight.</summary>
    public static string Say(Kit? k) => k == null ? "" : string.Join(", ", new[] { Find(k.Gun)?.Name ?? "", k.Sight == "" ? "" : SightName(k.Sight) + " sight", Parts(k) }.Where(x => x != ""));
    static string Parts(Kit k) => k.Gun == "" ? "" : Parts(k.Barrel, k.Grip); public static string Parts(string barrel, string grip) => string.Join(", ", new[] { barrel == "" ? "" : Barrels.FirstOrDefault(b => b.Id == barrel).Name, grip == "" ? "" : Grips.FirstOrDefault(g => g.Id == grip).Name }.Where(x => x != "").Select(x => x.ToLowerInvariant()));

    /// <summary>The drill with the player's gun and sight. Targets and scoring stay as they are.</summary>
    public static DrillDef Fit(DrillDef d, Kit? k)
    {
        if (k == null || k.Empty) return d; if (Problem(k, d) is { } bad) throw new InvalidDataException(bad); d = d.Base ?? d; var c = Json.Clone(d); c.Base = d; double top = c.Weapons.Max(w => w.Zoom);
        for (int i = 0; i < c.Weapons.Count; i++)
        {
            var w = c.Weapons[i]; if (Find(k.Gun) is { } g) { w.Name = c.Weapons.Count > 1 ? $"{g.Name}, {char.ToLower(w.Name[0]) + w.Name[1..]}" : g.Name; w.Mode = g.Auto ? "auto" : "semi"; w.Rpm = g.Rpm; w.Mag = g.Mag; w.Reload = g.Reload; w.Bloom = w.Spread = 0; w.Kick = new double[] { 0, 0 }; w.Recoil = Of(g, k.Barrel, k.Grip); w.AdsTime = g.Ads; }
            // A drill that changes between sights keeps the smaller one.
            if (k.Sight != "") { w.Ads = true; if (w.Zoom == top) w.Zoom = k.Zoom; }
        }
        // Aiming takes time the drill did not plan for, so each round gets that much longer.
        if (k.Sight != "" && !c.Task.NeedAds) { c.Task.NeedAds = true; if (c.Task.Mode != "track") foreach (var w in c.Waves) w.Window += c.Weapons.Max(x => x.AdsTime); } return c;
    }
}
