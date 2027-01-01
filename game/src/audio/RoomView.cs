using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;
using CB = Arcminute.Core.Basis;

namespace Arcminute.Game;

/// <summary>Draws an environment. People and sources are only ever added by the caller after a round is over, or for a target that is meant to be seen.</summary>
public partial class RoomView : Node3D
{
    static readonly StringName pSize = "size", pCol = "col", pInk = "ink", pRole = "role", pFlash = "flash", pKind = "kind", gLight = "arc_light", gCut = "cut_y";
    public readonly Camera3D Cam = new() { KeepAspect = Camera3D.KeepAspectEnum.Height, Near = .03f, Far = 500, Current = true }; readonly ShaderMaterial solid = new(), glass = new(), body = new(), orb = new(); readonly StandardMaterial3D dark = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new("0C0D0E"), CullMode = BaseMaterial3D.CullModeEnum.Disabled }; readonly MeshInstance3D shell = new(), veil = new() { Visible = false }; readonly List<MeshInstance3D> people = new(); int used; public string Palette = "default"; EnvInst? env; int curtain = -2; bool open; static readonly SphereMesh ball = new() { Radius = 1, Height = 2, RadialSegments = 24, Rings = 12 }; readonly Dictionary<(int, int), CapsuleMesh> pills = new();
    public RoomView()
    {
        solid.Shader = GD.Load<Shader>("res://shaders/room.gdshader"); glass.Shader = GD.Load<Shader>("res://shaders/roomglass.gdshader"); body.Shader = GD.Load<Shader>("res://shaders/target.gdshader"); orb.Shader = GD.Load<Shader>("res://shaders/orb.gdshader"); AddChild(Cam); shell.MaterialOverride = solid; shell.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; veil.MaterialOverride = dark; AddChild(shell); AddChild(veil);
    }
    static Vector3 G(Vec3 v) => RangeView.G(v); static Godot.Basis G(in CB b) => new(G(b.R), G(b.U), -G(b.F));
    public void Look3(Vec3 eye, double yaw, double pitch, double vfov, double zoom = 1) { Cam.Transform = new(G(CB.Euler(yaw, pitch)), G(eye)); float f = (float)Fov.Zoomed(vfov, zoom); if (Math.Abs(Cam.Fov - f) > 1e-4f) Cam.Fov = f; }

    /// <summary>Shows an environment. Room is the room whose openings stay dark, or -1 for none.</summary>
    public void Load(EnvInst e, int room = -1) { if (!ReferenceEquals(e, env)) { env = e; late = Soon && RoomMesh.Soon(e) == null; shell.Mesh = late ? null : RoomMesh.Of(e); RoomMesh.Style(solid, e); solid.SetShaderParameter(gLight, (float)RoomMesh.Light(e)); body.SetShaderParameter(gLight, 1f); curtain = -2; } if (curtain != room) { curtain = room; veil.Mesh = room < 0 ? null : Curtain(e, room); } veil.Visible = room >= 0 && !open; }
    /// <summary>Pictures inside a page may appear a moment later instead of holding the page up.</summary>
    public bool Soon; bool late; public bool Waiting => late; public override void _Process(double d) { if (late && env != null && RoomMesh.Soon(env) is { } m) { shell.Mesh = m; late = false; } }
    /// <summary>See-through walls, for looking back at a round.</summary>
    public void Open(bool on, double cut = 1000) { if (open != on) { open = on; shell.MaterialOverride = on ? glass : solid; veil.Visible = curtain >= 0 && !on; } glass.SetShaderParameter(gCut, (float)cut); }
    public void Clear() { for (int i = 0; i < used; i++) people[i].Visible = false; used = 0; }
    MeshInstance3D Get() { while (people.Count <= used) { var n = new MeshInstance3D { MaterialOverride = body, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; people.Add(n); AddChild(n); } var m = people[used++]; m.Visible = true; if (m.MaterialOverride != body) m.MaterialOverride = body; return m; }
    /// <summary>Adds an upright figure from its centre, or a ball when half is zero. Role gives the mark on it.</summary>
    public void Put(Vec3 centre, double r, double half, Role role, float flash = 0) { var n = Get(); if (half <= 0) { n.Mesh = ball; n.Transform = new(Godot.Basis.Identity.Scaled(Vector3.One * (float)r), G(centre)); n.SetInstanceShaderParameter(pSize, Vector2.One); n.SetInstanceShaderParameter(pKind, 1f); } else { var k = ((int)(r * 1000), (int)(half * 1000)); if (!pills.TryGetValue(k, out var m)) pills[k] = m = new CapsuleMesh { Radius = (float)r, Height = (float)(2 * (r + half)), RadialSegments = 24, Rings = 8 }; n.Mesh = m; n.Transform = new(Godot.Basis.Identity, G(centre)); n.SetInstanceShaderParameter(pSize, new Vector2((float)r, (float)half)); n.SetInstanceShaderParameter(pKind, 2f); } n.SetInstanceShaderParameter(pCol, Look.RoleColor(role, Palette)); n.SetInstanceShaderParameter(pInk, new Color("17191A")); n.SetInstanceShaderParameter(pRole, (float)(int)role); n.SetInstanceShaderParameter(pFlash, flash); }
    /// <summary>A plain ball in one colour.</summary>
    public void Ball(Vec3 centre, double r, Color c) { var n = Get(); n.MaterialOverride = orb; n.Mesh = ball; n.Transform = new(Godot.Basis.Identity.Scaled(Vector3.One * (float)r), G(centre)); n.SetInstanceShaderParameter(pCol, c); }
    TorusMesh? hoop; StandardMaterial3D? paint;
    /// <summary>A thin line in a circle on the floor.</summary>
    public void Ring(Vec3 centre, double r, Color c) { var n = Get(); paint ??= new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha }; if (paint.AlbedoColor != c) paint.AlbedoColor = c; if (hoop == null || Math.Abs(hoop.OuterRadius - (r + .015)) > 1e-4) hoop = new() { InnerRadius = (float)(r - .015), OuterRadius = (float)(r + .015), Rings = 72, RingSegments = 4 }; n.MaterialOverride = paint; n.Mesh = hoop; n.Transform = new(Godot.Basis.Identity, G(centre)); }
    public void Person(Vec3 foot, Role role) => Put(foot + Vec3.Up * .88, .22, .66, role);

    static ArrayMesh Curtain(EnvInst e, int room) { var b = new RoomMesh(e, false); var r = e.Rooms[room]; var mid = (r.Lo + r.Hi) * .5; foreach (var p in e.Portals) if (p.A == room || p.B == room) { var n = p.N; if (n.Dot(p.C - mid) < 0) n = n * -1; b.Quad(p.C - p.HalfU - p.HalfV + n * .16, p.HalfU * 2, p.HalfV * 2, n * -1, new("0C0D0E")); } return b.Done(); }
}

