namespace Arcminute.Core;

public enum Cover { PracticeOnly, Calibrated, Verified }

/// <summary>Versioned description of one game's settings. Data only: models are chosen by name from a fixed list.</summary>
public sealed class GameProfile
{
    public string Schema { get; set; } = "arcminute.game/1"; public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Platform { get; set; } = "Windows PC"; public string Input { get; set; } = "mouse"; public string Build { get; set; } = ""; public string Checked { get; set; } = "";
    public HipDef Hip { get; set; } = new(); public FovDef Fov { get; set; } = new(); public List<SightDef> Sights { get; set; } = new(); /// <summary>The game's choice between one aim sensitivity for every sight and one for each.</summary>
    public AimModeDef? AimMode { get; set; } public List<OptionDef> Options { get; set; } = new();
    public Dictionary<string, double> Skills { get; set; } = new(); public Dictionary<string, string> TestDrills { get; set; } = new(); public string? ScopeDrill { get; set; } public MoveModel Movement { get; set; } = new();
    public List<Reference> References { get; set; } = new(); public List<Evidence> Evidence { get; set; } = new(); public List<string> Conflicts { get; set; } = new(); public List<string> Missing { get; set; } = new();
}
public sealed class AimModeDef { public string Setting { get; set; } = ""; public string Global { get; set; } = ""; }
public sealed class MoveModel { public double Speed { get; set; } = 4; public bool Lean { get; set; } public bool Jump { get; set; } public string Note { get; set; } = "Approximate training preset, not a measurement of the game."; }
public sealed class HipDef
{
    public string Setting { get; set; } = "Sensitivity"; public string? VerticalSetting { get; set; }
    /// <summary>linear: Yaw x value x options. affine: Yaw x (value + Offset). exp: Yaw x 10^((value - Mid) / Range). fovlinear: Yaw x value x fov / RefFov. unknown: no mapping.</summary>
    public string Model { get; set; } = "unknown"; public double Yaw { get; set; } public double? PitchYaw { get; set; } public double Offset { get; set; } public double Mid { get; set; } = 50; public double Range { get; set; } = 50; public double RefFov { get; set; } = 90;
    public double Min { get; set; } = 0.01; public double Max { get; set; } = 100; public double Step { get; set; } = 0.01; public double Default { get; set; } = 1;
    /// <summary>What the evidence supports before tests run. The displayed state can only be this or lower.</summary>
    public string Claim { get; set; } = "practice"; public string? Note { get; set; }
}
public sealed class FovDef { public string Kind { get; set; } = "Hor169"; public double Min { get; set; } = 60; public double Max { get; set; } = 120; public double Default { get; set; } = 90; public bool Fixed { get; set; } public string Setting { get; set; } = "Field of view"; public string Claim { get; set; } = "practice"; public string? Note { get; set; } }
public sealed class SightDef
{
    public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string Setting { get; set; } = "";
    /// <summary>
    /// focal: value / Unit x image size. ratio: hip gain x value / Unit. fovmult: sight view = FovMult x hip view, scaled by image size.
    /// degrees: hip gain x value x ZoomDeg / HipDeg. distance: matched at Coef screen half-heights from the centre. unknown: no mapping.
    /// </summary>
    public string Model { get; set; } = "unknown"; public double Unit { get; set; } = 1; public double Coef { get; set; } = 1; public double Zoom { get; set; } = 1; public double FovMult { get; set; } = 1; public double ZoomDeg { get; set; } = 40; public double HipDeg { get; set; } = 90; public double Default { get; set; } = 1; public double Min { get; set; } = 0.01; public double Max { get; set; } = 10; public double Step { get; set; } = 0.01; public string Claim { get; set; } = "practice"; public string? Note { get; set; } public List<Reference> References { get; set; } = new();
}
public sealed class OptionDef { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public double Default { get; set; } = 1; public double Unit { get; set; } = 1; public string? Note { get; set; } }
public sealed class Reference { public double Value { get; set; } public double Dpi { get; set; } public double Cm360 { get; set; } public double Tolerance { get; set; } = 0.01; public string Url { get; set; } = ""; public Dictionary<string, double>? Options { get; set; } public double? Fov { get; set; } }
public sealed class Evidence { public string Url { get; set; } = ""; public string Kind { get; set; } = "community"; public string Claim { get; set; } = ""; public string Accessed { get; set; } = ""; }

