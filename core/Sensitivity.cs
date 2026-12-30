namespace Arcminute.Core;

/// <summary>Physical sensitivity. Gain is degrees of turn per mouse count.</summary>
public static class Sens
{
    public const double MinGain = 1e-6, MaxGain = 2;
    public static void Check(double v, string what, double lo = 1e-9, double hi = 1e9) { if (!double.IsFinite(v) || v < lo || v > hi) throw new ArgumentOutOfRangeException(what, v, $"{what} must be a finite number from {lo} to {hi}"); }
    public static double Cm360(double gain, double dpi) { Check(gain, "gain", MinGain, MaxGain); Check(dpi, "dpi", 1, 100000); return 360 * 2.54 / (dpi * gain); }
    public static double GainFrom(double cm360, double dpi) { Check(cm360, "cm/360", 0.1, 10000); Check(dpi, "dpi", 1, 100000); return 360 * 2.54 / (dpi * cm360); }
    /// <summary>Gain from a ruler measurement: the camera turned this many degrees while the mouse moved this far.</summary>
    public static double GainMeasured(double degrees, double cm, double dpi) { Check(degrees, "degrees", 1, 7200); Check(cm, "distance", 0.5, 1000); return GainFrom(cm * 360 / degrees, dpi); }

    /// <summary>Summary of repeated ruler measurements. Disagreement is the largest gap from the mean, as a share of it.</summary>
    public static (double Gain, double Disagreement, double LeftRightGap, bool Ok) Measured(IReadOnlyList<(double Degrees, double Cm, bool Right)> trials, double dpi)
    {
        if (trials.Count == 0) throw new ArgumentException("no measurements"); var g = trials.Select(t => GainMeasured(t.Degrees, t.Cm, dpi)).ToList(); double m = Num.Mean(g), dis = g.Max(x => Math.Abs(x - m)) / m;
        var r = trials.Where(t => t.Right).Select(t => GainMeasured(t.Degrees, t.Cm, dpi)).ToList(); var l = trials.Where(t => !t.Right).Select(t => GainMeasured(t.Degrees, t.Cm, dpi)).ToList(); double gap = r.Count > 0 && l.Count > 0 ? Math.Abs(Num.Mean(r) - Num.Mean(l)) / m : double.NaN;
        return (m, dis, gap, r.Count > 0 && l.Count > 0 && dis <= 0.03 && gap <= 0.03);
    }
}

public enum FovKind { Horizontal, Vertical, Hor43, Hor169, Vert75 }

/// <summary>Camera projection. Kept apart from angular gain: changing it never changes how far the camera turns.</summary>
public static class Fov
{
    static double T(double deg) => Math.Tan(deg / 2 * Ang.D2R); static double A(double t) => 2 * Math.Atan(t) * Ang.R2D;
    public static double Convert(double fov, double fromAspect, double toAspect) => A(T(fov) * toAspect / fromAspect);
    /// <summary>True vertical field of view for a stated value under a convention.</summary>
    public static double Vertical(double value, FovKind k, double aspect)
    {
        Sens.Check(value, "field of view", 1, 179); Sens.Check(aspect, "aspect ratio", 0.5, 6);
        return k switch { FovKind.Vertical => value, FovKind.Horizontal => A(T(value) / aspect), FovKind.Hor43 => A(T(value) * 3 / 4), FovKind.Vert75 => value * 0.75, _ => A(T(value) * 9 / 16) };
    }
    public static double Horizontal(double value, FovKind k, double aspect) => A(T(Vertical(value, k, aspect)) * aspect);
    public static double FromVertical(double v, FovKind k, double aspect) => k switch { FovKind.Vertical => v, FovKind.Horizontal => A(T(v) * aspect), FovKind.Hor43 => A(T(v) * 4 / 3), FovKind.Vert75 => v / 0.75, _ => A(T(v) * 16 / 9) };
    /// <summary>Field of view after magnification about the image centre.</summary>
    public static double Zoomed(double fov, double zoom) => A(T(fov) / zoom);
    public static double Magnification(double hipV, double sightV) => T(hipV) / T(sightV);
    /// <summary>Gain ratio that matches movement at a fraction of the way from the centre to the screen edge. 0 is the centre.</summary>
    public static double MatchRatio(double hipFov, double sightFov, double at)
    {
        if (at <= 1e-6) return T(sightFov) / T(hipFov); return Math.Atan(at * T(sightFov)) / Math.Atan(at * T(hipFov));
    }
}
public static class Aspect
{
    public static readonly (string Name, double Value)[] Common = { ("16:9", 16 / 9.0), ("16:10", 1.6), ("4:3", 4 / 3.0), ("5:4", 1.25), ("3:2", 1.5), ("21:9", 64 / 27.0), ("32:9", 32 / 9.0) };
}
