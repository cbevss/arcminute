namespace Arcminute.Core;

/// <summary>World space: x right, y up, z forward, metres. Yaw turns right, pitch turns up, both in degrees.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    /// <summary>Written out because the generated version also prints computed vectors, which never ends.</summary>
    public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"({X:0.###}, {Y:0.###}, {Z:0.###})");
    public static readonly Vec3 Zero = new(0, 0, 0);
    public static readonly Vec3 Up = new(0, 1, 0);
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public Vec3 Cross(Vec3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public Vec3 Normalised { get { var l = Length; return l < 1e-12 ? new(0, 0, 1) : this * (1 / l); } }
    public Vec3 MirrorX => new(-X, Y, Z);
    public static Vec3 Lerp(Vec3 a, Vec3 b, double k) => a + (b - a) * k;
    public static Vec3 Of(double[] a) => a.Length == 3 ? new(a[0], a[1], a[2]) : throw new FormatException("a point needs three numbers");
    public bool Finite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
}

/// <summary>Orthonormal basis. Built as yaw, then pitch, then roll.</summary>
public readonly record struct Basis(Vec3 R, Vec3 U, Vec3 F)
{
    public static readonly Basis Identity = new(new(1, 0, 0), new(0, 1, 0), new(0, 0, 1));
    public static Basis Euler(double yaw, double pitch = 0, double roll = 0)
    {
        var f = Ang.Dir(yaw, pitch);
        var r0 = new Vec3(Math.Cos(yaw * Ang.D2R), 0, -Math.Sin(yaw * Ang.D2R));
        var u0 = f.Cross(r0);
        if (roll == 0) return new(r0, u0, f);
        double c = Math.Cos(roll * Ang.D2R), s = Math.Sin(roll * Ang.D2R);
        return new(r0 * c - u0 * s, u0 * c + r0 * s, f);
    }
    public Vec3 ToWorld(Vec3 l) => R * l.X + U * l.Y + F * l.Z;
    public Vec3 ToLocal(Vec3 w) => new(R.Dot(w), U.Dot(w), F.Dot(w));
}

public static class Ang
{
    public const double D2R = Math.PI / 180, R2D = 180 / Math.PI;
    public static Vec3 Dir(double yaw, double pitch)
    {
        double y = yaw * D2R, p = pitch * D2R, c = Math.Cos(p);
        return new(Math.Sin(y) * c, Math.Sin(p), Math.Cos(y) * c);
    }
    public static double YawOf(Vec3 d) => Math.Atan2(d.X, d.Z) * R2D;
    public static double PitchOf(Vec3 d) => Math.Atan2(d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z)) * R2D;
    public static double Wrap(double a) { a %= 360; return a > 180 ? a - 360 : a <= -180 ? a + 360 : a; }
    public static double Between(Vec3 a, Vec3 b)
    {
        // atan2 form stays accurate for very small angles, where acos loses precision.
        var c = a.Cross(b).Length; return Math.Atan2(c, a.Dot(b)) * R2D;
    }
    /// <summary>Offset of a direction from the view, as (right, up) degrees in the plane of the view.</summary>
    public static (double H, double V) Offset(double viewYaw, double viewPitch, Vec3 dir)
    {
        var b = Basis.Euler(viewYaw, viewPitch); var l = b.ToLocal(dir.Normalised);
        double total = Math.Atan2(Math.Sqrt(l.X * l.X + l.Y * l.Y), l.Z) * R2D, m = Math.Sqrt(l.X * l.X + l.Y * l.Y);
        return m < 1e-12 ? (0, 0) : (total * l.X / m, total * l.Y / m);
    }
}

public static class Num
{
    public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    public static double Lerp(double a, double b, double k) => a + (b - a) * k;
    public static double Mean(IReadOnlyList<double> v) { if (v.Count == 0) return double.NaN; double s = 0; foreach (var x in v) s += x; return s / v.Count; }
    public static double Median(IEnumerable<double> v)
    {
        var a = v.ToArray(); if (a.Length == 0) return double.NaN; Array.Sort(a);
        int m = a.Length / 2; return a.Length % 2 == 1 ? a[m] : (a[m - 1] + a[m]) / 2;
    }
    public static double Sd(IReadOnlyList<double> v)
    {
        if (v.Count < 2) return double.NaN; var m = Mean(v); double s = 0; foreach (var x in v) s += (x - m) * (x - m);
        return Math.Sqrt(s / (v.Count - 1));
    }
}

