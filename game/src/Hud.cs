using Arcminute.Core;
using Godot;
using CB = Arcminute.Core.Basis;

namespace Arcminute.Game;

/// <summary>Everything drawn over the range. All sizes are in physical pixels so the crosshair stays sharp at any interface scale.</summary>
public partial class Hud : Control
{
    public Sim? Sim; public RangeBox Box = null!; public double Now; public CrosshairSettings Cross = App.Store.Settings.Crosshair; /// <summary>True when nothing else says that a shot hit the wrong target.</summary>
    public bool Plain = true; public bool HitMarks = App.Store.Settings.HitMarks, CueText = App.Store.Settings.Access.CueText; public double HitAt = -9, WrongAt = -9, BlockAt = -9, EarlyAt = -9; public double GhostYaw = double.NaN, GhostPitch; float k = 1; Vector2 mid; Vector2 half; readonly Font font = Look.Font(560, 112), small = Look.Font(480);
    public Hud() { MouseFilter = MouseFilterEnum.Ignore; }
    Vector2? Project(double yaw, double pitch) { var v = Sim!.ViewAt(Now); var l = CB.Euler(v.Yaw, v.Pitch).ToLocal(Ang.Dir(yaw, pitch)); if (l.Z < 0.02) return null; double z = Sim.ZoomNow; return new((float)(mid.X + l.X / l.Z / (Math.Tan(Sim.A.HFov / 2 * Ang.D2R) / z) * half.X), (float)(mid.Y - l.Y / l.Z / (Math.Tan(Sim.A.VFov / 2 * Ang.D2R) / z) * half.Y)); }
    void Text(Vector2 at, string s, int size, Color c, HorizontalAlignment a = HorizontalAlignment.Center, Font? f = null) { f ??= font; float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X; var p = a == HorizontalAlignment.Center ? at - new Vector2(w / 2, 0) : a == HorizontalAlignment.Right ? at - new Vector2(w, 0) : at; DrawStringOutline(f, p, s, HorizontalAlignment.Left, -1, size, Math.Max(2, size / 6), new(0, 0, 0, 0.75f)); DrawString(f, p, s, HorizontalAlignment.Left, -1, size, c); }
    void Line(Vector2 a, Vector2 b, Color c, float w) { DrawLine(a, b, new(0, 0, 0, 0.6f * c.A), w + 2 * k); DrawLine(a, b, c, w); }
    public override void _Draw()
    {
        k = Math.Max(0.5f, GetViewport().GetFinalTransform().Scale.X); DrawSetTransform(Vector2.Zero, 0, Vector2.One / k); var img = Box.Image; mid = ((img.Position + img.Size / 2) * k).Round(); half = img.Size * k / 2; if (Sim == null) { Crosshair(this, mid, Cross); return; }
        var s = Sim; var o = s.O; double ads = s.Ads; if (ads > 0.5 && s.W.Zoom > 1.2) Reticle(s, (float)((ads - 0.5) * 2)); else if (s.W.Lag <= 0) Crosshair(this, mid, Cross); else Crosshair(this, mid, new CrosshairSettings { Style = "dot", Dot = 3, Size = 0, Color = Cross.Color, Alpha = 0.7 });
        if (s.W.Lag > 0) { var a = s.AimAt(Now); if (Project(a.Yaw, a.Pitch) is { } p) { DrawArc(p, 11 * k, 0, MathF.Tau, 28, new(0, 0, 0, 0.6f), 4 * k, true); DrawArc(p, 11 * k, 0, MathF.Tau, 28, Look.Text, 2 * k, true); } }
        if (double.IsFinite(GhostYaw) && Project(GhostYaw, GhostPitch) is { } gp) { DrawArc(gp, 7 * k, 0, MathF.Tau, 24, new(0, 0, 0, 0.5f), 3.5f * k, true); DrawArc(gp, 7 * k, 0, MathF.Tau, 24, new(Look.Text, 0.6f), 1.5f * k, true); }
        if (HitMarks && Now - HitAt < 0.13) for (int i = 0; i < 4; i++) { var d = Vector2.FromAngle(MathF.PI / 4 + i * MathF.PI / 2); Line(mid + d * 9 * k, mid + d * 16 * k, Look.Text, 2 * k); }
        if (Plain && Now - WrongAt < 0.5) Text(mid + new Vector2(0, 60 * k), "Wrong target", (int)(20 * k), Look.Text); else if (Now - EarlyAt < 0.5) Text(mid + new Vector2(0, 60 * k), "Too early", (int)(20 * k), Look.Text); else if (Now - BlockAt < 0.35) Text(mid + new Vector2(0, 60 * k), "Blocked", (int)(18 * k), Look.Muted);
        if (o != null && s.Phase == Phase.Gate && o.Gate is { } g)
        {
            var at = Project(g.Yaw, g.Pitch); float r = (float)(Math.Tan(g.R * Ang.D2R) / Math.Tan(s.A.VFov / 2 * Ang.D2R) * half.Y); if (at is { } q && Math.Abs(q.X - mid.X) < half.X * 0.96 && Math.Abs(q.Y - mid.Y) < half.Y * 0.94) { DrawArc(q, r, 0, MathF.Tau, 48, new(0, 0, 0, 0.55f), 5 * k, true); DrawArc(q, r, 0, MathF.Tau, 48, Look.Text, 2 * k, true); }
            else { var v = s.ViewAt(Now); double dy = Ang.Wrap(g.Yaw - v.Yaw), dp = g.Pitch - v.Pitch; var d = new Vector2((float)dy, (float)-dp).Normalized(); Arrow(mid + d * Math.Min(half.X, half.Y) * 0.55f, d, Look.Text, 18 * k); }
            if (Now - s.T + s.PhaseTime > 1.6) Text(mid + new Vector2(0, 96 * k), "Aim inside the circle", (int)(19 * k), Look.Text);
        }
        if (o?.Cue is { } c && s.Phase == Phase.Live && s.CueOn) Cue(s, o, c);
        float bx = mid.X + half.X - 40 * k, by = mid.Y + half.Y - 40 * k; if (s.W.Mag > 0) { Text(new(bx, by), s.Reloading ? "Reloading" : s.Ammo.ToString(), (int)(34 * k), Look.Text, HorizontalAlignment.Right); by -= 44 * k; } if (s.W.Zero != null) { Text(new(bx, by), $"{s.W.Zero[Math.Min(s.ZeroIndex, s.W.Zero.Length - 1)]:0} m", (int)(28 * k), Look.Text, HorizontalAlignment.Right); by -= 34 * k; Text(new(bx, by), "Range mark, " + Binds.First("zeroup").ToLower(), (int)(16 * k), Look.Muted, HorizontalAlignment.Right, small); by -= 30 * k; } if (s.S.Def.Weapons.Count > 1) Text(new(bx, by), s.W.Name, (int)(20 * k), Look.Text, HorizontalAlignment.Right);
        if (s.ChargeK > 0) { DrawArc(mid, 24 * k, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * (float)s.ChargeK, 40, new(0, 0, 0, 0.5f), 6 * k, true); DrawArc(mid, 24 * k, -MathF.PI / 2, -MathF.PI / 2 + MathF.Tau * (float)s.ChargeK, 40, Look.Text, 3 * k, true); }
        double sp = s.SpreadNow; if (sp > 0.25) { float r = (float)(Math.Tan(sp * Ang.D2R) * s.ZoomNow / Math.Tan(s.A.VFov / 2 * Ang.D2R) * half.Y); DrawArc(mid, r, 0, MathF.Tau, 48, new(Look.Text, 0.4f), 1.5f * k, true); }
    }
    void Arrow(Vector2 p, Vector2 d, Color c, float r) { var n = new Vector2(-d.Y, d.X); Line(p - d * r * 0.5f + n * r * 0.7f, p + d * r * 0.5f, c, 4 * k); Line(p - d * r * 0.5f - n * r * 0.7f, p + d * r * 0.5f, c, 4 * k); }
    void Cue(Sim s, Opportunity o, CueDef c)
    {
        // A cue points at the live position of its target, and every sound cue draws the same information.
        var tp = s.Targets.Length > c.To ? s.TargetPos(c.To, Now) : Vec3.Zero; var v = s.ViewAt(Now); double yaw = Ang.Wrap(Ang.YawOf(tp - s.Foot) - v.Yaw); if (c.K is "arrow" or "sound" or "bearing") { var d = Vector2.FromAngle((float)(yaw * Ang.D2R) - MathF.PI / 2); float r = 150 * k; if (Math.Abs(yaw) > 6 || c.K != "arrow") { DrawArc(mid, r, d.Angle() - 0.22f, d.Angle() + 0.22f, 16, new(0, 0, 0, 0.6f), 9 * k, true); DrawArc(mid, r, d.Angle() - 0.22f, d.Angle() + 0.22f, 16, Look.Text, 5 * k, true); } }
        if (c.Text != null && (CueText || c.K != "sound")) Text(mid - new Vector2(0, 190 * k), c.K == "bearing" ? $"{c.Text} {(int)Math.Round((Ang.YawOf(tp - s.S.StartPos) + 360) % 360):000}°" : c.Text, (int)(28 * k), Look.Text); if (c.K == "bearing") Compass(v.Yaw);
    }
    void Compass(double yaw) { float y = mid.Y - half.Y + 150 * k, span = 460 * k; for (int d = -60; d <= 60; d++) { double b = Math.Round(yaw) + d; float x = mid.X + (float)((b - yaw) / 60) * span; int m = (int)((b % 360 + 360) % 360); if (m % 5 != 0) continue; float h = m % 15 == 0 ? 14 * k : 7 * k; DrawLine(new(x, y), new(x, y + h), Look.Text, 1.5f * k); if (m % 15 == 0) Text(new(x, y - 6 * k), m.ToString("000"), (int)(15 * k), Look.Text, HorizontalAlignment.Center, small); } }
    void Reticle(Sim s, float a) => Scope(this, mid, half, k, a, s.A.VFov, s.ZoomNow);
    /// <summary>The sight picture over any view, in physical pixels.</summary>
    public static void Scope(CanvasItem on, Vector2 mid, Vector2 half, float k, float a, double vfov, double zoom)
    {
        // An original sight picture: a thin angular scale, one tick per quarter degree of real angle.
        float r = half.Y * 0.82f; var c = new Color(Look.Text, a); on.DrawArc(mid, r + half.X, 0, MathF.Tau, 96, new(0, 0, 0, 0.72f * a), half.X * 2, true); on.DrawArc(mid, r, 0, MathF.Tau, 96, new(0, 0, 0, a), 3 * k, true); double per = 0.25 * Ang.D2R * zoom / Math.Tan(vfov / 2 * Ang.D2R) * half.Y; int step = per < 7 * k ? (per * 4 < 7 * k ? 4 : 2) : 1; for (int i = step; i * per < r * 0.92; i += step) { float d = (float)(i * per), h = i % (step * 4) == 0 ? 9 * k : 4 * k; foreach (var g in new[] { -1, 1 }) { on.DrawLine(mid + new Vector2(g * d, -h), mid + new Vector2(g * d, h), new(0, 0, 0, 0.5f * a), 3 * k); on.DrawLine(mid + new Vector2(g * d, -h), mid + new Vector2(g * d, h), c, 1.4f * k); } if (i % (step * 4) == 0) on.DrawLine(mid + new Vector2(-h / 2, d), mid + new Vector2(h / 2, d), c, 1.4f * k); }
        float gap = 5 * k; foreach (var d in new[] { Vector2.Left, Vector2.Right, Vector2.Down }) { var p = mid + d * gap; var q = mid + d * r * 0.09f; on.DrawLine(p, q, new(0, 0, 0, 0.6f * a), 3.6f * k); on.DrawLine(p, q, new(Look.Accent, a), 1.6f * k); } on.DrawCircle(mid, 1.6f * k, new(Look.Accent, a));
    }
    /// <summary>Draws in physical pixels around a centre. Shared by the range, the editor and the home preview.</summary>
    public static void Crosshair(CanvasItem ci, Vector2 c, CrosshairSettings x, float mag = 1)
    {
        var col = new Color(x.Color) { A = (float)x.Alpha }; var dark = new Color(0, 0, 0, 0.85f * (float)x.Alpha); float t = (float)Math.Max(1, Math.Round(x.Thick)) * mag, g = (float)Math.Round(x.Gap) * mag, s = (float)Math.Round(x.Size) * mag, o = (float)Math.Round(x.Outline) * mag; void Bar(float l, float u, float w, float h) { if (w <= 0 || h <= 0) return; if (o > 0) ci.DrawRect(new(c.X + l - o, c.Y + u - o, w + 2 * o, h + 2 * o), dark); ci.DrawRect(new(c.X + l, c.Y + u, w, h), col); }
        float h2 = MathF.Floor(t / 2); if (x.Style is "cross" or "tee") { Bar(-g - s - h2, -h2, s, t); Bar(g + t - h2, -h2, s, t); if (x.Style != "tee") Bar(-h2, -g - s - h2, t, s); Bar(-h2, g + t - h2, t, s); } else if (x.Style == "circle") { float r = g + s; if (o > 0) ci.DrawArc(c, r, 0, MathF.Tau, 48, dark, t + 2 * o, true); ci.DrawArc(c, r, 0, MathF.Tau, 48, col, t, true); }
        if (x.Dot > 0) { float r = (float)x.Dot * mag / 2; if (o > 0) ci.DrawCircle(c, r + o, dark); ci.DrawCircle(c, r, col); } else if (x.Style == "dot") ci.DrawCircle(c, Math.Max(1.5f, s / 2) * mag, col);
    }
}