public sealed record NativeValue(string Setting, double Value, double Exact, double Gain, double ErrorPct, bool Clamped);

/// <summary>Forward and inverse mapping between a native setting and degrees per count.</summary>
public static class Adapter
{
    public static double Forward(HipDef h, double v, IReadOnlyDictionary<string, double>? opt, IReadOnlyList<OptionDef> defs, double fov, bool vertical = false)
    {
        double o = 1; foreach (var d in defs) o *= (opt != null && opt.TryGetValue(d.Id, out var x) ? x : d.Default) / d.Unit;
        double yaw = vertical && h.PitchYaw is double p ? p : h.Yaw;
        return h.Model switch { "linear" => yaw * v * o, "affine" => yaw * (v + h.Offset) * o, "exp" => yaw * Math.Pow(10, (v - h.Mid) / h.Range) * o, "fovlinear" => yaw * v * fov / h.RefFov * o, _ => double.NaN };
    }
    public static double Inverse(HipDef h, double gain, IReadOnlyDictionary<string, double>? opt, IReadOnlyList<OptionDef> defs, double fov, bool vertical = false)
    {
        Sens.Check(gain, "gain", Sens.MinGain, Sens.MaxGain); double unit = Forward(h, h.Model == "affine" ? 1 - h.Offset : h.Model == "exp" ? h.Mid : 1, opt, defs, fov, vertical);
        return h.Model switch { "linear" or "fovlinear" => gain / unit, "affine" => gain / unit - h.Offset, "exp" => h.Mid + h.Range * Math.Log10(gain / unit), _ => double.NaN };
    }
    public static double Quantise(double v, double min, double max, double step) { double q = min + Math.Round((v - min) / step) * step; q = Math.Clamp(Math.Round(q, 10), min, max); return q; }

    /// <summary>The legal slider value whose turn is closest to the wanted gain, with the leftover error.</summary>
    public static NativeValue? Nearest(GameProfile g, double gain, IReadOnlyDictionary<string, double>? opt, double fov, bool vertical = false)
    {
        var h = g.Hip; double x = Inverse(h, gain, opt, g.Options, fov, vertical); if (!double.IsFinite(x)) return null;
        double best = double.NaN, err = double.PositiveInfinity, q = Quantise(x, h.Min, h.Max, h.Step); foreach (var c in new[] { q - h.Step, q, q + h.Step }) { var v = Math.Round(c, 10); if (v < h.Min - 1e-9 || v > h.Max + 1e-9) continue; double e = Math.Abs(Forward(h, v, opt, g.Options, fov, vertical) - gain); if (e < err - 1e-15) { err = e; best = v; } }
        double got = Forward(h, best, opt, g.Options, fov, vertical); return new(vertical && h.VerticalSetting != null ? h.VerticalSetting : h.Setting, best, x, got, 100 * (got / gain - 1), x < h.Min - h.Step / 2 || x > h.Max + h.Step / 2);
    }
    /// <summary>Gain ratio of a sight against hipfire. hipV is the true vertical field of view.</summary>
    public static double SightRatio(SightDef s, double value, double hipV) => s.Model switch { "focal" => value / s.Unit / s.Zoom, "ratio" => value / s.Unit, "fovmult" => value / s.Unit / ZoomOf(s, hipV), "degrees" => value / s.Unit * s.ZoomDeg / s.HipDeg, "distance" => value / s.Unit * Fov.MatchRatio(hipV, Fov.Zoomed(hipV, s.Zoom), s.Coef), _ => double.NaN };
    /// <summary>How much larger the picture is through this sight.</summary>
    public static double ZoomOf(SightDef s, double hipV) => s.Model switch { "fovmult" => Fov.Magnification(hipV, hipV * s.FovMult), "degrees" => Math.Tan(s.HipDeg / 2 * Ang.D2R) / Math.Tan(s.ZoomDeg / 2 * Ang.D2R), _ => s.Zoom };
    public static NativeValue? NearestSight(SightDef s, double ratio, double hipV)
    {
        double per = SightRatio(s, 1, hipV); if (!double.IsFinite(per) || per <= 0) return null; double x = ratio / per, q = Quantise(x, s.Min, s.Max, s.Step); return new(s.Setting, q, x, per * q, 100 * (per * q / ratio - 1), x < s.Min - s.Step / 2 || x > s.Max + s.Step / 2);
    }
}

