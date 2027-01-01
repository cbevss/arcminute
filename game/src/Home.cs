using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>Plays a scenario's targets without a player, for previews.</summary>
public partial class Preview : RangeBox
{
    Scenario? s; double t; int opp; Vec3 eye; public double YawDrift = 0; public double VFov = 58.7; public bool Fixed; public double Hold = double.NaN;
    System.Threading.Tasks.Task<Scenario>? next; public Preview() { View.Soon = true; }
    /// <summary>An exercise inside a map is laid out on another thread, so the page opens at once.</summary>
    public void Show(DrillDef d, Level l = Level.Standard, LevelDef? tune = null, ulong seed = 11) { if (d.Env == null) { next = null; Set(Scenario.Build(d, l, seed, "full", false, tune)); return; } s = null; next = System.Threading.Tasks.Task.Run(() => Scenario.Build(d, l, seed, "full", false, tune)); }
    void Set(Scenario q) { s = q; eye = s.StartPos + Vec3.Up * s.Rig.Eye; if (s.Rig.Shoulder is { } o) eye += new Vec3(o[0], o[1], -o[2]); View.Load(s); t = -0.5; opp = 0; }
    public override void _Process(double d)
    {
        base._Process(d); if (next is { IsCompletedSuccessfully: true } n) { next = null; Set(n.Result); } if (s == null || s.Opps.Length == 0) return; t += Math.Min(d, 0.05); if (double.IsFinite(Hold)) t = Hold; var o = s.Opps[opp]; if (t > Math.Min(o.Window, 6) + 0.6) { t = -0.5; opp = (opp + 1) % s.Opps.Length; o = s.Opps[opp]; } double yaw = o.Gate?.Yaw ?? s.StartYaw, pitch = o.Gate?.Pitch ?? s.Rig.Pitch; var e = eye + (o.Ride != null ? o.Ride.At(Math.Max(0, t)) : Vec3.Zero) + (s.Ride?.At(Math.Max(0, t)) ?? Vec3.Zero); View.Draw(s, opp, t, e, yaw, pitch, VFov);
    }
}

