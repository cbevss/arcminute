namespace Arcminute.Core.Audio;

/// <summary>
/// A listener's head and ears. Radius sets how much later and quieter sound reaches the far ear. Pinna moves the ear notches up for
/// small ears and down for large ones. Depth is how strong the ear's own colouring is.
/// </summary>
public sealed record EarProfile(string Id, string Name, string About, double RadiusCm, double Pinna, double Depth);

/// <summary>
/// Head-related transfer functions computed from a structural head model: spherical head delay and shadow (Woodworth; Brown and Duda),
/// a shoulder echo, and outer-ear peaks and notches whose frequency follows elevation. It is a general model, not a measurement of
/// anyone's ears, so height and front or back are less certain than left or right until the listener turns.
/// </summary>
public sealed class Hrtf
{
    public const int Taps = 128, Short = 48, AzStep = 5, ElStep = 10; const int NA = 360 / AzStep, NE = 180 / ElStep + 1; public const double C = 343;
    public static readonly EarProfile[] Profiles =
    {
        new("medium", "Medium", "Average head and ears", 8.75, 1.0, 1.0), new("small", "Small", "Smaller head and ears", 7.9, 1.13, 1.0), new("large", "Large", "Larger head and ears", 9.6, 0.89, 1.0),
        new("narrow", "Narrow head, large ears", "Smaller delay between ears, lower ear notches", 8.1, 0.9, 1.1), new("strong", "Strong cues", "Average head with exaggerated height and rear cues", 8.9, 1.0, 1.55),
    };
    public static EarProfile Profile(string id) => Profiles.FirstOrDefault(p => p.Id == id) ?? Profiles[0];
    public readonly EarProfile P; public readonly int Rate; readonly float[] table; readonly double a; static readonly Dictionary<(string, int), Hrtf> cache = new();
    public static Hrtf Get(string id, int rate = 48000) { lock (cache) return cache.TryGetValue((id, rate), out var h) ? h : cache[(id, rate)] = new(Profile(id), rate); }

    public Hrtf(EarProfile p, int rate)
    {
        P = p; Rate = rate; a = p.RadiusCm / 100; table = new float[NA * NE * Taps]; var ir = new double[Taps]; double energy = 0, weight = 0;
        for (int e = 0; e < NE; e++) for (int z = 0; z < NA; z++)
            {
                double el = -90 + e * ElStep, az = z * AzStep; Design(Ang.Dir(az, el), ir); double s = 0; for (int k = 0; k < Taps; k++) { table[(e * NA + z) * Taps + Taps - 1 - k] = (float)ir[k]; s += ir[k] * ir[k]; } double w = Math.Max(0.02, Math.Cos(el * Ang.D2R)); energy += s * w; weight += w;
            }
        float g = (float)(1 / Math.Sqrt(energy / weight)); for (int i = 0; i < table.Length; i++) table[i] *= g;
    }
    static double Curve(double x, double[] xs, double[] ys) { if (x <= xs[0]) return ys[0]; for (int i = 1; i < xs.Length; i++) if (x <= xs[i]) { double k = (x - xs[i - 1]) / (xs[i] - xs[i - 1]); k = k * k * (3 - 2 * k); return ys[i - 1] + (ys[i] - ys[i - 1]) * k; } return ys[^1]; }
    static readonly double[] rise = { -90, -45, 0, 45, 90, 135, 180, 225, 270 }, n1f = { 5400, 6100, 7300, 9000, 10600, 10000, 8700, 6900, 5400 }, n1d = { 8, 15, 19, 14, 5, 7, 9, 9, 8 };
    static double Bump(double deg, double at, double width) { double d = Ang.Wrap(deg - at) / width; return Math.Exp(-d * d); }

