namespace Arcminute.Core.Audio;

/// <summary>One part of hearing somebody and then shooting them, scored on its own.</summary>
public sealed record HearPart(string Id, string Name, double Score, string Text, int N);

/// <summary>Splits combined rounds into the parts that can go wrong, in the order they happen. Later parts only count where the ones before them gave them a fair chance.</summary>
public static class HearParts
{
    /// <summary>A crosshair further than this from the target was waiting for somewhere else, which is a listening mistake and not a placement one.</summary>
    public const double Far = 25;
    static bool Shot(Obs o) => o.Pre != null && (o.Shots != null || o.Hit != null);
    static bool Heard(Obs o) => o.Want is { Length: > 0 } w && o.Got != null ? w == o.Got : o.Pre <= Far;
    /// <summary>What cost this round the most, or nothing when it went well.</summary>
    public static string Cause(Obs o) => !Shot(o) ? "" : !Heard(o) ? "listen" : o.Pre > 10 ? "place" : o.Hit == null || (o.Shots ?? 1) > 2 ? "shot" : (o.Acq ?? 0) > .45 ? "reach" : "";
    public static List<HearPart> Of(IEnumerable<Obs> all)
    {
        var l = all.Where(Shot).ToList(); var o = new List<HearPart>(); if (l.Count == 0) return o; string Of(int k, int n) => $"{k} of {n}";
        int right = l.Count(Heard); o.Add(new("listen", "Listening", 100.0 * right / l.Count, $"You waited at the right place in {Of(right, l.Count)} rounds", l.Count));
        var h = l.Where(Heard).ToList(); if (h.Count == 0) return o; double pre = Num.Median(h.Select(x => x.Pre!.Value)); o.Add(new("place", "Crosshair placement", 100 * h.Average(x => Num.Clamp01((30 - x.Pre!.Value) / 27)), $"{pre:0.0}° from the target when it appeared", h.Count));
        var a = h.Where(x => x.Acq != null).ToList(); if (a.Count > 0) o.Add(new("reach", "Getting on target", 100 * a.Average(x => Num.Clamp01((1.1 - x.Acq!.Value) / 1.0)), $"{Num.Median(a.Select(x => x.Acq!.Value)) * 1000:0} ms from seeing it to the crosshair being on it", a.Count));
        int hit = h.Count(x => x.Hit != null), one = h.Count(x => x.Hit != null && x.Shots == 1); o.Add(new("shot", "The shot", 100 * h.Average(x => x.Hit == null ? 0 : x.Shots <= 1 ? 1 : Math.Max(.3, 1 - .2 * (x.Shots!.Value - 1))), $"{Of(hit, h.Count)} hit, {one} with the first shot", h.Count)); return o;
    }
    /// <summary>The part that cost the most, when one clearly did.</summary>
    public static HearPart? Weakest(IReadOnlyList<HearPart> l) => l.Count == 0 || l.Min(x => x.Score) >= 85 ? null : l.MinBy(x => x.Score);
}
