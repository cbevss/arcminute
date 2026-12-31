using System.Diagnostics;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
using Godot;

namespace Arcminute.Game;

/// <summary>What the player has set up inside one map. Targets and sounds are kept between visits. A map file can bring its own to start from.</summary>
public sealed class RoamKit
{
    public sealed class Aim { public Vec3 P; public bool Low; public Vec3? To; public double Gone = -9; public Vec3 At(double t) { if (To is not { } b) return P; double l = Math.Max(.1, (b - P).Length), k = t * 1.8 / l % 2; return Vec3.Lerp(P, b, k > 1 ? 2 - k : k); } public double Tall => Low ? 1.2 : 1.76; }
    public sealed class Snd { public Vec3 P; public string Id = "eq.reload"; public double Every = 2.5, Next; }
    public readonly EnvTweak Tweak = new() { Set = new() }; public readonly List<Aim> Aims = new(); public readonly List<Snd> Sounds = new(); static readonly Dictionary<string, RoamKit> all = new();
    public static RoamKit Of(string env) { if (!all.TryGetValue(env, out var k)) { all[env] = k = new(); k.Put(Learn.Shelf.State.Kits.GetValueOrDefault(env) ?? EnvLibrary.Find(env)?.Marks); } return k; } public static void Forget(string env) { all.Remove(env); if (Learn.Shelf.State.Kits.Remove(env)) Learn.Shelf.Save(); } public static void Clear() => all.Clear();
    /// <summary>Moves what the player placed in a map along when the map itself becomes larger or smaller.</summary>
    public static void Rescale(string env, double f) { all.Remove(env); var st = Learn.Shelf.State; void P(double[] a) { for (int i = 0; i < 3 && i < a.Length; i++) a[i] = Math.Round(a[i] * f, 3); } foreach (var m in st.Kits.GetValueOrDefault(env) ?? new()) { P(m.At); if (m.To != null) P(m.To); } foreach (var s in st.Spots.GetValueOrDefault(env) ?? new()) P(s); Learn.Shelf.Save(); }
    void Put(List<MarkDef>? l) { Aims.Clear(); Sounds.Clear(); foreach (var m in l ?? new()) if (m.At.Length != 3 || m.To is { Length: not 3 }) continue; else if (m.Kind == "sound") { if (Core.Audio.Sounds.Find(m.Sound) != null) Sounds.Add(new() { P = Vec3.Of(m.At), Id = m.Sound, Every = Math.Clamp(m.Every, .5, 10) }); } else Aims.Add(new() { P = Vec3.Of(m.At), Low = m.Low, To = m.To == null ? null : Vec3.Of(m.To) }); }
    public List<MarkDef> Marks() { double[] A(Vec3 v) => new[] { Math.Round(v.X, 3), Math.Round(v.Y, 3), Math.Round(v.Z, 3) }; return Aims.Select(a => new MarkDef { At = A(a.P), To = a.To is { } t ? A(t) : null, Low = a.Low }).Concat(Sounds.Select(s => new MarkDef { Kind = "sound", At = A(s.P), Sound = s.Id, Every = s.Every })).Take(100).ToList(); }
    /// <summary>What the map itself brings, in the same order and rounding as a kit writes it.</summary>
    static List<MarkDef> Brought(string env) { var k = new RoamKit(); k.Put(EnvLibrary.Find(env)?.Marks); return k.Marks(); }
    /// <summary>Keeps the targets and sounds for the next visit, unless they are just what the map brings.</summary>
    public void Keep(string env) { var l = Marks(); var kits = Learn.Shelf.State.Kits; bool own = Json.Write(l) != Json.Write(Brought(env)); if (own ? Json.Write(kits.GetValueOrDefault(env)) == Json.Write(l) : !kits.ContainsKey(env)) return; if (own) kits[env] = l; else kits.Remove(env); Learn.Shelf.Save(); }
}