    /// <summary>Impulse response of the left ear for a direction in head space (x right, y up, z ahead), without the arrival delay.</summary>
    void Design(Vec3 d, double[] ir)
    {
        var ear = Ang.Dir(-100, -4); double th = Ang.Between(d, ear), rate = Rate; const double am = 0.1, tm = 150; double al = 1 + am / 2 + (1 - am / 2) * Math.Cos(th / tm * Math.PI), beta = 2 * C / a, k2 = 2 * rate;
        // Head shadow: (alpha s + beta) / (s + beta), mapped to discrete time.
        double b0 = (al * k2 + beta) / (k2 + beta), b1 = (beta - al * k2) / (k2 + beta), a1 = (beta - k2) / (k2 + beta);
        double up = Math.Atan2(d.Y, d.Z) * Ang.R2D; if (up < -90) up += 360; double lat = Math.Asin(Math.Clamp(d.X, -1, 1)), mid = Math.Cos(lat), near = 0.65 + 0.35 * Math.Cos(th * Ang.D2R), dep = P.Depth, back = Math.Max(0, -d.Z), high = Math.Max(0, d.Y), low = Math.Max(0, -d.Y);
        double f1 = Curve(up, rise, n1f) * P.Pinna, depth1 = Curve(up, rise, n1d) * dep * near * (0.35 + 0.65 * mid);
        var fs = new[]
        {
            Biquad.Peak(4100 * P.Pinna, 1.1, (6.5 - 4 * back) * near, rate), Biquad.Peak(f1, 4.2, -depth1, rate), Biquad.Peak(Math.Min(f1 * 1.5, 15500), 5, -depth1 * 0.55, rate), Biquad.Peak(7600 * P.Pinna, 1.6, 7 * dep * Bump(up, 90, 42) * mid, rate),
            Biquad.HighShelf(4600, -9.5 * dep * back * (0.4 + 0.6 * mid), rate), Biquad.Peak(1150, 1.0, 2.8 * dep * Bump(up, 180, 50) * mid, rate), Biquad.HighShelf(2300, -5.5 * dep * Bump(up, -90, 48) * mid - 3 * low * low * dep, rate), Biquad.Peak(3300, 1.0, 1.8 * Bump(up, 0, 50) * mid, rate),
        };
        // Shoulder echo: later when the source is higher.
        int echo = (int)Math.Round(rate * (0.00035 + 0.00075 * (0.5 + 0.5 * Math.Sin(up * Ang.D2R)) * mid)); double eg = 0.2 * (0.3 + 0.7 * mid) * (1 - 0.6 * low), x1 = 0, y1 = 0;
        for (int i = 0; i < Taps; i++) { double x = i == 0 ? 1 : i == echo ? eg : 0, y = b0 * x + b1 * x1 - a1 * y1; x1 = x; y1 = y; for (int j = 0; j < fs.Length; j++) y = fs[j].Run(y); ir[i] = i > Taps - 24 ? y * (0.5 + 0.5 * Math.Cos(Math.PI * (i - (Taps - 24)) / 24.0)) : y; }
        _ = high;
    }

    /// <summary>Extra travel time around the head to one ear, in samples. Never negative.</summary>
    public double Delay(Vec3 d, bool right) { double x = Math.Clamp(right ? d.X : -d.X, -1, 1), th = Math.Acos(x); return Rate * a / C * (th < Math.PI / 2 ? 1 - x : 1 + th - Math.PI / 2); }
    public double MaxDelay => Rate * a / C * (1 + Math.PI / 2) + 2;

    /// <summary>Filters for both ears, stored reversed for the convolver. The head is symmetric, so the right ear is the mirrored left.</summary>
    public void Pick(Vec3 d, Span<float> l, Span<float> r, int taps) { double az = Ang.YawOf(d), el = Ang.PitchOf(d); One(az, el, l, taps); One(-az, el, r, taps); }
    void One(double az, double el, Span<float> o, int taps)
    {
        double e = (el + 90) / ElStep, z = az / AzStep; z -= Math.Floor(z / NA) * NA; int e0 = Math.Clamp((int)e, 0, NE - 2), z0 = (int)z % NA, z1 = (z0 + 1) % NA; float fe = (float)(e - e0), fz = (float)(z - Math.Floor(z)); int off = Taps - taps;
        var a = Row(e0, z0); var b = Row(e0, z1); var c = Row(e0 + 1, z0); var d = Row(e0 + 1, z1); float ka = (1 - fe) * (1 - fz), kb = (1 - fe) * fz, kc = fe * (1 - fz), kd = fe * fz; for (int i = 0; i < taps; i++) { int j = i + off; o[i] = a[j] * ka + b[j] * kb + c[j] * kc + d[j] * kd; }
    }
    ReadOnlySpan<float> Row(int e, int z) => table.AsSpan((e * NA + z) * Taps, Taps);
    /// <summary>Gain in dB of one ear at a frequency, for tests and the ear profile picture.</summary>
    public double Response(Vec3 d, double hz, bool right) { Span<float> l = stackalloc float[Taps], r = stackalloc float[Taps]; Pick(d, l, r, Taps); var h = right ? r : l; double re = 0, im = 0; for (int i = 0; i < Taps; i++) { double w = 2 * Math.PI * hz / Rate * i; double v = h[Taps - 1 - i]; re += v * Math.Cos(w); im -= v * Math.Sin(w); } return 10 * Math.Log10(re * re + im * im + 1e-18); }
}
