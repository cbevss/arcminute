using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>
/// The angular scale. Over a range picture each tick sits exactly where that angle appears on screen, labelled with the
/// mouse travel it takes. In results it becomes a ruler of tested settings.
/// </summary>
public partial class AngleScale : Control
{
    public double HFov = 90, Cm360 = 40; public float PicW, MidX;
    public AngleScale() { MouseFilter = MouseFilterEnum.Ignore; }
    public void Set(double hfov, double cm) { HFov = hfov; Cm360 = cm; QueueRedraw(); }
    public override void _Draw()
    {
        float w = PicW > 0 ? PicW : Size.X, mid = MidX > 0 ? MidX : Size.X / 2; double t = Math.Tan(HFov / 2 * Ang.D2R); var big = Look.Font(560, 116); var sm = Look.Font(450); int max = (int)Math.Min(80, HFov / 2);
        DrawLine(new(0, 0), new(Size.X, 0), new(Look.Text, 0.55f), 1.5f, true); for (int d = -max; d <= max; d++) { float x = mid + (float)(Math.Tan(d * Ang.D2R) / t) * w / 2; bool ten = d % 10 == 0, five = d % 5 == 0; DrawLine(new(x, 0), new(x, ten ? 26 : five ? 17 : 9), new(Look.Text, ten ? 1 : five ? 0.8f : 0.5f), ten ? 2 : 1.2f, true); if (!ten || d == 0) continue; Mid(big, new(x, 52), Math.Abs(d) + "°", 20, Look.Text); Mid(sm, new(x, 75), $"{Cm360 * Math.Abs(d) / 360:0.00} cm", 16, Look.Muted); }
        DrawLine(new(mid, -34), new(mid, 40), Look.Accent, 4, true);
    }
    void Mid(Font f, Vector2 p, string s, int size, Color c) { float w = f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X; DrawString(f, p - new Vector2(w / 2, 0), s, HorizontalAlignment.Left, -1, size, c); }
}

/// <summary>Tested settings on one ruler, from slow to fast turns.</summary>
public partial class SettingScale : Control
{
    readonly List<(double Ratio, string Label, bool Now, bool Pick, bool Near)> pts; public SettingScale(List<(double, string, bool, bool, bool)> p) { pts = p; CustomMinimumSize = new(0, 128); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw()
    {
        double lo = Math.Log(pts.Min(p => p.Ratio)) - 0.06, hi = Math.Log(pts.Max(p => p.Ratio)) + 0.06; float X(double r) => (float)((Math.Log(r) - lo) / (hi - lo)) * (Size.X - 80) + 40; float y = 62; var f = Look.Font(560, 112); var s = Look.Font(450); DrawLine(new(0, y), new(Size.X, y), Look.Line, 1.5f, true); for (double r = 0.4; r < 2.6; r += 0.01) { float x = X(r); if (x < 0 || x > Size.X) continue; bool ten = Math.Round(r * 100) % 10 == 0; DrawLine(new(x, y), new(x, y + (ten ? 12 : 6)), new(Look.Text, ten ? 0.5f : 0.25f), 1, true); }
        var near = pts.Where(p => p.Near).ToList(); if (near.Count > 1) DrawLine(new(X(near.Min(p => p.Ratio)), y), new(X(near.Max(p => p.Ratio)), y), Look.Text, 5, true); float last = -999; int row = 0; foreach (var p in pts.OrderBy(p => p.Ratio)) { float x = X(p.Ratio); DrawLine(new(x, y - (p.Pick || p.Now ? 26 : 12)), new(x, y + 16), p.Pick ? Look.Accent : Look.Text, p.Pick ? 5 : p.Now ? 3 : 1.6f, true); float w = f.GetStringSize(p.Label, HorizontalAlignment.Left, -1, 18).X; row = x - last < w + 18 ? row + 1 : 0; last = x; DrawString(f, new(x - w / 2, y + 40 + (row % 2) * 22), p.Label, HorizontalAlignment.Left, -1, 18, p.Pick || p.Now ? Look.Text : Look.Muted); string? tag = p.Pick ? "Try this" : p.Now ? "Now" : null; if (tag != null) { float tw = s.GetStringSize(tag, HorizontalAlignment.Left, -1, 17).X; DrawString(s, new(x - tw / 2, y - 34), tag, HorizontalAlignment.Left, -1, 17, Look.Text); } }
        DrawString(s, new(0, y - 34), "Slower", HorizontalAlignment.Left, -1, 16, Look.Muted); float fw = s.GetStringSize("Faster", HorizontalAlignment.Left, -1, 16).X; DrawString(s, new(Size.X - fw, y - 34), "Faster", HorizontalAlignment.Left, -1, 16, Look.Muted);
    }
}
