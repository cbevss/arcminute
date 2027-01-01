using System.Net;
using Arcminute.Core;
using Arcminute.Core.Audio;
using Arcminute.Core.Friends;
using Arcminute.Core.Learn;
using Godot;
using Seat = Arcminute.Core.Friends.Seat;

namespace Arcminute.Game;

/// <summary>The room this copy of Arcminute is in, if any, and everything that starts or ends because of it. No port is opened and nothing is sent before the player opens or joins a room.</summary>
public static class Together
{
    public static Party? P { get; private set; } public static RoomSetup Draft = new(); public static bool Joining { get; private set; } public static string Problem = ""; static FriendStore? store; static Store? of; static CancellationTokenSource? cancel; static LiveBoard? board;
    /// <summary>Scores and names of friends, read again whenever the data folder was replaced.</summary>
    public static FriendStore Friends { get { if (of != App.Store || store == null) { of = App.Store; store = new(App.Store); } return store; } }
    public static bool Open => P is { Closed: null }; static bool playing; static int round = -1; static (int, double) sent; static double sentAt; public static bool Playing => playing;
    static List<BoardEntry> Own() => Friends.Me.Share ? Friends.Bests(App.Store.History, App.Audio.History, App.Sixth.History) : new();
#if DEBUG
    /// <summary>Development only: stay on the loopback address, so that tests never reach the network.</summary>
    static readonly bool local = OS.GetCmdlineUserArgs().Contains("--loopback");
#else
    const bool local = false;
#endif

