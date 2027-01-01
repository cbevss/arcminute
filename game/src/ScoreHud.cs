using System.Globalization;
using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>
/// The live score over every kind of exercise. It listens to a LiveScore, so a new exercise only has to provide one of those.
/// It draws again only when something it shows has changed, and builds its texts only then.
/// </summary>
public partial class ScoreHud : Control
{
    readonly Func<Rect2> area; readonly HudSettings s = App.Store.Settings.Hud.Clean(); readonly bool still = App.Store.Settings.Access.ReducedMotion; LiveScore? live; double shown, last = -1, pointsAt = -9, sayAt = -9, bestAt = -9, add; string say = "", points = "", score = "", best = "", time = "", round = "", against = ""; int mark, goodBad; bool dirty = true, moving;
    readonly (string Value, string Name)[] stats = new (string, string)[5]; int rows; (int R, int W, int S, int D, int Left, int Rate, double T, double Score, int Of) was; Rect2 wasArea;
    const double PointsFor = 1.1, SayFor = 1.2, Fade = .3;
    public ScoreHud(Func<Rect2> picture) { area = picture; MouseFilter = MouseFilterEnum.Ignore; SetAnchorsPreset(LayoutPreset.FullRect); Visible = s.On; }
    public static Color Good => App.Store.Settings.Access.Palette == "default" ? new("74CF8C") : new("6FB7FF"); public static Color Bad => App.Store.Settings.Access.Palette == "default" ? new("FF5A3C") : new("FFA02E");
    public static bool Shapes => App.Store.Settings.Hud.Symbols || App.Store.Settings.Access.Palette != "default"; public static string Number(double v, int d) => (d == 0 ? Math.Round(v, MidpointRounding.ToEven) : v).ToString(d == 0 ? "#,0" : "#,0." + new string('0', d), CultureInfo.InvariantCulture); public static string Clock(double v) { int n = (int)Math.Ceiling(Math.Max(0, v) - 1e-6); return $"{n / 60}:{n % 60:00}"; }
    /// <summary>Starts over with a new run.</summary>
    public void Watch(LiveScore? l) { live = l; shown = l?.Score ?? 0; last = -1; pointsAt = sayAt = bestAt = -9; was = default; dirty = true; QueueRedraw(); } public LiveScore? Live => live;
    /// <summary>What is on the screen right now, for checks.</summary>
    public string Shown => score; public string Said => say;
    /// <summary>Takes in what happened up to run time t. Call once for every picture.</summary>
    public void Step(double t)
    {
        if (live is not { } l) return; l.Step(); double dt = last < 0 ? 0 : Math.Clamp(t - last, 0, .1); last = t; if (l.Events.Count > 0) Hear(l, t); if (!s.On) return;
        double gap = l.Score - shown; if (gap != 0) { shown = still || Math.Abs(gap) < (l.Decimals > 0 ? .05 : .5) || l.Finished ? l.Score : shown + gap * (1 - Math.Exp(-dt * 14)); dirty = true; }
        double left = l.Left, rate = l.Rate; var now = (l.Right, l.Wrong, l.Streak, l.Done, double.IsNaN(left) ? -1 : (int)Math.Ceiling(left - 1e-6), double.IsNaN(rate) ? -1 : (int)Math.Round(rate * 100), l.Times, l.Score, l.Of); if (now != was) { was = now; dirty = true; } bool was2 = moving; moving = t - pointsAt < PointsFor || t - sayAt < SayFor || t - bestAt < 2.4; var a = area(); if (a != wasArea) { wasArea = a; dirty = true; } if (dirty || moving || was2) { if (dirty) Words(l); dirty = false; QueueRedraw(); }
    }
    void Hear(LiveScore l, double t)
    {
        double got = 0, late = 0, times = 0; int up = 0; bool right = false, wrong = false, miss = false, slow = false; foreach (var e in l.Events) switch (e.K) { case ScoreKind.Points: got += e.A; break; case ScoreKind.Correct: right = true; break; case ScoreKind.Incorrect: wrong = true; break; case ScoreKind.Miss: miss = true; break; case ScoreKind.Timeout: slow = true; break; case ScoreKind.Penalty: late += e.A; break; case ScoreKind.StreakUp: up = e.N; break; case ScoreKind.Multiplier: times = e.A; break; case ScoreKind.PersonalBest: bestAt = t; best = "New best"; break; }
        l.Events.Clear(); string p = got == 0 ? "" : (got > 0 ? "+" : "−") + Number(Math.Abs(got), l.Decimals); if (Math.Abs(got) > (l.Decimals > 0 ? .049 : .49)) { points = p; add = got; pointsAt = t; }
        string delay = late > 0 ? $" • +{late.ToString("0.00", CultureInfo.InvariantCulture)}s delay" : "";
        if (wrong) Say((live is AimLive ? "Wrong target" : "Incorrect") + delay, -1, 1); else if (miss) Say("Miss" + delay, -1, 2); else if (slow) Say("Too slow" + (got == 0 ? " • 0 points" : ""), -1, 3); else if (right && got > 0) Say(p + (times > 1 ? $" • ×{times.ToString("0.00", CultureInfo.InvariantCulture)}" : up >= 5 && up % 5 == 0 ? $" • {up} in a row" : ""), 1, 0); else if (late > 0) Say("Wait" + delay, -1, 3);
        void Say(string what, int good, int m) { say = what; goodBad = good; mark = m; sayAt = t; }
    }
    void Words(LiveScore l)
    {
        score = Number(shown, l.Decimals); rows = 0; void Row(string v, string n) => stats[rows++] = (v, n); Row(was.Rate < 0 ? "–" : was.Rate + "%", l.RateName); Row(l.Right.ToString(), l.RightName); Row(l.Wrong.ToString(), l.WrongName); Row(l.Streak.ToString(), "Streak"); if (l.Multiplies) Row("×" + l.Times.ToString("0.00", CultureInfo.InvariantCulture), "Multiplier");
        time = double.IsNaN(l.Left) ? "" : Clock(l.Left); round = l.Of > 1 ? $"Round {Math.Min(l.Done + (l.Finished ? 0 : 1), l.Of)} of {l.Of}" : ""; if (double.IsNaN(l.Best)) against = l.Finished ? "" : "No best yet"; else { double d = l.Score - l.Best; against = $"Best {Number(l.Best, l.Decimals)}, " + (Math.Abs(d) < (l.Decimals > 0 ? .05 : .5) ? "level" : d > 0 ? Number(d, l.Decimals) + " above" : Number(-d, l.Decimals) + " to go"); }
    }
    static float Side(double x) => x < .34 ? 0 : x > .66 ? 1 : .5f;
    public override void _Draw() { if (live is { } l && s.On) { float In(double at, double len) => (float)Num.Clamp01((at + len - last) / Fade); Paint(new Pen(this), area(), s, score, last - pointsAt < PointsFor ? points : "", add >= 0, In(pointsAt, PointsFor), last - bestAt < 2.4 ? best : "", In(bestAt, 2.4), stats, rows, time, round, against, l.Through, last - sayAt < SayFor ? say : "", goodBad > 0, mark, In(sayAt, SayFor)); } }
    /// <summary>Draws all parts. The settings page uses the same drawing for its preview.</summary>
    public static void Paint(Pen g, Rect2 img, HudSettings s, string score, string points, bool up, float pf, string best, float bf, (string Value, string Name)[] stats, int rows, string time, string round, string against, double through, string say, bool good, int mark, float sf)
    {
        float z = (float)s.Size, a = (float)s.Alpha, k = g.K; Vector2 At(double[] p) => (img.Position + new Vector2(img.Size.X * (float)p[0], img.Size.Y * (float)p[1])) * k; Color C(Color c, float f = 1) => new(c, a * f);
        if (s.Score) { var p = At(s.ScoreAt); float q = Side(s.ScoreAt[0]); g.Text(p + new Vector2(0, 42 * z * k), score, 46 * z, C(Look.Text), q); if (s.Points && points != "") g.Text(p + new Vector2(0, 70 * z * k), points, 22 * z, C(up ? Good : Bad, pf), q); else if (best != "") g.Text(p + new Vector2(0, 70 * z * k), best, 20 * z, C(Good, bf), q); }
        if (s.Stats && rows > 0) { var p = At(s.StatsAt); float q = Side(s.StatsAt[0]), w = 0; for (int i = 0; i < rows; i++) w = Math.Max(w, g.Wide(stats[i].Value, 20 * z)); for (int i = 0; i < rows; i++) { var at = p + new Vector2(0, (20 + 25 * i) * z * k); var (v, n) = stats[i]; if (q == 1) { g.Text(at, v, 20 * z, C(Look.Text), 1); g.Text(at - new Vector2(w + 10 * k * z, 0), n, 16 * z, C(Look.Muted), 1, false); } else { if (q == .5f) at.X -= 70 * z * k; g.Text(at, v, 20 * z, C(Look.Text), 0); g.Text(at + new Vector2(w + 10 * k * z, 0), n, 16 * z, C(Look.Muted), 0, false); } } }
        if (s.Round) { var p = At(s.RoundAt); float q = Side(s.RoundAt[0]), y = 20; if (time != "") { g.Text(p + new Vector2(0, (y + 8) * z * k), time, 30 * z, C(Look.Text), q); y += 34; } if (round != "") { g.Text(p + new Vector2(0, y * z * k), round, 18 * z, C(Look.Text), q); y += 24; } if (against != "") { g.Text(p + new Vector2(0, y * z * k), against, 16 * z, C(Look.Muted), q, false); y += 14; } float w = 180 * z * k; var bar = new Rect2(p + new Vector2(-w * q, y * z * k), new(w, 3 * k)); g.Box(bar, C(new(0, 0, 0), .45f)); g.Box(new(bar.Position, new(w * (float)Num.Clamp01(through), 3 * k)), C(Look.Text, .85f)); }
        if (s.Feedback && say != "") { var p = At(s.FeedbackAt); float q = Side(s.FeedbackAt[0]); if (s.FeedbackAt[0] is >= .34 and <= .66) q = s.FeedbackAt[0] > .53 ? 0 : s.FeedbackAt[0] < .47 ? 1 : .5f; var c = C(good ? Good : Bad, sf); float size = 21 * z; if (Shapes) { float w = g.Wide(say, size), d = 7 * z * k; var m = p + new Vector2(q == 0 ? d : q == 1 ? -w - d * 2.4f : -w / 2 - d * 1.2f, -size * k * .34f); Sign(g, m, d, c, mark); if (q == 0) p.X += d * 3.2f; else if (q == .5f) p.X += d * 1.2f; } g.Text(p, say, size, c, q); }
    }
    /// <summary>A tick, a cross, a ring for a miss and a bar for too slow, so colour is never the only sign.</summary>
    public static void Sign(Pen g, Vector2 m, float d, Color c, int mark) { float u = d / g.K; switch (mark) { case 0: g.Line(m + new Vector2(-d, 0), m + new Vector2(-d * .2f, d * .8f), c, 3); g.Line(m + new Vector2(-d * .2f, d * .8f), m + new Vector2(d, -d * .8f), c, 3); break; case 1: g.Line(m - new Vector2(d, d) * .8f, m + new Vector2(d, d) * .8f, c, 3); g.Line(m + new Vector2(-d, d) * .8f, m + new Vector2(d, -d) * .8f, c, 3); break; case 2: g.Ring(m, u * .9f, c, 2.5f); break; default: g.Line(m - new Vector2(d, 0), m + new Vector2(d, 0), c, 3); break; } }
}

