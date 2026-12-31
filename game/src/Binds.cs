using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>Maps physical inputs to actions. Names are stored as text, such as key:W, mouse:1 or pad:0.</summary>
public static class Binds
{
    public static readonly (string Id, string Name, string Default, string Left)[] Actions =
    {
        ("fire", "Shoot", "mouse:1,axis:5", "mouse:2,axis:5"), ("ads", "Aim down sights", "mouse:2,axis:4", "mouse:1,axis:4"), ("forward", "Move forward", "key:W", "key:I"), ("back", "Move back", "key:S", "key:K"), ("left", "Move left", "key:A", "key:J"), ("right", "Move right", "key:D", "key:L"), ("leanleft", "Lean left", "key:Q,pad:9", "key:U,pad:9"), ("leanright", "Lean right", "key:E,pad:10", "key:O,pad:10"), ("crouch", "Crouch", "key:C,key:Ctrl,pad:1", "key:N,key:Space,pad:1"), ("jump", "Jump", "key:Space,pad:0", "key:H,pad:0"), ("reload", "Reload", "key:R,pad:2", "key:P,pad:2"), ("zeroup", "Raise range mark", "mouse:4,pad:11", "mouse:4,pad:11"), ("zerodown", "Lower range mark", "mouse:5,pad:12", "mouse:5,pad:12"), ("pause", "Pause", "key:Escape,pad:6", "key:Escape,pad:6"), ("restart", "Restart", "key:Backspace,key:F5,pad:4", "key:Backspace,key:F5,pad:4"),
        ("sprint", "Sprint", "key:Shift,pad:7", "key:Slash,pad:7"), ("walk", "Walk slowly", "key:Alt", "key:Period"), ("use", "Open or shut a door", "key:F,pad:3", "key:Semicolon,pad:3"), ("place", "Place a target", "key:T", "key:Y"), ("emit", "Place a sound", "key:G", "key:G"), ("measure", "Measure a distance", "key:X", "key:X"), ("spot", "Save this place", "key:B", "key:B"), ("point", "Point at a place for friends", "key:V", "key:V"), ("map", "Map and tools", "key:Tab,pad:8", "key:Tab,pad:8"),
    };
    static readonly Dictionary<string, List<string>> map = new();
    public static void Load(AppSettings s) { map.Clear(); foreach (var a in Actions) foreach (var k in s.Bindings.TryGetValue(a.Id, out var l) ? l : a.Default.Split(',').ToList()) { if (!map.TryGetValue(k, out var t)) map[k] = t = new(); t.Add(a.Id); } }
    static readonly List<string> none = new(); public static List<string> Of(string input) => map.TryGetValue(input, out var l) ? l : none;
    public static List<string> Keys(AppSettings s, string action) => s.Bindings.TryGetValue(action, out var l) ? l : Actions.First(a => a.Id == action).Default.Split(',').ToList();
    public static Btn? Game(string a) => a switch { "fire" => Btn.Fire, "ads" => Btn.Ads, "forward" => Btn.Forward, "back" => Btn.Back, "left" => Btn.Left, "right" => Btn.Right, "leanleft" => Btn.LeanLeft, "leanright" => Btn.LeanRight, "crouch" => Btn.Crouch, "jump" => Btn.Jump, "reload" => Btn.Reload, "zeroup" => Btn.ZeroUp, "zerodown" => Btn.ZeroDown, _ => null };
    public static string Label(string k) { var p = k.Split(':'); if (p[0] == "key") return p[1] == "Escape" ? "Esc" : p[1]; if (p[0] == "mouse") return p[1] switch { "1" => "Left mouse", "2" => "Right mouse", "3" => "Middle mouse", "4" => "Wheel up", "5" => "Wheel down", "8" => "Mouse 4", "9" => "Mouse 5", _ => "Mouse " + p[1] }; if (p[0] == "axis") return p[1] == "4" ? "Left trigger" : p[1] == "5" ? "Right trigger" : "Axis " + p[1]; return p[1] switch { "0" => "Pad A", "1" => "Pad B", "2" => "Pad X", "3" => "Pad Y", "4" => "Pad back", "6" => "Pad start", "9" => "Left bumper", "10" => "Right bumper", "11" => "D-pad up", "12" => "D-pad down", _ => "Pad " + p[1] }; }
    public static string First(string action) => Label(Keys(App.Store.Settings, action).FirstOrDefault() ?? "unbound");
    public static string? NameOf(InputEvent e, out bool down)
    {
        down = false; switch (e) { case InputEventKey k: if (k.Echo) return null; down = k.Pressed; return "key:" + (k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode); case InputEventMouseButton m: down = m.Pressed; return "mouse:" + (int)m.ButtonIndex; case InputEventJoypadButton j: down = j.Pressed; return "pad:" + (int)j.ButtonIndex; default: return null; }
    }
}