public partial class HomeScreen : Control
{
    readonly Preview range = new(); readonly AngleScale scale = new(); Control? column, low;
    public override void _Ready()
    {
        var p = App.Me(); var st = App.Store; range.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(range); range.VFov = p.VFov; var last = st.History.LastOrDefault(h => h.Session == null && h.Game == p.GameId); var pack = Catalogue.Packs.FirstOrDefault(k => k.Id == p.GameId); var next = Continue(p); range.Show(InSiege.Shown(next.Drill));
        var shade = Ui.Shade(Vector2.Right, 0.5f, 0.95f); shade.SetAnchorsPreset(LayoutPreset.LeftWide); shade.OffsetRight = 960; AddChild(shade); low = Ui.Shade(Vector2.Up, 0.4f, 0.93f); low.SetAnchorsPreset(LayoutPreset.BottomWide); low.OffsetTop = -230; AddChild(low);
        scale.SetAnchorsPreset(LayoutPreset.BottomWide); scale.OffsetTop = -128; scale.OffsetBottom = -20; AddChild(scale); scale.Set(p.HFov, p.Cm360); range.Resized += Fit; Resized += Fit;
        var g = p.Game; var known = g?.Sights.Where(s => s.Model != "unknown").ToList() ?? new(); string game = g?.Name ?? (p.Name == "" ? "Custom setup" : p.Name); var col = Ui.Col(6); var sw = p.Starter ? Ui.Button("Enter your sensitivity", () => App.Go(new SetupScreen(null, false), false), "") : Ui.Button(st.Profiles.Count > 1 ? "Change setup" : "Edit setup", () => App.Go(new SetupsScreen()), "Quiet"); col.Add(Ui.Row(18, Ui.Text(game, Ui.T.Title), sw), Ui.Text(g?.AimMode == null ? "Hipfire" : p.SightAll is double all ? $"{g.AimMode.Global} {Fmt.Num(all)}" : "Sights: " + string.Join(", ", known.Select(s => $"{Guns.SightName(s.Id)} {Fmt.Num(p.SightValue(s))}")), Ui.T.Lead, Look.Muted), Ui.Gap(0, 26));
        if (p.MeasuredGain == null && g != null && p.Value is double v) { var r = Ui.Row(34, Value(g.Hip.VerticalSetting != null ? g.Hip.Setting : g.Hip.Setting, Fmt.Num(v))); if (g.Hip.VerticalSetting != null) r.Add(Value(g.Hip.VerticalSetting, Fmt.Num(p.ValueV ?? v))); col.Add(r); } col.Add(Ui.Gap(0, 6), Ui.Text($"{p.Cm360:0.0} cm for a full turn at {p.Dpi:0} DPI", Ui.T.Lead), p.Starter ? Ui.Text("A common starting point, not a setting from your game.", Ui.T.Body, Look.Muted) : null); var cov = g != null ? Coverage.Hip(g, p) : null; if (cov != null) col.Add(Ui.Text(cov.State switch { Cover.Verified => "Verified conversion", Cover.Calibrated => "Calibrated with your own measurement", _ => "Practice only: the turn distance is a published formula nobody has confirmed" }, Ui.T.Body, Look.Muted, true, 560));
        col.Add(Ui.Gap(0, 34)); var open = st.Sessions().FirstOrDefault(s => s.Decision == null && s.ProfileId == p.Id && (s.SightId == null || TestFlow.Sight(s, p) != null)); col.Add(Ui.Button(open != null ? "Resume sensitivity test" : "Start sensitivity test", () => { if (open != null) TestFlow.Run(open); else App.Open("test"); }, "Primary").Min(400)); col.Add(Ui.Gap(0, 4), Ui.Button("Continue training", () => App.Play(App.Spec(next.Drill, next.Level), () => App.Open("home"), siege: p.GameId == Core.Maps.SiegeDrills.Game), "Outline").Min(400), Ui.Text($"Next: {next.Drill.Name}. {next.Why}", Ui.T.Body, Look.Muted, true, 520));
        if (st.Settings.Streaks) { int n = Daily.Streak(st.History, DateOnly.FromDateTime(DateTime.Now)); if (n > 0) col.Add(Ui.Gap(0, 10), Ui.Text($"{n} day{(n == 1 ? "" : "s")} in a row", Ui.T.Body)); } _ = last; _ = pack; var pad = Ui.Pad(col, 96, 86, 0, 24); column = pad; var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = MouseFilterEnum.Pass }; sc.SetAnchorsPreset(LayoutPreset.FullRect); sc.OffsetTop = App.NavH; sc.AddChild(pad); AddChild(sc); Fit(); Callable.From(Fit).CallDeferred();
    }
    void Fit() { if (column != null) { bool room = column.GetCombinedMinimumSize().Y + App.NavH + 120 <= Size.Y; scale.Visible = room; low!.Visible = room; } scale.PicW = range.Image.Size.X; scale.MidX = Size.X / 2; scale.QueueRedraw(); } public override void _Process(double d) { if (Math.Abs(scale.PicW - range.Image.Size.X) > 0.5) Fit(); }
    static Control Value(string name, string v) => Ui.Col(-4, Ui.Text(v, Ui.T.Huge), Ui.Text(name, Ui.T.Body, Look.Muted));
    /// <summary>The next drill: anything queued, then the weakest or least played drill of the active game.</summary>
    public static (DrillDef Drill, Level Level, string Why) Continue(PlayerProfile p)
    {
        var st = App.Store; foreach (var q in st.Settings.Queue.ToList()) if (App.Find(q) is { } f) return (f.Drill, Level.Standard, "From your queue."); var pack = Catalogue.Packs.FirstOrDefault(k => k.Id == p.GameId) ?? Catalogue.Packs.First(k => k.Id == "shared"); var h = st.History.Where(x => x.Session == null).ToList(); var fresh = pack.Drills.FirstOrDefault(d => !h.Any(x => x.Root == d.Id)); if (fresh != null) return (fresh, Level.Standard, "You have not played it yet.");
        var weak = pack.Drills.OrderBy(d => h.Where(x => x.Root == d.Id).TakeLast(5).Average(x => x.Summary.Score) + h.Count(x => x.Root == d.Id && DateTime.TryParse(x.When, out var t) && (DateTime.UtcNow - t.ToUniversalTime()).TotalHours < 2) * 60).First(); return (weak, Level.Standard, "It is your lowest recent score in this pack.");
    }
}
public static class Fmt
{
    static readonly System.Globalization.CultureInfo C = System.Globalization.CultureInfo.InvariantCulture; public static string Num(double v) => Math.Round(v, 4).ToString("0.####", C); public static string Pct(double v) => double.IsFinite(v) ? $"{v * 100:0}%" : "None"; public static string Ms(double s) => double.IsFinite(s) ? $"{s * 1000:0} ms" : "None"; public static string Deg(double v) => double.IsFinite(v) ? $"{v:0.0}°" : "None"; public static string Time(double s) => s < 90 ? $"{Math.Round(s / 5) * 5:0} seconds" : $"{s / 60:0} minutes";
    public static string When(string iso) { if (!DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t)) return ""; t = t.ToLocalTime(); var n = DateTime.Now; return t.Date == n.Date ? "Today " + t.ToString("HH:mm", C) : t.Date == n.Date.AddDays(-1) ? "Yesterday " + t.ToString("HH:mm", C) : t.ToString("d MMM yyyy HH:mm", C); } public static string State(Cover c) => c switch { Cover.Verified => "Verified", Cover.Calibrated => "Calibrated", _ => "Practice only" }; public static string LevelName(Level l) => l.ToString();
}