public sealed record CoverRow(string Capability, Cover State, List<string> Reasons);
public static class Coverage
{
    public const int StaleDays = 180;
    static Cover Claimed(string c) => c switch { "verified" => Cover.Verified, "calibrated" => Cover.Calibrated, _ => Cover.PracticeOnly };

    /// <summary>
    /// The state shown to players. A claim of verified is accepted only with a traceable source, two or more independent
    /// reference points at different settings, matching forward and inverse results, and complete slider limits.
    /// </summary>
    public static CoverRow Hip(GameProfile g, PlayerProfile? me = null)
    {
        var why = new List<string>(); var h = g.Hip; bool known = h.Model != "unknown" && h.Yaw > 0; var mine = me == null ? null : me.CheckState();
        if (me?.MeasuredGain != null) { why.Add("Uses your own measured turn."); return new("Hipfire", Cover.Calibrated, why); }
        if (!known) { why.Add("No published link between the slider and turn distance was found."); return new("Hipfire", Cover.PracticeOnly, why); }
        if (g.Evidence.Count == 0) why.Add("No traceable source."); var pts = g.References.Select(r => (r, gain: Sens.GainFrom(r.Cm360, r.Dpi))).ToList(); int n = pts.Select(p => p.r.Value).Distinct().Count(); if (n < 2) why.Add($"{(n == 0 ? "No" : "Only one")} independent measurement{(n == 0 ? "s were" : " was")} found. Two at different settings are needed.");
        foreach (var (r, gain) in pts) { double f = Adapter.Forward(h, r.Value, r.Options, g.Options, r.Fov ?? g.Fov.Default); if (Math.Abs(f / gain - 1) > r.Tolerance) why.Add($"Reference {r.Value} at {r.Dpi} DPI expects {r.Cm360:0.##} cm, the model gives {Sens.Cm360(f, r.Dpi):0.##} cm."); double inv = Adapter.Inverse(h, gain, r.Options, g.Options, r.Fov ?? g.Fov.Default); if (Math.Abs(Adapter.Forward(h, inv, r.Options, g.Options, r.Fov ?? g.Fov.Default) / gain - 1) > 1e-9) why.Add("The inverse does not return to the same turn."); }
        if (Claimed(h.Claim) != Cover.Verified && h.Note != null) why.Add(h.Note); if (why.Count == 0 && Claimed(h.Claim) == Cover.Verified) return new("Hipfire", Cover.Verified, why);
        if (mine is { Ok: true }) { why.Insert(0, $"Your ruler check agrees within {mine.Value.Error:P1}."); return new("Hipfire", Cover.Calibrated, why); }
        why.Insert(0, "Uses a published formula that nobody has confirmed with a measurement we can trace. A ruler check on your PC would calibrate it."); return new("Hipfire", Cover.PracticeOnly, why);
    }
    public static CoverRow Sight(GameProfile g, SightDef s, PlayerProfile? me = null)
    {
        var why = new List<string>(); if (s.Note != null) why.Add(s.Note); if (s.Model == "unknown") { if (why.Count == 0) why.Add("How this sight scales with its slider is not documented."); return new(s.Name, Cover.PracticeOnly, why); }
        bool bad = false; foreach (var r in s.References) { double f = Adapter.SightRatio(s, r.Value, r.Fov ?? 60); if (Math.Abs(f / r.Cm360 - 1) > r.Tolerance) { bad = true; why.Add($"Reference at {r.Value} does not match."); } } if (!bad && Claimed(s.Claim) == Cover.Verified && s.References.Select(r => r.Value).Distinct().Count() >= 2 && Hip(g).State == Cover.Verified) return new(s.Name, Cover.Verified, why); if (me != null && me.SightChecks.TryGetValue(s.Id, out var c) && Math.Abs(c / me.SightRatioFor(s) - 1) < 0.04) { why.Insert(0, "Your own scoped measurement agrees."); return new(s.Name, Cover.Calibrated, why); }
        why.Insert(0, "The scaling comes from a published description. There are no independent measurements to check it."); return new(s.Name, Cover.PracticeOnly, why);
    }
    public static CoverRow Projection(GameProfile g)
    {
        var why = new List<string>(); if (Claimed(g.Fov.Claim) == Cover.Verified) { if (g.Evidence.Any(e => e.Claim.Contains("fov", StringComparison.OrdinalIgnoreCase) || e.Claim.Contains("field of view", StringComparison.OrdinalIgnoreCase))) return new("Field of view", Cover.Verified, why); why.Add("No traceable source for the field of view convention."); }
        else why.Add(g.Fov.Note ?? "The convention is not confirmed. The view can still be matched by eye."); return new("Field of view", Cover.PracticeOnly, why);
    }
    public static List<CoverRow> Rows(GameProfile g, PlayerProfile? me = null) { var l = new List<CoverRow> { Hip(g, me), Projection(g) }; l.AddRange(g.Sights.Select(s => Sight(g, s, me))); return l; }
    public static bool Stale(GameProfile g, DateOnly today) => !DateOnly.TryParse(g.Checked, out var d) || today.DayNumber - d.DayNumber > StaleDays;
}

