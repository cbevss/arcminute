using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

/// <summary>Starts audio runs, saves them and decides which screen follows.</summary>
public static class AudioFlow
{
    static AudioStore St => App.Audio; public static TrainSettings Set => App.Audio.Settings;
    /// <summary>The configuration for the device in use, with the rules of a benchmark applied when one is played.</summary>
    public static SoundConfig Config(bool bench) => bench ? Set.Current.ForBenchmark() : Set.Current.Copy();
    public static string LevelFor(string drill) => Set.LevelOf.GetValueOrDefault(drill, "beginner");
    /// <summary>Settings for a practice run at the player's own level and way of answering.</summary>
    public static AudioSpec Practice(string drill, string? level = null, ulong? seed = null)
    {
        level ??= LevelFor(drill); var k = AudioDrills.Find(drill)!; var s = AudioSpec.For(drill, level, seed ?? App.NewSeed()); if (level == "custom" && Set.Custom.TryGetValue(drill, out var t)) s.Tune = Json.Clone(t); s.Answer = k.Choice ? Set.Answer : "aim"; s.Adaptive = Set.Adaptive && level != "custom"; s.Assisted = Set.Assist; if (s.Adaptive) s.Weights = AudioCoach.Weights(St.History); return s;
    }
    public static AudioSpec Repeat(AudioSpec src, Round r) { var o = src.Source ?? src; bool again = src.Source != null; return new() { Drill = o.Drill, V = o.V, Scene = o.Scene, Level = o.Level, D = again ? src.D : r.D, Answer = o.Answer, Seed = App.NewSeed(), Kit = o.Kit, Source = o, SourceTrial = again ? src.SourceTrial : r.I, SourceD = again ? src.SourceD : r.D, SourceW = again ? src.SourceW : r.W, Trials = Gen.Changes.Length, Assisted = Set.Assist }; }
    public static bool Setup() { App.Me(); return true; }
    /// <summary>Plays a run, saves it, then shows the results or calls back.</summary>
    public static void Play(AudioSpec s, Action back, string title = "", string note = "", Action<AudioResult>? after = null, bool auto = false, string leave = "Leave drill", string go = "Start", string set = "", bool asIs = false, bool siege = false, bool fixedPlace = false, Core.Maps.MapWant? want = null)
    {
        if (!Setup()) return;
        // Siege exercises always take place on a Siege map, whichever page they are started from.
        var o = s.Source ?? s; string from = o.Preset != "" ? o.Preset : o.Drill; if (o.Scene == null && !o.Drill.StartsWith("map.") && Core.Maps.SiegeDrills.KeyOf(from) is { } key && (siege || Core.Maps.SiegeDrills.Owned(from)))
        {
            void On(Core.Maps.Area a) => Play(Core.Maps.SiegeDrills.Into(o, a), back, title, note, after, auto, leave, go, set, asIs, false, fixedPlace); if (fixedPlace || o.Bench) On(Core.Maps.SiegeDrills.Fixed(key)); else InSiege.Find(key, On, back, want: want); return;
        }
        if (!asIs && s.Source == null && s.Shoots) { s = s.Copy(); s.Kit = Loadout.For(s); } if (s.Source == null && s.Scene == null && !s.Bench) { Set.Last = s.Copy(); St.Save(); }
        var spot = s.Source == null ? InSiege.Of(s.Drill) : null; if (spot != null) InSiege.Went(spot);
        App.Go(new AudioRunner(new() { Spec = s, Aim = App.Aim(App.Me()), Sound = Config(s.Bench), Title = title, Note = note, Leave = back, LeaveText = leave, Go = go, AutoStart = auto, InputKind = App.InputKind, Place = spot, Moved = fixedPlace || s.Bench || spot is not { } here ? null : a => { void On(Core.Maps.Area x) => Play(Core.Maps.SiegeDrills.Into(s, x), back, title, note, after, false, leave, go, set, asIs); if (a != null) On(a); else InSiege.Find(here.Key, On, back); }, Done = r => { r.Record.Set = set; if (r.Record.Rounds > 0) St.Add(r.Record, App.Store.Settings.SaveReplays ? r.Replay : null); if (after != null) after(r); else App.Go(new AudioResultsScreen(r.Record, r.Replay, back, r), false); } }), false);
    }
    public static void Benchmark(AudioSpec s, Action back, string set = "", Action<AudioResult>? after = null) => Play(s, back, s.Title, "Benchmark. The difficulty is fixed, the walls stay shut after each answer, and this layout counts once.", after, false, "Leave benchmark", "Start benchmark", set);
    public static void Practise(AudioSpec src, Round r, Action back) => Play(Repeat(src, r), back, "Practise this sound", "Three exact repeats, then mirrored, slower, faster, other recordings, more noise and other routes. Kept apart from your ratings.");
    public static void Tutorial(string drill, Action back) { if (!Setup()) return; var s = AudioSpec.For(drill, "beginner", 41); s.Trials = 3; App.Go(new AudioRunner(new() { Spec = s, Aim = App.Aim(App.Me()), Sound = Config(false), Title = s.Title + ", tutorial", Note = "Three short rounds. Nothing here is saved.", Tutorial = true, Leave = back, LeaveText = "Leave tutorial", Go = "Start tutorial", InputKind = App.InputKind, Done = r => { if (!Set.Learned.Contains(drill)) Set.Learned.Add(drill); St.Save(); App.Toast("Tutorial done. Try it on your own now."); back(); } }), false); }
    public static void Replay(AudioRecord r, Action back, int round = -1) { try { App.Go(new AudioReplayScreen(St.Replay(r.Id), r, round, back), false); } catch (InvalidDataException e) { App.Toast(e.Message); } }
    public static string KindName(string k) => k switch { "benchmark" => "Benchmark", "repeat" => "Repeat of one sound", "custom" => "Your own drill", _ => "Practice" };
    public static string EnvName(string id) => EnvLibrary.Find(id)?.Name ?? id;
    /// <summary>The best earlier result with the same settings as a run that is about to start, or NaN.</summary>
    public static double Best(AudioSim s, AudioRequest q) { var like = AudioRecord.From(s, 0, q.Sound, "", App.Profile?.Name ?? "", App.Profile?.GameId ?? "", q.InputKind).Like; double b = double.NaN; foreach (var h in St.History) if (h.Like == like && !(h.Score <= b)) b = h.Score; return b; }
    /// <summary>How a run stands against earlier ones like it.</summary>
    public static string Against(AudioRecord r) { var l = St.History.Where(h => h.Like == r.Like && h.Id != r.Id && string.CompareOrdinal(h.When, r.When) < 0).ToList(); if (r.Kind == "repeat") return "Repeats of one sound are kept apart from your ratings."; if (l.Count == 0) return "Your first run with these settings."; double b = l.Max(x => x.Score); return r.Score > b + .05 ? $"A new best, {r.Score - b:0.0} above the old one." : $"Your best with these settings is {b:0.0}, from {l.Count} earlier run{(l.Count == 1 ? "" : "s")}."; }
}