/// <summary>The same live score as one line, for questions and matching, where there is no picture to draw over.</summary>
public partial class ScoreStrip : HBoxContainer
{
    readonly MarkLive live; readonly Label score, got, rest;
    public ScoreStrip(int questions, Core.Friends.BoardKey? board)
    {
        live = new(questions); if (board != null) { string k = board.ToString(); foreach (var q in Together.Friends.Quiz) if (q.Board == k && !(q.Score <= live.Best)) live.Best = q.Score; } AddThemeConstantOverride("separation", 12); AddChild(rest = Ui.Text("", Ui.T.Body, Look.Muted)); AddChild(got = Ui.Text("", Ui.T.Strong)); AddChild(score = Ui.Text("", Ui.T.Head)); foreach (var l in new[] { rest, got, score }) l.VerticalAlignment = VerticalAlignment.Center; Visible = App.Store.Settings.Hud.On && questions > 0; Show_();
    }
    public void Add(double mark) { double was = live.Score; live.Add(mark, Time.GetTicksMsec() / 1000.0); live.Step(); bool best = false; foreach (var e in live.Events) if (e.K == ScoreKind.PersonalBest) best = true; live.Events.Clear(); double up = live.Score - was; got.Text = best ? "New best" : "+" + ScoreHud.Number(up, 1); got.Modulate = up > 0 ? ScoreHud.Good : ScoreHud.Bad; Show_(); } public void Quiet() => got.Text = "";
    void Show_() { score.Text = ScoreHud.Number(live.Score, 1); rest.Text = (live.Done == 0 ? "" : $"{live.Right} right, {live.Wrong} not, streak {live.Streak}") + (double.IsNaN(live.Best) ? "" : (live.Done == 0 ? "" : ", ") + $"best {ScoreHud.Number(live.Best, 1)}"); }
}

