using Arcminute.Core;
using Arcminute.Core.Audio;
using Godot;
using AMat = Arcminute.Core.Audio.Material;

namespace Arcminute.Game;

/// <summary>Turns the solid blocks of an environment into one mesh. The picture is made from the very blocks that stop shots, sight, sound and steps.</summary>
public sealed class RoomMesh
{
    static readonly Dictionary<EnvInst, ArrayMesh> built = new(); static readonly StringName pTint = "tint", pDetail = "detail", pShade = "shade", pGrid = "grid", pFar = "far", pWall = "wall_ink", pFloor = "floor_ink";
    readonly List<Vector3> V = new(), N = new(); readonly List<Vector2> U = new(), S = new(); readonly List<Color> C = new(); readonly List<int> I = new(); readonly List<(Vec3 P, Vec3 N)> at = new(); readonly EnvInst e; readonly bool shade; readonly List<int> near = new();
    public RoomMesh(EnvInst env, bool shaded) { e = env; shade = shaded; }
    static int Pattern(string id) => id switch { "wood" or "hollow" or "woodstair" => 1, "tile" => 2, "brick" => 3, "gravel" or "sand" or "dirt" or "debris" or "carpet" or "snow" or "mud" => 4, "metal" or "metalstair" => 5, "grass" or "water" => 6, _ => 0 };
    static Color Tone(int mat) { var k = AMat.All[mat]; return new Color(k.Color) { A = Pattern(k.Id) / 16f }; }
    static Color Ink(string hex) => hex.Length == 6 && Color.HtmlIsValid(hex) ? new Color(hex).SrgbToLinear() with { A = .9f } : default;
    /// <summary>How bright a place is. The plain look evens out dark buildings, because it is for seeing targets, not for atmosphere.</summary>
    public static double Light(EnvInst e) => e.D.Map == null ? e.Light : App.Store.Settings.Video.MapStyle switch { "competitive" => 1 + (e.Light - 1) * .3, "balanced" => 1 + (e.Light - 1) * .75, _ => e.Light };
    /// <summary>Sets how a map looks. Nothing here changes where anything is.</summary>
    public static void Style(ShaderMaterial m, EnvInst e) { var v = App.Store.Settings.Video; bool map = e.D.Map != null; m.SetShaderParameter(pTint, map ? (float)Math.Clamp(v.MapTint, 0, 1) : 1f); m.SetShaderParameter(pDetail, !map || v.MapStyle == "immersive" ? 1f : v.MapStyle == "competitive" ? 0f : .55f); m.SetShaderParameter(pShade, v.MapStyle switch { "competitive" => .5f, "balanced" => .85f, _ => 1f }); m.SetShaderParameter(pWall, map ? Ink(v.MapWall) : default); m.SetShaderParameter(pFloor, map ? Ink(v.MapFloor) : default); m.SetShaderParameter(pGrid, map && v.MapGrid ? 1f : 0f); m.SetShaderParameter(pFar, map && v.MapStyle != "immersive" ? 0f : 1f); }