/// <summary>Plays the sounds of a round against the clock, for replays and previews. Slower playback spreads the sounds out and keeps their pitch.</summary>
public sealed class Feed
{
    Trial? t; double from, speed = 1; long q0; int next; public bool On { get; private set; } static readonly double F = System.Diagnostics.Stopwatch.Frequency;
    public void Start(Trial trial, double at, double rate = 1) { Stop(); t = trial; from = at; speed = rate; q0 = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(.07 * F); next = 0; On = true; while (next < t.Hears.Count && t.Hears[next].T < at - 1e-6) { var h = t.Hears[next]; if (h.Loop && (h.Stop <= 0 || h.Stop > at)) Put(h, at); next++; } }
    public void Stop() { if (On) Speaker.E?.StopAll(); On = false; }
    public double Now => On ? from + Math.Max(0, (System.Diagnostics.Stopwatch.GetTimestamp() - q0) / F * speed) : from;
    void Put(in Hear h, double at) { long due = q0 + (long)((at - from) / speed * F); var c = Speaker.Cmd(h, Speaker.FrameAt(due) is { } f ? (long)f : 0, -1); c.PathAt = at; Speaker.E?.Play(c); }
    public void Tick() { if (!On || t == null) return; double now = from + (System.Diagnostics.Stopwatch.GetTimestamp() - q0) / F * speed; while (next < t.Hears.Count && t.Hears[next].T < now + .2 * speed) { Put(t.Hears[next], t.Hears[next].T); next++; } foreach (var h in t.Hears) if (h.Loop && h.Stop > 0 && now > h.Stop && now < h.Stop + .1 * speed) Speaker.E?.Stop(h.Emit); }
}
