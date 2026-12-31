using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>Colours and type. One family: Archivo. Readings use its wide cut, everything else its normal width.</summary>
public static class Look
{
    /// <summary>A switch drawn at three times its size and scaled down, so its edge stays smooth. Off is an outline, on is filled.</summary>
    static ImageTexture Switch(bool on)
    {
        const int W = 44, H = 24, S = 3; var im = Image.CreateEmpty(W * S, H * S, false, Image.Format.Rgba8); float r = H * S / 2f, kx = on ? W * S - r : r;
        for (int y = 0; y < H * S; y++) for (int x = 0; x < W * S; x++)
            {
                float px = x + 0.5f, py = y + 0.5f, edge = r - new Vector2(px - Mathf.Clamp(px, r, W * S - r), py - r).Length(), knob = new Vector2(px - kx, py - r).Length(); Color c = Colors.Transparent;
                if (edge > 0) c = on ? Text : edge < 2 * S ? Muted : Ink; if (edge > 0 && knob < r - 5 * S) c = on ? Ink : Muted; im.SetPixel(x, y, c);
            }
        im.Resize(W, H, Image.Interpolation.Lanczos); return ImageTexture.CreateFromImage(im);
    }
    public static readonly Color Ink = new("151718"), Surface = new("1E2022"), Raised = new("282B2E"), Line = new("43474A"), Text = new("F3EEE4"), Muted = new("ACA89E"), Accent = new("F0452B"), AccentDim = new("8E2F20");
    static readonly FontFile file = LoadFont(); static readonly Dictionary<(int, int, bool), FontVariation> cache = new();
    static FontFile LoadFont() { var f = GD.Load<FontFile>("res://fonts/Archivo.ttf"); return f; }
    public static Font Font(int weight = 430, int width = 100, bool tab = true)
    {
        if (cache.TryGetValue((weight, width, tab), out var v)) return v; var ts = TextServerManager.GetPrimaryInterface(); v = new FontVariation { BaseFont = file, VariationOpentype = new Godot.Collections.Dictionary { [ts.NameToTag("wght")] = weight, [ts.NameToTag("wdth")] = width }, OpentypeFeatures = new Godot.Collections.Dictionary { [ts.NameToTag("tnum")] = tab ? 1 : 0 } }; return cache[(weight, width, tab)] = v;
    }
    public sealed record Palette(string Name, Color Hostile, Color Marked, Color Protected, Color Decoy, Color Beacon, Color Unknown);
    public static readonly Dictionary<string, Palette> Palettes = new()
    {
        ["default"] = new("Vermilion and blue", new("FF5A3C"), new("FFC24A"), new("6FB7FF"), new("9A9A94"), new("F3EEE4"), new("C9C4B8")), ["redgreen"] = new("Red-green safe", new("FF9E1B"), new("FFF06A"), new("5AA9FF"), new("8F8F8F"), new("FFFFFF"), new("C9C4B8")), ["blueyellow"] = new("Blue-yellow safe", new("FF4F64"), new("FF9EC4"), new("35D0C0"), new("8F8F8F"), new("FFFFFF"), new("C9C4B8")), ["mono"] = new("Light on dark", new("FFFFFF"), new("FFFFFF"), new("D8D8D8"), new("8A8A8A"), new("FFFFFF"), new("BDBDBD")), ["violet"] = new("Violet and lime", new("C77DFF"), new("FFFFFF"), new("B7F34A"), new("8F8F8F"), new("F3EEE4"), new("C9C4B8")),
    };
    public static Color RoleColor(Role r, string palette) { var p = Palettes.GetValueOrDefault(palette, Palettes["default"]); return r switch { Role.Hostile => p.Hostile, Role.Marked => p.Marked, Role.Protected => p.Protected, Role.Decoy => p.Decoy, Role.Beacon => p.Beacon, _ => p.Unknown }; }