    bool In(Vec3 p) { near.Clear(); e.Around(p - new Vec3(.001, .001, .001), p + new Vec3(.001, .001, .001), near); foreach (int i in near) { ref readonly var s = ref e.Solids[i]; var q = s.In(p); if (q.X > s.Lo.X && q.X < s.Hi.X && q.Y > s.Lo.Y && q.Y < s.Hi.Y && q.Z > s.Lo.Z && q.Z < s.Hi.Z) return true; } return false; }
    /// <summary>Whether a surface carries on past an edge. Such an edge is a joint between two blocks of one wall and is not drawn.</summary>
    bool Joint(Vec3 edge, Vec3 away, Vec3 n) { var p = edge + away * (.02 / away.Length); return In(p - n * .02) && !In(p + n * .02); }
    public void Quad(Vec3 a, Vec3 u, Vec3 v, Vec3 n, Color c, bool block = false)
    {
        float w = (float)u.Length, h = (float)v.Length, x0 = 0, y0 = 0, x1 = 0, y1 = 0; if (w < 1e-4 || h < 1e-4) return; if (block) { const float Far = 96; if (Joint(a + v * .5, u * -1, n)) x0 = Far; if (Joint(a + u + v * .5, u, n)) x1 = Far; if (Joint(a + u * .5, v * -1, n)) y0 = Far; if (Joint(a + v + u * .5, v, n)) y1 = Far; }
        double cell = !shade ? 1e9 : w * h > 900 ? 2.5 : 1; int nx = Math.Clamp((int)Math.Ceiling(w / cell), 1, 60), ny = Math.Clamp((int)Math.Ceiling(h / cell), 1, 60); int k = V.Count; bool cw = u.Cross(v).Dot(n) > 0; double ix = Math.Min(.5, .04 / w), iy = Math.Min(.5, .04 / h); var size = new Vector2(w + x0 + x1, h + y0 + y1);
        for (int j = 0; j <= ny; j++) for (int i = 0; i <= nx; i++) { double p = i / (double)nx, q = j / (double)ny; var at0 = a + u * p + v * q; V.Add(RangeView.G(at0)); N.Add(RangeView.G(n)); U.Add(new((float)(w * p) + x0, (float)(h * q) + y0)); S.Add(size); C.Add(c); if (shade) at.Add((a + u * Math.Clamp(p, ix, 1 - ix) + v * Math.Clamp(q, iy, 1 - iy), n)); }
        for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { if (block && nx * ny > 1 && Hidden(a + u * (i / (double)nx) + v * (j / (double)ny), u * (1.0 / nx), v * (1.0 / ny), n)) continue; int q = k + j * (nx + 1) + i, r = q + 1, s = r + nx + 1, t = s - 1; if (cw) { I.Add(q); I.Add(r); I.Add(s); I.Add(q); I.Add(s); I.Add(t); } else { I.Add(q); I.Add(s); I.Add(r); I.Add(q); I.Add(t); I.Add(s); } }
    }
    /// <summary>A cell pressed against another block cannot be seen from anywhere. Only cells wholly covered by a single block are left out.</summary>
    bool Hidden(Vec3 a, Vec3 u, Vec3 v, Vec3 n) { var off = n * .004; Vec3 p0 = a + off, p1 = a + u + off, p2 = a + v + off, p3 = a + u + v + off; near.Clear(); e.Around(p0 - new Vec3(.001, .001, .001), p0 + new Vec3(.001, .001, .001), near); foreach (int i in near) { ref readonly var s = ref e.Solids[i]; if (Has(s, p0) && Has(s, p1) && Has(s, p2) && Has(s, p3)) return true; } return false; }
    static bool Has(in Solid s, Vec3 p) { p = s.In(p); return p.X >= s.Lo.X - 1e-6 && p.X <= s.Hi.X + 1e-6 && p.Y >= s.Lo.Y - 1e-6 && p.Y <= s.Hi.Y + 1e-6 && p.Z >= s.Lo.Z - 1e-6 && p.Z <= s.Hi.Z + 1e-6; }
    public void Box(in Solid b, Color c, bool block = true) { var s = b.Hi - b.Lo; var lo = b.Out(b.Lo); Vec3 X = b.OutDir(new(1, 0, 0)), Y = new(0, 1, 0), Z = b.OutDir(new(0, 0, 1)); Vec3 x = X * s.X, y = Y * s.Y, z = Z * s.Z; Quad(lo, x, z, Y * -1, c, block); Quad(lo + y, x, z, Y, c, block); Quad(lo, x, y, Z * -1, c, block); Quad(lo + z, x, y, Z, c, block); Quad(lo, z, y, X * -1, c, block); Quad(lo + x, z, y, X, c, block); }
    void Tris(TriMesh t) { for (int i = 0; i < t.Count; i++) { var (a, b, c) = t.Tri(i); var n = (b - a).Cross(c - a); if (n.Length < 1e-10) continue; n = n.Normalised; var tone = Tone(t.M[i]); int k = V.Count; bool flat = Math.Abs(n.Y) > .6, side = Math.Abs(n.X) > Math.Abs(n.Z); foreach (var p in new[] { a, b, c }) { V.Add(RangeView.G(p)); N.Add(RangeView.G(n)); U.Add(flat ? new((float)p.X + 2000, (float)p.Z + 2000) : side ? new((float)p.Z + 2000, (float)p.Y + 2000) : new((float)p.X + 2000, (float)p.Y + 2000)); S.Add(new(4000, 4000)); C.Add(tone); if (shade) at.Add((p + ((a + b + c) * (1 / 3.0) - p) * .03, n)); } I.Add(k); I.Add(k + 2); I.Add(k + 1); I.Add(k); I.Add(k + 1); I.Add(k + 2); } }

