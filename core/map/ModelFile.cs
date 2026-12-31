using System.Globalization;
using System.Text;
using System.Text.Json;
using Arcminute.Core.Audio;

namespace Arcminute.Core.Maps;

/// <summary>Triangles read from a model the player supplied, still in the units of the file. Axes are already Arcminute's: x right, y up, z forward.</summary>
public sealed class Model { public Vec3[] V = Array.Empty<Vec3>(); public int[] I = Array.Empty<int>(); public byte[] M = Array.Empty<byte>(); public readonly List<string> Materials = new(), Notes = new(); public Vec3 Lo, Hi; public int Count => I.Length / 3; public Vec3 Size => Hi - Lo; }

/// <summary>
/// Reads GLB, GLTF and OBJ. Only positions, triangles and material names are taken. Nothing in a file can run, and the only other file a model may
/// name is a plain .bin next to it.
/// </summary>
public static class ModelFile
{
    public const long MaxBytes = 160_000_000; public const int MaxTriangles = 1_200_000; static InvalidDataException Bad(string s) => new(s);
    public static Model Load(string path) { var f = new FileInfo(path); if (!f.Exists) throw Bad("This file does not exist."); if (f.Length > MaxBytes) throw Bad("This model is larger than 160 MB. Simplify it first."); var b = File.ReadAllBytes(path); string dir = f.DirectoryName ?? "."; try { return Read(b, f.Extension, n => { var g = new FileInfo(Path.Combine(dir, n)); if (!g.Exists) throw Bad($"The model needs the file {n} next to it."); if (g.Length > MaxBytes) throw Bad($"{n} is larger than 160 MB."); return File.ReadAllBytes(g.FullName); }); } catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or IndexOutOfRangeException or ArgumentException or OverflowException or InvalidOperationException or NullReferenceException) { throw new InvalidDataException("This model is damaged or uses something Arcminute cannot read.", e); } }
    public static Model Read(byte[] b, string ext, Func<string, byte[]>? beside = null) => Done(ext.ToLowerInvariant() switch { ".obj" => Obj(b), ".glb" => Glb(b), ".gltf" => Gltf(JsonDocument.Parse(b).RootElement, null, beside), _ => throw Bad("Arcminute reads .glb, .gltf and .obj models.") });
    static Model Done(Model m)
    {
        if (m.I.Length == 0) throw Bad("There are no triangles in this model."); if (m.Count > MaxTriangles) throw Bad($"This model has {m.Count:N0} triangles. The most Arcminute takes is {MaxTriangles:N0}."); foreach (var v in m.V) if (!double.IsFinite(v.X + v.Y + v.Z) || Math.Abs(v.X) > 1e7 || Math.Abs(v.Y) > 1e7 || Math.Abs(v.Z) > 1e7) throw Bad("A point in this model has no usable position."); foreach (int i in m.I) if (i < 0 || i >= m.V.Length) throw Bad("A triangle points at something that is not in the file.");
        var keep = new List<int>(m.I.Length); var mats = new List<byte>(); int flat = 0; for (int t = 0; t < m.Count; t++) { var a = m.V[m.I[t * 3]]; var n = (m.V[m.I[t * 3 + 1]] - a).Cross(m.V[m.I[t * 3 + 2]] - a); if (n.Length < 1e-14) { flat++; continue; } keep.Add(m.I[t * 3]); keep.Add(m.I[t * 3 + 1]); keep.Add(m.I[t * 3 + 2]); mats.Add(t < m.M.Length ? m.M[t] : (byte)0); } if (keep.Count == 0) throw Bad("Every triangle in this model is flat."); m.I = keep.ToArray(); m.M = mats.ToArray(); if (flat > 0) m.Notes.Add($"{flat:N0} empty triangles were left out."); Bounds(m); return m;
    }
    static void Bounds(Model m) { double lx = 1e18, ly = 1e18, lz = 1e18, hx = -1e18, hy = -1e18, hz = -1e18; foreach (int i in m.I) { var v = m.V[i]; lx = Math.Min(lx, v.X); ly = Math.Min(ly, v.Y); lz = Math.Min(lz, v.Z); hx = Math.Max(hx, v.X); hy = Math.Max(hy, v.Y); hz = Math.Max(hz, v.Z); } m.Lo = new(lx, ly, lz); m.Hi = new(hx, hy, hz); }
    /// <summary>For files whose up axis is z, which the format does not say.</summary>
    public static Model Upright(Model m) { var o = new Model { V = m.V.Select(v => new Vec3(v.X, -v.Z, v.Y)).ToArray(), I = (int[])m.I.Clone(), M = m.M }; o.Materials.AddRange(m.Materials); o.Notes.AddRange(m.Notes); Bounds(o); return o; }
    static readonly (string Word, string Mat)[] guess = { ("carpet", "carpet"), ("rug", "carpet"), ("wood", "wood"), ("plank", "wood"), ("floorboard", "wood"), ("metal", "metal"), ("steel", "metal"), ("iron", "metal"), ("glass", "glass"), ("window", "glass"), ("brick", "brick"), ("tile", "tile"), ("gravel", "gravel"), ("sand", "sand"), ("grass", "grass"), ("dirt", "dirt"), ("snow", "snow"), ("water", "water"), ("plaster", "plaster"), ("drywall", "plaster"), ("concrete", "concrete"), ("stone", "concrete") };
    /// <summary>The material that sounds closest to a name from the file. Unknown names become concrete.</summary>
    public static byte Mat(string name) { var n = name.ToLowerInvariant(); foreach (var (w, m) in guess) if (n.Contains(w) && Material.Known(m)) return (byte)Material.Index(m); return (byte)Material.Index("concrete"); }

    static Model Obj(byte[] b)
    {
        var v = new List<Vec3>(); var i = new List<int>(); var m = new List<byte>(); byte mat = Mat(""); var r = new Model(); using var s = new StreamReader(new MemoryStream(b), Encoding.UTF8); var c = CultureInfo.InvariantCulture; var face = new List<int>(); while (s.ReadLine() is { } line)
        {
            if (line.Length < 2) continue; var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries); if (p.Length == 0) continue; switch (p[0])
            {
                case "v" when p.Length >= 4: v.Add(new(double.Parse(p[1], c), double.Parse(p[2], c), -double.Parse(p[3], c))); if (v.Count > 6_000_000) throw Bad("This model has too many points."); break;
                case "usemtl": { var n = string.Join(" ", p.Skip(1)); mat = Mat(n); if (n.Length is > 0 and <= 80 && r.Materials.Count < 200 && !r.Materials.Contains(n)) r.Materials.Add(n); break; }
                case "f": face.Clear(); foreach (var q in p.Skip(1)) { int k = int.Parse(q.Split('/')[0], c); face.Add(k < 0 ? v.Count + k : k - 1); } for (int k = 2; k < face.Count; k++) { i.Add(face[0]); i.Add(face[k]); i.Add(face[k - 1]); m.Add(mat); } if (m.Count > MaxTriangles) throw Bad($"This model has more than {MaxTriangles:N0} triangles."); break;
            }
        }
        r.V = v.ToArray(); r.I = i.ToArray(); r.M = m.ToArray(); return r;
    }
    static Model Glb(byte[] b)
    {
        if (b.Length < 20 || BitConverter.ToUInt32(b, 0) != 0x46546C67) throw Bad("This is not a GLB file."); if (BitConverter.ToUInt32(b, 4) != 2) throw Bad("Only version 2 of this format can be read."); byte[]? bin = null; JsonElement? js = null; long at = 12; while (at + 8 <= b.Length) { long len = BitConverter.ToUInt32(b, (int)at); uint kind = BitConverter.ToUInt32(b, (int)at + 4); if (at + 8 + len > b.Length) throw Bad("This file ends too early."); if (kind == 0x4E4F534A) js = JsonDocument.Parse(new ReadOnlyMemory<byte>(b, (int)at + 8, (int)len)).RootElement; else if (kind == 0x004E4942 && bin == null) bin = b[((int)at + 8)..(int)(at + 8 + len)]; at += 8 + len; } return Gltf(js ?? throw Bad("This file has no description of the model."), bin, null);
    }
    static Model Gltf(JsonElement g, byte[]? bin, Func<string, byte[]>? beside)
    {
        var o = new Model(); if (g.TryGetProperty("extensionsRequired", out var ex)) foreach (var e in ex.EnumerateArray()) if (e.GetString() is { } n && (n.Contains("draco") || n.Contains("meshopt") || n.Contains("quantization"))) throw Bad("This model is compressed. Export it again without mesh compression."); JsonElement[] L(string n) => g.TryGetProperty(n, out var a) ? a.EnumerateArray().ToArray() : Array.Empty<JsonElement>(); static int Int(JsonElement e, string n, int or) => e.TryGetProperty(n, out var x) ? x.GetInt32() : or;
        var data = L("buffers").Select((x, k) => { if (!x.TryGetProperty("uri", out var u)) return bin ?? throw Bad("Part of this model is missing."); var s = u.GetString()!; if (s.StartsWith("data:")) { int c = s.IndexOf(','); if (c < 0 || !s[..c].EndsWith("base64")) throw Bad("Part of this model is stored in a way Arcminute cannot read."); return Convert.FromBase64String(s[(c + 1)..]); } var name = Uri.UnescapeDataString(s); if (name != Path.GetFileName(name) || name.Contains("..") || name.Contains(':') || !name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) || beside == null) throw Bad("This model points at a file somewhere else. Only a .bin next to it is allowed."); return beside(name); }).ToArray();
        var views = L("bufferViews"); var acc = L("accessors"); (byte[] B, int At, int Step, int N, int Type) Acc(int k, int size) { var a = acc[k]; if (a.TryGetProperty("sparse", out _) || !a.TryGetProperty("bufferView", out var bv)) throw Bad("This model stores its points in a way Arcminute cannot read."); var w = views[bv.GetInt32()]; var d = data[w.GetProperty("buffer").GetInt32()]; int type = a.GetProperty("componentType").GetInt32(), each = size * (type is 5126 or 5125 ? 4 : type is 5123 or 5122 ? 2 : 1), step = Int(w, "byteStride", each), off = Int(w, "byteOffset", 0) + Int(a, "byteOffset", 0), n = a.GetProperty("count").GetInt32(); if (n < 0 || n > 8_000_000 || off < 0 || step < each || n > 0 && off + (long)(n - 1) * step + each > d.Length) throw Bad("This file ends too early."); return (d, off, step, n, type); }
        var mats = L("materials").Select(m => m.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "").ToArray(); foreach (var n in mats.Where(n => n.Length is > 0 and <= 80).Distinct().Take(200)) o.Materials.Add(n); var meshes = L("meshes"); var nodes = L("nodes"); var V = new List<Vec3>(); var I = new List<int>(); var M = new List<byte>(); int skipped = 0;
        void Mesh(int k, double[] w)
        {
            foreach (var p in meshes[k].GetProperty("primitives").EnumerateArray())
            {
                int mode = Int(p, "mode", 4); if (mode is not (4 or 5 or 6) || !p.GetProperty("attributes").TryGetProperty("POSITION", out var pos)) { skipped++; continue; } if (p.TryGetProperty("extensions", out var pe) && pe.TryGetProperty("KHR_draco_mesh_compression", out _)) throw Bad("This model is compressed. Export it again without mesh compression."); var (d, at, step, n, type) = Acc(pos.GetInt32(), 3); if (type != 5126) throw Bad("This model is compressed. Export it again without mesh compression."); int b0 = V.Count; if (b0 + n > 8_000_000) throw Bad("This model has too many points.");
                for (int q = 0; q < n; q++) { double x = BitConverter.ToSingle(d, at + q * step), y = BitConverter.ToSingle(d, at + q * step + 4), z = BitConverter.ToSingle(d, at + q * step + 8); V.Add(new(w[0] * x + w[4] * y + w[8] * z + w[12], w[1] * x + w[5] * y + w[9] * z + w[13], -(w[2] * x + w[6] * y + w[10] * z + w[14]))); }
                var ix = new List<int>(); if (p.TryGetProperty("indices", out var ie)) { var (bi, ai, si, ni, ti) = Acc(ie.GetInt32(), 1); for (int q = 0; q < ni; q++) ix.Add(b0 + (ti switch { 5125 => (int)BitConverter.ToUInt32(bi, ai + q * si), 5123 => BitConverter.ToUInt16(bi, ai + q * si), 5121 => bi[ai + q * si], _ => throw Bad("This model numbers its triangles in an unknown way.") })); } else for (int q = 0; q < n; q++) ix.Add(b0 + q);
                byte mat = Mat(p.TryGetProperty("material", out var me) && me.GetInt32() < mats.Length ? mats[me.GetInt32()] : ""); bool turned = Det(w) < 0; void Tri(int a, int b, int c) { if (turned) (b, c) = (c, b); I.Add(a); I.Add(c); I.Add(b); M.Add(mat); } if (mode == 4) for (int q = 0; q + 2 < ix.Count; q += 3) Tri(ix[q], ix[q + 1], ix[q + 2]); else for (int q = 2; q < ix.Count; q++) if (mode == 6) Tri(ix[0], ix[q - 1], ix[q]); else if (q % 2 == 0) Tri(ix[q - 2], ix[q - 1], ix[q]); else Tri(ix[q - 1], ix[q - 2], ix[q]); if (M.Count > MaxTriangles) throw Bad($"This model has more than {MaxTriangles:N0} triangles.");
            }
        }
        var one = new double[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }; int visits = 0; void Node(int k, double[] w, int deep) { if (deep > 64 || ++visits > 200_000) throw Bad("The parts of this model are nested too deeply."); var e = nodes[k]; var t = Mul(w, Local(e)); if (e.TryGetProperty("mesh", out var m)) Mesh(m.GetInt32(), t); if (e.TryGetProperty("children", out var c)) foreach (var x in c.EnumerateArray()) Node(x.GetInt32(), t, deep + 1); }
        var scenes = L("scenes"); if (nodes.Length == 0) for (int k = 0; k < meshes.Length; k++) Mesh(k, one); else if (scenes.Length > 0 && scenes[Int(g, "scene", 0)].TryGetProperty("nodes", out var roots)) foreach (var r in roots.EnumerateArray()) Node(r.GetInt32(), one, 0); else { var child = nodes.Where(n => n.TryGetProperty("children", out _)).SelectMany(n => n.GetProperty("children").EnumerateArray().Select(x => x.GetInt32())).ToHashSet(); for (int k = 0; k < nodes.Length; k++) if (!child.Contains(k)) Node(k, one, 0); }
        if (skipped > 0) o.Notes.Add($"{skipped} parts made of lines or points were left out."); o.V = V.ToArray(); o.I = I.ToArray(); o.M = M.ToArray(); return o;
    }
    static double Det(double[] w) => w[0] * (w[5] * w[10] - w[6] * w[9]) - w[4] * (w[1] * w[10] - w[2] * w[9]) + w[8] * (w[1] * w[6] - w[2] * w[5]);
    static double[] Mul(double[] a, double[] b) { var r = new double[16]; for (int c = 0; c < 4; c++) for (int w = 0; w < 4; w++) for (int k = 0; k < 4; k++) r[c * 4 + w] += a[k * 4 + w] * b[c * 4 + k]; return r; }
    static double[] Local(JsonElement e)
    {
        double[] A(string n, double[] or) => e.TryGetProperty(n, out var x) ? x.EnumerateArray().Select(q => q.GetDouble()).ToArray() is { } l && l.Length == or.Length ? l : throw Bad("A part of this model has no usable position.") : or; if (e.TryGetProperty("matrix", out _)) return A("matrix", new double[16]); var t = A("translation", new double[3]); var q = A("rotation", new double[] { 0, 0, 0, 1 }); var s = A("scale", new double[] { 1, 1, 1 }); double x = q[0], y = q[1], z = q[2], w = q[3];
        return new[] { (1 - 2 * (y * y + z * z)) * s[0], 2 * (x * y + z * w) * s[0], 2 * (x * z - y * w) * s[0], 0, 2 * (x * y - z * w) * s[1], (1 - 2 * (x * x + z * z)) * s[1], 2 * (y * z + x * w) * s[1], 0, 2 * (x * z + y * w) * s[2], 2 * (y * z - x * w) * s[2], (1 - 2 * (x * x + y * y)) * s[2], 0, t[0], t[1], t[2], 1 };
    }
}