    public static void Host_() { if (Open || Joining) return; Leave(); Problem = ""; try { var h = Host.Open(Friends, () => Learn.Lib, Own(), App.NewSeed, local ? IPAddress.Loopback : null, Outside()); Take(h); h.Set(Json.Clone(Draft)); if (Friends.Me.Router && !local) Router.Open(h); } catch (IOException e) { Problem = e.Message; } Show(); }
    static IEnumerable<IPAddress>? Outside() => IPAddress.TryParse(Friends.Me.Address, out var a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? new[] { a } : null;
    public static void Join(string code)
    {
        if (Open || Joining) return; Leave(); Problem = ""; Invite inv; try { inv = Invite.Parse(code); } catch (InvalidDataException e) { Problem = e.Message; Show(); return; } Joining = true; var c = cancel = new(); var f = Friends; var own = Own(); Show();
        App.Later(() => Guest.Join(f, () => Learn.Lib, inv, own, c.Token).GetAwaiter().GetResult(), t => { if (cancel != c) { if (t.IsCompletedSuccessfully) t.Result.Dispose(); else _ = t.Exception; return; } Joining = false; cancel = null; if (t.IsCompletedSuccessfully) Take(t.Result); else Problem = t.Exception?.GetBaseException() is IOException e ? e.Message : "The room could not be joined."; Show(); });
    }
    public static void StopJoining() { cancel?.Cancel(); cancel = null; Joining = false; Show(); }
    static void Take(Party p)
    {
        P = p; playing = false; round = -1; p.Said = s => { if (!App.Playing) App.Toast(s); }; p.Began = Begin; p.Changed = Changed; p.GotReplay = Watch; if (p is Guest g) g.Walked = m => { if (App.Current is FriendsScreen) Walk(m); else App.Toast("The walk has started. Open your room to join in."); }; board ??= new LiveBoard(); if (!board.IsInsideTree()) App.Pin(board);
    }
    public static void Leave() { cancel?.Cancel(); cancel = null; Joining = false; Router.Close(); P?.Dispose(); P = null; playing = false; board?.Refresh(); }
    /// <summary>Tells the others before the program ends, and closes the port in the router.</summary>
    public static void Quit() { if (P == null && !Joining) return; bool any = P != null; Leave(); if (any) System.Threading.Thread.Sleep(120); Router.Finish(); }
    /// <summary>Opens the room's page, or refreshes it when it is already there.</summary>
    public static void Show() { if (App.Current is FriendsScreen f) f.Refresh(); else App.Open("friends"); board?.Refresh(); }
    static void Changed()
    {
        if (P == null) return; if (playing && P.Closed == null && (P.S.Stage != Stage.Round || P.S.Round != round || P.Mine is { Finished: true })) { playing = false; if (App.Playing || App.Current is QuestionRun) { App.Toast("The round ended before you were done."); App.Open("friends"); } } if (P.Closed is { } why && !playing) { Problem = why; P = null; Router.Close(); if (App.Current is not FriendsScreen) App.Toast(why); } if (App.Current is FriendsScreen f) f.Refresh(); board?.Refresh();
    }
    /// <summary>Called once a frame.</summary>
    public static void Tick()
    {
        if (P == null) return; P.Pump(Party.Now); if (P == null) return; Router.Tick(); if (!playing || Party.Now - sentAt < .25) return; var far = App.Current switch { Runner r => r.Far, AudioRunner a => a.Far, SixthRunner s => s.Far, QuestionRun q => q.Far, _ => default }; if (far.Of > 0 && (far.Done, far.Live) != sent) { sent = (far.Done, far.Live); sentAt = Party.Now; P.Progress(round, far.Done, far.Of, far.Live); }
    }

    // ---- Playing a round ----
    static void Begin(PlayItem i, int r)
    {
        round = r; playing = true; sent = default; foreach (var c in App.I.GetNode("/root").FindChildren("*", "", true, false).OfType<Overlay>().ToList()) c.Close(); bool here = DisplayServer.WindowIsFocused();
#if DEBUG
        here |= Shots.Pilot;
#endif
        if (!here) App.I.GetWindow().RequestAttention(); string title = i.Title(Learn.Lib), note = $"Round {r + 1}{(P!.S.Rounds > 1 && P.S.Setup.Mode != "last" ? $" of {P.S.Rounds}" : "")}. Everybody has the same layout. Interrupted rounds count as zero."; bool pad = App.InputKind == "pad"; void Give() => Done(r, new(0, 0, pad, null)); const string leave = "Give up this round";
        if (i.Aim is { } a) App.Go(new Runner(new() { Spec = a, Aim = App.Aim(App.Me()), Title = title, Note = note, Match = true, AutoStart = here, Leave = Give, LeaveText = leave, InputKind = App.InputKind, Done = x => { var rec = App.Record(x, "friends"); App.Store.AddRun(rec, x.Results, App.Store.Settings.SaveReplays ? x.Replay : null); Done(r, new(ScoreCheck.Points(x.Results, x.S), x.Summary.Score, pad, x.Replay.ToBytes())); } }), false);
        else if (i.Ear is { } e) App.Go(new AudioRunner(new() { Spec = e, Aim = App.Aim(App.Me()), Sound = AudioFlow.Config(e.Bench), Title = title, Note = note, Match = true, AutoStart = here, Leave = Give, LeaveText = leave, InputKind = App.InputKind, Done = x => { x.Record.Set = "friends"; if (x.Record.Rounds > 0) App.Audio.Add(x.Record, App.Store.Settings.SaveReplays ? x.Replay : null); Done(r, new(ScoreCheck.Points(x.Sim), x.Record.Score, pad, x.Replay.ToBytes())); } }), false);
        else if (i.Six is { } six) App.Go(new SixthRunner(new() { Spec = six, Aim = App.Aim(App.Me()), Sound = AudioFlow.Config(false), Place = InSiege.Say(SixthFlow.At(six)), Title = title, Note = note, Match = true, AutoStart = here, Leave = Give, LeaveText = leave, InputKind = App.InputKind, Done = x => { SixthFlow.Keep(x); Done(r, new(ScoreCheck.Points(x.Sim), x.Sim.Pauses > 0 ? 0 : x.Sim.Score, pad, x.Replay.ToBytes())); } }), false);
        else App.Go(new QuestionRun(title, QuizSet.Make(Learn.Lib, i), "", "choose", 40) { Board = BoardKey.Of(i, "mouse"), Match = m => Done(r, new(m, m, false, null)), GiveUp = Give }, false); board?.Refresh();
    }
    static void Done(int r, RoundDone d) { playing = false; if (P is { Closed: null } p) p.Result(r, d); else if (P?.Closed is { } why) { Problem = why; P = null; Router.Close(); } App.Open("friends"); board?.Refresh(); }
    static void Watch(int seat, int r, byte[]? b)
    {
        if (b == null) { App.Toast("This replay is no longer there."); return; } string who = P?.S.Seat(seat)?.Name ?? "Player"; var item = P?.Item(r); void Back() => App.Open("friends");
        // Played through once in the background first, so that a damaged replay never reaches the screen
        App.Later<object>(() => { if (item == null) throw new InvalidDataException("This replay is no longer there."); var v = ScoreCheck.Round(b, item); if (!v.Ok) throw new InvalidDataException(v.Why == "" ? "The replay could not be played." : v.Why); return item.Aim != null ? ScoreCheck.ReadAim(b) : item.Six != null ? ScoreCheck.ReadSixth(b) : ScoreCheck.ReadEar(b); }, t =>
        {
            if (!t.IsCompletedSuccessfully) { App.Toast(t.Exception?.GetBaseException() is InvalidDataException e ? e.Message : "The replay could not be played."); return; } if (playing || App.Current is not FriendsScreen) return; if (t.Result is Replay a) App.Go(new ReplayScreen(a, null, -1, Back), false); else if (t.Result is Core.Sixth.SixthReplay x) App.Go(new SixthReplayScreen(x, null, -1, Back), false); else App.Go(new AudioReplayScreen((AudioReplay)t.Result, null, -1, Back), false); App.Toast($"{who}, round {r + 1}");
        });
    }
    /// <summary>Puts a drill on the list of the room, or of the next one.</summary>
    public static void Add(PlayItem i, bool stay = false)
    {
        var s = P is Host h ? h.S.Setup : Draft; if (P is Guest) { App.Toast("Only the host chooses the drills. Tell them which one you want."); return; } if (P is Host { S.Stage: Stage.Round or Stage.Table }) { App.Toast("Wait until the match is over, then add it."); return; } if (s.Items.Count >= RoomSetup.MaxItems) { App.Toast($"A match holds {RoomSetup.MaxItems} drills."); return; } var n = Json.Clone(s); if (n.Mode == "walk") n.Mode = "race"; n.Items.Add(i); if (n.TooBig) { App.Toast("Your own drills on this list are too large to send together. Remove one first."); return; } Put(n); if (stay) App.Toast($"Added {i.Title(Learn.Lib)}."); else App.Open("friends");
    }
    public static void Put(RoomSetup s) { Draft = Json.Clone(s); if (P is Host h) h.Set(s); else Show(); }

    // ---- Walking together ----
    public static void Walk(string map) { if (EnvLibrary.Find(map) is { Map: not null }) App.Go(new RoamScreen(map, () => App.Open("friends")), false); }
    public static bool Walking(string map) => P is { Closed: null } p && p.S.Setup.Mode == "walk" && p.S.Setup.Map == map; public static void Here(Step s) => P?.Walk(s);
    public static IEnumerable<(Seat Seat, Step Step, double Age)> Others(string map) { if (P is not { Closed: null } p) yield break; foreach (var (n, x) in p.Steps) if (n != p.My && x.Step.Map == map && p.S.Seat(n) is { Here: true } s && Party.Now - x.At < 6) yield return (s, x.Step, Party.Now - x.At); }
    public static readonly Color Blue = new("7FB2E5"), Gold = new("D9B36C"); public static Color Of(Seat s) => P?.S.Setup.Mode == "teams" ? s.Team == 0 ? Blue : Gold : palette[s.N % palette.Length]; static readonly Color[] palette = { new("7FB2E5"), new("D9B36C"), new("8CCB9B"), new("D98FB0"), new("B7A1E0"), new("E0A07A"), new("7CCFCB"), new("C9C27A") };
}

/// <summary>Asks the home router to let friends in while a room is open. Only when the player switched it on.</summary>
public static class Router
{
    static Upnp? upnp; static int port; static double again; static bool busy; static int turn; public static string Status { get; private set; } = ""; public static Invite? Better { get; private set; }
    static bool Shared(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 100 && b[1] is >= 64 and < 128 || b[0] == 0; }
    public static void Open(Host h)
    {
        if (busy || upnp != null) return; busy = true; int me = ++turn, p = h.Port; Status = "Asking the router"; App.Later<(Upnp? U, string Ip)>(() => { var u = new Upnp(); if (u.Discover(2500, 2, "InternetGatewayDevice") != (int)Upnp.UpnpResult.Success || u.GetGateway() is not { } g || !g.IsValidGateway()) return (null, ""); if (u.AddPortMapping(p, p, "Arcminute room", "TCP", 7200) != (int)Upnp.UpnpResult.Success && u.AddPortMapping(p, p, "Arcminute room", "TCP", 0) != (int)Upnp.UpnpResult.Success) return (null, "no"); return (u, u.QueryExternalAddress()); }, t =>
        {
            busy = false; var (u, ip) = t.IsCompletedSuccessfully ? t.Result : (null, ""); if (me != turn) { if (u != null) System.Threading.Tasks.Task.Run(() => u.DeletePortMapping(p, "TCP")); return; } upnp = u; port = p; again = Party.Now + 3600; bool good = IPAddress.TryParse(ip, out var a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork; Better = good && !Shared(a!) ? h.With(a!) : null;
            Status = u == null ? ip == "no" ? "The router answered but did not open the port. Open it by hand, or use a private network." : "No router answered. Many have this switched off. Open the port by hand, or use a private network." : Better != null ? $"The router opened port {p}. The code now leads to your public address." : "The router opened the port, but your provider shares one public address between several homes. Friends elsewhere cannot reach you this way. A private network such as Tailscale or ZeroTier works."; Together.Show();
        });
    }
    public static void Tick() { if (upnp is not { } u || Party.Now < again) return; again = Party.Now + 3600; int p = port; System.Threading.Tasks.Task.Run(() => { if (u.AddPortMapping(p, p, "Arcminute room", "TCP", 7200) != (int)Upnp.UpnpResult.Success) u.AddPortMapping(p, p, "Arcminute room", "TCP", 0); }); }
    static System.Threading.Tasks.Task? closing; public static void Close() { turn++; busy = false; Better = null; Status = ""; if (upnp is not { } u) return; upnp = null; int p = port; closing = System.Threading.Tasks.Task.Run(() => { u.DeletePortMapping(p, "TCP"); }); }
    /// <summary>Gives the router a moment to shut the port before the program ends.</summary>
    public static void Finish() => closing?.Wait(2500);
}

/// <summary>A small list over a drill with everybody's score so far. On other pages it is the way back to the room.</summary>
public partial class LiveBoard : PanelContainer
{
    public LiveBoard() { MouseFilter = MouseFilterEnum.Ignore; AddThemeStyleboxOverride("panel", Look.Panel(new(Look.Ink, .72f), 14)); Visible = false; } Control? seen;
    public override void _Process(double d) { if (App.Current != seen) Refresh(); }
    public void Refresh()
    {
        seen = App.Current; this.Clear(); var quit = App.I.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Quit"); if (quit != null) quit.FocusNeighborBottom = ""; if (Together.P is not { Closed: null } p || seen is FriendsScreen or RoamScreen) { Visible = false; return; } bool run = Together.Playing && seen is (Runner or AudioRunner or SixthRunner or QuestionRun); if (!run && (seen is Runner or AudioRunner or SixthRunner or QuestionRun or ReplayScreen or AudioReplayScreen or SixthReplayScreen || quit?.IsVisibleInTree() != true) || run && (!Together.Friends.Me.Live || App.Store.Settings.Access.LowDistraction)) { Visible = false; return; } Visible = true; MouseFilter = run ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
        if (run) { var c = Ui.Col(4); foreach (var s in p.S.Seats.Where(s => s.Playing).OrderByDescending(s => s.Finished ? s.Points.LastOrDefault() : s.Live).ThenBy(s => s.N)) { double v = s.Finished ? s.Points.LastOrDefault() : s.Live; bool me = s.N == p.My; c.Add(Ui.Row(12, new ColorRect { Color = Together.Of(s), CustomMinimumSize = new(5, 20), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore }, Name_(s, me), Num(s.Of == 0 && !s.Finished ? "" : $"{v:0}", 44, me), Num(!s.Here ? "left" : s.Finished ? "done" : s.Of > 0 ? $"{s.Done} of {s.Of}" : "", 74, false))); } foreach (var n in c.FindChildren("*", "Control", true, false)) ((Control)n).MouseFilter = MouseFilterEnum.Ignore; c.MouseFilter = MouseFilterEnum.Ignore; AddChild(c); bool low = seen is QuestionRun; SetAnchorsAndOffsetsPreset(low ? LayoutPreset.BottomRight : LayoutPreset.TopRight, LayoutPresetMode.Minsize, 20); GrowHorizontal = GrowDirection.Begin; GrowVertical = low ? GrowDirection.Begin : GrowDirection.End; }
        else { var go = Ui.Button("Open the room", () => App.Open("friends")); AddChild(Ui.Row(16, Ui.Text($"In a room with {Fmt_(p)}", Ui.T.Body), go)); if (quit != null) quit.FocusNeighborBottom = quit.GetPathTo(go); SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight, LayoutPresetMode.Minsize, 20); GrowHorizontal = GrowDirection.Begin; GrowVertical = GrowDirection.Begin; }
    }
    static Label Name_(Seat s, bool me) { var l = Ui.Text(s.Name, me ? Ui.T.Strong : Ui.T.Body).Trim(); l.CustomMinimumSize = new(130, 0); return l; }
    static Label Num(string t, float w, bool strong) { var l = Ui.Text(t, strong ? Ui.T.Strong : Ui.T.Body, strong ? null : Look.Muted); l.HorizontalAlignment = HorizontalAlignment.Right; l.CustomMinimumSize = new(w, 0); return l; }
    static string Fmt_(Party p) { var l = p.S.Seats.Where(s => s.N != p.My && s.Here).Select(s => s.Name).ToList(); return l.Count switch { 0 => "nobody else yet", 1 => l[0], 2 => $"{l[0]} and {l[1]}", _ => $"{l[0]} and {l.Count - 1} others" }; }
}
