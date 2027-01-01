using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>One exercise of the Siege section: where it is played, what it trains, and how it went on each map.</summary>
public partial class SiegePage : LearnPage
{
    static Level hard = Core.Level.Standard; static string ear = ""; readonly string id, key; Area? at; readonly VBoxContainer top = Ui.Col(16), past = Ui.Col(6); Preview? aimView; DrillPreview? earView;
    public static SiegePage? Open(string id, string level = "") { string root = SiegeDrills.Root(id); return SiegeDrills.KeyOf(root) is { } k && k != "sixth" ? new SiegePage(root, k, level, root == id ? null : InSiege.Of(id)) : null; }
    SiegePage(string id, string key, string level, Area? at)
    {
        this.id = id; this.key = key; this.at = at; if (Aim) { if (Enum.TryParse<Level>(level, true, out var l) && Enum.IsDefined(l)) hard = l; } else if (AudioDrills.Levels.Any(l => l.Id == level)) ear = level;
    }
    /// <summary>The exercise at the place shown now.</summary>
    public string Spot => at?.Id ?? ""; bool Aim => key.StartsWith("aim:"); AudioPreset? Preset => AudioGames.Preset(id); string EarLevel => ear != "" ? ear : Preset?.Level ?? (AudioFlow.LevelFor(id) is var v && v != "custom" ? v : "intermediate");
    string Link => (!SiegeDrills.Owned(id) ? "siege/" : Aim ? "drill/" : "preset/") + id;
    RunSpec AimSpec(string variant = "full") { var s = App.Spec(Catalogue.Find(id)!.Value.Drill, hard, variant); if (at == null) return s; s = SiegeDrills.Into(s, at); s.Kit = Loadout.For(s.Def); return s; }
    AudioSpec EarSpec() { var s = Preset is { } p ? p.Spec(App.NewSeed()) : AudioFlow.Practice(id, EarLevel); if (at != null) s = SiegeDrills.Into(s, at); s.Level = EarLevel; s.D = AudioDrills.LevelOf(EarLevel); s.Answer = s.Def is { Choice: true } ? AudioFlow.Set.Answer : "aim"; s.Assisted = AudioFlow.Set.Assist; s.Adaptive = AudioFlow.Set.Adaptive; if (s.Adaptive) s.Weights = AudioCoach.Weights(App.Audio.History); return s; }
    public override void _Ready()
    {
        at ??= InSiege.Peek(key); string skill = Aim ? Skills.Label(Catalogue.Find(id)!.Value.Drill.Skill) : AudioDrills.SkillName(AudioDrills.Find(Preset?.Drill ?? id)!.Skill);
        Frame(SiegeDrills.NameOf(key), (Aim ? "Siege aim exercise. " : "Siege listening exercise. ") + skill, Link, null, "", null, Links.Copy(() => $"{Link}@{(Aim ? hard.ToString().ToLowerInvariant() : EarLevel)}"), BoardScreen.Open(() => at == null ? null : Aim ? Core.Friends.BoardKey.Of(AimSpec(), App.InputKind) : Core.Friends.BoardKey.Of(EarSpec(), App.InputKind), look: "Quiet")); Body.Add(top, past); Fill();
    }
    void Fill()
    {
        top.Clear(); void Back() => Links.Return(); void Moved(Area? a) { at = a; Fill(); }
        Control? view = null; if (at != null) { if (Aim) { aimView = new() { VFov = App.Me().VFov }; view = aimView; } else { earView = new(); view = earView; } view.CustomMinimumSize = new(0, 330); view.SizeFlagsHorizontal = SizeFlags.ExpandFill; top.Add(Narrow ? view : Ui.Row(18, view, InSiege.Plan(at, 360, 330))); if (Aim) { aimView!.Show(SiegeDrills.Find(at.Id)!.Value.Drill, hard); if (App.Store.Settings.Access.ReducedMotion) aimView.SetProcess(false); } else earView!.Show(EarSpec()); }
        top.Add(InSiege.Row(key, at, Moved)); var go = Ui.Flow(12);
        if (Aim)
        {
            var play = Ui.Button("Play", () => App.Play(AimSpec(), Back, siege: true), "Primary"); go.Add(play, Ui.Button("Short run", () => App.Play(AimSpec("short"), Back, siege: true), "Outline"), Ui.Button("Benchmark", () => App.Play(App.Spec(Catalogue.Find(id)!.Value.Drill, Core.Level.Standard, "full", MapEx.BenchSeed(id)), Back, "", "Benchmark. The place and the targets are the same every time.", siege: true, fixedPlace: true), "Outline"), Ui.Choice(new[] { "Beginner", "Standard", "Advanced" }, (int)hard, i => { hard = (Level)i; Fill(); }, 170));
        }
        else
        {
            var lv = AudioDrills.Levels.Where(l => l.Id != "custom").ToList(); Button hear = null!; if (earView != null) { var v = earView; hear = Ui.Button("Hear an example", v.Hear); v.Heard = on => { if (IsInstanceValid(hear)) hear.Text = on ? "Stop" : "Hear an example"; }; } string bench = Preset?.Drill ?? id;
            go.Add(Ui.Button("Play", () => AudioFlow.Play(EarSpec(), Back, siege: true), "Primary"), Ui.Button("Benchmark", () => AudioFlow.Play(AudioSpec.Benchmark(SiegeDrills.Fixed("ear:" + bench).Id, App.NewSeed()), Back, "", "Benchmark. The place and the difficulty are fixed.", go: "Start benchmark", siege: true), "Outline"), Ui.Choice(lv.Select(l => l.Name).ToList(), lv.FindIndex(l => l.Id == EarLevel), i => { ear = lv[i].Id; Fill(); }, 170), hear);
        }
        top.Add(go); if (Aim) { var d = Catalogue.Find(id)!.Value.Drill; top.Add(Para(at != null ? SiegeDrills.Find(at.Id)!.Value.Drill.Trains : d.Trains), Fact("Tip", d.Cue, 110)); } else { var d = AudioDrills.Find(Preset?.Drill ?? id)!; top.Add(Para(Preset?.About ?? d.About), Fact("Scoring", d.Scoring, 110)); }
        past.Clear(); var runs = Aim ? App.Store.History.Where(h => h.Root == id && h.Session == null && !h.Tuned).Select(h => (h.Drill, h.When, Score: h.Summary.Score)).ToList() : App.Audio.History.Where(h => h.Root == id && h.Kind != "repeat" && h.Rounds > 0).Select(h => (h.Drill, h.When, h.Score)).ToList(); if (runs.Count == 0) return;
        past.Add(Head("Your runs")); foreach (var g in runs.GroupBy(r => r.Drill).OrderByDescending(g => g.Last().When, StringComparer.Ordinal)) { var l = g.ToList(); var place = InSiege.Of(g.Key); past.Add(Ui.Row(18, Ui.Text(place != null ? InSiege.Say(place) : g.Key == id ? "Before it moved to Siege maps" : "A map that is not installed").Min(Narrow ? 260 : 430), Ui.Text($"Best {l.Max(r => r.Score):0}", Ui.T.Strong).Min(110), Ui.Text($"{l.Count} run{(l.Count == 1 ? "" : "s")}, last {l[^1].Score:0}, {Fmt.When(l[^1].When).ToLowerInvariant()}", Ui.T.Body, Look.Muted))); }
    }
    public override void _ExitTree() => Speaker.Rest();
}