/// <summary>Size, visibility and place of each part of the live score, over a small picture of a drill. Parts can be dragged or moved with the sliders.</summary>
public partial class HudEditor : VBoxContainer
{
    sealed partial class Pic : Control
    {
        public HudEditor E = null!; int drag = -1; static readonly (string, string)[] sample = { ("84%", "Accuracy"), ("16", "Correct"), ("3", "Incorrect"), ("6", "Streak"), ("×1.05", "Multiplier") };
        public override void _Draw()
        {
            DrawRect(new(Vector2.Zero, Size), new("4C5154")); DrawRect(new(0, Size.Y * .62f, Size.X, Size.Y * .38f), new("2A2D2F")); DrawCircle(new(Size.X * .68f, Size.Y * .5f), 15, new("C9C4B8")); Hud.Crosshair(this, (Size / 2).Round(), App.Store.Settings.Crosshair); var s = App.Store.Settings.Hud; if (!s.On) { DrawString(Look.Font(450), new(20, 34), "The live score is off.", HorizontalAlignment.Left, -1, 18, Look.Text); return; }
            var c = new HudSettings { Size = s.Size * Size.X / 1500, Alpha = s.Alpha, Score = s.Score, Points = s.Points, Stats = s.Stats, Round = s.Round, Feedback = s.Feedback, Symbols = s.Symbols, ScoreAt = s.ScoreAt, StatsAt = s.StatsAt, RoundAt = s.RoundAt, FeedbackAt = s.FeedbackAt }; ScoreHud.Paint(new Pen(this), new(Vector2.Zero, Size), c, "12,450", "+435", true, 1, "", 0, sample, 5, "0:42", "Round 8 of 20", "Best 13,100, 650 to go", .4, "+435 • 5 in a row", true, 0, 1); DrawSetTransform(Vector2.Zero, 0, Vector2.One); var b = Box(E.part); DrawRect(b, Look.Accent, false, 1.5f);
        }
        Rect2 Box(int i) { var s = App.Store.Settings.Hud; var p = At(s, i); float z = (float)s.Size * Size.X / 1500; var w = new[] { new Vector2(150, 78), new(190, 128), new(210, 84), new(210, 32) }[i] * z; float x = (float)p[0] * Size.X, q = i == 3 && p[0] is >= .34 and <= .66 ? p[0] > .53 ? 0 : p[0] < .47 ? 1 : .5f : p[0] < .34 ? 0 : p[0] > .66 ? 1 : .5f; return new Rect2(x - w.X * q, (float)p[1] * Size.Y - (i == 3 ? 24 * z : 0), w).Grow(4); }
        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b) { if (b.Pressed) { for (int i = 3; i >= 0; i--) if (Box(i).HasPoint(b.Position)) { drag = i; E.Pick(i); break; } } else if (drag >= 0) { drag = -1; E.Save(true); } AcceptEvent(); }
            else if (e is InputEventMouseMotion m && drag >= 0) { var p = At(App.Store.Settings.Hud, drag); p[0] = Math.Round(Math.Clamp(p[0] + m.Relative.X / Size.X, 0, 1), 4); p[1] = Math.Round(Math.Clamp(p[1] + m.Relative.Y / Size.Y, 0, .97), 4); E.Save(false); AcceptEvent(); }
        }
    }
    static double[] At(HudSettings s, int i) => i switch { 0 => s.ScoreAt, 1 => s.StatsAt, 2 => s.RoundAt, _ => s.FeedbackAt }; static readonly string[] names = { "Score", "Statistics", "Time and progress", "Feedback near the crosshair" }; int part; readonly Pic pic = new(); VBoxContainer side = null!;
    void Save(bool whole) { App.Store.Settings.Hud.Clean(); if (whole) { App.Store.SaveSettings(); Fill(); } pic.QueueRedraw(); } void Pick(int i) { part = i; Fill(); pic.QueueRedraw(); }
    public override void _Ready() { AddThemeConstantOverride("separation", 16); pic.E = this; pic.CustomMinimumSize = new(Ui.W(880), Ui.W(880) * 9 / 16); pic.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; side = Ui.Col(8); this.Add(pic, side); Fill(); }
    void Fill()
    {
        side.Clear(); var s = App.Store.Settings.Hud; void Up() { App.Store.SaveSettings(); pic.QueueRedraw(); } var at = At(s, part);
        side.Add(Ui.Field("Live score", Ui.Toggle("Show it in every drill", s.On, x => { s.On = x; Up(); }), "It fills up to the result you get at the end"), Ui.Field("Size", Ui.Slider(s.Size * 100, 60, 180, 5, x => { s.Size = x / 100; Up(); }, x => $"{x:0}%")), Ui.Field("Opacity", Ui.Slider(s.Alpha * 100, 20, 100, 5, x => { s.Alpha = x / 100; Up(); }, x => $"{x:0}%")), Ui.Field("Show", Ui.Col(2, Ui.Toggle("Score", s.Score, x => { s.Score = x; Up(); }), Ui.Toggle("Points under the score", s.Points, x => { s.Points = x; Up(); }), Ui.Toggle("Accuracy, answers and streak", s.Stats, x => { s.Stats = x; Up(); }), Ui.Toggle("Time, round and personal best", s.Round, x => { s.Round = x; Up(); }), Ui.Toggle("Feedback near the crosshair", s.Feedback, x => { s.Feedback = x; Up(); }))), Ui.Field("Signs", Ui.Toggle("Add a shape to green and red", s.Symbols, x => { s.Symbols = x; Up(); }), "Always on with the colour-safe palettes"),
            Ui.Field("Move", Ui.Choice(names, part, Pick, 320), "Or drag a part in the picture"), Ui.Field("Left to right", Ui.Slider(at[0] * 100, 0, 100, .5, x => { at[0] = x / 100; Up(); }, x => $"{x:0.#}%")), Ui.Field("Top to bottom", Ui.Slider(at[1] * 100, 0, 97, .5, x => { at[1] = x / 100; Up(); }, x => $"{x:0.#}%")), Ui.Button("Put everything back", () => { App.Store.Settings.Hud = new(); App.Store.SaveSettings(); Fill(); pic.QueueRedraw(); }));
    }
}

