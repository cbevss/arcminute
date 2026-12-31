using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;

namespace Arcminute.Game;

/// <summary>A drill seen from outside with see-through walls: who walks where, and where the player stands. It can also be heard from the player's place.</summary>
public partial class DrillPreview : Control
{
    readonly RoomBox box = new(); readonly Over over; readonly List<Trial> l = new(); int i; double t = -.6; Vec3 focus; double dist = 20; double turn = 35; readonly Feed feed = new(); bool want; System.Threading.Tasks.Task? fetch; AudioSpec? spec; readonly bool still = App.Store.Settings.Access.ReducedMotion; public Action<bool>? Heard; /// <summary>Starts the next example by itself, for trying out settings.</summary>
    public bool Again; public bool Loud => want || feed.On;
    public DrillPreview() { over = new(this); box.SetAnchorsPreset(LayoutPreset.FullRect); over.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(box); AddChild(over); ClipContents = true; MouseFilter = MouseFilterEnum.Ignore; box.View.Soon = true; }
    System.Threading.Tasks.Task<List<Trial>>? next; bool ask; volatile bool gone;
    /// <summary>The preview always uses the same example rounds, so it never gives away a benchmark layout.</summary>
    public void Show(AudioSpec s) { Hush(); spec = s.Copy(); spec.Seed = 11; spec.Source = null; l.Clear(); ask = false; var q = spec; bool Stale() => gone || !ReferenceEquals(spec, q); next = System.Threading.Tasks.Task.Run(() => { var o = new List<Trial>(); int n = Math.Min(4, q.Trials > 0 ? q.Trials : 4); for (int k = 0; k < n && !Stale(); k++) try { o.Add(Gen.Make(q, k, q.D, null)); } catch (Exception e) when (e is InvalidDataException or ArgumentException) { break; } return o; }); }
    void Next(int k) { if (l.Count == 0) return; i = k % l.Count; t = -.6; (focus, dist) = Frame(l[i]); box.View.Load(l[i].Env); }
    /// <summary>A point and distance that fit a round's walking routes and the player into view.</summary>
    public static (Vec3, double) Frame(Trial c) { var all = c.Emits.SelectMany(e => e.Path.P).Append(c.Foot).ToList(); double w = all.Max(q => q.X) - all.Min(q => q.X), d = all.Max(q => q.Z) - all.Min(q => q.Z); return (new((all.Min(q => q.X) + all.Max(q => q.X)) / 2, c.Foot.Y + 1, (all.Min(q => q.Z) + all.Max(q => q.Z)) / 2), Math.Clamp(Math.Max(w, d) * 1.45 + 9, 11, 90)); }
    public static double Cut(Trial c) => Math.Max(c.Foot.Y, c.Emits.Where(e => e.Main).Select(e => e.Path.P.Max(q => q.Y)).DefaultIfEmpty(0).Max()) + 2.2;
    double Last => l.Count == 0 ? 1 : Math.Min(l[i].End, l[i].Hears.Any(h => h.Loop) ? 8 : l[i].SoundEnd + .8) + .6;
    /// <summary>Plays the round being shown through the player's own output, heard from where they would stand.</summary>
    public void Hear() { if (Loud) Hush(); else Hear(false); }
    void Hear(bool more) { if (l.Count == 0) { ask = next != null; return; } Speaker.Open(AudioFlow.Config(false)); var c = l[i]; fetch = System.Threading.Tasks.Task.Run(() => { foreach (var h in c.Hears.Select(h => (h.Sound, h.Take)).Distinct()) Sounds.Get(h.Sound, h.Take); }); want = true; if (!more) Heard?.Invoke(true); }
    public void Hush() { bool was = Loud; want = ask = false; feed.Stop(); if (was) { Speaker.Rest(); Heard?.Invoke(false); } }
    public override void _ExitTree() { gone = true; Hush(); }
    public override void _Process(double d)
    {
        if (next is { IsCompletedSuccessfully: true } n) { next = null; l.AddRange(n.Result); Next(0); if (ask) { ask = false; Hear(false); } } if (l.Count == 0) return; var c = l[i]; if (want && Speaker.Ready && fetch is not { IsCompleted: false }) { want = false; Speaker.Room(c.Env); Speaker.Bed(c.Env.Ambience, c.Env.Noise + c.Noise); feed.Start(c, 0); } if (feed.On) { Speaker.E?.Listen(new() { Eye = c.Eye, Yaw = c.Yaw }); feed.Tick(); t = feed.Now; if (t > Last) { if (Again) { feed.Stop(); Next(i + 1); Hear(true); } else { Hush(); Next(i + 1); } } } else if (want || still) t = still ? Math.Min(Last, 1.5) : 0; else { t += Math.Min(d, .05); if (t > Last) Next(i + 1); }
        c = l[i]; if (!still) turn += Math.Min(d, .05) * 3; var v = box.View; v.Open(true, Cut(c)); v.Clear(); Reveal.People(v, c, Math.Max(0, t)); v.Person(c.Foot, Role.Beacon); var dir = Ang.Dir(turn, -50); v.Look3(focus - dir * dist, turn, -50, 42); over.QueueRedraw();
    }
    partial class Over : Control
    {
        readonly DrillPreview w; public Over(DrillPreview p) { w = p; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw() { var img = w.box.Image; if (w.l.Count == 0 || img.Size.X < 2) return; var g = new Pen(this); double hf = 2 * Math.Atan(Math.Tan(21 * Ang.D2R) * img.Size.X / Math.Max(1, img.Size.Y)) * Ang.R2D; var d = Ang.Dir(w.turn, -50); var lens = new Lens(w.focus - d * w.dist, w.turn, -50, hf, 42, 1, img, g.K); var c = w.l[w.i]; foreach (var e in c.Emits) ReplayPane.Route(g, lens, e, Math.Max(0, w.t), e.Main ? Reveal.Source : Reveal.Other); if (lens.P(c.Eye) is { } a && lens.P(c.Eye + Ang.Dir(c.Yaw, 0) * 2.2) is { } b) { g.Line(a, b, Look.Text, 2); g.Tag(a + new Vector2(0, 34 * g.K), "You", 14, Look.Text); } }
    }
}