/// <summary>xoshiro256** seeded through SplitMix64. Identical output on every platform and .NET version.</summary>
public sealed class Rng
{
    ulong a, b, c, d;
    public Rng(ulong seed) { a = Mix(ref seed); b = Mix(ref seed); c = Mix(ref seed); d = Mix(ref seed); }
    static ulong Mix(ref ulong s) { s += 0x9E3779B97F4A7C15; var z = s; z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9; z = (z ^ (z >> 27)) * 0x94D049BB133111EB; return z ^ (z >> 31); }
    public static ulong Hash(ulong x, ulong y) { var s = x ^ (y * 0xD6E8FEB86659FD93 + 0x9E3779B97F4A7C15); return Mix(ref s); }
    public static ulong Hash(string t, ulong salt = 0) { ulong h = 14695981039346656037 ^ salt; foreach (var ch in t) h = (h ^ ch) * 1099511628211; return Mix(ref h); }
    public ulong Next()
    {
        ulong r = ulong.RotateLeft(b * 5, 7) * 9, t = b << 17;
        c ^= a; d ^= b; b ^= c; a ^= d; c ^= t; d = ulong.RotateLeft(d, 45); return r;
    }
    public double Unit() => (Next() >> 11) * (1.0 / (1UL << 53));
    public double Range(double lo, double hi) => lo + (hi - lo) * Unit();
    public int Int(int n) => (int)(Unit() * n);
    public bool Coin() => (Next() >> 63) == 1;
    public double Gauss()
    {
        double u = 1 - Unit(), v = Unit();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }
    public void Shuffle<T>(IList<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = Int(i + 1); (l[i], l[j]) = (l[j], l[i]); } }
}

public static class Ray
{
    /// <summary>Distance along a unit ray to an oriented box, or infinity. A ray that starts inside returns 0.</summary>
    public static double Box(Vec3 o, Vec3 d, Vec3 centre, Vec3 half, in Basis b)
    {
        var p = o - centre;
        double t0 = 0, t1 = double.PositiveInfinity;
        if (!Slab(p.Dot(b.R), d.Dot(b.R), half.X, ref t0, ref t1)) return double.PositiveInfinity;
        if (!Slab(p.Dot(b.U), d.Dot(b.U), half.Y, ref t0, ref t1)) return double.PositiveInfinity;
        if (!Slab(p.Dot(b.F), d.Dot(b.F), half.Z, ref t0, ref t1)) return double.PositiveInfinity;
        return t0;
    }
    static bool Slab(double p, double d, double h, ref double t0, ref double t1)
    {
        if (Math.Abs(d) < 1e-12) return Math.Abs(p) <= h;
        double a = (-h - p) / d, b = (h - p) / d; if (a > b) (a, b) = (b, a);
        if (a > t0) t0 = a; if (b < t1) t1 = b; return t0 <= t1;
    }
    public static double Sphere(Vec3 o, Vec3 d, Vec3 c, double r)
    {
        var m = o - c; double b = m.Dot(d), q = m.Dot(m) - r * r; if (q <= 0) return 0; if (b > 0) return double.PositiveInfinity;
        double disc = b * b - q; return disc < 0 ? double.PositiveInfinity : -b - Math.Sqrt(disc);
    }
    /// <summary>Vertical capsule. halfLen is half the straight section between the caps.</summary>
    public static double Capsule(Vec3 o, Vec3 d, Vec3 c, double halfLen, double r)
    {
        double best = Math.Min(Sphere(o, d, c + Vec3.Up * halfLen, r), Sphere(o, d, c - Vec3.Up * halfLen, r));
        double mx = o.X - c.X, mz = o.Z - c.Z, a = d.X * d.X + d.Z * d.Z;
        if (a < 1e-12) return best;
        double b = mx * d.X + mz * d.Z, q = mx * mx + mz * mz - r * r, disc = b * b - a * q;
        if (disc < 0) return best;
        double t = (-b - Math.Sqrt(disc)) / a; if (t < 0) t = q <= 0 ? 0 : double.PositiveInfinity;
        if (double.IsFinite(t) && Math.Abs(o.Y + d.Y * t - c.Y) <= halfLen) best = Math.Min(best, t);
        return best;
    }
}