    public sealed record Place(string Name, Color Wall, Color Edge, Color Floor, Color Grid, Color Fog);
    public static readonly Dictionary<string, Place> Places = new()
    {
        ["clean"] = new("Clean range", new("4C5154"), new("9A9C99"), new("2A2D2F"), new("868884"), new("34373A")), ["daylight"] = new("Concrete daylight", new("B9B7B0"), new("6E6D69"), new("D2CFC6"), new("8C8A84"), new("DAD8D1")), ["dusk"] = new("Dusk yard", new("4A4656"), new("A08D93"), new("2B2934"), new("7F7487"), new("5C4B58")), ["night"] = new("Low light for OLED", new("26282A"), new("56595A"), new("0B0C0D"), new("3A3D3E"), new("000000")), ["contrast"] = new("High contrast", new("3A3A3A"), new("FFFFFF"), new("000000"), new("8A8A8A"), new("101010")),
    };
    public static void ApplyPlace(string id) { var p = Places.GetValueOrDefault(id, Places["clean"]); RenderingServer.GlobalShaderParameterSet("arc_wall", p.Wall); RenderingServer.GlobalShaderParameterSet("arc_edge", p.Edge); RenderingServer.GlobalShaderParameterSet("arc_floor", p.Floor); RenderingServer.GlobalShaderParameterSet("arc_line", p.Grid); RenderingServer.GlobalShaderParameterSet("arc_fog", p.Fog); RenderingServer.SetDefaultClearColor(p.Fog); }

    static StyleBoxFlat Box(Color bg, float pad = 0, float padY = -1, Color? border = null, int bw = 0, int radius = 3) { var s = new StyleBoxFlat { BgColor = bg, ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = padY < 0 ? pad : padY, ContentMarginBottom = padY < 0 ? pad : padY, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius }; if (border is { } b) { s.BorderColor = b; s.BorderWidthBottom = s.BorderWidthLeft = s.BorderWidthRight = s.BorderWidthTop = bw; } return s; }
    public static StyleBoxFlat Panel(Color bg, float pad = 24, Color? border = null, int radius = 3) => Box(bg, pad, -1, border, border != null ? 1 : 0, radius);
    static StyleBoxFlat Under(Color bg, float pad, float padY, Color line, int w) { var s = Box(bg, pad, padY, null, 0, 0); s.BorderColor = line; s.BorderWidthBottom = w; return s; }

