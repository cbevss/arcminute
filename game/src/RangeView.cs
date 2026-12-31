using Arcminute.Core;
using Godot;
using CB = Arcminute.Core.Basis;

namespace Arcminute.Game;

/// <summary>Draws a scenario. Core space is x right, y up, z forward. Godot looks down negative z, so z is flipped here and nowhere else.</summary>
public partial class RangeView : Node3D
{
    static readonly StringName pSize = "size", pTint = "tint", pGhost = "ghost", pCol = "col", pInk = "ink", pRole = "role", pFlash = "flash", pKind = "kind", gLight = "arc_light";
    public readonly Camera3D Cam = new() { KeepAspect = Camera3D.KeepAspectEnum.Height, Near = 0.03f, Far = 700, Current = true };
    readonly BoxMesh cube = new(); readonly SphereMesh ball = new() { Radius = 1, Height = 2, RadialSegments = 40, Rings = 20 }; readonly SphereMesh dot = new() { Radius = 1, Height = 2, RadialSegments = 10, Rings = 5 }; readonly Dictionary<(int, int), CapsuleMesh> pills = new();
    readonly ShaderMaterial block = new(), floor = new(), target = new(), contact = new(); readonly PlaneMesh flat = new() { Size = Vector2.One }; readonly List<MeshInstance3D> arenaSh = new(), propSh = new(); readonly StandardMaterial3D mark = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Look.Text }, shot = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new("FFD7A0") };
    readonly List<MeshInstance3D> arena = new(), props = new(), targets = new(), shots = new(), marks = new(); readonly List<double> markAt = new(); Box[] arenaBoxes = Array.Empty<Box>(), propBoxes = Array.Empty<Box>(); int nArena, nProps, nTargets, nShots, markNext; readonly float[] flashes = new float[64]; double lastLight = -1; Opportunity? shown; Node3D? body; MeshInstance3D floorNode = null!, place = null!; readonly ShaderMaterial solid = new(); Core.Audio.EnvInst? env; Vec3 home;
    public string Palette = "default"; public bool NoFlash, Outlines; Role[] rolesShown = new Role[64];

    public RangeView()
    {
        block.Shader = GD.Load<Shader>("res://shaders/block.gdshader"); floor.Shader = GD.Load<Shader>("res://shaders/floor.gdshader"); target.Shader = GD.Load<Shader>("res://shaders/target.gdshader"); contact.Shader = GD.Load<Shader>("res://shaders/contact.gdshader"); AddChild(Cam); floorNode = new MeshInstance3D { Mesh = new PlaneMesh { Size = new(1600, 1600), SubdivideWidth = 32, SubdivideDepth = 32 }, MaterialOverride = floor }; AddChild(floorNode); solid.Shader = GD.Load<Shader>("res://shaders/room.gdshader"); place = new MeshInstance3D { MaterialOverride = solid, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(place);
        for (int i = 0; i < 40; i++) { var m = new MeshInstance3D { Mesh = dot, MaterialOverride = mark, Visible = false, Scale = Vector3.One * 0.02f }; marks.Add(m); markAt.Add(-9); AddChild(m); }
    }
    public static Vector3 G(Vec3 v) => new((float)v.X, (float)v.Y, (float)-v.Z); static Godot.Basis G(in CB b) => new(G(b.R), G(b.U), -G(b.F));
    static MeshInstance3D Get(List<MeshInstance3D> l, int i, Node3D host, Mesh m, Material mat) { while (l.Count <= i) { var n = new MeshInstance3D { Mesh = m, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; l.Add(n); host.AddChild(n); } l[i].Visible = true; return l[i]; }
    static void Hide(List<MeshInstance3D> l, int from) { for (int i = from; i < l.Count; i++) if (l[i].Visible) l[i].Visible = false; }
    static Transform3D At(Box b, double t) => new(G(b.B).ScaledLocal(new((float)(b.Half.X * 2), (float)(b.Half.Y * 2), (float)(b.Half.Z * 2))), G(b.Pos(t)));
    void Put(List<MeshInstance3D> l, int i, Box b) { var n = Get(l, i, this, cube, block); n.Transform = At(b, 0); n.SetInstanceShaderParameter(pSize, new Vector3((float)(b.Half.X * 2), (float)(b.Half.Y * 2), (float)(b.Half.Z * 2))); n.SetInstanceShaderParameter(pGhost, b.Ghost ? 1f : 0f); n.SetInstanceShaderParameter(pTint, b.Hazard ? new Color("E8A33B") : new Color(0, 0, 0, 0)); }

    /// <summary>A soft patch under anything that stands on the floor.</summary>
    void Under(List<MeshInstance3D> l, int i, Box b) { var n = Get(l, i, this, flat, contact); bool on = env == null && !b.Ghost && b.C.Y - b.Half.Y < 0.12 && b.C.Y + b.Half.Y > 0.15 && Math.Abs(b.Pitch) < 1; n.Visible = on; if (!on) return; var z = new Vector3((float)(b.Half.X * 2), 1, (float)(b.Half.Z * 2)); n.SetInstanceShaderParameter(pSize, z); n.Transform = new(G(CB.Euler(b.Yaw)).ScaledLocal(new(z.X + 1.4f, 1, z.Z + 1.4f)), Low(b.Pos(0))); }
    static Vector3 Low(Vec3 p) => new((float)p.X, 0.012f, (float)-p.Z);
    public void Load(Scenario s) { floor.SetShaderParameter("centre", new Vector2((float)s.StartPos.X, (float)-s.StartPos.Z)); arenaBoxes = Array.Empty<Box>(); shown = null; Array.Clear(flashes); for (int i = 0; i < marks.Count; i++) { marks[i].Visible = false; markAt[i] = -9; } body?.QueueFree(); body = null; if (s.Rig.Shoulder != null) BuildBody(); }
    void BuildBody()
    {
        // A plain walking figure so the offset camera has something to sit beside.
        body = new Node3D(); AddChild(body); void Part(Mesh m, Vector3 p, Vector3 s) { var n = new MeshInstance3D { Mesh = m, MaterialOverride = block, Position = p, Scale = s }; n.SetInstanceShaderParameter(pSize, s); body!.AddChild(n); }
        Part(ball, new(0, 0.06f, 0), Vector3.One * 0.12f); Part(cube, new(0, -0.36f, 0), new(0.42f, 0.56f, 0.24f)); Part(cube, new(0.11f, -1.06f, 0), new(0.15f, 0.84f, 0.17f)); Part(cube, new(-0.11f, -1.06f, 0), new(0.15f, 0.84f, 0.17f)); Part(cube, new(0.24f, -0.26f, -0.3f), new(0.07f, 0.09f, 0.55f));
    }
    /// <summary>Puts the exercise inside a map, or back on the open range.</summary>
    /// <summary>Whether the building is still being prepared. Asking also puts it in place once it is finished.</summary>
    public bool Waiting { get { if (late) Inside(env); return late; } }
    public bool Soon; bool late; readonly ShaderMaterial glass = new(); MeshInstance3D? me;
    /// <summary>Looks at a replay from somewhere else than the player's eyes. Cut hides everything above a height, so a floor can be seen from above.</summary>
    public (Vec3 Eye, double Yaw, double Pitch, double VFov, double Cut)? Outside;
    void Look_(Vec3 eye, Vec3 dir) { if (glass.Shader == null) glass.Shader = GD.Load<Shader>("res://shaders/roomglass.gdshader"); bool see = Outside is { } q && q.Cut < 900; place.MaterialOverride = see ? glass : solid; if (see) glass.SetShaderParameter("cut_y", (float)Outside!.Value.Cut); if (me == null) { me = new MeshInstance3D { Mesh = new CapsuleMesh { Radius = .22f, Height = 1.76f, RadialSegments = 24, Rings = 8 }, MaterialOverride = target, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(me); me.SetInstanceShaderParameter(pSize, new Vector2(.22f, .66f)); me.SetInstanceShaderParameter(pKind, 2f); me.SetInstanceShaderParameter(pCol, Look.RoleColor(Role.Beacon, Palette)); me.SetInstanceShaderParameter(pInk, new Color("17191A")); me.SetInstanceShaderParameter(pRole, (float)(int)Role.Beacon); me.SetInstanceShaderParameter(pFlash, 0f); } me.Visible = Outside != null; me.Position = G(eye - Vec3.Up * .82); }
    void Inside(Core.Audio.EnvInst? e) { if (late && env != null && RoomMesh.Soon(env) is { } m) { place.Mesh = m; late = false; } if (ReferenceEquals(e, env)) return; env = e; place.Visible = e != null; floorNode.Visible = e == null; if (e == null) return; late = Soon && RoomMesh.Soon(e) == null; place.Mesh = late ? null : RoomMesh.Of(e); RoomMesh.Style(solid, e); lastLight = -1; }
    void Boxes(Opportunity o, Vec3 start)
    {
        home = o.Home ?? start; if (shown == o) { if (late) Inside(env); return; } shown = o; Inside(o.Env); if (!ReferenceEquals(arenaBoxes, o.Arena)) { arenaBoxes = o.Arena; nArena = arenaBoxes.Length; for (int i = 0; i < nArena; i++) { Put(arena, i, arenaBoxes[i]); Under(arenaSh, i, arenaBoxes[i]); } Hide(arena, nArena); Hide(arenaSh, nArena); } propBoxes = o.Props; nProps = propBoxes.Length; for (int i = 0; i < nProps; i++) { Put(props, i, propBoxes[i]); Under(propSh, i, propBoxes[i]); } Hide(props, nProps); Hide(propSh, nProps);
        nTargets = o.Targets.Length; for (int i = 0; i < nTargets; i++) { var s = o.Targets[i]; var n = Get(targets, i, this, cube, target); n.Visible = false; Shape(n, s); Tone(n, i, s.Role); n.SetInstanceShaderParameter(pFlash, 0f); flashes[i] = 0; } Hide(targets, nTargets);
    }
    void Shape(MeshInstance3D n, TargetSpec s)
    {
        if (s.Shape == Core.Shape.Plate) { n.Mesh = cube; n.Scale = new((float)s.A * 2, (float)s.B * 2, 0.08f); n.SetInstanceShaderParameter(pSize, new Vector2((float)s.A * 2, (float)s.B * 2)); n.SetInstanceShaderParameter(pKind, 0f); }
        else if (s.Shape == Core.Shape.Orb) { n.Mesh = ball; n.Scale = Vector3.One * (float)s.A; n.SetInstanceShaderParameter(pSize, Vector2.One); n.SetInstanceShaderParameter(pKind, 1f); }
        else { var k = ((int)(s.A * 1000), (int)(s.B * 1000)); if (!pills.TryGetValue(k, out var m)) pills[k] = m = new CapsuleMesh { Radius = (float)s.A, Height = (float)(2 * (s.A + s.B)), RadialSegments = 32, Rings = 10 }; n.Mesh = m; n.Scale = Vector3.One; n.SetInstanceShaderParameter(pSize, new Vector2((float)s.A, (float)s.B)); n.SetInstanceShaderParameter(pKind, 2f); }
    }
    void Tone(MeshInstance3D n, int i, Role r) { rolesShown[i] = r; n.SetInstanceShaderParameter(pCol, Look.RoleColor(r, Palette)); n.SetInstanceShaderParameter(pInk, Palette == "mono" ? new Color("000000") : new Color("17191A")); n.SetInstanceShaderParameter(pRole, (float)(int)r); }
    void Place(int i, TargetSpec s, bool on, Vec3 p, Role r, Vec3 start)
    {
        var n = targets[i]; if (n.Visible != on) n.Visible = on; if (!on) return; if (r != rolesShown[i]) Tone(n, i, r); var b = s.Shape == Core.Shape.Plate ? G(CB.Euler(Ang.YawOf(p - start))) : Godot.Basis.Identity; n.Transform = new(b.ScaledLocal(n.Scale), G(p)); if (flashes[i] > 0) { flashes[i] = Math.Max(0, flashes[i] - (float)GetProcessDeltaTime() * 5f); n.SetInstanceShaderParameter(pFlash, NoFlash ? 0f : flashes[i] * 0.7f); }
    }
    void Moving(double t, double local) { for (int i = 0; i < nArena; i++) if (arenaBoxes[i].Move != null) { arena[i].Position = G(arenaBoxes[i].Pos(t)); arenaSh[i].Position = Low(arenaBoxes[i].Pos(t)); } for (int i = 0; i < nProps; i++) if (propBoxes[i].Move != null) { props[i].Position = G(propBoxes[i].Pos(local)); propSh[i].Position = Low(propBoxes[i].Pos(local)); } }
    void Light(double k) { if (Math.Abs(k - lastLight) < 1e-3) return; lastLight = k; block.SetShaderParameter(gLight, (float)k); floor.SetShaderParameter(gLight, (float)k); target.SetShaderParameter(gLight, (float)k); solid.SetShaderParameter(gLight, (float)(k * (env == null ? 1 : RoomMesh.Light(env)))); }
    public void Look3(Vec3 eye, double yaw, double pitch, double vfov, double zoom) { Cam.Transform = new(G(CB.Euler(yaw, pitch)), G(eye)); float f = (float)Fov.Zoomed(vfov, zoom); if (Math.Abs(Cam.Fov - f) > 1e-4f) Cam.Fov = f; }

    /// <summary>Draw the live simulation at time t.</summary>
    public void Draw(Sim sim, double t)
    {
        var o = sim.O; var cam = sim.CameraFor(t); var v = sim.ViewAt(t); Look3(cam, v.Yaw, v.Pitch, sim.A.VFov, sim.ZoomNow); if (body != null) { body.Position = G(sim.EyeFor(t)); body.Rotation = new(0, (float)(-sim.Yaw * Ang.D2R), 0); } Fade(t); if (o == null) { Hide(targets, 0); Hide(shots, 0); return; }
        Boxes(o, sim.S.StartPos); Light(o.Light); Moving(t, sim.LocalT(t)); bool live = sim.Phase == Phase.Live; for (int i = 0; i < nTargets && i < sim.Targets.Length; i++) { var q = sim.Targets[i]; bool on = live && q.Alive(t); Place(i, q.S, on, on ? sim.TargetPos(i, t) : Vec3.Zero, q.Role, home); }
        nShots = sim.Projs.Count; for (int i = 0; i < nShots; i++) { var p = sim.Projs[i]; var n = Get(shots, i, this, dot, shot); n.Transform = new(Godot.Basis.Identity.Scaled(Vector3.One * 0.05f), G(p.P + p.V * (t - sim.T))); } Hide(shots, nShots);
    }
    /// <summary>Draw a recorded moment from the player's own view, or from a free camera when one is given.</summary>
    public void Draw(Playback p, double t, double? vfov = null)
    {
        var s = p.At(t); if (s.Opp < 0 || s.Opp >= p.S.Opps.Length) return; var o = p.S.Opps[s.Opp]; var w = p.S.Def.Weapons[Math.Min(s.Weapon, p.S.Def.Weapons.Count - 1)]; if (Outside is { } c) Look3(c.Eye, c.Yaw, c.Pitch, c.VFov, 1); else Look3(s.Eye, s.Yaw, s.Pitch, vfov ?? p.R.Aim.VFov, 1 + (w.Zoom - 1) * s.Ads); Boxes(o, p.S.StartPos); if (Outside != null || me != null) Look_(s.Eye, Ang.Dir(s.Yaw, s.Pitch)); Light(o.Light); bool live = s.Phase == (byte)Phase.Live; Moving(t, s.Phase >= (byte)Phase.Live ? t - s.T0 : 0); if (body != null) body.Visible = false; Fade(t); for (int i = 0; i < nTargets; i++) { var q = p.TargetAt(s.Opp, i, t, s.T0); Place(i, o.Targets[i], live && q.Alive, q.Pos, q.Role, home); } Hide(shots, 0);
    }
    /// <summary>Preview one opportunity with nobody playing.</summary>
    public void Draw(Scenario s, int opp, double local, Vec3 eye, double yaw, double pitch, double vfov)
    {
        var o = s.Opps[opp]; Look3(eye, yaw, pitch, vfov, 1); Boxes(o, s.StartPos); Light(o.Light); Moving(local, Math.Max(0, local)); Fade(0); for (int i = 0; i < nTargets; i++) { var q = o.Targets[i]; double at = q.On == Trigger.Time ? q.At : 0.8 + q.At + i * 0.3; bool on = local >= at && local < at + q.Stay && local < o.Window; Vec3 Pos(TargetSpec z) => z.Parent >= 0 ? Pos(o.Targets[z.Parent]) + CB.Euler(Ang.YawOf(Pos(o.Targets[z.Parent]) - home)).ToWorld(z.Offset) : z.Path.At(Math.Max(0, local - at)); Place(i, q, on, Pos(q), local - at >= q.TurnAt ? q.TurnTo : q.Role, home); } Hide(shots, 0);
    }
    public void Flash(int i) { if (i >= 0 && i < flashes.Length) flashes[i] = 1; }
    public void Mark(Vec3 at, double t, float size = 0.025f) { int i = markNext++ % marks.Count; marks[i].Position = G(at); double d = (at - new Vec3(Cam.Position.X, Cam.Position.Y, -Cam.Position.Z)).Length; marks[i].Scale = Vector3.One * (float)Math.Clamp(size * d / 12, 0.008, 0.2); marks[i].Visible = true; markAt[i] = t; }
    void Fade(double t) { for (int i = 0; i < marks.Count; i++) if (marks[i].Visible && (t - markAt[i] > 0.7 || t < markAt[i])) marks[i].Visible = false; }
}

/// <summary>A range inside the interface. Keeps the projection of the player's setup whatever the window shape is.</summary>
public partial class RangeBox : Control
{
    public readonly SubViewport Vp = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false, GuiDisableInput = true, PositionalShadowAtlasSize = 0 }; public readonly RangeView View; readonly TextureRect tex = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Linear };
    /// <summary>Width over height of the picture. Zero fills the area.</summary>
    public double Aspect; public bool Stretch; public double Scale3D = 1; readonly ColorRect back = new() { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
    public Rect2 Image => new(tex.Position, tex.Size);
    public RangeBox() { var st = App.Store.Settings; View = new() { Palette = st.Access.Palette, NoFlash = st.Access.NoFlash }; MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; back.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(back); AddChild(Vp); Vp.AddChild(View); tex.Texture = Vp.GetTexture(); AddChild(tex); Vp.Msaa3D = st.Video.Msaa switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Msaa4X }; Scale3D = st.Video.RenderScale; }
    public override void _Process(double d) => Fit();
    public void Fit()
    {
        var r = Size; if (r.X < 2 || r.Y < 2) return; var pic = r; if (Aspect > 0 && !Stretch) { if (r.X / r.Y > Aspect) pic.X = (float)(r.Y * Aspect); else pic.Y = (float)(r.X / Aspect); } if (tex.Size != pic) { tex.Size = pic; tex.Position = (r - pic) / 2; }
        var px = GetViewport().GetFinalTransform().Scale * pic * (float)Scale3D; var want = new Vector2I(Math.Max(16, (int)MathF.Round(px.X)), Math.Max(16, (int)MathF.Round(px.Y))); if (Aspect > 0 && Stretch) want.X = Math.Max(16, (int)Math.Round(want.Y * Aspect)); if (Vp.Size != want) Vp.Size = want;
    }
}
