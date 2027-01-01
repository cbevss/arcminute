using Arcminute.Core.Audio;
using Arcminute.Core.Sixth;

namespace Arcminute.Core.Friends;

/// <summary>What came out of playing a friend's recorded input again. Score is the normal result, Points the one that counts in a match, from 0 to 100.</summary>
public sealed record Verdict(bool Ok, double Score, double Points, string Why);

/// <summary>
/// Works out a score again from recorded input. This shows that the score belongs to that input on that layout. It cannot show who or what moved the mouse.
/// Everything here may come from another computer, so sizes, times and content are checked before anything is simulated.
/// </summary>
public static class ScoreCheck
{
    public const int MaxBytes = 12 << 20, MaxEvents = 6_000_000; public const long MaxRaw = 96 << 20; const int MaxText = 3 << 19; const double MaxSeconds = 2700;
    static InvalidDataException Bad(string s) => new(s);
    /// <summary>Points in a match. Rounds that were interrupted count as zero, so pausing never pays.</summary>
    public static double AimPoints(double score, int valid, int total) => total <= 0 || !double.IsFinite(score) ? 0 : Math.Round(Math.Clamp(score / 10 * Math.Min(1, valid / (double)total), 0, 100), 1);
    /// <summary>Two interrupted rounds are replaced for free. Every further one counts as a round with zero, and so does a round that was never finished.</summary>
    public static double EarPoints(double score, int done, int want, int voids) => want <= 0 || !double.IsFinite(score) ? 0 : Math.Round(Math.Clamp(score * done / Math.Max(want, done + Math.Max(0, voids - 2)), 0, 100), 1);
    public static double Points(AudioSim s) => EarPoints(s.Score, s.Done, s.Want, s.Voids);
    /// <summary>A Sixth Sense score as a share of a run where every sound is hit in its middle within 0.4 seconds. Sounds lost to an interruption count as zero.</summary>
    public static double SixthPoints(int score, SixthSpec s, int answers, int voids) { var q = s.Set; double full = Math.Max(1, s.Seconds / ((q.Gap0 + q.Gap1) / 2 + .4)) * (q.Streak ? 480 * 1.15 : 480); return Math.Round(Math.Clamp(100 * score / full * answers / Math.Max(1, answers + voids), 0, 100), 1); }
    /// <summary>A paused run is worth nothing in a match, because the others had no rest.</summary>
    public static double Points(SixthSim s) => s.Pauses > 0 ? 0 : SixthPoints(s.Score, s.S, s.Right + s.Wrong + s.Misses + s.Late, s.Voids);
    public static double Points(IReadOnlyList<OppResult> all, Scenario s) => AimPoints(Scoring.Summarise(all, s.Def).Score, all.Count(r => r.Invalid == null), s.Opps.Length);

    static void Times(IReadOnlyList<InEvent> ev, IReadOnlyList<double[]> snaps, double length)
    {
        if (!double.IsFinite(length) || length is < 0 or > MaxSeconds) throw Bad("The replay has an impossible length."); double last = 0; foreach (var e in ev) { if (!double.IsFinite(e.T) || e.T < last || e.T > length + 5 || !float.IsFinite(e.A) || !float.IsFinite(e.B) || !double.IsFinite(e.P)) throw Bad("The replay holds impossible input."); last = e.T; } last = -1; foreach (var s in snaps) { if (!double.IsFinite(s[0]) || s[0] < last || s[0] > length + 5) throw Bad("The replay is damaged."); last = s[0]; }
    }
    static void Settings(AimSettings a) { foreach (var p in typeof(AimSettings).GetProperties()) if (p.PropertyType == typeof(double) && (!double.IsFinite((double)p.GetValue(a)!) || Math.Abs((double)p.GetValue(a)!) > 1e6)) throw Bad("The replay holds impossible settings."); if (a.GainH <= 0 || a.GainV <= 0) throw Bad("The replay holds impossible settings."); }
    /// <summary>A player-made drill must be sound, and must not pose as one that belongs to Arcminute.</summary>
    public static void Safe(RunSpec s)
    {
        if (!Enum.IsDefined(s.Level) || s.Variant is not ("full" or "short") || s.Tune != null || s.Source != null || s.SourceStart != null || s.Mirror) throw Bad("The run was not played with standard settings."); if (s.Custom is { } d) { var e = DrillCheck.Validate(d); if (e.Count > 0) throw Bad(e[0]); if (d.Id != s.Drill || d.V != s.DrillV) throw Bad("The drill does not match its description."); if (Catalogue.Find(d.Id) != null) throw Bad("The drill replaces a built-in one."); }
        else { var f = Catalogue.Find(s.Drill) ?? throw Bad("The drill is not installed here."); if (f.Drill.V != s.DrillV) throw Bad("The drill has another version here."); }
        if (s.Kit != null && Guns.Problem(s.Kit, s.Def) is { } bad) throw Bad(bad);
    }
    public static void Safe(SixthSpec s) { if (s.Seconds > 900) throw Bad("The run is too long."); if (s.Focus >= 0) throw Bad("Practice for one direction cannot be compared."); s.Validate(); }
    public static SixthReplay ReadSixth(byte[] file) { if (file.Length > MaxBytes) throw Bad("The replay is too large."); var r = SixthReplay.FromBytes(file, MaxEvents, MaxRaw, MaxText); Times(r.Events, r.Snaps, r.Length); Settings(r.Aim); Safe(r.Spec); return r; }
    public static Replay ReadAim(byte[] file) { if (file.Length > MaxBytes) throw Bad("The replay is too large."); var r = Replay.FromBytes(file, MaxEvents, MaxRaw, MaxText); Times(r.Events, r.Snaps, r.Length); Settings(r.Aim); Safe(r.Spec); return r; }
    public static AudioReplay ReadEar(byte[] file) { if (file.Length > MaxBytes) throw Bad("The replay is too large."); var r = AudioReplay.FromBytes(file, MaxEvents, MaxRaw, MaxText); Times(r.Events, r.Snaps, r.Length); Settings(r.Aim); if (r.Spec.Source != null || r.Spec.Assisted) throw Bad("The run was not played with standard settings."); return r; }