    public static Theme Build()
    {
        var t = new Theme { DefaultFont = Font(), DefaultFontSize = 18 }; var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Text, BorderWidthBottom = 2, BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, ExpandMarginBottom = 3, ExpandMarginLeft = 3, ExpandMarginRight = 3, ExpandMarginTop = 3, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5, CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5 };
        void Btn(string k, Color bg, Color hov, Color press, Color fg, float px, float py, Color? border = null) { t.SetStylebox("normal", k, Box(bg, px, py, border, border != null ? 1 : 0)); t.SetStylebox("hover", k, Box(hov, px, py, border, border != null ? 1 : 0)); t.SetStylebox("pressed", k, Box(press, px, py, border, border != null ? 1 : 0)); t.SetStylebox("hover_pressed", k, Box(press, px, py, border, border != null ? 1 : 0)); t.SetStylebox("disabled", k, Box(new Color(bg, bg.A * 0.4f), px, py, border, border != null ? 1 : 0)); t.SetStylebox("focus", k, focus); foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) t.SetColor(c, k, fg); t.SetColor("font_disabled_color", k, new Color(fg, 0.4f)); t.SetFont("font", k, Font(560)); }
        Btn("Button", Raised, new("34383B"), new("3F4447"), Text, 20, 11); t.SetTypeVariation("Primary", "Button"); Btn("Primary", new("C9351E"), new("DB4028"), new("A82C18"), new("FFFFFF"), 28, 17); t.SetFontSize("font_size", "Primary", 22); t.SetFont("font", "Primary", Font(620)); t.SetTypeVariation("Quiet", "Button"); Btn("Quiet", Colors.Transparent, new(Text, 0.08f), new(Text, 0.14f), Text, 12, 8); t.SetTypeVariation("Outline", "Button"); Btn("Outline", new(Ink, 0.55f), new("34383B"), new("3F4447"), Text, 28, 16, new Color(Text, 0.45f)); t.SetFontSize("font_size", "Outline", 22);
        t.SetTypeVariation("Tab", "Button"); foreach (var (n, line, w) in new[] { ("normal", Colors.Transparent, 3), ("hover", Line, 3), ("pressed", Accent, 3), ("hover_pressed", Accent, 3), ("disabled", Colors.Transparent, 3) }) t.SetStylebox(n, "Tab", Under(Colors.Transparent, 4, 10, line, w)); t.SetStylebox("focus", "Tab", focus); t.SetColor("font_color", "Tab", Muted); foreach (var c in new[] { "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) t.SetColor(c, "Tab", Text); t.SetFont("font", "Tab", Font(540)); t.SetFontSize("font_size", "Tab", 19);
        t.SetTypeVariation("RowButton", "Button"); foreach (var (n, c) in new[] { ("normal", Colors.Transparent), ("hover", new Color(Text, 0.05f)), ("pressed", new Color(Text, 0.10f)), ("hover_pressed", new Color(Text, 0.12f)), ("disabled", Colors.Transparent) }) t.SetStylebox(n, "RowButton", Under(c, 14, 10, new Color(Line, 0.6f), 1)); t.SetStylebox("focus", "RowButton", focus);
        t.SetColor("font_color", "Label", Text); t.SetStylebox("panel", "PanelContainer", Panel(Surface)); t.SetStylebox("panel", "Panel", Panel(Surface));
        foreach (var k in new[] { "LineEdit", "TextEdit" }) { t.SetStylebox("normal", k, Box(Ink, 12, 9, Line, 1)); t.SetStylebox("focus", k, focus); t.SetStylebox("read_only", k, Box(Surface, 12, 9, Line, 1)); t.SetColor("font_color", k, Text); t.SetColor("font_placeholder_color", k, Muted); t.SetColor("caret_color", k, Accent); t.SetColor("selection_color", k, AccentDim); }
        t.SetStylebox("normal", "OptionButton", Box(Ink, 14, 9, Line, 1)); t.SetStylebox("hover", "OptionButton", Box(Raised, 14, 9, Muted, 1)); t.SetStylebox("pressed", "OptionButton", Box(Raised, 14, 9, Muted, 1)); t.SetStylebox("focus", "OptionButton", focus); t.SetFont("font", "OptionButton", Font(480)); t.SetConstant("arrow_margin", "OptionButton", 12); t.SetStylebox("panel", "PopupMenu", Box(Raised, 8, 8, Line, 1)); t.SetStylebox("hover", "PopupMenu", Box(new("3F4447"), 6, 4)); t.SetConstant("v_separation", "PopupMenu", 10); t.SetFontSize("font_size", "PopupMenu", 18);
        foreach (var k in new[] { "CheckBox", "CheckButton" }) { foreach (var n in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) t.SetStylebox(n, k, Box(Colors.Transparent, 0, 6)); t.SetStylebox("focus", k, focus); t.SetFont("font", k, Font(450)); } t.SetIcon("unchecked", "CheckButton", Switch(false)); t.SetIcon("checked", "CheckButton", Switch(true)); t.SetConstant("h_separation", "CheckButton", 12);
        var gr = Box(Text, 0, 0, null, 0, 2); t.SetStylebox("slider", "HSlider", new StyleBoxFlat { BgColor = Line, ContentMarginTop = 2, ContentMarginBottom = 2 }); t.SetStylebox("grabber_area", "HSlider", new StyleBoxFlat { BgColor = Muted, ContentMarginTop = 2, ContentMarginBottom = 2 }); t.SetStylebox("grabber_area_highlight", "HSlider", new StyleBoxFlat { BgColor = Text, ContentMarginTop = 2, ContentMarginBottom = 2 }); var gi = Image.CreateEmpty(8, 24, false, Image.Format.Rgba8); gi.Fill(Text); var gt = ImageTexture.CreateFromImage(gi); t.SetIcon("grabber", "HSlider", gt); var gh = Image.CreateEmpty(8, 24, false, Image.Format.Rgba8); gh.Fill(Accent); t.SetIcon("grabber_highlight", "HSlider", ImageTexture.CreateFromImage(gh)); t.SetIcon("grabber_disabled", "HSlider", gt); t.SetStylebox("focus", "HSlider", focus); _ = gr;
        foreach (var k in new[] { "VScrollBar", "HScrollBar" }) { t.SetStylebox("scroll", k, Box(Colors.Transparent, 4)); t.SetStylebox("grabber", k, Box(Line, 4)); t.SetStylebox("grabber_highlight", k, Box(Muted, 4)); t.SetStylebox("grabber_pressed", k, Box(Text, 4)); } t.SetStylebox("panel", "TooltipPanel", Box(Raised, 12, 8, Line, 1)); t.SetColor("font_color", "TooltipLabel", Text); t.SetFontSize("font_size", "TooltipLabel", 16); t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Line, Thickness = 1 }); t.SetStylebox("background", "ProgressBar", Box(Line)); t.SetStylebox("fill", "ProgressBar", Box(Text)); return t;
    }
}