/// <summary>How well the size of an imported place is known. A name for it is only given when there is something to back it up.</summary>
public static class ScaleRule
{
    public static readonly (string Id, string Name, double Metres)[] Units = { ("m", "Metres", 1), ("cm", "Centimetres", .01), ("mm", "Millimetres", .001), ("ft", "Feet", .3048), ("in", "Inches", .0254), ("custom", "Something else", 1) };
    public static double Measured(MeasureDef c) => (Vec3.Of(c.A) - Vec3.Of(c.B)).Length; public static double Off(MeasureDef c) => c.Known > 0 ? Measured(c) / c.Known - 1 : double.NaN;
    /// <summary>Verified needs three known dimensions, in at least two directions, each within one percent. One dimension within two percent makes it calibrated.</summary>
    public static string Status(ScaleDef s)
    {
        if (s.Status == "original") return "original"; var l = s.Checks.Where(c => c.Known > 0).ToList(); if (l.Count == 0) return s.Unit == "custom" || s.Note.StartsWith("Guess") ? "approximate" : "unverified"; bool Way(MeasureDef a, MeasureDef b) { var x = Vec3.Of(a.B) - Vec3.Of(a.A); var y = Vec3.Of(b.B) - Vec3.Of(b.A); return x.Length > 0 && y.Length > 0 && Math.Abs(x.Dot(y)) / (x.Length * y.Length) < .7; } bool two = l.Any(a => l.Any(b => Way(a, b))); if (l.Count >= 3 && two && l.All(c => Math.Abs(Off(c)) <= .01)) return "verified"; return l.All(c => Math.Abs(Off(c)) <= .02) ? "calibrated" : "approximate";
    }
    public static string Name(string s) => s switch { "verified" => "Verified scale", "calibrated" => "User-calibrated scale", "approximate" => "Approximate scale", "original" => "Designed in metres", _ => "Unverified scale" };
    public static string Says(ScaleDef s) => Status(s) switch { "original" => s.Note, "verified" => $"{s.Checks.Count} known dimensions in more than one direction all agree within 1%.", "calibrated" => s.Checks.Count == 1 ? "Set from one known dimension. Add two more, in other directions, to check it." : $"{s.Checks.Count} known dimensions agree within 2%.", "approximate" => s.Checks.Count > 0 ? "Some known dimensions do not agree with the model, so sizes may be off." : "The unit was estimated. Distances are a guess until you enter a known dimension.", _ => "The file says nothing about its scale that we can check. Enter a known dimension to calibrate it." };
}