/// <summary>The score of a recording at the moment being shown. Stands in the top right corner of every replay view.</summary>
public partial class ReplayScore : PanelContainer
{
    readonly ScoreTrack p; readonly Label big = Ui.Text("0", Ui.T.Reading), small = Ui.Text("", Ui.T.Body, Look.Muted); ScoreTrack.At was; bool first = true;
    public ReplayScore(ScoreTrack t) { p = t; MouseFilter = MouseFilterEnum.Ignore; AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new(Look.Ink, .72f), ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 10, ContentMarginBottom = 10 }); big.HorizontalAlignment = small.HorizontalAlignment = HorizontalAlignment.Right; var c = Ui.Col(2, big, small); c.MouseFilter = MouseFilterEnum.Ignore; AddChild(c); SetAnchorsPreset(LayoutPreset.TopRight); GrowHorizontal = GrowDirection.Begin; OffsetRight = -16; OffsetTop = 16; }
    public void Show(double t)
    {
        if (p.Live is not { } l) { Visible = false; return; } var a = p.Get(t); if (!first && a == was) return; first = false; was = a; big.Text = $"{ScoreHud.Number(a.Score, l.Decimals)} of {ScoreHud.Number(l.Max, 0)}"; small.Text = (double.IsNaN(a.Rate) ? "" : $"{l.RateName} {a.Rate * 100:0}%, ") + $"streak {a.Streak}";
    }
}
