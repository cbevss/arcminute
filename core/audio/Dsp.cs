using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Arcminute.Core.Audio;

/// <summary>Second-order filter, transposed direct form II. Used to design ear filters and to make sounds, not on the audio thread.</summary>
public struct Biquad
{
    public double B0, B1, B2, A1, A2; double z1, z2;
    public double Run(double x) { double y = B0 * x + z1; z1 = B1 * x - A1 * y + z2; z2 = B2 * x - A2 * y; return y; }
    static Biquad Of(double b0, double b1, double b2, double a0, double a1, double a2) => new() { B0 = b0 / a0, B1 = b1 / a0, B2 = b2 / a0, A1 = a1 / a0, A2 = a2 / a0 };
    static (double C, double S, double Al) W(double f, double q, double rate) { double w = 2 * Math.PI * Math.Clamp(f, 5, rate * 0.48) / rate; return (Math.Cos(w), Math.Sin(w), Math.Sin(w) / (2 * q)); }
    public static Biquad Peak(double f, double q, double db, double rate) { var (c, _, al) = W(f, q, rate); double a = Math.Pow(10, db / 40); return Of(1 + al * a, -2 * c, 1 - al * a, 1 + al / a, -2 * c, 1 - al / a); }
    public static Biquad Low(double f, double q, double rate) { var (c, _, al) = W(f, q, rate); return Of((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al); }
    public static Biquad High(double f, double q, double rate) { var (c, _, al) = W(f, q, rate); return Of((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al); }
    public static Biquad Band(double f, double q, double rate) { var (c, _, al) = W(f, q, rate); return Of(al, 0, -al, 1 + al, -2 * c, 1 - al); }
    public static Biquad HighShelf(double f, double db, double rate)
    {
        var (c, s, _) = W(f, 0.7071, rate); double a = Math.Pow(10, db / 40), al = s / 2 * Math.Sqrt(2), r = 2 * Math.Sqrt(a) * al;
        return Of(a * (a + 1 + (a - 1) * c + r), -2 * a * (a - 1 + (a + 1) * c), a * (a + 1 + (a - 1) * c - r), a + 1 - (a - 1) * c + r, 2 * (a - 1 - (a + 1) * c), a + 1 - (a - 1) * c - r);
    }
}

public static class Db { public static double Gain(double db) => Math.Pow(10, db / 20); public static double Of(double g) => g <= 1e-9 ? -180 : 20 * Math.Log10(g); }

public static class Fir
{
    /// <summary>Dot product with four running sums, so the processor is never waiting for the one before.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    static float Dot(ref float x, ref float h, int n)
    {
        int w = Vector<float>.Count, i = 0; var a = Vector<float>.Zero; var b = a; var c = a; var d = a;
        for (; i <= n - 4 * w; i += 4 * w) { a += Vector.LoadUnsafe(ref x, (nuint)i) * Vector.LoadUnsafe(ref h, (nuint)i); b += Vector.LoadUnsafe(ref x, (nuint)(i + w)) * Vector.LoadUnsafe(ref h, (nuint)(i + w)); c += Vector.LoadUnsafe(ref x, (nuint)(i + 2 * w)) * Vector.LoadUnsafe(ref h, (nuint)(i + 2 * w)); d += Vector.LoadUnsafe(ref x, (nuint)(i + 3 * w)) * Vector.LoadUnsafe(ref h, (nuint)(i + 3 * w)); }
        for (; i <= n - w; i += w) a += Vector.LoadUnsafe(ref x, (nuint)i) * Vector.LoadUnsafe(ref h, (nuint)i); float y = Vector.Sum(a + b + c + d); for (; i < n; i++) y += Unsafe.Add(ref x, i) * Unsafe.Add(ref h, i); return y;
    }
    /// <summary>out[i] += sum of x[i + k] * h[k], with x holding taps - 1 samples of the past in front. h is stored reversed. Old and new filters are faded across the block.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void AddRamp(ReadOnlySpan<float> x, ReadOnlySpan<float> hOld, ReadOnlySpan<float> hNew, Span<float> o, int taps, bool same)
    {
        int n = o.Length; if (x.Length < n + taps - 1 || hOld.Length < taps || hNew.Length < taps) throw new ArgumentException("the history is too short"); float step = 1f / n; ref float rx = ref MemoryMarshal.GetReference(x); ref float ra = ref MemoryMarshal.GetReference(hOld); ref float rb = ref MemoryMarshal.GetReference(hNew);
        for (int i = 0; i < n; i++) { float yb = Dot(ref Unsafe.Add(ref rx, i), ref rb, taps); if (same) { o[i] += yb; continue; } float ya = Dot(ref Unsafe.Add(ref rx, i), ref ra, taps); o[i] += ya + (yb - ya) * ((i + 1) * step); }
    }
}

/// <summary>Eight-line feedback delay reverb. Decay is set per band from the room, so a tiled room rings and a carpeted one does not.</summary>
public sealed class Reverb
{
    static readonly int[] len = { 1423, 1637, 1889, 2131, 2371, 2633, 2917, 3251 }; readonly float[][] line = new float[8][]; readonly int[] at = new int[8]; readonly float[] lp = new float[8], lo = new float[8], gM = new float[8], gH = new float[8], gL = new float[8]; readonly float rate; float inLp;
    public Reverb(int rate) { this.rate = rate; for (int i = 0; i < 8; i++) line[i] = new float[len[i] * rate / 48000 + 1]; Set(0.4, 0.4, 0.3); }
    /// <summary>Seconds for each band to fall by 60 dB.</summary>
    public void Set(double low, double mid, double high) { for (int i = 0; i < 8; i++) { double t = line[i].Length / (double)rate; gL[i] = (float)Math.Pow(10, -3 * t / Math.Max(0.05, low)); gM[i] = (float)Math.Pow(10, -3 * t / Math.Max(0.05, mid)); gH[i] = (float)Math.Pow(10, -3 * t / Math.Max(0.05, high)); } }
    public void Add(ReadOnlySpan<float> x, Span<float> l, Span<float> r, float gain)
    {
        Span<float> v = stackalloc float[8]; const float kl = 0.045f, kh = 0.34f;
        for (int n = 0; n < x.Length; n++)
        {
            for (int i = 0; i < 8; i++)
            {
                float s = line[i][at[i]]; lo[i] += (s - lo[i]) * kl; lp[i] += (s - lp[i]) * kh; v[i] = lo[i] * gL[i] + (lp[i] - lo[i]) * gM[i] + (s - lp[i]) * gH[i];
            }
            l[n] += (v[0] - v[2] + v[4] - v[6]) * gain; r[n] += (v[1] - v[3] + v[5] - v[7]) * gain;
            for (int h = 1; h < 8; h <<= 1) for (int i = 0; i < 8; i += h << 1) for (int j = i; j < i + h; j++) { float a = v[j], b = v[j + h]; v[j] = a + b; v[j + h] = a - b; }
            inLp += (x[n] - inLp) * 0.6f; for (int i = 0; i < 8; i++) { line[i][at[i]] = v[i] * 0.35355339f + inLp * 0.25f + 1e-20f; if (++at[i] >= line[i].Length) at[i] = 0; }
        }
    }
    public void Clear() { foreach (var b in line) Array.Clear(b); Array.Clear(lp); Array.Clear(lo); inLp = 0; }
}

/// <summary>Peak limiter with a short look ahead. Channels share one gain so the sound image never moves.</summary>
public sealed class Limiter
{
    const int Look = 64; readonly float[] buf; readonly int ch; int w; float env = 1; readonly float rel; public float Ceiling = 0.891f; public float Lowest = 1; readonly float[] peaks = new float[Look];
    public Limiter(int channels, int rate) { ch = channels; buf = new float[Look * channels]; rel = 1 - MathF.Exp(-1f / (0.08f * rate)); }
    public void Run(Span<float> x)
    {
        int n = x.Length / ch;
        for (int i = 0; i < n; i++)
        {
            float pk = 0; for (int c = 0; c < ch; c++) { float s = x[i * ch + c]; if (!float.IsFinite(s)) s = x[i * ch + c] = 0; pk = MathF.Max(pk, MathF.Abs(s)); }
            peaks[w] = pk; float hi = 0; for (int k = 0; k < Look; k++) if (peaks[k] > hi) hi = peaks[k]; float want = hi > Ceiling ? Ceiling / hi : 1;
            env = want < env ? env + (want - env) * 0.12f : env + (want - env) * rel; if (env < Lowest) Lowest = env;
            int r = (w + 1) % Look; for (int c = 0; c < ch; c++) { buf[w * ch + c] = x[i * ch + c]; float y = buf[r * ch + c] * env; x[i * ch + c] = Math.Clamp(y, -Ceiling, Ceiling); } w = r;
        }
    }
    public const int Delay = Look - 1;
}

/// <summary>Windowed-sinc converter from the internal rate to the device's. Only used when they differ.</summary>
public sealed class Resampler
{
    const int Half = 16, Phases = 256; readonly float[] table = new float[(Phases + 1) * Half * 2]; readonly int ch; readonly double step; readonly float[] hist; int have; double pos; public double Ratio => 1 / step;
    public Resampler(int channels, int from, int to, int maxIn) { ch = channels; step = from / (double)to; hist = new float[(maxIn + Half * 4) * channels]; have = Half; double cut = Math.Min(1, to / (double)from) * 0.94; for (int p = 0; p <= Phases; p++) for (int k = 0; k < Half * 2; k++) { double x = k - Half + 1 - p / (double)Phases, s = Math.Abs(x) < 1e-9 ? cut : Math.Sin(Math.PI * x * cut) / (Math.PI * x), q = (x + Half) / (2.0 * Half); table[p * Half * 2 + k] = (float)(q is <= 0 or >= 1 ? 0 : s * (0.42 - 0.5 * Math.Cos(2 * Math.PI * q) + 0.08 * Math.Cos(4 * Math.PI * q))); } }
    /// <summary>How many input frames are needed before the given number of output frames can be made.</summary>
    public int Need(int outFrames) => Math.Max(0, (int)Math.Floor(pos + step * (outFrames - 1)) + Half * 2 - have);
    public void Run(ReadOnlySpan<float> x, Span<float> o)
    {
        x.CopyTo(hist.AsSpan(have * ch)); have += x.Length / ch; int n = o.Length / ch;
        for (int i = 0; i < n; i++) { int b = (int)pos; double f = (pos - b) * Phases; int p = (int)f; float m = (float)(f - p); int t0 = p * Half * 2, t1 = t0 + Half * 2; for (int c = 0; c < ch; c++) { float y = 0; for (int k = 0; k < Half * 2; k++) y += hist[(b + k) * ch + c] * (table[t0 + k] + (table[t1 + k] - table[t0 + k]) * m); o[i * ch + c] = y; } pos += step; }
        int drop = Math.Min((int)pos, have); if (drop > 0) { hist.AsSpan(drop * ch, (have - drop) * ch).CopyTo(hist); have -= drop; pos -= drop; }
    }
    public double DelayIn => Half;
}
