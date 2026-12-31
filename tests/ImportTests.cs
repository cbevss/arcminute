using System.Text;
using Arcminute.Core.Audio;
using Arcminute.Core.Maps;
/// <summary>Models and map files from outside are read with the right size, and refused when they are damaged or hostile.</summary>
public class ImportTests
{
    static string Box(double x, double y, double z) => $"v 0 0 0\nv {x} 0 0\nv {x} {y} 0\nv 0 {y} 0\nv 0 0 {z}\nv {x} 0 {z}\nv {x} {y} {z}\nv 0 {y} {z}\nf 1 4 3 2\nf 5 6 7 8\nf 1 2 6 5\nf 3 4 8 7\nf 2 3 7 6\nf 1 5 8 4\n";
    static Model Obj(string s) => ModelFile.Read(Encoding.UTF8.GetBytes(s), ".obj");
    [Theory, InlineData("m", 12, 1), InlineData("cm", 1200, .01), InlineData("mm", 12000, .001), InlineData("ft", 39.3700787, .3048), InlineData("in", 472.440945, .0254)] public void EveryUnitGivesTheSameRoom(string unit, double wide, double per)
    {
        Assert.Equal(per, ScaleRule.Units.First(u => u.Id == unit).Metres, 9); var (m, t) = OwnMap.From(Obj(Box(wide, wide / 4, wide / 2)), "Room", unit, per, "room.obj"); Assert.Equal(12, t.Hi.X - t.Lo.X, 3); Assert.Equal(3, t.Hi.Y - t.Lo.Y, 3); Assert.Equal(6, t.Hi.Z - t.Lo.Z, 3); Assert.Equal("unverified", ScaleRule.Status(m.Env.Map!.Scale)); Assert.Empty(OwnMap.Check(m.Env));
    }
    [Fact] public void ScaleIsOnlyVerifiedByThreeGoodDimensionsInTwoDirections()
    {
        MeasureDef M(double[] b, double known) => new() { A = new double[] { 0, 0, 0 }, B = b, Known = known }; var s = new ScaleDef(); Assert.Equal("unverified", ScaleRule.Status(s)); s.Checks.Add(M(new double[] { 2, 0, 0 }, 2.01)); Assert.Equal("calibrated", ScaleRule.Status(s)); s.Checks.Add(M(new double[] { 5, 0, 0 }, 5)); s.Checks.Add(M(new double[] { 9, 0, 0 }, 9)); Assert.Equal("calibrated", ScaleRule.Status(s)); s.Checks.Add(M(new double[] { 0, 2.1, 0 }, 2.1)); Assert.Equal("verified", ScaleRule.Status(s)); s.Checks.Add(M(new double[] { 0, 0, 3 }, 3.3)); Assert.Equal("approximate", ScaleRule.Status(s));
    }
    [Fact] public void AFileCannotClaimAScaleItDoesNotSupport() { var (m, _) = OwnMap.From(Obj(Box(12, 3, 6)), "Room", "m", 1, "room.obj"); m.Env.Map!.Scale.Status = "verified"; Assert.Contains(OwnMap.Check(m.Env), x => x.Contains("scale")); Assert.Throws<InvalidDataException>(() => OwnMap.Parse(Json.Write(m))); }
    [Fact] public void SavedMapsComeBackTheSame() { var (m, t) = OwnMap.From(Obj(Box(12, 3, 6)), "Room", "m", 1, "room.obj"); var b = OwnMap.Parse(Json.Write(m)); var u = b.Mesh()!; Assert.Equal(t.Count, u.Count); Assert.Equal(t.V, u.V); Assert.Equal(Json.Write(m), Json.Write(b)); }
    [Fact] public void RescalingMovesEverythingTogether() { var (m, _) = OwnMap.From(Obj(Box(12, 3, 6)), "Room", "m", 1, "room.obj"); m.Env.Map!.Scale.Checks.Add(new() { A = new double[] { 0, 0, 0 }, B = new double[] { 4, 0, 0 }, Known = 2 }); m.Rescale(.5); var t = m.Mesh()!; Assert.Equal(6, t.Hi.X - t.Lo.X, 3); Assert.Equal("calibrated", m.Env.Map.Scale.Status); Assert.Equal(.5, m.Env.Map.Scale.PerUnit, 6); Assert.Throws<InvalidDataException>(() => m.Rescale(double.NaN)); Assert.Throws<InvalidDataException>(() => m.Rescale(1e6)); }
    [Fact] public void WrongUnitsAreCaught() { Assert.Throws<InvalidDataException>(() => OwnMap.From(Obj(Box(1200, 300, 600)), "Room", "m", 1, "x")); Assert.Throws<InvalidDataException>(() => OwnMap.From(Obj(Box(12, 3, 6)), "Room", "mm", .001, "x")); Assert.Throws<InvalidDataException>(() => OwnMap.From(Obj(Box(12, 3, 6)), "Room", "custom", double.NaN, "x")); }
    [Theory, InlineData(""), InlineData("v 0 0\nf 1 2 3"), InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 9"), InlineData("v 0 0 0\nv 1 0 0\nv nan 1 0\nf 1 2 3"), InlineData("hello")] public void DamagedModelsAreRefused(string s) => Assert.Throws<InvalidDataException>(() => Obj(s));
    [Fact] public void RandomBytesNeverCrashTheReader()
    {
        var r = new Rng(9); foreach (var ext in new[] { ".glb", ".gltf", ".obj" }) for (int k = 0; k < 300; k++) { var b = new byte[r.Int(400) + 1]; for (int i = 0; i < b.Length; i++) b[i] = (byte)r.Int(256); if (ext == ".glb" && b.Length > 20) { Encoding.ASCII.GetBytes("glTF").CopyTo(b, 0); b[4] = 2; b[5] = b[6] = b[7] = 0; } try { ModelFile.Read(b, ext); } catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException) { } }
    }
    [Theory, InlineData("../../secret.bin"), InlineData("C:/Windows/win.ini"), InlineData("https://example.com/a.bin"), InlineData("/etc/passwd"), InlineData("..\\..\\x.bin")] public void ModelsCannotReachOtherFiles(string uri)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "arcminute-import-" + Guid.NewGuid().ToString("N"))); try { var f = Path.Combine(dir.FullName, "a.gltf"); File.WriteAllText(f, "{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"uri\":\"" + uri.Replace("\\", "\\\\") + "\",\"byteLength\":36}],\"bufferViews\":[{\"buffer\":0,\"byteLength\":36}],\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"}],\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0}}]}],\"nodes\":[{\"mesh\":0}],\"scenes\":[{\"nodes\":[0]}]}"); Assert.Throws<InvalidDataException>(() => ModelFile.Load(f)); } finally { dir.Delete(true); }
    }
    [Fact] public void MapFilesWithExtraFieldsAreRefused() { var (m, _) = OwnMap.From(Obj(Box(12, 3, 6)), "Room", "m", 1, "room.obj"); Assert.Throws<InvalidDataException>(() => OwnMap.Parse(Json.Write(m).Insert(1, "\"script\":\"run\","))); m.V = m.V![..40]; Assert.Throws<InvalidDataException>(() => OwnMap.Parse(Json.Write(m))); }

    [Fact] public void ABrokenMapFileIsRefusedWithAReason() { foreach (var s in new[] { "", "{}", "[]", "null", "{\"schema\":\"arcminute.map/1\"}", "{\"schema\":\"arcminute.map/1\",\"env\":null}", "{\"schema\":\"arcminute.map/1\",\"env\":{\"rooms\":null}}", "{\"schema\":\"arcminute.map/1\",\"env\":{\"rooms\":[null]}}" }) Assert.Throws<InvalidDataException>(() => OwnMap.Parse(s)); }
    [Fact] public void PlacedTargetsAndSoundsTravelWithTheMap()
    {
        var d = Doc(); Assert.Null(d.Add("target", new Vec3(-16, 0, -16))); d.Commit(); Assert.Null(d.Add("noise", new Vec3(-15, 0, -16))); d.Commit(); Assert.Equal(2, d.D.Marks!.Count); d.Pick("m:0"); d.Shift(new(1, 0, 0)); d.Commit(); Assert.Equal(-15, d.D.Marks[0].At[0], 2); Assert.Empty(EnvLibrary.Check(d.D)); var back = Json.Parse<EnvDef>(Json.Write(d.D)); Assert.Equal(Json.Write(d.D.Marks), Json.Write(back.Marks));
        d.Delete(); d.Commit(); Assert.Single(d.D.Marks!); d.Undo(); Assert.Equal(2, d.D.Marks!.Count); d.D.Marks[1].Sound = "C:/x.wav"; Assert.NotEmpty(EnvLibrary.Check(d.D)); d.D.Marks[1].Sound = "eq.reload"; d.D.Marks[1].Every = 0; Assert.NotEmpty(EnvLibrary.Check(d.D)); d.D.Marks[1].Every = 2; d.D.Marks[1].At = new[] { double.NaN, 0, 0 }; Assert.NotEmpty(EnvLibrary.Check(d.D));
    }

    // ---- The editor ----
    static MapDoc Doc() { var d = Json.Clone(EnvLibrary.Find("rural")!); d.Id = "own-test"; return new(d); }
    [Fact] public void EveryEditCanBeUndoneAndDoneAgain()
    {
        var d = Doc(); string start = Json.Write(d.D); foreach (var k in new[] { "room", "light", "stand", "prop" }) { Assert.Null(d.Add(k, new Vec3(-16, 0, -16))); d.Commit(); } Assert.NotEqual(start, Json.Write(d.D)); string end = Json.Write(d.D); while (d.CanUndo) d.Undo(); Assert.Equal(start, Json.Write(d.D)); while (d.CanRedo) d.Redo(); Assert.Equal(end, Json.Write(d.D));
    }
    [Fact] public void MovingFollowsTheGrid() { var d = Doc(); int i = d.D.Props.Count; d.Add("prop", new Vec3(-16.1, 0, -15.9)); d.Commit(); d.Pick("p:" + i); d.Shift(new(.61, 0, 0)); d.Commit(); double x = d.D.Props[i].At[0]; Assert.Equal(Math.Round(x / .25) * .25, x, 3); }
    [Fact] public void TheEditorNamesProblemsBeforeSaving() { var d = Doc(); Assert.Empty(d.Problems().Errors); d.D.Rooms[0].Name = ""; Assert.NotEmpty(d.Problems().Errors); }
}
