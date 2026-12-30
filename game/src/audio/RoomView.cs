using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;
using AMat = Arcminute.Core.Audio.Material;
using CB = Arcminute.Core.Basis;

namespace Arcminute.Game;

/// <summary>Draws an environment. People and sources are only ever added by the caller after a round is over, or for a target that is meant to be seen.</summary>
public partial class RoomView : Node3D
{
    static readonly StringName pSize = "size", pCol = "col", pInk = "ink", pRole = "role", pFlash = "flash", pKind = "kind", gLight = "arc_light", gCut = "cut_y";
    public readonly Camera3D Cam = new() { KeepAspect = Camera3D.KeepAspectEnum.Height, Near = .03f, Far = 500, Current = true }; readonly ShaderMaterial solid = new(), glass = new(), body = new(); readonly StandardMaterial3D dark = new() { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new("0C0D0E"), CullMode = BaseMaterial3D.CullModeEnum.Disabled }; readonly MeshInstance3D shell = new(), veil = new() { Visible = false }; readonly List<MeshInstance3D> people = new(); int used; public string Palette = "default"; EnvInst? env; int curtain = -2; bool open; static readonly Dictionary<EnvInst, ArrayMesh> built = new(); static readonly SphereMesh ball = new() { Radius = 1, Height = 2, RadialSegments = 24, Rings = 12 }; readonly Dictionary<(int, int), CapsuleMesh> pills = new();
    public RoomView()
    {
        solid.Shader = GD.Load<Shader>("res://shaders/room.gdshader"); glass.Shader = GD.Load<Shader>("res://shaders/roomglass.gdshader"); body.Shader = GD.Load<Shader>("res://shaders/target.gdshader"); AddChild(Cam); shell.MaterialOverride = solid; shell.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; veil.MaterialOverride = dark; AddChild(shell); AddChild(veil);
    }
    static Vector3 G(Vec3 v) => RangeView.G(v); static Godot.Basis G(in CB b) => new(G(b.R), G(b.U), -G(b.F));
    public void Look3(Vec3 eye, double yaw, double pitch, double vfov, double zoom = 1) { Cam.Transform = new(G(CB.Euler(yaw, pitch)), G(eye)); float f = (float)Fov.Zoomed(vfov, zoom); if (Math.Abs(Cam.Fov - f) > 1e-4f) Cam.Fov = f; }