/// <summary>A room inside the interface, with the projection of the player's setup.</summary>
public partial class RoomBox : Control
{
    public readonly SubViewport Vp = new() { OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, HandleInputLocally = false, GuiDisableInput = true, PositionalShadowAtlasSize = 0 }; public readonly RoomView View; readonly TextureRect tex = new() { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Linear }; public double Aspect; public bool Stretch; readonly double scale; readonly ColorRect back = new() { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
    public Rect2 Image => new(tex.Position, tex.Size);
    public RoomBox() { var st = App.Store.Settings; View = new() { Palette = st.Access.Palette }; MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; back.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(back); AddChild(Vp); Vp.AddChild(View); tex.Texture = Vp.GetTexture(); AddChild(tex); Vp.Msaa3D = st.Video.Msaa switch { 0 => Viewport.Msaa.Disabled, 1 => Viewport.Msaa.Msaa2X, 3 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Msaa4X }; scale = st.Video.RenderScale; }
    public override void _Process(double d) => Fit();
    public void Fit() { var r = Size; if (r.X < 2 || r.Y < 2) return; var pic = r; if (Aspect > 0 && !Stretch) { if (r.X / r.Y > Aspect) pic.X = (float)(r.Y * Aspect); else pic.Y = (float)(r.X / Aspect); } if (tex.Size != pic) { tex.Size = pic; tex.Position = (r - pic) / 2; } var px = GetViewport().GetFinalTransform().Scale * pic * (float)scale; float big = Math.Max(px.X, px.Y); if (big > 8192) px *= 8192 / big; var want = new Vector2I(Math.Max(16, (int)MathF.Round(px.X)), Math.Max(16, (int)MathF.Round(px.Y))); if (Aspect > 0 && Stretch) want.X = Math.Max(16, (int)Math.Round(want.Y * Aspect)); if (Vp.Size != want) Vp.Size = want; }
}