public static class Games
{
    static readonly Lazy<List<GameProfile>> all = new(() => { var l = Catalogue.Load<GameProfile>("games/"); return Catalogue.GameOrder.Select(id => l.FirstOrDefault(g => g.Id == id)).Where(g => g != null).Concat(l.Where(g => !Catalogue.GameOrder.Contains(g.Id))).ToList()!; });
    public static IReadOnlyList<GameProfile> All => all.Value; public static GameProfile? Find(string id) => All.FirstOrDefault(g => g.Id == id);
}

/// <summary>One saved setup: a game (or custom), a mouse, a DPI, and the values the player really uses.</summary>
public sealed class PlayerProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10]; public string Name { get; set; } = "My setup"; public string GameId { get; set; } = "custom"; public string Mouse { get; set; } = ""; public double Dpi { get; set; } = 800;
    /// <summary>True for the setup used until the player enters their own: a common turn distance that belongs to no game.</summary>
    public bool Starter { get; set; }
    /// <summary>A full turn in 40 cm at 800 DPI, with a 90 degree picture. Nothing in it is claimed to match the player's game.</summary>
    public static PlayerProfile Start(double aspect) => new() { Name = "Practice setup", GameId = "custom", Dpi = 800, MeasuredGain = 360 * 2.54 / (800 * 40), MeasuredGainV = 360 * 2.54 / (800 * 40), Aspect = aspect, Starter = true };
    /// <summary>Native hipfire values, when the game is known. Null for a measured profile.</summary>
    public double? Value { get; set; } public double? ValueV { get; set; } public Dictionary<string, double> Options { get; set; } = new();
    /// <summary>Measured gain in degrees per count. Takes priority over the native value when set.</summary>
    public double? MeasuredGain { get; set; } public double? MeasuredGainV { get; set; }
    public double Fov { get; set; } = 90; public string FovKind { get; set; } = "Hor169"; public double Aspect { get; set; } = 16 / 9.0; public bool Stretch { get; set; } public bool InvertX { get; set; } public bool InvertY { get; set; }
    /// <summary>One value for every sight, when the game is set that way. Otherwise each sight has its own.</summary>
    public double? SightAll { get; set; } public string SightId { get; set; } = ""; public Dictionary<string, double> SightValues { get; set; } = new(); public Dictionary<string, string> SightChecked { get; set; } = new();
    public Dictionary<string, double> Skills { get; set; } = new(); public double PadCm { get; set; } = 40; public double MinCm { get; set; } public double MaxCm { get; set; } public List<SavedValue> Saved { get; set; } = new();
    /// <summary>Ruler checks made at a known slider value, and the correction they imply for the published formula.</summary>
    public List<RulerCheck> Checks { get; set; } = new(); public double Scale { get; set; } = 1; public Dictionary<string, double> SightChecks { get; set; } = new();
    /// <summary>Compares ruler checks with the model in use. Needs a turn in each direction.</summary>
    public (bool Ok, double Error, double Correction)? CheckState()
    {
        if (Game is not { } g || g.Hip.Model == "unknown" || Checks.Count == 0) return null; var r = Checks.Select(c => Sens.GainMeasured(c.Degrees, c.Cm, c.Dpi) / Adapter.Forward(g.Hip, c.Value, Options, g.Options, Fov)).ToList(); double m = Num.Mean(r), err = r.Max(x => Math.Abs(x / Scale - 1)); return (Checks.Any(c => c.Right) && Checks.Any(c => !c.Right) && err <= 0.03, err, m);
    }
    public NativeValue? Native(double gain, bool vertical = false) { if (Game is not { } g || MeasuredGain != null && Value == null) return null; var n = Adapter.Nearest(g, gain / Scale, Options, Fov, vertical); return n == null ? null : n with { Gain = n.Gain * Scale }; }
    public GameProfile? Game => Games.Find(GameId);
    FovKind Kind => Enum.TryParse<FovKind>(FovKind, out var k) ? k : Core.FovKind.Hor169;
    public double VFov => Core.Fov.Vertical(Fov, Kind, Aspect); public double HFov => Core.Fov.Horizontal(Fov, Kind, Aspect);
    public double GainH => MeasuredGain ?? (Game is { } g && Value is double v ? Scale * Adapter.Forward(g.Hip, v, Options, g.Options, Fov) : double.NaN);
    public double GainV => MeasuredGainV ?? (MeasuredGain is double m ? m : Game is { } g && (ValueV ?? Value) is double v ? Scale * Adapter.Forward(g.Hip, v, Options, g.Options, Fov, true) : double.NaN);
    public bool Ready => double.IsFinite(GainH) && GainH > 0 && double.IsFinite(GainV) && GainV > 0; public double Cm360 => Sens.Cm360(GainH, Dpi);
    public double SightRatioFor(SightDef s) => Adapter.SightRatio(s, SightValue(s), VFov); public double SightValue(SightDef s) => SightAll ?? (SightValues.TryGetValue(s.Id, out var v) ? v : s.Default);
    /// <summary>Changes one sight. When one value was used for all, the others keep it as their own.</summary>
    public void SetSight(SightDef s, double v) { if (SightAll is double all) { foreach (var x in Game?.Sights ?? new()) SightValues[x.Id] = all; SightAll = null; } SightValues[s.Id] = v; }
    public AimSettings Aim()
    {
        if (!Ready) throw new InvalidOperationException("This setup needs a sensitivity value or a measured turn first."); var a = new AimSettings { GainH = GainH, GainV = GainV, InvertX = InvertX, InvertY = InvertY, HFov = HFov, VFov = VFov };
        if (Game is { } g) foreach (var s in g.Sights) { double r = SightRatioFor(s); if (double.IsFinite(r) && r > 0) a.Sights.Add(new() { Zoom = Adapter.ZoomOf(s, VFov), RatioH = r, RatioV = r }); } return a;
    }
}
public sealed class RulerCheck { public double Value { get; set; } public double Degrees { get; set; } public double Cm { get; set; } public double Dpi { get; set; } public bool Right { get; set; } }
public sealed class SavedValue { public string When { get; set; } = ""; public double Gain { get; set; } public double? Value { get; set; } public string Note { get; set; } = ""; public string Sight { get; set; } = ""; }