/// <summary>Walking through a map. The same blocks stop the player, the shots, the view and the sound as in every exercise there.</summary>
public partial class RoamScreen : Control
{
    /// <summary>A strategy laid over a building: what each player does, step by step, and the room chosen for it.</summary>
    public sealed class Plan { public string Name = "", Note = ""; public List<(string Phase, string Who, string Text, Vec3? At, string Room)> Steps = new(); public int I; public Action Done = () => { }; }
    static Plan? next; Plan? plan; public static void With(Plan p) => next = p; void Turn_(int d) { if (plan is { } p) p.I = Math.Clamp(p.I + d, 0, p.Steps.Count - 1); }
    readonly EnvDef def; readonly Action back; readonly RoamKit kit; readonly RoomBox box = new(); readonly Marks marks; readonly AimSettings aim; readonly double vfov; readonly InputSettings inp = App.Store.Settings.Input; readonly RawMouse? raw = App.Raw; EnvInst env; Body body; double yaw, pitch, ads, clock, lag; long last; bool on; Vec3 eye0, eye1; static readonly double F = Stopwatch.Frequency;
    readonly HashSet<string> held = new(); static bool gun, mySteps = true, seeSounds = true, fly; static double pace = 1, tall = 1.65; static int sightAt; readonly List<Loadout.Glass> glass; double sight => glass[Math.Clamp(sightAt, 0, glass.Count - 1)].Zoom; GunDef? arm; Recoil? recoil; readonly Kick kick = new(); readonly Rng kickRng = new(1); double nextShot; double Yaw => yaw + kick.Yaw; double Pitch => Math.Clamp(pitch + kick.Pitch, -89, 89); static string sound = "eq.reload"; static bool low; double stepped, shown; bool ground = true; Vec3? m0, m1; bool measuring; int shots, hits; string room = ""; PanelContainer? panel; EnvMap? map; static string tab = "map"; Vec3? walkFrom; readonly bool silent = Speaker.Silent;
    static (double, double, double, double)? spot; public static void StartAt(Vec3 p, double yaw) => spot = (p.X, p.Y, p.Z, yaw);
    public RoamScreen(string id, Action b)
    {
        def = EnvLibrary.Find(id)!; back = b; glass = Loadout.Sights(App.Me()).Prepend(new("", "No magnification", 1)).ToList(); Arm(); plan = next; next = null; if (plan != null) tab = "plan"; else if (tab == "plan") tab = "map"; kit = RoamKit.Of(id); env = new(def, kit.Tweak, false, false); var s = spot ?? (def.Stands.Count > 0 ? (def.Stands[0].At[0], def.Stands[0].At[1], def.Stands[0].At[2], def.Stands[0].Yaw) : (0, 0, 0, 0)); spot = null; body = new(env, new(s.Item1, s.Item2, s.Item3), Gait.For(def.Map?.Games.FirstOrDefault() ?? "")); yaw = s.Item4; body.M.Eye = tall; aim = App.Profile is { Ready: true } p ? App.Aim(p) : new(); vfov = App.Profile is { Ready: true } q ? q.VFov : 58.7155; marks = new(this); eye0 = eye1 = body.Eye(yaw);
    }
    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect); box.SetAnchorsPreset(LayoutPreset.FullRect); marks.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(box); AddChild(marks); if (App.Profile is { Ready: true } p) { box.Aspect = p.Aspect; box.Stretch = p.Stretch; } box.View.Load(env); Speaker.Open(AudioFlow.Config(false)); Speaker.Room(env); Speaker.Bed(env.Ambience, env.Noise); last = Stopwatch.GetTimestamp(); if (Together.Walking(def.Id) && Together.P!.S.Seats.FindIndex(x => x.N == Together.P.My) is > 0 and var nth) Go(body.Foot + Ang.Dir(yaw + 90 + nth * 137.5, 0) * (1 + nth * .15), yaw); Panel();
    }
    public override void _ExitTree() { Release(); Speaker.Rest(); kit.Keep(def.Id); }
    public override void _Notification(int w) { if ((w == NotificationApplicationFocusOut || w == NotificationWMWindowFocusOut) && on) Callable.From(() => { if (IsInsideTree()) Panel(); }).CallDeferred(); }
    void Walk() { panel?.QueueFree(); panel = null; map = null; held.Clear(); Input.UseAccumulatedInput = false;
#if DEBUG
        if (!Shots.Pilot)
#endif
        Input.MouseMode = Input.MouseModeEnum.Captured; if (inp.Backend == "raw" && raw != null && !raw.Start()) App.Toast(raw.Error + " Using the engine's mouse input instead."); on = true; }
    void Release() { raw?.Stop(); Input.MouseMode = Input.MouseModeEnum.Visible; on = false; held.Clear(); }

    // ---- Input ----
    void Arm() { arm = Loadout.Carried; recoil = Loadout.CarriedRecoil; kick.Clear(); }
    void Look(double dx, double dy) { double kh = 1, kv = 1; if (ads > 0) { var (h, v) = aim.SightRatio(sight); kh = Num.Lerp(1, h, ads); kv = Num.Lerp(1, v, ads); } double turn = dx * aim.GainH * kh * (aim.InvertX ? -1 : 1), rise = -dy * aim.GainV * kv * (aim.InvertY ? -1 : 1); if (recoil != null) { turn = Kick.Pull(ref kick.Yaw, turn); rise = Kick.Pull(ref kick.Pitch, rise); } yaw = Ang.Wrap(yaw + turn); pitch = Math.Clamp(pitch + rise, -89, 89); }
    public override void _Input(InputEvent e)
    {
        if (!on) { if (e is InputEventKey { Pressed: true, Echo: false } k0 && (k0.PhysicalKeycode == Key.Tab || Binds.Of("key:" + k0.PhysicalKeycode).Contains("pause")) && panel != null && GetViewport().GuiGetFocusOwner() is not LineEdit) { Walk(); GetViewport().SetInputAsHandled(); } return; }
        switch (e) { case InputEventMouseMotion m: if (raw is not { Active: true }) Look(m.ScreenRelative.X, m.ScreenRelative.Y); break; case InputEventMouseButton b: if (raw is not { Active: true }) Key_("mouse:" + (int)b.ButtonIndex, b.Pressed); break; default: if (Binds.NameOf(e, out bool dn) is { } n) Key_(n, dn); break; } GetViewport().SetInputAsHandled();
    }
    static readonly (int Down, int Up, string Name)[] btn = { (1, 2, "mouse:1"), (4, 8, "mouse:2"), (0x10, 0x20, "mouse:3") };
    void Drain(long now) { if (raw is not { Active: true }) return; raw.Ensure(); while (raw.TryRead(now, out var r)) { if (r.Dx != 0 || r.Dy != 0) Look(r.Dx, r.Dy); int b = r.Buttons; if (b == 0) continue; for (int i = 0; i < 3; i++) { var n = RawMouse.Swapped && i < 2 ? btn[1 - i].Name : btn[i].Name; if ((b & btn[i].Down) != 0) Key_(n, true); if ((b & btn[i].Up) != 0) Key_(n, false); } if ((b & 0x40) != 0) Key_(r.Data == 1 ? "mouse:8" : "mouse:9", true); if ((b & 0x80) != 0) Key_(r.Data == 1 ? "mouse:8" : "mouse:9", false); if ((b & 0x400) != 0) Key_(r.Wheel > 0 ? "mouse:4" : "mouse:5", true); } }
    void Key_(string name, bool down)
    {
        foreach (var a in Binds.Of(name))
        {
            bool tg = a == "ads" && inp.AdsToggle || a is "leanleft" or "leanright" && inp.LeanToggle || a == "crouch" && inp.CrouchToggle; if (tg) { if (down && !held.Remove(a)) { held.Add(a); if (a == "leanleft") held.Remove("leanright"); if (a == "leanright") held.Remove("leanleft"); } continue; } if (!down) { held.Remove(a); continue; } held.Add(a);
            switch (a) { case "fire" when gun: if (arm == null) Fire(); else if (clock >= nextShot) { nextShot = clock; Shots_(); } break; case "pause": case "map": CallDeferred(MethodName.Panel); break; case "use": Use(); break; case "place": Place(); break; case "emit": Emit(); break; case "measure": Measure(); break; case "point" when Together.Walking(def.Id): aimed = Ahead(out _); aimedAt = clock; Friends_(0); break; case "spot": SaveSpot(); break; case "zeroup" or "zerodown" when !gun && plan != null: Turn_(a == "zeroup" ? -1 : 1); break; case "zeroup" or "zerodown" when gun: sightAt = Math.Clamp(Math.Min(sightAt, glass.Count - 1) + (a == "zeroup" ? 1 : -1), 0, glass.Count - 1); break; }
        }
    }

    // ---- Things to do in the world ----
    Vec3 Ahead(out Vec3 n, double max = 200) { var eye = body.Eye(yaw); var d = Ang.Dir(yaw, pitch); double t = env.Cast(eye, d, max); n = d; return eye + d * (double.IsFinite(t) ? Math.Min(t, max) : max); }
    Vec3? Ground(Vec3 p) { double y = body.Floor(p + Vec3.Up * .1, .32, 30); return double.IsFinite(y) ? new Vec3(p.X, y, p.Z) : null; }
    void Use()
    {
        var eye = body.Eye(yaw); var d = Ang.Dir(yaw, pitch); Portal? best = null; double top = .55; foreach (var p in env.Portals) { if (p.Kind is "stairs" or "opening") continue; var v = p.C - eye; double l = v.Length; if (l > 3.2) continue; double k = l < .7 ? 1 : v.Normalised.Dot(d); if (k > top) { top = k; best = p; } } if (best == null) { App.Toast("There is no door, window or hatch within reach."); return; }
        double was = best.Open; kit.Tweak.Set![best.Id] = was > .5 ? 0 : 1; var next = new EnvInst(def, kit.Tweak, false, false); var trial = new Body(next, body.Foot, body.M); if (!trial.Fits(body.Foot, body.Height)) { kit.Tweak.Set[best.Id] = was; App.Toast("You are standing in the way."); return; } Swap(next); Speaker.At(best.Kind == "window" ? "env.glass" : was > .5 ? "env.doorclose" : "env.dooropen", best.C);
    }
    void Swap(EnvInst n) { env = n; body.E = n; box.View.Load(n); Speaker.Room(n); map?.Show(n, true); }
    void Place() { var p = Ahead(out var d, 80); if (Ground(p - d * .35) is not { } g) { App.Toast("There is no floor there."); return; } if (walkFrom is { } a) { walkFrom = null; if ((g - a).Length < .4) { App.Toast("Choose a second place further away."); return; } kit.Aims.Add(new() { P = a, To = g, Low = low }); return; } kit.Aims.Add(new() { P = g, Low = low }); gun = true; }
    void Emit() { var p = Ahead(out var d, 80) - d * .12; kit.Sounds.Add(new() { P = p, Id = sound }); }
    void Measure() { var p = Ahead(out _); if (!measuring || m1 != null) { measuring = true; m0 = p; m1 = null; } else m1 = p; }
    void SaveSpot() { var l = Learn.Shelf.State.Spots.TryGetValue(def.Id, out var q) ? q : Learn.Shelf.State.Spots[def.Id] = new(); if (l.Count >= 40) { App.Toast("Forty places are saved here already. Remove one first."); return; } l.Add(new[] { Math.Round(body.Foot.X, 2), Math.Round(body.Foot.Y, 2), Math.Round(body.Foot.Z, 2), Math.Round(yaw, 1) }); Learn.Shelf.Save(); App.Toast($"Saved as place {l.Count}."); }
    void Go(Vec3 p, double? look = null) { var f = Ground(p + Vec3.Up * .4) ?? p; if (!body.Fits(f, body.M.Eye + .12)) { double best = 9; Vec3? near = null; for (int i = 0; i < 160; i++) { double r = .15 * Math.Sqrt(i), a = i * 137.5; if (Ground(p + Ang.Dir(a, 0) * r + Vec3.Up * .4) is { } g && Math.Abs(g.Y - p.Y) < 1.6 && body.Fits(g, body.M.Eye + .12) && (g - p).Length < best) { best = (g - p).Length; near = g; } } if (near is not { } ok) { App.Toast("There is no room to stand there."); return; } f = ok; } body = new(env, f, body.M); if (look is { } y) { yaw = y; pitch = 0; } eye0 = eye1 = body.Eye(yaw); }
    /// <summary>Every shot that is due by now, at the rate of the gun. A gun that is not automatic needs a new press for each.</summary>
    void Shots_() { do { Fire(); kick.Shot(recoil!, nextShot, Pitch, kickRng); nextShot += 60 / arm!.Rpm; } while (arm.Auto && nextShot <= clock); }
    void Fire()
    {
        shots++; Sfx.Effect("shot"); var o = body.Eye(yaw); var d = Ang.Dir(Yaw, Pitch); double wall = env.Cast(o, d, 400); if (!double.IsFinite(wall)) wall = 400; RoamKit.Aim? hit = null; double best = wall; foreach (var a in kit.Aims) { if (clock - a.Gone < 1.1) continue; var f = a.At(clock); double r = .22; if (Near(o, d, f + Vec3.Up * r, f + Vec3.Up * (a.Tall - r), out double t) < r && t < best) { best = t; hit = a; } } if (hit != null) { hit.Gone = clock; hits++; Sfx.Effect("hit"); }
    }
    /// <summary>The smallest distance between a ray and an upright line, and where on the ray that is.</summary>
    static double Near(Vec3 o, Vec3 d, Vec3 a, Vec3 b, out double t) { var u = b - a; var w = o - a; double B = d.Dot(u), C = u.Dot(u), D = d.Dot(w), E = u.Dot(w), den = C - B * B, s = den < 1e-9 ? 0 : (E - B * D) / den; s = Math.Clamp(s, 0, 1); t = Math.Max(0, (a + u * s - o).Dot(d)); s = Math.Clamp((o + d * t - a).Dot(u) / C, 0, 1); t = Math.Max(0, (a + u * s - o).Dot(d)); return (o + d * t - (a + u * s)).Length; }

    /// <summary>The target nearest to the crosshair: how far it is and how wide it looks.</summary>
    (double M, double W)? Facing() { if (!on || kit.Aims.Count == 0) return null; var eye = body.Eye(yaw); var d = Ang.Dir(yaw, pitch); double best = Math.Cos(8 * Ang.D2R); (double, double)? o = null; foreach (var a in kit.Aims) { if (clock - a.Gone < 1.1) continue; var v = a.At(clock) + Vec3.Up * (a.Tall / 2) - eye; double k = v.Normalised.Dot(d); if (k > best && env.Sees(eye, a.At(clock) + Vec3.Up * (a.Tall - .25))) { best = k; o = (v.Length, 2 * Math.Atan(.22 / v.Length) * Ang.R2D); } } return o; }

    // ---- Walking with friends ----
    Vec3? aimed; double aimedAt, told; readonly Dictionary<int, (Vec3 Foot, double Yaw)> seen = new(); readonly List<(string Name, Vec3 Foot, double Tall, Color C, Vec3? Mark)> friends = new();
    /// <summary>Tells the others where this player is and draws them where they are, moving smoothly between messages.</summary>
    void Friends_(double d)
    {
        friends.Clear(); if (!Together.Walking(def.Id)) return; if (aimed != null && clock - aimedAt > 8) aimed = null; double height = body.Eye(yaw).Y - body.Foot.Y + .12; if (d == 0 || clock - told > .1) { told = clock; Together.Here(new() { Map = def.Id, X = body.Foot.X, Y = body.Foot.Y, Z = body.Foot.Z, Yaw = yaw, Pitch = pitch, Low = Math.Clamp(height, .4, 2.2), Mark = aimed is { } a ? new[] { a.X, a.Y, a.Z } : null, Room = room.Length > 60 ? room[..60] : room }); } if (d == 0) return;
        foreach (var (s, x, _) in Together.Others(def.Id)) { var to = new Vec3(x.X, x.Y, x.Z); var at = seen.TryGetValue(s.N, out var w) && (w.Foot - to).Length < 4 ? Vec3.Lerp(w.Foot, to, Math.Min(1, d * 14)) : to; seen[s.N] = (at, x.Yaw); double h = Math.Clamp(x.Low, .5, 2.2) / 2; if ((at - body.Foot).Length > .5) box.View.Put(at + Vec3.Up * h, .22, Math.Max(.05, h - .22), Role.Protected); Vec3? m = x.Mark is { } q ? new Vec3(q[0], q[1], q[2]) : null; if (m is { } p) box.View.Put(p, .08, 0, Role.Beacon); friends.Add((s.Name, at, h * 2, Together.Of(s), m)); }
        if (aimed is { } mine) box.View.Put(mine, .08, 0, Role.Beacon);
    }

    // ---- Every frame ----
    public override void _Process(double _)
    {
        long now = Stopwatch.GetTimestamp(); double d = Math.Min(.1, (now - last) / F); last = now; clock += d; if (on) { Drain(now); if (arm != null) { if (gun && arm.Auto && held.Contains("fire") && clock >= nextShot) Shots_(); kick.Settle(recoil!, clock, d); } double want = gun && held.Contains("ads") ? 1 : 0; ads += Math.Clamp(want - ads, -d / .2, d / .2); Move(d); }
        double k = Num.Clamp01(lag / Dt); var eye = Vec3.Lerp(eye0, eye1, k); var v = box.View; v.Clear(); foreach (var a in kit.Aims) if (clock - a.Gone > 1.1) { double h = a.Tall / 2; v.Put(a.At(on ? clock : 0) + Vec3.Up * h, .22, h - .22, Role.Hostile); } if (seeSounds) foreach (var s in kit.Sounds) v.Put(s.P, .09, 0, Role.Beacon); Friends_(d); v.Look3(eye, Yaw, Pitch, vfov, 1 + (sight - 1) * ads); if (body.Lean != 0) v.Cam.RotateObjectLocal(Vector3.Forward, (float)(-body.Roll * Ang.D2R));
        Speaker.E?.Listen(new() { Eye = eye, Yaw = yaw, Pitch = pitch }); if (Speaker.Ready) foreach (var s in kit.Sounds) if (clock >= s.Next) { s.Next = clock + s.Every; Speaker.At(s.Id, s.P, 0, 1, 10 + kit.Sounds.IndexOf(s) % 40); }
        int ri = env.RoomAt(body.Foot + Vec3.Up * .3); room = ri >= 0 ? env.Rooms[ri].D.Name : ""; marks.QueueRedraw(); if (map != null && clock > shown) { shown = clock + .1; Me(map); map.QueueRedraw(); }
    }
    const double Dt = 1 / 240.0;
    void Move(double d)
    {
        lag += d; while (lag >= Dt)
        {
            lag -= Dt; eye0 = eye1; double f = (held.Contains("forward") ? 1 : 0) - (held.Contains("back") ? 1 : 0), r = (held.Contains("right") ? 1 : 0) - (held.Contains("left") ? 1 : 0); if (fly) { var v = Ang.Dir(yaw, pitch) * f + Ang.Dir(yaw + 90, 0) * r + Vec3.Up * ((held.Contains("jump") ? 1 : 0) - (held.Contains("crouch") ? 1 : 0)); if (v.Length > .01) body.Foot += v.Normalised * (Dt * 5 * pace * (held.Contains("sprint") ? 3 : 1)); body.Vel = Vec3.Zero; body.Crouch = 0; eye1 = body.Foot + Vec3.Up * body.M.Eye; continue; }
            var was = body.Distance; body.Step(Dt * pace, new Wish { Forward = f, Right = r, Yaw = yaw, Walk = held.Contains("walk"), Sprint = held.Contains("sprint"), Crouch = held.Contains("crouch"), Jump = held.Contains("jump"), Aim = ads > .5, Lean = (held.Contains("leanright") ? 1 : 0) - (held.Contains("leanleft") ? 1 : 0) }); eye1 = body.Eye(yaw); if ((eye1 - eye0).Length > 1.2) eye0 = eye1;
            stepped += body.Distance - was; double sp = Math.Sqrt(body.Vel.X * body.Vel.X + body.Vel.Z * body.Vel.Z); string kind = body.Crouch > .5 ? "crouch" : body.Sprinting ? "sprint" : sp < 2.7 ? "walk" : "run"; if (!ground && body.Ground) { Step_("land"); stepped = 0; } ground = body.Ground; if (body.Ground && !body.Climbing && stepped > Walker.Gait(kind).Stride) { stepped = 0; Step_(kind); }
        }
    }
    void Step_(string kind) { if (mySteps && !fly) Speaker.At($"step.{env.SurfaceAt(body.Foot)}.{kind}", body.Foot + Vec3.Up * .05, 0, .55f, 2); }

    // ---- The panel beside the view ----
    static readonly (string Id, string Name)[] tabs = { ("plan", "Plan"), ("map", "Map"), ("place", "Targets and sounds"), ("move", "Movement"), ("make", "Make an exercise") };
    void Panel()
    {
        Release(); panel?.QueueFree(); map = null; var c = Ui.Col(14); var bar = Ui.Flow(14); foreach (var (id, name) in tabs) { if (id == "plan" && plan == null) continue; var n = id; var b = Ui.Button(name, () => { tab = n; Panel(); }, "Tab"); b.ToggleMode = true; b.ButtonPressed = tab == id; bar.AddChild(b); } var go = Ui.Button("Walk", Walk, "Primary", "Escape or Tab also goes back to walking"); c.Add(Ui.Row(12, Ui.Text(def.Name, Ui.T.Head).Trim(), go, Ui.Button("Leave", back, "Outline")), bar);
        Control body_ = tab switch { "plan" when plan != null => PlanTab(plan), "place" => PlaceTab(), "move" => MoveTab(), "make" => MakeTab(), _ => MapTab() }; c.Add(tab == "map" ? body_.Grow(true) : Ui.Scroll(body_)); panel = Ui.Panel(c, new(global::Arcminute.Game.Look.Surface, .97f), 22); panel.SetAnchorsPreset(LayoutPreset.RightWide); float w = Math.Min(760, GetViewport().GetVisibleRect().Size.X * .56f); panel.OffsetLeft = -w; AddChild(panel); go.GrabFocus();
    }
    static Label Dim(string s) => Ui.Text(s, Ui.T.Body, global::Arcminute.Game.Look.Muted, true); static string B(string a) => Binds.First(a);
    void Me(EnvMap m) { m.Marks.Clear(); m.Marks.Add(new(body.Foot, "You", "me", yaw)); foreach (var f in friends) { m.Marks.Add(new(f.Foot, f.Name, "person")); if (f.Mark is { } fm) m.Marks.Add(new(fm, f.Name + " points here", "target")); } foreach (var a in kit.Aims) { m.Marks.Add(new(a.P, "", "target")); } foreach (var s in kit.Sounds) if (seeSounds) m.Marks.Add(new(s.P, "", "sound")); if (plan is { } pl && pl.Steps[pl.I] is { At: { } goal } ps) m.Marks.Add(new(goal, ps.Who, "person")); int n = 0; foreach (var q in Learn.Shelf.State.Spots.GetValueOrDefault(def.Id) ?? new()) m.Marks.Add(new(new(q[0], q[1], q[2]), $"Place {++n}", "spot", q[3])); m.Lines.Clear(); foreach (var a in kit.Aims) if (a.To is { } to) m.Lines.Add((new() { a.P, to }, "", new("D9B36C"))); }
    Control MapTab()
    {
        map = new EnvMap(); map.Show(env); map.Follow(body.Foot); Me(map); map.Clicked = (p, _) => { Go(p); Me(map); map.QueueRedraw(); }; var spots = Learn.Shelf.State.Spots.GetValueOrDefault(def.Id) ?? new(); var l = Ui.Flow(8); foreach (var s in def.Stands) { var q = s; l.AddChild(Ui.Button(StandName(def, s), () => { Go(Vec3.Of(q.At), q.Yaw); map?.Follow(body.Foot); }, "Quiet")); } var mine = Ui.Flow(8, Ui.Button("Save this place", () => { SaveSpot(); Panel(); })); for (int i = 0; i < spots.Count; i++) { int k = i; var q = spots[i]; mine.AddChild(Ui.Row(0, Ui.Button($"Place {i + 1}", () => { Go(new(q[0], q[1], q[2]), q[3]); map?.Follow(body.Foot); }, "Quiet"), Ui.Button("Remove", () => { spots.RemoveAt(k); Learn.Shelf.Save(); Panel(); }, "Quiet", $"Remove place {k + 1}"))); }
        var low = Ui.Col(8, Fold.Make("training places", l), mine); return Ui.Col(10, Dim("Click a room to stand there."), map.WithTools(), low);
    }
    public static string StandName(EnvDef d, StandDef s) { var p = Vec3.Of(s.At); var r = d.Rooms.Where(r => p.X >= r.Box[0] && p.X <= r.Box[3] && p.Z >= r.Box[2] && p.Z <= r.Box[5] && p.Y >= r.Box[1] - .2 && p.Y < r.Box[4]).MaxBy(r => r.Box[1]); return r?.Name ?? "Start"; }
    static readonly (string Id, string Name)[] kinds = { ("eq.reload", "Reload"), ("eq.swap", "Weapon change"), ("eq.deploy", "Something set down"), ("eq.interact", "Interaction"), ("eq.throw", "Throw"), ("env.dooropen", "Door opening"), ("env.glass", "Glass breaking"), ("step.wood.walk", "Step on wood"), ("step.concrete.run", "Running step on concrete"), ("step.metal.walk", "Step on metal"), ("step.carpet.walk", "Step on carpet") };
    Control PlanTab(Plan p)
    {
        var c = Ui.Col(10, Ui.Text(p.Name, Ui.T.Strong, null, true), Dim(p.Note), Dim(gun ? "Put the weapon away under Movement to change steps with the wheel." : "While walking, the wheel goes to the next or previous step."), Ui.Flow(10, Ui.Button("Previous step", () => { Turn_(-1); Panel(); }), Ui.Button("Next step", () => { Turn_(1); Panel(); }), Ui.Button("Back to the plan", p.Done, "Outline"))); string last = ""; for (int i = 0; i < p.Steps.Count; i++) { int k = i; var s = p.Steps[i]; if (s.Phase != last) { c.AddChild(Ui.Text(s.Phase, Ui.T.Head)); last = s.Phase; } var b = Ui.Button($"{s.Who}: {s.Text}", () => { p.I = k; if (s.At is { } a) Go(a); Panel(); }, i == p.I ? "" : "Quiet", s.At == null ? "No room was chosen for this step" : $"Stand in {s.Room}"); b.Alignment = HorizontalAlignment.Left; b.AutowrapMode = TextServer.AutowrapMode.WordSmart; b.SizeFlagsHorizontal = SizeFlags.ExpandFill; c.AddChild(b); } return c;
    }
    public static (string Id, string Name)[] Kinds => kinds;
    Control PlaceTab()
    {
        var c = Ui.Col(12, Ui.Text("Targets", Ui.T.Head), Dim($"While walking, look at the floor and press {B("place")}. The target stands where you look."), Ui.Flow(12, Ui.Choice(new[] { "Standing", "Crouched" }, low ? 1 : 0, i => low = i == 1, 160), Ui.Button("Next one walks", () => { if (Ground(Ahead(out var d, 80) - d * .35) is { } g) { walkFrom = g; App.Toast($"Starts where you look now. Press {B("place")} where it should turn round."); Walk(); } else App.Toast("Look at the floor first."); }, "", "It walks to and fro between two places")), Ui.Toggle("Carry a weapon", gun, v => gun = v), Dim(kit.Aims.Count == 0 ? "No targets yet." : $"{kit.Aims.Count} placed. {hits} hits from {shots} shots."));
        c.Add(Ui.Flow(10, Ui.Button("Remove the last target", () => { if (kit.Aims.Count > 0) kit.Aims.RemoveAt(kit.Aims.Count - 1); Panel(); }), Ui.Button("Remove all targets", () => { kit.Aims.Clear(); shots = hits = 0; Panel(); })), MapFiles.Mine(def.Id) ? Ui.Button("Keep targets and sounds in the map file", KeepIn, "Outline", "Anyone you give the map to gets them too") : null, Ui.Rule(), Ui.Text("Sounds", Ui.T.Head), Dim($"Look at a place and press {B("emit")}. The sound repeats there and is heard through this map's walls and openings."), Ui.Flow(12, Ui.Choice(kinds.Select(k => k.Name).ToList(), Math.Max(0, Array.FindIndex(kinds, k => k.Id == sound)), i => sound = kinds[i].Id, 260), Ui.Toggle("Show where sounds are", seeSounds, v => { seeSounds = v; Panel(); })));
        for (int i = 0; i < kit.Sounds.Count; i++) { int k = i; var s = kit.Sounds[i]; c.Add(Ui.Row(12, Ui.Text($"{i + 1}. {kinds.FirstOrDefault(q => q.Id == s.Id).Name ?? s.Id}" + (seeSounds ? $", {(s.P - body.Eye(yaw)).Length:0.0} m from you" : ""), Ui.T.Body).Grow(), Ui.Text("Every", Ui.T.Body, global::Arcminute.Game.Look.Muted), Ui.Slider(s.Every, .5, 10, .5, v => { s.Every = v; s.Next = Math.Min(s.Next, clock + v); }, v => $"{v:0.0} s", 120), Ui.Button("Remove", () => { kit.Sounds.RemoveAt(k); Panel(); }, "Quiet"))); }
        c.Add(Ui.Rule(), Ui.Text("Distance", Ui.T.Head), Dim($"Press {B("measure")} at one point and again at another. The length shows between them."), Ui.Button("Clear the measurement", () => { measuring = false; m0 = m1 = null; })); return c;
    }
    void KeepIn() { try { var m = MapFiles.Get(def.Id); m.Env.Marks = kit.Marks(); MapFiles.Save(m); App.Toast("Saved in the map."); } catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException) { App.Toast(e.Message.Split('\n')[0]); } }
    Control MoveTab()
    {
        var g = body.M; string can = string.Join(", ", new[] { "walk", "run", "crouch" }.Concat(g.CanSprint ? new[] { "sprint" } : Array.Empty<string>()).Concat(g.CanLean ? new[] { "lean" } : Array.Empty<string>()).Concat(g.CanJump ? new[] { "jump" } : Array.Empty<string>()).Concat(g.CanVault ? new[] { "climb low cover" } : Array.Empty<string>()));
        var c = Ui.Col(14, Dim($"In this map you can {can}, as in {MapHub.GameName(MapHub.GameOf(def.Id))}. The pace is Arcminute's own and only roughly like the game."), Ui.Field("Pace", Ui.Slider(pace, .4, 2, .05, v => pace = v, v => $"{v:P0}", 240), null, 170), Ui.Field("Eye height, standing", Ui.Slider(tall, 1.3, 1.9, .01, v => { tall = v; body.M.Eye = v; }, v => $"{v:0.00} m", 240), $"Made for {(def.Map?.Body[0] ?? 1.65):0.00} m", 170), Ui.Field("Sight", Ui.Choice(glass.Select(z => z.Name).ToList(), Math.Clamp(sightAt, 0, glass.Count - 1), i => sightAt = i, 260), "The wheel also changes it while walking", 170), Ui.Toggle("Carry a weapon", gun, v => { gun = v; Panel(); }), gun ? Loadout.Row(null, App.Store.Settings.LastGun, k => { Loadout.Keep((DrillDef?)null, k); Arm(); Panel(); }, false, "Plain, without recoil", 560) : null, Ui.Toggle("Hear my own steps", mySteps, v => mySteps = v), Ui.Toggle("Fly through walls", fly, v => { fly = v; if (!v) Go(body.Foot); }), Ui.Rule(), Ui.Text("Doors, windows and hatches", Ui.T.Head), Dim($"Press {B("use")} in front of one to open or shut it. Sound and sight change with it."), Ui.Flow(10, Ui.Button("Open all", () => All(1)), Ui.Button("Shut all", () => All(0)), Ui.Button("As designed", () => { kit.Tweak.Set!.Clear(); Swap(new(def, kit.Tweak, false, false)); })), Ui.Rule(), Ui.Text("Keys", Ui.T.Head));
        foreach (var a in new[] { "sprint", "walk", "crouch", "jump", "leanleft", "leanright", "use", "place", "emit", "measure", "spot", "map" }) c.Add(Ui.Row(16, Ui.Text(Binds.Actions.First(x => x.Id == a).Name, Ui.T.Body).Min(260), Ui.Text(B(a), Ui.T.Strong))); return c; void All(double v) { foreach (var p in env.Portals) if (p.Kind is not ("stairs" or "opening")) kit.Tweak.Set![p.Id] = v; var n = new EnvInst(def, kit.Tweak, false, false); if (!new Body(n, body.Foot, body.M).Fits(body.Foot, body.Height)) App.Toast("You are standing in a doorway. Step out of it first."); else Swap(n); }
    }

    // ---- Turning what was placed into an exercise ----
    static string made = "";
    /// <summary>Where the eyes are when the exercise is played: standing upright, however the player walks around now.</summary>
    Vec3 Stand_ => body.Foot + Vec3.Up * new RigDef().Eye; bool Up_() { if (!fly && body.Ground) return true; App.Toast("Stand on the floor first. Exercises start from where you stand."); return false; }
    Control MakeTab()
    {
        var name = new LineEdit { Text = made == "" ? $"{def.Name} practice" : made, MaxLength = 50, CustomMinimumSize = new(Ui.W(340), 0) }; name.TextChanged += s => made = s; int seen = kit.Aims.Count(a => env.Sees(Stand_, a.P + Vec3.Up * (a.Low ? 1 : 1.5)) || a.To is { } t && env.Sees(Stand_, t + Vec3.Up * (a.Low ? 1 : 1.5)));
        return Ui.Col(14, Dim("You stand where you are now, upright, and look the same way. Doors stay as you left them."), Ui.Field("Name", name, null, 110), Ui.Rule(), Ui.Text("Aim exercise", Ui.T.Head), Dim(kit.Aims.Count == 0 ? "Place at least one target first." : seen == 0 ? "None of your targets can be seen from here." : $"{seen} of {kit.Aims.Count} targets can be seen from here. They appear one at a time in a random order."), Ui.Button("Save and play the aim exercise", () => MakeAim(name.Text), seen > 0 ? "Primary" : ""), Ui.Rule(), Ui.Text("Listening exercise", Ui.T.Head), Dim(kit.Sounds.Count == 0 ? "Place at least one sound first." : $"One of your {kit.Sounds.Count} places sounds each round and you aim at it. Nothing is shown before you answer."), Ui.Button("Save and play the listening exercise", () => MakeAudio(name.Text), kit.Sounds.Count > 0 ? "Primary" : ""), Dim("Both are kept in your own drills, where you can change every detail."));
    }
    EnvTweak? Kept() => kit.Tweak.Set!.Count == 0 ? null : Json.Clone(kit.Tweak);
    void MakeAim(string name)
    {
        if (!Up_()) return; var eye = Stand_; double[] A(Vec3 v) => new[] { Math.Round(v.X, 3), Math.Round(v.Y, 3), Math.Round(v.Z, 3) }; var d = new DrillDef { Id = "own." + def.Id + "." + Guid.NewGuid().ToString("N")[..8], Name = name.Trim() == "" ? "My map exercise" : name.Trim(), Skill = "flick", Trains = $"Targets you placed in {def.Name}.", Cue = "Look at the target, then move.", Success = "The first shot hits.", Fail = "Firing before the crosshair arrives.", Why = "Made while walking through the map.", Env = def.Id, Room = Kept(), Rig = new() { At = A(body.Foot), Yaw = Math.Round(yaw, 1), Bounds = new[] { -400.0, 400, -400, 400 } }, Weapons = { new() { Name = "Single shot", Rpm = 380 } } };
        foreach (var (a, i) in kit.Aims.Select((a, i) => (a, i))) { double h = a.Low ? .58 : .87, tall_ = a.Low ? 1.12 : 1.7; bool ok = env.Sees(eye, a.P + Vec3.Up * (a.Low ? 1 : 1.5)) || a.To is { } t0 && env.Sees(eye, t0 + Vec3.Up * (a.Low ? 1 : 1.5)); if (!ok) continue; var p = new PathDef { At = A(a.P + Vec3.Up * h) }; if (a.To is { } to) { p.K = "line"; p.To = A(to + Vec3.Up * h); p.Speed = new(1.6, 2.2); p.Loop = true; } d.Waves.Add(new() { Tag = $"Target {i + 1}", Window = a.To == null ? 2.2 : 3.4, T = { new() { Shape = "pill", S = new[] { .24, tall_ }, Path = p } } }); }
        if (d.Waves.Count == 0) { App.Toast("None of your targets can be seen from here."); return; } if (d.Waves.Count > DrillCheck.MaxWaves) d.Waves.RemoveRange(DrillCheck.MaxWaves, d.Waves.Count - DrillCheck.MaxWaves); var g = eye + Ang.Dir(yaw, Math.Clamp(pitch, -30, 30)) * 6; d.Task = new() { Count = Math.Max(12, d.Waves.Count * 2), Short = 6, Gate = new[] { Math.Round(g.X, 3), Math.Round(g.Y, 3), Math.Round(g.Z, 3), 4 }, Delay = new(.4, 1.1) };
        var e = DrillCheck.Validate(d); if (e.Count > 0) { App.Toast(e[0]); return; } var pack = App.UserPacks.Find(p => p.Id == "my-maps") ?? new PackDoc { Id = "my-maps", Name = "My map exercises", Style = "Exercises you made while walking through maps." }; pack = Json.Clone(pack); pack.Drills.Add(d); try { App.Store.SavePack(pack); } catch (InvalidDataException x) { App.Toast(x.Message); return; } App.UserPacks = App.Store.UserPacks(); Learn.Reindex(); Leave(() => App.Play(App.Spec(d), Again));
    }
    void MakeAudio(string name)
    {
        if (kit.Sounds.Count == 0) { App.Toast("Place at least one sound first."); return; } if (!Up_()) return; var s = new AudioScene { Name = name.Trim() == "" ? "My listening exercise" : name.Trim(), About = $"Sounds you placed in {def.Name}.", Env = def.Id, Room = Kept() ?? new(), Stand = new[] { body.Foot.X, body.Foot.Y, body.Foot.Z }, Yaw = yaw, Ask = "direction", Mirror = false, Rounds = Math.Clamp(kit.Sounds.Count * 3, 8, 30), Items = { new() { Id = "source", Kind = "sound", Name = "", Sound = kit.Sounds[0].Id, Answer = true, Anywhere = true, Repeat = 2, Every = .9, Points = kit.Sounds.Take(40).Select(q => new[] { q.P.X, q.P.Y, q.P.Z }).ToList() } } };
        try { App.Audio.SaveScene(s); } catch (InvalidDataException x) { App.Toast(x.Message); return; } Leave(() => AudioFlow.Play(new AudioSpec { Scene = s, Drill = "", Level = "custom", Seed = App.NewSeed() }, Again));
    }
    void Again() { next = plan; spot = (body.Foot.X, body.Foot.Y, body.Foot.Z, yaw); App.Go(new RoamScreen(def.Id, back), false); } void Leave(Action a) { Release(); a(); }

    /// <summary>Crosshair, room name, key hints and the measuring line.</summary>
    partial class Marks : Control
    {
        readonly RoamScreen r; public Marks(RoamScreen s) { r = s; MouseFilter = MouseFilterEnum.Ignore; }
        public override void _Draw()
        {
            var img = r.box.Image; if (img.Size.X < 2) return; var g = new Pen(this); var bold = global::Arcminute.Game.Look.Font(620); var f = global::Arcminute.Game.Look.Font(480); if (gun && r.on) Hud.Crosshair(this, (img.Position + img.Size / 2) * g.K, App.Store.Settings.Crosshair); DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            void T(Vector2 p, string s, int size, Color c, Font font) { DrawStringOutline(font, p, s, HorizontalAlignment.Left, -1, size, 6, new(0, 0, 0, .6f)); DrawString(font, p, s, HorizontalAlignment.Left, -1, size, c); } T(new(28, 44), r.room, 24, Colors.White, bold); string sub = Level(r) + (gun && r.kit.Aims.Count > 0 ? $"   {r.hits} hits, {r.shots} shots" : "") + (gun && r.sight > 1 ? $"   {r.sight:0.0}x sight" : ""); if (r.Facing() is { } see) sub += $"   Target {see.M:0.0} m away, {see.W:0.0}° wide"; T(new(28, 72), sub, 16, new(1, 1, 1, .8f), f); if (r.on) T(new(28, Size.Y - 26), $"{B("map")} map and tools    {B("use")} doors    {B("place")} target    {B("emit")} sound    {B("measure")} measure    {B("spot")} save place" + (Together.Walking(r.def.Id) ? $"    {B("point")} point" : ""), 16, new(1, 1, 1, .75f), f);
            Lens Eyes() { double z = 1 + (r.sight - 1) * r.ads, hf = 2 * Math.Atan(Math.Tan(r.vfov / 2 * Ang.D2R) * img.Size.X / Math.Max(1, img.Size.Y)) * Ang.R2D; return new(r.body.Eye(r.yaw), r.Yaw, r.Pitch, hf, r.vfov, z, img, 1); }
            foreach (var x in r.friends) { var lens = Eyes(); if (lens.P(x.Foot + Vec3.Up * (x.Tall + .25)) is { } top) { float wide = bold.GetStringSize(x.Name, HorizontalAlignment.Left, -1, 16).X; T(top - new Vector2(wide / 2, 0), x.Name, 16, x.C, bold); } if (x.Mark is { } to && lens.P(to) is { } dot) { DrawArc(dot, 11, 0, MathF.Tau, 24, x.C, 2.4f, true); T(dot + new Vector2(18, 6), $"{x.Name}, {(to - r.body.Foot).Length:0} m", 16, x.C, bold); } }
            if (r.plan is { } pl && r.on) { var s = pl.Steps[pl.I]; float wide = Math.Min(760, Size.X - 80), x = (Size.X - wide) / 2; string head = $"{s.Phase}, step {pl.I + 1} of {pl.Steps.Count}. {s.Who}{(s.At == null ? "" : ", " + s.Room)}"; float h = f.GetMultilineStringSize(s.Text, HorizontalAlignment.Left, wide - 36, 17).Y + 58; DrawRect(new(x, 92, wide, h), new(global::Arcminute.Game.Look.Surface, .92f)); DrawString(bold, new(x + 18, 120), head, HorizontalAlignment.Left, wide - 36, 17, Colors.White); DrawMultilineString(f, new(x + 18, 146), s.Text, HorizontalAlignment.Left, wide - 36, 17, -1, new(1, 1, 1, .9f)); if (s.At is { } goal && Eyes().P(goal + Vec3.Up * 1.2) is { } at) { DrawArc(at, 9, 0, MathF.Tau, 24, new("D9B36C"), 2.4f, true); T(at + new Vector2(16, 6), $"{s.Who}, {(goal - r.body.Foot).Length:0} m", 16, new("D9B36C"), bold); } }
            if (r.measuring && r.m0 is { } a) { var b = r.m1 ?? r.Ahead(out _); double z = 1 + (r.sight - 1) * r.ads, hf = 2 * Math.Atan(Math.Tan(r.vfov / 2 * Ang.D2R) * img.Size.X / Math.Max(1, img.Size.Y)) * Ang.R2D; var lens = new Lens(r.body.Eye(r.yaw), r.Yaw, r.Pitch, hf, r.vfov, z, img, 1); var p = lens.P(a); var q = lens.P(b); if (p is { } u && q is { } v) DrawLine(u, v, Colors.White, 2, true); if (p is { } u2) DrawCircle(u2, 4, Colors.White); if (q is { } v2) { DrawCircle(v2, 4, Colors.White); double h = Math.Abs(b.Y - a.Y), fl = new Vec3(b.X - a.X, 0, b.Z - a.Z).Length; var eye = r.body.Eye(r.yaw); double ang = Math.Acos(Math.Clamp((a - eye).Normalised.Dot((b - eye).Normalised), -1, 1)) * Ang.R2D; if (fl > .3) T(v2 + new Vector2(14, 14), $"{ang:0.0}° from where you stand, about {(b - a).Length / Walker.Gait("run").Speed:0.0} s to run" + (r.env.Sees(a + Vec3.Up * .1, b + Vec3.Up * .1) ? "" : " if nothing were in the way"), 15, new(1, 1, 1, .85f), f); T(v2 + new Vector2(14, -8), $"{(b - a).Length:0.00} m" + (h > .05 && fl > .05 ? $"  ({fl:0.00} m flat, {h:0.00} m high)" : ""), 18, Colors.White, bold); } }
        }
        static string Level(RoamScreen r) { var l = Arcminute.Core.Learn.EnvQuiz.Levels(r.def); string n = ""; foreach (var x in l) if (x.Y <= r.body.Foot.Y + .8) n = x.Name; return n == "" && l.Count > 0 ? l[0].Name : n; }
    }
}