    /// <summary>How open each corner is to its surroundings: short rays over the half space in front of it, against the same geometry.</summary>
    float[] Open() { const double Reach = 2.2; const int Rays = 14; var o = new float[at.Count]; var dirs = new Vec3[Rays]; for (int i = 0; i < Rays; i++) { double z = Math.Sqrt((i + .5) / Rays), r = Math.Sqrt(1 - z * z), a = i * 2.399963; dirs[i] = new(r * Math.Cos(a), r * Math.Sin(a), z); } System.Threading.Tasks.Parallel.For(0, (at.Count + 511) / 512, b => { for (int i = b * 512; i < Math.Min(at.Count, b * 512 + 512); i++) { var (p, n) = at[i]; var t = Math.Abs(n.Y) > .9 ? new Vec3(1, 0, 0) : new Vec3(0, 1, 0); var x = t.Cross(n).Normalised; var y = n.Cross(x); var from = p + n * .015; double sum = 0; foreach (var d in dirs) { double hit = e.Cast(from, x * d.X + y * d.Y + n * d.Z, Reach); sum += hit < Reach ? hit / Reach : 1; } o[i] = (float)(sum / Rays); } }); return o; }
    public ArrayMesh Done()
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = V.ToArray(); a[(int)Mesh.ArrayType.Normal] = N.ToArray(); a[(int)Mesh.ArrayType.TexUV] = U.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = S.ToArray(); a[(int)Mesh.ArrayType.Color] = C.ToArray(); a[(int)Mesh.ArrayType.Index] = I.ToArray(); var ao = open ?? (shade ? Open() : Enumerable.Repeat(1f, V.Count).ToArray()); a[(int)Mesh.ArrayType.Custom0] = ao; var m = new ArrayMesh(); if (V.Count > 0) m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a, null, null, (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)); return m;
    }
    public int Triangles => I.Count / 3;
    /// <summary>The finished mesh. Waits for it when it is not there yet, so call Start first where a wait would be felt.</summary>
    public static ArrayMesh Of(EnvInst e) { if (built.TryGetValue(e, out var m)) return m; Start(e); var t = making[e]; making.Remove(e); if (built.Count > 24 || built.Keys.Sum(k => (long)(k.Tri?.Count ?? 0)) > 1_500_000) built.Clear(); try { return built[e] = t.Result.Done(); } catch (AggregateException x) { GD.PushError(x.ToString()); App.Toast($"{e.D.Name} could not be drawn. You can still leave this page."); return built[e] = new ArrayMesh(); } }
    /// <summary>Works the shape out on another thread.</summary>
    public static void Start(EnvInst e) { if (!built.ContainsKey(e) && !making.ContainsKey(e)) { if (making.Count > 12) foreach (var k in making.Keys.Where(k => making[k].IsCompleted).ToList()) making.Remove(k); making[e] = System.Threading.Tasks.Task.Run(() => Shape(e)); } }
    /// <summary>The mesh if it is finished, or nothing while it is still being made.</summary>
    public static ArrayMesh? Soon(EnvInst e) { if (built.TryGetValue(e, out var m)) return m; Start(e); return making[e].IsCompleted ? Of(e) : null; }
    static readonly Dictionary<EnvInst, System.Threading.Tasks.Task<RoomMesh>> making = new(); float[]? open;
    static RoomMesh Shape(EnvInst e)
    {
        var b = new RoomMesh(e, true); foreach (var s in e.Solids) b.Box(s, Tone(s.Mat)); if (e.Tri != null) b.Tris(e.Tri);
        // Floor patches of another material lie just above the floor they replace.
        foreach (var r in e.Rooms) foreach (var q in r.D.Patches) b.Quad(new(q.Box[0], r.Lo.Y + .004, q.Box[1]), new(q.Box[2] - q.Box[0], 0, 0), new(0, 0, q.Box[3] - q.Box[1]), Vec3.Up, Tone(AMat.Index(q.Mat)));
        var trim = new Color("B8B4AA"); foreach (var p in e.Portals) if (p.Kind is "door" or "window" or "hatch" or "panel" && p.HalfU.Length < 1.6) { double w = p.HalfU.Length, h = p.HalfV.Length; var u = p.HalfU * (1 / w); var v = p.HalfV * (1 / h); bool flat = p.Kind == "hatch"; void Bar(Vec3 c, Vec3 half) { var x = new Vec3(Math.Abs(half.X), Math.Abs(half.Y), Math.Abs(half.Z)); b.Box(new Solid { Lo = p.C + c - x, Hi = p.C + c + x }, trim); } var n = p.N * (flat ? .012 : .13); Bar(u * (w + .03), u * .035 + v * h + n); Bar(u * (-w - .03), u * .035 + v * h + n); Bar(v * (h + .03), u * (w + .065) + v * .035 + n); if (p.Kind is "window" or "hatch") Bar(v * (-h - .03), u * (w + .065) + v * .035 + n); }
        b.open = b.Open(); return b;
    }
}