    static Verdict Try(Func<Verdict> f) { try { return f(); } catch (Exception e) when (e is InvalidDataException or ArgumentException or InvalidOperationException or ArithmeticException or IndexOutOfRangeException or NullReferenceException or KeyNotFoundException or FormatException) { return new(false, 0, 0, e is InvalidDataException ? e.Message : "The replay could not be played."); } }
    static bool Stick(IEnumerable<InEvent> l) => l.Any(e => e.K == InKind.StickLook && (Math.Abs(e.A) > .1 || Math.Abs(e.B) > .1));
    static Verdict Run(Replay r) { var p = new Playback(r); var s = Scoring.Summarise(p.Results, p.S.Def); return new(p.Matches, Math.Round(s.Score, 3), AimPoints(s.Score, p.Results.Count(x => x.Invalid == null), p.S.Opps.Length), p.Problem ?? ""); }
    static Verdict Run(AudioReplay r) { var p = new AudioPlayback(r); int done = p.Rounds.Count(x => x.Valid), voids = p.Rounds.Count(x => !x.Valid), want = r.Spec.Trials > 0 ? r.Spec.Trials : r.Spec.Scene?.Rounds ?? r.Spec.Def!.Trials; double score = done == 0 ? 0 : Math.Round(p.Rounds.Where(x => x.Valid).Average(x => x.Score), 2); return new(p.Matches, score, EarPoints(score, done, want, voids), p.Problem ?? ""); }
    static Verdict Run(SixthReplay r, bool whole = false) { var p = new SixthPlayback(r, false); if (whole && p.Sim.Pauses > 0) throw Bad("The run was paused."); if (!p.Sim.Finished) throw Bad("The run was not played to its end."); return new(p.Matches, p.Sim.Pauses > 0 ? 0 : p.Sim.Score, Points(p.Sim), p.Problem ?? ""); }
    static string Text(object? o) => o == null ? "" : Json.Write(o);

    /// <summary>Checks a replay sent for one leaderboard.</summary>
    public static Verdict Board(byte[] file, BoardKey k) => Try(() =>
    {
        if (k.Kind == "aim") { var r = ReadAim(file); if (!k.Equals(BoardKey.Of(r.Spec, k.Input))) throw Bad("The replay belongs to another leaderboard."); if (k.Input == "mouse" && Stick(r.Events)) throw Bad("The run was played with a controller."); return Run(r); }
        if (k.Kind == "ear") { var r = ReadEar(file); if (!k.Equals(BoardKey.Of(r.Spec, k.Input))) throw Bad("The replay belongs to another leaderboard."); if (k.Input == "mouse" && Stick(r.Events)) throw Bad("The run was played with a controller."); return Run(r); }
        if (k.Kind == "sixth") { var r = ReadSixth(file); if (!k.Equals(BoardKey.Of(r.Spec, k.Input))) throw Bad("The replay belongs to another leaderboard."); if (k.Input == "mouse" && Stick(r.Events)) throw Bad("The run was played with a controller."); return Run(r, true); }
        throw Bad("Question results have no replay.");
    });
    /// <summary>Checks the replay of one round of a match against what everybody was asked to play.</summary>
    public static Verdict Round(byte[] file, PlayItem want) => Try(() =>
    {
        if (want.Aim is { } a) { var r = ReadAim(file); var s = r.Spec; if (s.Drill != a.Drill || s.DrillV != a.DrillV || s.Level != a.Level || s.Variant != a.Variant || s.Seed != a.Seed || Text(s.Custom) != Text(a.Custom) || Text(s.Kit) != Text(a.Kit)) throw Bad("The replay is of another round."); return Run(r); }
        if (want.Six is { } x) { var r = ReadSixth(file); if (Text(r.Spec) != Text(x)) throw Bad("The replay is of another round."); return Run(r); }
        if (want.Ear is { } q) { var r = ReadEar(file); if (Text(r.Spec) != Text(q)) throw Bad("The replay is of another round."); return Run(r); }
        throw Bad("Question results have no replay.");
    });
}