    /// <summary>Shows an environment. Room is the room whose openings stay dark, or -1 for none.</summary>
    public void Load(EnvInst e, int room = -1) { if (!ReferenceEquals(e, env)) { env = e; shell.Mesh = Mesh(e); solid.SetShaderParameter(gLight, (float)e.Light); body.SetShaderParameter(gLight, 1f); curtain = -2; } if (curtain != room) { curtain = room; veil.Mesh = room < 0 ? null : Curtain(e, room); } veil.Visible = room >= 0 && !open; }
    /// <summary>See-through walls, for looking back at a round.</summary>
    public void Open(bool on, double cut = 1000) { if (open != on) { open = on; shell.MaterialOverride = on ? glass : solid; veil.Visible = curtain >= 0 && !on; } glass.SetShaderParameter(gCut, (float)cut); }
    public void Clear() { for (int i = 0; i < used; i++) people[i].Visible = false; used = 0; }
    MeshInstance3D Get() { while (people.Count <= used) { var n = new MeshInstance3D { MaterialOverride = body, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; people.Add(n); AddChild(n); } var m = people[used++]; m.Visible = true; return m; }
    /// <summary>Adds an upright figure from its centre, or a ball when half is zero. Role gives the mark on it.</summary>
    public void Put(Vec3 centre, double r, double half, Role role, float flash = 0) { var n = Get(); if (half <= 0) { n.Mesh = ball; n.Transform = new(Godot.Basis.Identity.Scaled(Vector3.One * (float)r), G(centre)); n.SetInstanceShaderParameter(pSize, Vector2.One); n.SetInstanceShaderParameter(pKind, 1f); } else { var k = ((int)(r * 1000), (int)(half * 1000)); if (!pills.TryGetValue(k, out var m)) pills[k] = m = new CapsuleMesh { Radius = (float)r, Height = (float)(2 * (r + half)), RadialSegments = 24, Rings = 8 }; n.Mesh = m; n.Transform = new(Godot.Basis.Identity, G(centre)); n.SetInstanceShaderParameter(pSize, new Vector2((float)r, (float)half)); n.SetInstanceShaderParameter(pKind, 2f); } n.SetInstanceShaderParameter(pCol, Look.RoleColor(role, Palette)); n.SetInstanceShaderParameter(pInk, new Color("17191A")); n.SetInstanceShaderParameter(pRole, (float)(int)role); n.SetInstanceShaderParameter(pFlash, flash); }
    public void Person(Vec3 foot, Role role) => Put(foot + Vec3.Up * .88, .22, .66, role);

    static int Pattern(string id) => id switch { "wood" or "hollow" or "woodstair" => 1, "tile" => 2, "brick" => 3, "gravel" or "sand" or "dirt" or "debris" or "carpet" or "snow" or "mud" => 4, "metal" or "metalstair" => 5, "grass" or "water" => 6, _ => 0 };
    sealed class Build { public readonly List<Vector3> V = new(), N = new(); public readonly List<Vector2> U = new(), S = new(); public readonly List<Color> C = new(); public readonly List<int> I = new();
        public Solid[] All = Array.Empty<Solid>(); bool In(Vec3 p) { foreach (var s in All) if (p.X > s.Lo.X && p.X < s.Hi.X && p.Y > s.Lo.Y && p.Y < s.Hi.Y && p.Z > s.Lo.Z && p.Z < s.Hi.Z) return true; return false; }
        /// <summary>Whether a surface carries on past an edge. Such an edge is a joint between two blocks of one wall and is not drawn.</summary>
        bool Joint(Vec3 edge, Vec3 away, Vec3 n) { var p = edge + away * (.02 / away.Length); return In(p - n * .02) && !In(p + n * .02); }
        public void Quad(Vec3 a, Vec3 u, Vec3 v, Vec3 n, Color c, bool block = false) { int k = V.Count; float w = (float)u.Length, h = (float)v.Length, x0 = 0, y0 = 0, x1 = 0, y1 = 0; if (block) { const float Far = 96; if (Joint(a + v * .5, u * -1, n)) x0 = Far; if (Joint(a + u + v * .5, u, n)) x1 = Far; if (Joint(a + u * .5, v * -1, n)) y0 = Far; if (Joint(a + v + u * .5, v, n)) y1 = Far; } foreach (var (p, x, y) in new[] { (a, 0f, 0f), (a + u, w, 0f), (a + u + v, w, h), (a + v, 0f, h) }) { V.Add(G(p)); N.Add(G(n)); U.Add(new(x + x0, y + y0)); S.Add(new(w + x0 + x1, h + y0 + y1)); C.Add(c); } bool cw = u.Cross(v).Dot(n) > 0; I.AddRange(cw ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
        public void Box(Vec3 lo, Vec3 hi, Color c) { var s = hi - lo; Vec3 x = new(s.X, 0, 0), y = new(0, s.Y, 0), z = new(0, 0, s.Z); Quad(lo, x, z, new(0, -1, 0), c, true); Quad(lo + y, x, z, new(0, 1, 0), c, true); Quad(lo, x, y, new(0, 0, -1), c, true); Quad(lo + z, x, y, new(0, 0, 1), c, true); Quad(lo, z, y, new(-1, 0, 0), c, true); Quad(lo + x, z, y, new(1, 0, 0), c, true); }
        public ArrayMesh Done() { var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray(); a[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV] = U.ToArray(); a[(int)Godot.Mesh.ArrayType.TexUV2] = S.ToArray(); a[(int)Godot.Mesh.ArrayType.Color] = C.ToArray(); a[(int)Godot.Mesh.ArrayType.Index] = I.ToArray(); var m = new ArrayMesh(); if (V.Count > 0) m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, a); return m; } }
    static ArrayMesh Mesh(EnvInst e)
    {
        if (built.TryGetValue(e, out var m)) return m; if (built.Count > 24) built.Clear(); var b = new Build { All = e.Solids }; Color Tone(int mat) { var k = AMat.All[mat]; return new Color(k.Color) { A = Pattern(k.Id) / 16f }; } foreach (var s in e.Solids) b.Box(s.Lo, s.Hi, Tone(s.Mat));
        // Floor patches of another material lie just above the floor they replace.
        foreach (var r in e.Rooms) foreach (var q in r.D.Patches) b.Quad(new(q.Box[0], r.Lo.Y + .004, q.Box[1]), new(q.Box[2] - q.Box[0], 0, 0), new(0, 0, q.Box[3] - q.Box[1]), Vec3.Up, Tone(AMat.Index(q.Mat)));
        var trim = new Color("B8B4AA"); foreach (var p in e.Portals) if (p.Kind is "door" or "window" && p.HalfU.Length < 1.6) { var u = p.HalfU * (1 / p.HalfU.Length); double w = p.HalfU.Length, h = p.HalfV.Length; void Bar(Vec3 c, Vec3 half) { var x = new Vec3(Math.Abs(half.X), Math.Abs(half.Y), Math.Abs(half.Z)); b.Box(p.C + c - x, p.C + c + x, trim); } var n = p.N * .13; Bar(u * (w + .03), u * .035 + Vec3.Up * h + n); Bar(u * (-w - .03), u * .035 + Vec3.Up * h + n); Bar(Vec3.Up * (h + .03), u * (w + .065) + Vec3.Up * .035 + n); if (p.Kind == "window") Bar(Vec3.Up * (-h - .03), u * (w + .065) + Vec3.Up * .035 + n); }
        return built[e] = b.Done();
    }
    static ArrayMesh Curtain(EnvInst e, int room) { var b = new Build(); var r = e.Rooms[room]; var mid = (r.Lo + r.Hi) * .5; foreach (var p in e.Portals) if (p.A == room || p.B == room) { var n = p.N; if (n.Dot(p.C - mid) < 0) n = n * -1; b.Quad(p.C - p.HalfU - p.HalfV + n * .16, p.HalfU * 2, p.HalfV * 2, n * -1, new("0C0D0E")); } return b.Done(); }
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