/// <summary>Small builders so screens read as content rather than node plumbing.</summary>
public static class Ui
{
    /// <summary>A dark fade behind text that sits on the range.</summary>
    public static ColorRect Shade(Vector2 dir, float hold, float peak) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/shade.gdshader") }; m.SetShaderParameter("dir", dir); m.SetShaderParameter("hold", hold); m.SetShaderParameter("peak", peak); m.SetShaderParameter("col", Look.Ink); return new ColorRect { Material = m, MouseFilter = Control.MouseFilterEnum.Ignore }; }
    /// <summary>A column width that gives way when the interface is large or the window is narrow, so pages never run off the side.</summary>
    public static float W(float n) { if (n < 150 || App.I == null || !App.I.IsInsideTree()) return n; float v = App.I.GetViewport().GetVisibleRect().Size.X; return v >= 1700 ? n : MathF.Round(n * Math.Max(0.55f, v / 1700)); }
    /// <summary>As wide as asked, or as wide as the page allows.</summary>
    public static float Wide(float n) => Math.Min(n, (App.I?.IsInsideTree() == true ? App.I.GetViewport().GetVisibleRect().Size.X : 1920) - 2 * Side(96) - 16);
    /// <summary>One line that ends in an ellipsis when there is no room, with the full text as a tooltip.</summary>
    public static Label Trim(this Label l) { l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; l.ClipText = true; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; l.TooltipText = l.Text; return l; }
    public static int Side(int n) => n >= 90 ? (int)MathF.Round(n * W(1000) / 1000 * (W(1000) < 1000 ? 0.7f : 1)) : n;
    public enum T { Body, Small, Lead, Title, Head, Reading, Huge, Strong }
    public static Label Text(string s, T k = T.Body, Color? c = null, bool wrap = false, float width = 0)
    {
        var (size, font) = k switch { T.Small => (16, Look.Font(430)), T.Lead => (22, Look.Font(430)), T.Title => (46, Look.Font(640, 108)), T.Head => (25, Look.Font(620, 104)), T.Reading => (30, Look.Font(560, 118)), T.Huge => (84, Look.Font(600, 112, false)), T.Strong => (18, Look.Font(620)), _ => (18, Look.Font(430)) };
        var l = new Label { Text = s, VerticalAlignment = VerticalAlignment.Center }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeFontOverride("font", font); if (c is { } q) l.AddThemeColorOverride("font_color", q); if (wrap || width > 0) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; if (width > 0) l.CustomMinimumSize = new(W(width), 0); } return l;
    }
    public static Button Button(string s, Action a, string kind = "", string? tip = null) { var b = new Button { Text = s, ThemeTypeVariation = kind, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; if (tip != null) b.TooltipText = tip; b.Pressed += () => { Sfx.Click(); a(); }; return b; }
    public static T2 Add<T2>(this T2 p, params Node?[] c) where T2 : Node { foreach (var n in c) if (n != null) p.AddChild(n); return p; }
    public static VBoxContainer Col(int gap, params Node?[] c) { var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", gap); return v.Add(c); }
    public static HBoxContainer Row(int gap, params Node?[] c) { var v = new HBoxContainer(); v.AddThemeConstantOverride("separation", gap); return v.Add(c); }
    /// <summary>Keeps a short line of buttons on one line when it stands inside another line.</summary>
    public static HFlowContainer OneLine(this HFlowContainer c) { c.Ready += () => c.CustomMinimumSize = new(c.GetChildren().OfType<Control>().Sum(x => x.GetCombinedMinimumSize().X + c.GetThemeConstant("h_separation")), 0); return c; }
    public static HFlowContainer Flow(int gap, params Node?[] c) { var v = new HFlowContainer(); v.AddThemeConstantOverride("h_separation", gap); v.AddThemeConstantOverride("v_separation", gap); return v.Add(c); }
    public static GridContainer Grid(int cols, int h, int v, params Node?[] c) { var g = new GridContainer { Columns = cols }; g.AddThemeConstantOverride("h_separation", h); g.AddThemeConstantOverride("v_separation", v); return g.Add(c); }
    public static MarginContainer Pad(Node c, int l, int t = -1, int r = -1, int b = -1) { var m = new MarginContainer(); m.AddThemeConstantOverride("margin_left", Side(l)); m.AddThemeConstantOverride("margin_top", t < 0 ? l : t); m.AddThemeConstantOverride("margin_right", Side(r < 0 ? l : r)); m.AddThemeConstantOverride("margin_bottom", b < 0 ? (t < 0 ? l : t) : b); return m.Add(c); }
    public static PanelContainer Panel(Node c, Color? bg = null, int pad = 24, Color? border = null) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Look.Panel(bg ?? Look.Surface, pad, border)); return p.Add(c); }
    public static ScrollContainer Scroll(Control c) { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var s = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FollowFocus = true }; return s.Add(c); }
    public static T2 Grow<T2>(this T2 c, bool v = false) where T2 : Control { c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; if (v) c.SizeFlagsVertical = Control.SizeFlags.ExpandFill; return c; }
    public static T2 Min<T2>(this T2 c, float w, float h = 0) where T2 : Control { c.CustomMinimumSize = new(W(w), h); return c; }
    public static Control Gap(float w = 0, float h = 0) => new Control { CustomMinimumSize = new(w, h), MouseFilter = Control.MouseFilterEnum.Ignore }; public static Control Spring() => new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }; public static HSeparator Rule() => new();
    public static OptionButton Choice(IReadOnlyList<string> items, int sel, Action<int> f, float w = 260) { var o = new OptionButton { CustomMinimumSize = new(W(w), 0), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, ClipText = true }; foreach (var i in items) o.AddItem(i); if (sel >= 0 && sel < items.Count) o.Selected = sel; o.ItemSelected += i => { Sfx.Click(); f((int)i); }; return o; }
    public static CheckButton Toggle(string s, bool v, Action<bool> f) { var c = new CheckButton { Text = s, ButtonPressed = v, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin }; c.Toggled += on => { Sfx.Click(); f(on); }; return c; }
    public static Control Slider(double v, double lo, double hi, double step, Action<double> f, Func<double, string>? show = null, float w = 300) { show ??= x => x.ToString("0.##"); var s = new HSlider { MinValue = lo, MaxValue = hi, Step = step, Value = v, CustomMinimumSize = new(W(w), 28), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; var l = Text(show(v)).Min(80); s.ValueChanged += x => { l.Text = show(x); f(x); }; return Row(16, s, l); }
    /// <summary>A number box that reports only valid input and says what is wrong otherwise.</summary>
    public static Control Number(double? v, double lo, double hi, Action<double> f, string suffix = "", float w = 150, bool optional = false, Action? cleared = null)
    {
        var e = new LineEdit { Text = v is double d ? d.ToString("0.######") : "", CustomMinimumSize = new(w, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, PlaceholderText = optional ? "Optional" : "" }; var err = Text("", T.Small, Look.Accent); err.Visible = false; e.TextChanged += s => { s = s.Trim().Replace(',', '.'); if (s == "" && optional) { err.Visible = false; cleared?.Invoke(); return; } bool ok = double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) && double.IsFinite(x) && x >= lo && x <= hi; err.Visible = !ok; err.Text = lo > 0 && lo < 0.0001 ? "Enter a number above 0" : $"Enter {lo:0.####} to {hi:0.####}"; if (ok) f(x); }; return Row(10, e, suffix != "" ? Text(suffix, T.Body, Look.Muted) : null, err);
    }
    public static Control Field(string label, Control c, string? help = null, float w = 280) => Row(20, Col(2, Text(label, T.Body, null, true, w), help != null ? Text(help, T.Small, Look.Muted, true, w) : null).Min(w).Middle(), c); static T Middle<T>(this T c) where T : Control { c.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; return c; }
    public static void Clear(this Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }
}