/// <summary>A place made or imported by the player, in one file that can be shared. It holds numbers and names only.</summary>
public sealed class OwnMap
{
    public const string Current = "arcminute.map/1", Ext = ".arcmap"; public const int MaxText = 80_000_000; public string Schema { get; set; } = Current; public EnvDef Env { get; set; } = new(); /// <summary>Points as 32-bit floats, triangles as 32-bit numbers and one material byte each, all base64.</summary>
    public string? V { get; set; } public string? I { get; set; } public string? M { get; set; }
    public static string NewId() => "own-" + Guid.NewGuid().ToString("N")[..10];
    public static List<string> Check(EnvDef d) { var e = EnvLibrary.Check(d); if (e.Count > 0) return e; if (!d.Id.StartsWith("own-")) e.Add("The id of your own map has to start with own-."); if (d.Map == null) e.Add("The file does not say what kind of map this is."); else if (d.Map.Scale.Status is "verified" or "calibrated" && ScaleRule.Status(d.Map.Scale) != d.Map.Scale.Status) e.Add("The file claims a scale that its own measurements do not support."); return e; }
    public static OwnMap Parse(string text) { try { return Parse_(text); } catch (Exception e) when (e is NullReferenceException or ArgumentException or IndexOutOfRangeException or InvalidOperationException or KeyNotFoundException or FormatException or OverflowException) { throw new InvalidDataException("Part of the file is empty or damaged.", e); } }
    static OwnMap Parse_(string text)
    {
        if (text.Length > MaxText) throw new InvalidDataException("This map file is too large."); OwnMap o; try { if (text.Contains("\"arcminute.room/1\"") && !text.Contains(Current)) { var d = Json.Parse<EnvDef>(text); d.Mesh = null; if (!d.Id.StartsWith("own-")) d.Id = NewId(); d.Map ??= new(); if (d.Map.Scale.Status == "original") d.Map.Scale.Status = "unverified"; d.Map.Scale.Status = ScaleRule.Status(d.Map.Scale); o = new() { Env = d }; } else o = Json.Parse<OwnMap>(text); } catch (JsonException e) { throw new InvalidDataException("This is not a map file. " + Json.Why(e), e); }
        if (o.Schema != Current) throw new InvalidDataException("This map was made for a different version of Arcminute."); try { var e = Check(o.Env); if (e.Count > 0) throw new InvalidDataException(string.Join("\n", e.Take(5))); } catch (NullReferenceException e) { throw new InvalidDataException("Part of the file is empty.", e); } if (o.V != null || o.Env.Mesh != null) o.Mesh(); return o;
    }
    public TriMesh? Mesh()
    {
        if (V == null) { if (Env.Mesh != null) throw new InvalidDataException("The model that belongs to this map is missing."); return null; } byte[] v, i, m; try { v = Convert.FromBase64String(V); i = Convert.FromBase64String(I ?? ""); m = Convert.FromBase64String(M ?? ""); } catch (FormatException e) { throw new InvalidDataException("The model in this file is damaged.", e); } int n = v.Length / 12, t = i.Length / 12; if (v.Length % 12 != 0 || i.Length % 12 != 0 || m.Length != t || t == 0 || t > ModelFile.MaxTriangles) throw new InvalidDataException("The model in this file is damaged.");
        var p = new Vec3[n]; for (int k = 0; k < n; k++) { p[k] = new(BitConverter.ToSingle(v, k * 12), BitConverter.ToSingle(v, k * 12 + 4), BitConverter.ToSingle(v, k * 12 + 8)); if (!double.IsFinite(p[k].X + p[k].Y + p[k].Z) || Math.Abs(p[k].X) > 500 || Math.Abs(p[k].Y) > 500 || Math.Abs(p[k].Z) > 500) throw new InvalidDataException("A point in this model lies too far away."); } var x = new int[t * 3]; for (int k = 0; k < x.Length; k++) { x[k] = BitConverter.ToInt32(i, k * 4); if (x[k] < 0 || x[k] >= n) throw new InvalidDataException("The model in this file is damaged."); } foreach (var b in m) if (b >= Material.All.Length) throw new InvalidDataException("The model uses an unknown material."); return new(p, x, m);
    }
    public void Put(TriMesh t) { var v = new byte[t.V.Length * 12]; for (int k = 0; k < t.V.Length; k++) { BitConverter.TryWriteBytes(v.AsSpan(k * 12), (float)t.V[k].X); BitConverter.TryWriteBytes(v.AsSpan(k * 12 + 4), (float)t.V[k].Y); BitConverter.TryWriteBytes(v.AsSpan(k * 12 + 8), (float)t.V[k].Z); } var i = new byte[t.I.Length * 4]; Buffer.BlockCopy(t.I, 0, i, 0, i.Length); V = Convert.ToBase64String(v); I = Convert.ToBase64String(i); M = Convert.ToBase64String(t.M); Env.Mesh = Env.Id + ".tri"; }
    /// <summary>Makes a place out of an imported model: metres, lowest point on the ground, middle at zero.</summary>
    public static (OwnMap Map, TriMesh Mesh) From(Model m, string name, string unit, double perUnit, string source)
    {
        if (!(perUnit > 0) || !double.IsFinite(perUnit)) throw new InvalidDataException("Choose how large one unit of the model is."); var size = m.Size * perUnit; if (size.X > 760 || size.Z > 760 || size.Y > 380) throw new InvalidDataException($"At this scale the model is {Math.Max(size.X, size.Z):0} m across. The most Arcminute can use is 760 m. Check the unit."); if (Math.Max(size.X, size.Z) < 1.5) throw new InvalidDataException($"At this scale the model is only {Math.Max(size.X, size.Z):0.00} m across. Check the unit.");
        var mid = new Vec3((m.Lo.X + m.Hi.X) / 2, m.Lo.Y, (m.Lo.Z + m.Hi.Z) / 2); var used = new Dictionary<int, int>(); var pts = new List<Vec3>(); var ix = new int[m.I.Length]; for (int k = 0; k < ix.Length; k++) { if (!used.TryGetValue(m.I[k], out var at)) { used[m.I[k]] = at = pts.Count; var q = (m.V[m.I[k]] - mid) * perUnit; pts.Add(new((float)q.X, (float)q.Y, (float)q.Z)); } ix[k] = at; } var mesh = new TriMesh(pts.ToArray(), ix, m.M); string id = NewId(); double hx = Math.Max(3, size.X / 2 + 2), hz = Math.Max(3, size.Z / 2 + 2); double R(double v) => Math.Round(v, 3);
        var d = new EnvDef { Id = id, Name = name, About = $"Imported from {source}.", Ambience = "outdoor", Noise = -52, Outdoor = true, Mesh = id + ".tri", Rooms = { new() { Id = "area", Name = "Whole map", Box = new[] { R(-hx), -.05, R(-hz), R(hx), R(Math.Max(4, size.Y + 3)), R(hz) }, Wall = "concrete", Floor = "concrete", Ceil = "concrete", Open = new() { "x0", "x1", "z0", "z1", "top" } } }, Map = new() { Games = { "custom" }, Setting = "Imported", By = "You", Licence = "Your own file", Source = source, Scale = new() { Unit = unit, PerUnit = perUnit, Status = unit == "custom" ? "approximate" : "unverified" } } };
        d.Stands.Add(new() { Id = "start", At = new double[3] }); var o = new OwnMap { Env = d }; o.Put(mesh); EnvLibrary.Forget(id); EnvLibrary.AddMesh(id, mesh); var s = Spot(d); d.Stands[0].At = new[] { R(s.X), R(s.Y), R(s.Z) }; return (o, mesh);
    }
    /// <summary>Moves an exercise along with its map. People stay as tall as they are, so only the ground below a target is scaled.</summary>
    public static void Rescale(DrillDef d, double f)
    {
        void P(double[]? a, double h = 0) { if (a == null || a.Length < 3) return; a[0] = Math.Round(a[0] * f, 4); a[1] = Math.Round((a[1] - h) * f + h, 4); a[2] = Math.Round(a[2] * f, 4); } if (d.Task?.Gate is { Length: >= 3 } g) for (int i = 0; i < 3; i++) g[i] = Math.Round(g[i] - d.Rig.At[i] + d.Rig.At[i] * f, 4); P(d.Rig.At);
        foreach (var w in d.Waves) { P(w.Stand); foreach (var t in w.T) { double h = t.Shape == "pill" && t.S.Length > 1 ? t.S[1] / 2 : 0; P(t.Path.At, h); P(t.Path.To, h); foreach (var q in t.Path.Pts ?? Array.Empty<double[]>()) P(q, h); } }
    }
    public static void Rescale(Audio.AudioScene s, double f) { void P(double[] a) { for (int i = 0; i < a.Length; i++) a[i] = Math.Round(a[i] * f, 4); } P(s.Stand); foreach (var i in s.Items) foreach (var p in i.Points) P(p); }
    /// <summary>Makes the whole map larger or smaller, with everything placed in it. Known dimensions keep their value, because they come from outside.</summary>
    public void Rescale(double f)
    {
        if (!(f > 0) || !double.IsFinite(f)) throw new InvalidDataException("That measurement cannot set the scale."); var d = Env; double far = d.Rooms.SelectMany(r => r.Box).Select(Math.Abs).DefaultIfEmpty(0).Max() * f; if (far > 395) throw new InvalidDataException($"At this scale the map would be about {far * 2:0} m across. Check the measurement and its unit."); if (far < 1.5) throw new InvalidDataException("At this scale the map would be smaller than a person. Check the measurement and its unit."); void P(double[] a) { for (int i = 0; i < a.Length; i++) a[i] = Math.Round(a[i] * f, 5); }
        if (d.Mesh != null) { foreach (var r in d.Rooms) { P(r.Box); foreach (var q in r.Patches) P(q.Box); r.Box[4] = Math.Max(r.Box[4], r.Box[1] + 4); } } else foreach (var r in d.Rooms) { P(r.Box); foreach (var q in r.Patches) P(q.Box); } foreach (var o in d.Doors) { P(o.At); o.W *= f; o.H *= f; } foreach (var s in d.Stairs) { P(s.At); s.Run *= f; s.W *= f; } foreach (var p in d.Props) { P(p.At); P(p.S); } foreach (var l in d.Lights ?? new()) { P(l.At); l.Reach = Math.Clamp(l.Reach * f, .1, 100); } foreach (var s in d.Stands) P(s.At); foreach (var k in d.Marks ?? new()) { P(k.At); if (k.To != null) P(k.To); } foreach (var r in d.Routes ?? new()) foreach (var q in r.Points) P(q);
        if (d.Map is { } m) { m.Scale.PerUnit *= f; foreach (var c in m.Scale.Checks) { P(c.A); P(c.B); } if (m.Scale.Status == "original") m.Scale.Status = "unverified"; m.Scale.Status = ScaleRule.Status(m.Scale); } if (Mesh() is { } t) Put(t.Changed(false, f));
    }
    /// <summary>A place where a person fits, as close to the middle as there is one.</summary>
    static Vec3 Spot(EnvDef d) { var e = new EnvInst(d, null, false, false); var b = d.Rooms[0].Box; double w = Math.Max(b[3], b[5]); for (double r = 0; r < w; r += Math.Max(.5, w / 60)) for (int a = 0; a < (r == 0 ? 1 : 12); a++) { var p = Ang.Dir(a * 30, 0) * r; var body = new Body(e, p); for (double y = b[4]; y > -1; y -= 2.2) { double f = body.Floor(new(p.X, y, p.Z), .1, 2.4); if (double.IsFinite(f) && body.Fits(new(p.X, f, p.Z), 1.8)) return new(p.X, f, p.Z); } } return new(0, d.Rooms[0].Box[4], 0); }
}
