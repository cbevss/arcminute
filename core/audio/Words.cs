using System.Globalization;

namespace Arcminute.Core.Audio;

/// <summary>Answers put into plain sentences. Used in rounds, results and replays, so they always say the same thing.</summary>
public static class AudioWords
{
    static string D(double v) => Math.Abs(v).ToString("0", CultureInfo.InvariantCulture) + "°"; public static string Ms(double s) => (s * 1000).ToString("0", CultureInfo.InvariantCulture) + " ms"; static string M(double v) => v.ToString(v < 10 ? "0.0" : "0", CultureInfo.InvariantCulture) + " m";
    public static string Of(Obs o)
    {
        switch (o.K)
        {
            case "floor": return o.Got == "none" ? $"No answer. It was {o.Want!.ToLowerInvariant()}." : o.Ok ? $"{o.Want}. Right." : $"It was {o.Want!.ToLowerInvariant()}, you said {o.Got!.ToLowerInvariant()}.";
            case "way": return o.Got == "none" ? $"No answer. It came {Way(o.Want!)}." : o.Ok ? $"Right, it came {Way(o.Want!)}." : $"It came {Way(o.Want!)}, you said {Way(o.Got!)}.";
            case "distance": return o.Got == "none" ? $"No answer. It was {M(o.M)} away." : o.Said is { } s ? $"It was {M(o.M)} away, you said {M(s)}." : o.Ok ? $"Right, it was {M(o.M)} away." : $"It was {M(o.M)} away, you said {o.Got!.ToLowerInvariant()}.";
            case "react": return o.Got == "Too early" ? "Too early." : o.Want == "Wait" ? o.Ok ? "Right, that one was to be ignored." : "That one was to be ignored." : o.Got == "Wait" ? "Missed it." : o.Ok ? Ms(o.Rt ?? 0) + "." : "Wrong button.";
            case "track": return $"On the steps {(o.On ?? 0) * 100:0}% of the time, {D(o.Mean ?? 0)} away on average." + (o.Wrong > .1 ? $" On someone else {o.Wrong * 100:0}%." : "");
            case "shoot": { var p = o.Want != null ? o.Ok ? $"Right opening: {o.Want.ToLowerInvariant()}." : $"They came through {o.Want.ToLowerInvariant()}, you were on {(o.Got == "none" ? "no opening" : o.Got!.ToLowerInvariant())}." : o.Pre is { } q ? $"{D(q)} from the target when it appeared." : ""; return (p + (o.Hit is { } h ? $" Hit after {Ms(h)}." : " Not hit.")).Trim(); }
            case "order": return o.Got == "none" ? $"No answer for number {o.Want}." : o.Ok ? $"Number {o.Want} right, {D(o.Err ?? 0)} off." : $"Number {o.Want}: you shot where number {o.Got} was.";
        }
        if (o.Got == "none") return "No answer."; if (o.Err == null && o.Got != null) return o.Ok ? $"Right, {o.Want!.ToLowerInvariant()}." : $"It was {o.Want?.ToLowerInvariant()}, you said {o.Got.ToLowerInvariant()}."; if (o.K == "direction" && !o.Ok && o.Want != null && o.Got != null && o.Want != o.Got) return $"That was {o.Got.ToLowerInvariant()}, not {o.Want.ToLowerInvariant()}."; if (o.Err is not { } e) return ""; var l = new List<string>(); if (o.H is { } x && Math.Abs(x) >= 2) l.Add($"{D(x)} too far {(x > 0 ? "right" : "left")}"); if (o.Vt is { } v && Math.Abs(v) >= 2 && e > 2) l.Add($"{D(v)} too {(v > 0 ? "high" : "low")}"); string head = e < 2 ? "Right on it." : $"{D(e)} off" + (l.Count > 0 ? ": " + string.Join(" and ", l) + "." : "."); return head;
    }
    static string Way(string w) { int i = Array.IndexOf(Gen.Ways, w); return i switch { 0 => "straight to you", 1 => "through a wall or floor", 2 => "through an opening", _ => w.ToLowerInvariant() }; }
    public static string Round(Round r) => !r.Valid ? r.Why + ". This round does not count." : string.Join(" ", r.Obs.Select(Of).Where(s => s != ""));
    /// <summary>Where a source is against the view, in words.</summary>
    public static string Where(double az, double el, double m) { var s = Gen.Dial[(int)Math.Floor((Ang.Wrap(az) + 360 + 22.5) % 360 / 45) % 8]; return s + (el > 15 ? ", above" : el < -15 ? ", below" : "") + ", " + M(m); }
}
