using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Arcminute.Core.Sixth;
using Godot;

namespace Arcminute.Game;

/// <summary>Starts runs of Sixth Sense, finds their place, saves them and shows the results.</summary>
public static class SixthFlow
{
    static SixthStore St => App.Sixth; public static SixthSettings Set => App.Sixth.Settings;
    /// <summary>With a Siege setup the exercise belongs to the Siege maps, wherever it is started from.</summary>
    public static bool Siege => App.Me().GameId == SiegeDrills.Game;
    /// <summary>A run with the player's last choices, still without a place.</summary>
    public static SixthSpec Make() { var s = new SixthSpec { Level = Set.Level, Seconds = Set.Seconds, Move = Set.Move, Cue = Set.Cue, Sound = Set.Cue == "custom" ? Set.Sound : "", Repeat = Set.Repeat, Own = Set.Level == "custom" ? Json.Clone(Set.Own) : null, Game = App.Me().GameId, Seed = App.NewSeed(), Kit = Loadout.ForSixth() }; return s; }
    public static SixthSpec Into(SixthSpec s, Area a) { var n = s.Copy(); n.Env = a.Env; n.At = a.At.ToArray(); n.R = a.R; return n; }
    /// <summary>The place of a finished run, for showing it and for playing there again.</summary>
    public static Area At(SixthSpec s) { var e = EnvLibrary.Find(s.Env); var (r, f) = e == null ? (null, "") : SiegeDrills.FloorAt(e, s.Centre); return new("sixth", s.Env, "sixth", r?.Id ?? "", r?.Name ?? e?.Name ?? s.Env, f, s.At, s.R); }

    /// <summary>Whether the places of an environment are known already, so nothing has to be searched first.</summary>
    static bool Quick(string env, string level, SixthSetup? own) => SiegeDrills.Ready("sixth", env, level, own) || env == "ring" || EnvLibrary.Find(env) is { Map: null };
    public static Area? Chosen(IReadOnlyList<Area> l) => l.FirstOrDefault(a => a.Name == Set.Area) ?? l.FirstOrDefault();
    /// <summary>The place the next run outside Siege will use, or nothing while its map still has to be searched.</summary>
    public static Area? Peek(SixthSpec s) => Quick(Set.Env, s.Level, s.Own) ? Chosen(SiegeDrills.Areas("sixth", Set.Env, s.Level, s.Own)) : null;
    /// <summary>Finds the place and starts. Siege runs only ever get a Siege map.</summary>
    public static void Play(SixthSpec s, Action back, bool siege, string title = "", string note = "", Action<SixthResult>? after = null, string leave = "Leave drill", Area? at = null, bool fixedPlace = false, MapWant? want = null)
    {
        if (s.Own?.Problem() is { } bad) { App.Toast(bad); return; } void Go(Area a) => Run(Into(s, a), back, siege, title, note, after, leave, a, fixedPlace); if (at != null && (!siege || SiegeDrills.IsSiege(at.Env))) { Go(at); return; }
        if (siege) { if (fixedPlace) Go(SiegeDrills.Fixed("sixth", s.Seed, s.Level)); else InSiege.Find("sixth", Go, back, s.Own == null ? s.Level : "intermediate", s.Own, want); return; }
        // A run that names its environment, such as one from a leaderboard, takes place there. Everything else uses the player's choice.
        string env = s.Env != "" && EnvLibrary.Find(s.Env) != null ? s.Env : Set.Env; void Done(IReadOnlyList<Area> l) { if (Chosen(l) is { } a) Go(a); else { App.Toast($"{AudioFlow.EnvName(env)} has no place where all targets fit. Choose another place, or smaller distances."); back(); } }
        if (Quick(env, s.Level, s.Own)) { Done(SiegeDrills.Areas("sixth", env, s.Level, s.Own)); return; } var w = new Waiting(AudioFlow.EnvName(env), back); App.Go(w, false); w.Work = System.Threading.Tasks.Task.Run(() => { SiegeDrills.Areas("sixth", env, s.Level, s.Own); return ((Area?)null, ""); }); w.Then = _ => Done(SiegeDrills.Areas("sixth", env, s.Level, s.Own));
    }
    /// <summary>Plays a run whose place is settled.</summary>
    static void Run(SixthSpec s, Action back, bool siege, string title, string note, Action<SixthResult>? after, string leave, Area a, bool fixedPlace)
    {
        if (SiegeDrills.IsSiege(a.Env)) InSiege.Went(a); App.Go(new SixthRunner(new()
        {
            Spec = s, Aim = App.Aim(App.Me()), Sound = AudioFlow.Config(false), Place = InSiege.Say(a), Title = title, Note = note, LeaveText = leave, InputKind = App.InputKind, Best = St.Best(s.Like + "|" + App.InputKind)?.Score ?? double.NaN, Leave = back, At = siege ? a : null,
            Moved = fixedPlace || !siege ? null : x => { s.Kit = Loadout.ForSixth(); Play(s, back, true, title, note, after, leave, x); }, Done = r => { Keep(r); if (after != null) after(r); else App.Go(new SixthResults(r.Record, r.Replay, siege, back), false); }
        }), false);
    }
    /// <summary>The fixed test: always the same sounds in the same place.</summary>
    public static void Bench(Action back) { var s = new SixthSpec { Game = App.Me().GameId, Seed = BenchSeed, Env = "ring", Kit = Loadout.ForSixth() }; if (Siege) { Play(s, back, true, "", "Benchmark. The sounds and the place are the same every time.", fixedPlace: true); return; } Run(Into(s, SiegeDrills.Areas("sixth", "ring")[0]), back, false, "", "Benchmark. The sounds and the place are the same every time.", null, "Leave drill", SiegeDrills.Areas("sixth", "ring")[0], true); }
    static ulong BenchSeed => MapEx.BenchSeed("sixth"); public static bool IsBench(SixthSpec s) => s.Seed == BenchSeed && s.Kind == "standard" && s.Seconds == 60 && s.Level == "intermediate" && SiegeDrills.IsSiege(s.Env) == Siege;
    public static void Keep(SixthResult r) { if (r.Record.Answers > 0) St.Add(r.Record, App.Store.Settings.SaveReplays ? r.Replay : null); }
    public static void Replay(SixthRecord r, Action back, int call = -1) { try { App.Go(new SixthReplayScreen(St.Replay(r.Id), r, call, back), false); } catch (InvalidDataException e) { App.Toast(e.Message); } }