public sealed record Conversion(double SourceGain, double SourceCm, double WantedGain, NativeValue? Native, double ResultCm, double SourceV, double TargetV, double? MatchingFov, string Method, string Explain, Cover Weakest);
public static class Converter
{
    /// <summary>distance keeps the same mouse travel for the same turn. centre keeps on-screen movement near the crosshair the same when the views differ.</summary>
    public static Conversion Convert(PlayerProfile from, GameProfile to, double toDpi, double toFov, double toAspect, Dictionary<string, double>? opt, string method)
    {
        double g = from.GainH, sv = from.VFov; var kind = Enum.Parse<FovKind>(to.Fov.Kind); double tv = Fov.Vertical(toFov, kind, toAspect), k = method == "centre" ? Fov.MatchRatio(sv, tv, 0) : 1; double want = g * k * from.Dpi / toDpi; var n = to.Hip.Model == "unknown" ? null : Adapter.Nearest(to, want, opt, toFov);
        var src = from.MeasuredGain != null ? Cover.Calibrated : from.Game is { } fg ? Coverage.Hip(fg, from).State : Cover.Calibrated; var dst = Coverage.Hip(to).State; double same = Fov.FromVertical(sv, kind, toAspect);
        return new(g, Sens.Cm360(g, from.Dpi), want, n, Sens.Cm360(n?.Gain ?? want, toDpi), sv, tv, same >= to.Fov.Min && same <= to.Fov.Max ? same : null, method, method == "centre" ? "Targets near the crosshair cross the screen at the same speed for the same mouse movement. Full turns take a different distance when the views differ." : "The same mouse travel turns the camera by the same angle. If the views differ, targets will look faster or slower on screen.", src < dst ? src : dst);
    }
}