    // ---- Words ----
    public static string Length(double s) => s % 60 == 0 ? $"{s / 60:0} minute{(s == 60 ? "" : "s")}" : $"{s:0.#} seconds"; public static string MoveName(string m) => m == "free" ? "Free movement" : "Stationary";
    public static string SoundName(SixthSpec s) => s.Cue == "custom" ? Sounds.Find(s.Sound)?.Name ?? s.Sound : SixthCue.NameOf(s.Cue);
    public static string Say(SixthSpec s) => $"{SixthSetup.NameOf(s.Level)}, {Length(s.Seconds)}, {MoveName(s.Move).ToLowerInvariant()}, {char.ToLower(SoundName(s)[0])}{SoundName(s)[1..]}{(s.Repeat ? ", repeating until answered" : "")}{(s.Focus >= 0 ? ", practising " + (s.ByView ? SixthStats.SeenName(s.Focus, s.Set.Count) : SixthStats.Side(s.Focus, s.Set.Count)).ToLowerInvariant() : "")}";
    public static string Secs(double v) => double.IsFinite(v) ? $"{v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} s" : "None"; public static string Ms(double v) => double.IsFinite(v) ? $"{v * 1000:0} ms" : "None";
}

#if DEBUG
/// <summary>A scripted player for trying the real screens. It hears only what the run has started.</summary>
public sealed class SixthPilot
{
    int at = -1; bool shot; double cx, cy; readonly Rng r = new(11); int aim;
    public void Act(SixthSim s, double t, Action<InEvent> send)
    {
        if (s.Phase != SixthPhase.Open || s.Cur is not { } c) return; double q = t - c.Heard; if (at != c.I) { at = c.I; shot = false; cx = cy = 0; aim = r.Unit() < (Shots.Noise - 1) * .25 ? (c.Target + 2) % s.Targets.Length : c.Target; } if (q < .24 || shot) return;
        var d = s.Targets[aim] - s.Eye; double dy = Ang.Wrap(Ang.YawOf(d) - s.Yaw), dp = Ang.PitchOf(d) - s.Pitch, l = Math.Sqrt(dy * dy + dp * dp), k = l > 9 ? 9 / l : 1; var (gh, gv) = s.Ads > 0 && s.Zoom > 1 ? s.A.SightRatio(s.Zoom) : (1, 1); cx += dy * k / (s.A.GainH * Num.Lerp(1, gh, s.Ads)); cy += -dp * k / (s.A.GainV * Num.Lerp(1, gv, s.Ads)); int mx = (int)Math.Round(cx), my = (int)Math.Round(cy); cx = cy = 0; if (mx != 0 || my != 0) send(InEvent.Move(t, mx, my)); if (l < 1.2 && q > .4) { shot = true; send(InEvent.Down(t, Btn.Fire)); send(InEvent.Up(t, Btn.Fire)); }
    }
}
#endif
